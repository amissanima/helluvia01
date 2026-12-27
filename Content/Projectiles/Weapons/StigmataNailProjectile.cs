#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Projectiles.Weapons;

/// <summary>
/// Соборный гвоздь арбалета Stigmata:
/// - Вылетает и остаётся вбитым прямо В ПРОСТРАНСТВЕ там, где был курсор игрока (или вбивается в поражённого врага/блок);
/// - Сцепляется кровавыми цепями со всеми вбитыми гвоздями (до 4);
/// - Связывает всех врагов, пригвождённых гвоздями, задетых цепями или оказавшихся ВНУТРИ площади между гвоздями
///   (враги с вбитыми в них кольями ВСЕГДА засчитываются как находящиеся внутри области!).
/// </summary>
public sealed class StigmataNailProjectile : ModProjectile
{
    public const string AssetPath = "helluvia01/Content/Assets/Projectiles/Weapons/StigmataNail";
    public const string GlowAssetPath = "helluvia01/Content/Assets/Projectiles/Weapons/StigmataNail_Glow";
    public override string Texture => AssetPath;

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static int _globalEmbedCounter;
    private static readonly List<Projectile> _chainCheckScratch = new(8);
    private static readonly List<Vector2> _polyScratch = new(8);
    private static readonly HashSet<int> _pinnedScratch = new();

    private bool _embedded;
    private bool _hasCursorTarget;
    private Vector2 _cursorTargetWorld;
    private Vector2 _launchDir;
    private int _pinnedNpcIndex = -1;
    private Vector2 _pinnedLocalOffset;
    private float _pinnedNpcStartRot;
    private float _nailRot;
    private int _embedOrder;
    private int _embedAge;
    private int _chainCutCooldown;
    private float _echoPulse;
    private float _execTension;

    public bool IsEmbedded => _embedded;
    public int EmbedOrder => _embedOrder;
    public int PinnedNpcIndex => _pinnedNpcIndex;
    public float NailRotation => _nailRot;
    public float EchoPulse01 => _echoPulse;

    public Vector2 ShackleWorldPos => Projectile.Center - _nailRot.ToRotationVector2() * 22f;

    private int SourceItemType => (int)Projectile.ai[2];
    private BowWeaponProfile? Profile => BowWeaponProfile.For(SourceItemType);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.timeLeft = 240;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 2;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public void SetExecutionTension(float tension01)
    {
        _execTension = Math.Clamp(tension01, 0f, 1f);
        if (_embedded && Projectile.timeLeft < 70)
            Projectile.timeLeft = 70;
    }

    public void TriggerEchoFlash() => _echoPulse = 1.0f;

    public override bool? CanDamage() => !_embedded;

    public override void AI()
    {
        if (_echoPulse > 0f)
            _echoPulse = MathF.Max(0f, _echoPulse - 0.055f);

        if (!_embedded)
        {
            if (!_hasCursorTarget)
            {
                _hasCursorTarget = true;
                _cursorTargetWorld = new Vector2(Projectile.ai[0], Projectile.ai[1]);
                _launchDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            }

            if (Projectile.velocity.LengthSquared() > 0.5f)
                _nailRot = Projectile.velocity.ToRotation();
            Projectile.rotation = _nailRot;

            int keep = Math.Min(_trailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _trail[i] = _trail[i - 1];
            _trail[0] = Projectile.Center;
            _trailCount = keep + 1;

            if (!Main.dedServ)
                Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.12f, 0.22f));

            if (_cursorTargetWorld != Vector2.Zero)
            {
                Vector2 toTarget = _cursorTargetWorld - Projectile.Center;
                float stepLen = MathF.Max(18f, Projectile.velocity.Length() * 1.15f);
                if (toTarget.LengthSquared() <= stepLen * stepLen || Vector2.Dot(toTarget, _launchDir) <= 0f)
                {
                    Projectile.Center = _cursorTargetWorld;
                    EmbedInSpace();
                }
            }
            return;
        }

        _embedAge++;
        Projectile.velocity = Vector2.Zero;

        if (_pinnedNpcIndex >= 0)
        {
            if (_pinnedNpcIndex >= Main.maxNPCs)
            {
                Projectile.Kill();
                return;
            }

            NPC npc = Main.npc[_pinnedNpcIndex];
            if (!npc.active || npc.life <= 0 || npc.dontTakeDamage)
            {
                _pinnedNpcIndex = -1;
                if (Projectile.timeLeft > 90)
                    Projectile.timeLeft = 90;
            }
            else
            {
                float dRot = npc.rotation - _pinnedNpcStartRot;
                Projectile.Center = npc.Center + _pinnedLocalOffset.RotatedBy(dRot);
                if (npc.TryGetGlobalNPC(out StigmataLinkGlobalNPC link))
                    link.ApplyLink(Projectile.owner, 24);
            }
        }

        if (!Main.dedServ)
            Lighting.AddLight(ShackleWorldPos, new Vector3(0.78f, 0.10f, 0.20f) * (0.75f + 0.45f * _echoPulse));

        if (Projectile.owner == Main.myPlayer)
            TickNetworkLinksAndCuttingIfLeader();
    }

    private static readonly int[] _prevIntactEdgeMask = new int[Main.maxPlayers];

    public static bool BuildPerimeterAndCheckIntact(List<Projectile> nails, List<Vector2> outPoints, float maxDistPx)
    {
        outPoints.Clear();
        int n = nails.Count;
        if (n == 0)
            return false;

        if (n >= 3)
        {
            Vector2 centroid = Vector2.Zero;
            for (int i = 0; i < n; i++)
                centroid += ((StigmataNailProjectile)nails[i].ModProjectile).ShackleWorldPos;
            centroid /= n;

            nails.Sort((a, b) =>
            {
                Vector2 pa = ((StigmataNailProjectile)a.ModProjectile).ShackleWorldPos;
                Vector2 pb = ((StigmataNailProjectile)b.ModProjectile).ShackleWorldPos;
                float aa = MathF.Atan2(pa.Y - centroid.Y, pa.X - centroid.X);
                float ab = MathF.Atan2(pb.Y - centroid.Y, pb.X - centroid.X);
                return aa.CompareTo(ab);
            });
        }

        for (int i = 0; i < n; i++)
            outPoints.Add(((StigmataNailProjectile)nails[i].ModProjectile).ShackleWorldPos);

        if (n < 2)
            return false;

        float maxDistSq = maxDistPx * maxDistPx;
        int edgeCount = n == 2 ? 1 : n;
        for (int e = 0; e < edgeCount; e++)
        {
            if (Vector2.DistanceSquared(outPoints[e], outPoints[(e + 1) % n]) > maxDistSq)
                return false;
        }
        return true;
    }

    private void TickNetworkLinksAndCuttingIfLeader()
    {
        _chainCheckScratch.Clear();
        CollectOwnerEmbeddedNails(Projectile.owner, Type, _chainCheckScratch);
        if (_chainCheckScratch.Count < 2 || _chainCheckScratch[0].whoAmI != Projectile.whoAmI)
            return;

        StigmataProfile cfg = Profile?.Stigmata ?? new StigmataProfile();
        float maxDist = cfg.MaxChainLinkDistancePx;
        float maxDistSq = maxDist * maxDist;

        bool allIntact = BuildPerimeterAndCheckIntact(_chainCheckScratch, _polyScratch, maxDist);
        int count = _polyScratch.Count;
        int edgeCount = count == 2 ? 1 : count;

        int curMask = 0;
        for (int e = 0; e < edgeCount; e++)
        {
            if (Vector2.DistanceSquared(_polyScratch[e], _polyScratch[(e + 1) % count]) <= maxDistSq)
                curMask |= 1 << e;
        }

        if ((uint)Projectile.owner < Main.maxPlayers)
        {
            int brokenBits = _prevIntactEdgeMask[Projectile.owner] & ~curMask;
            if (brokenBits != 0 && !Main.dedServ)
            {
                for (int e = 0; e < edgeCount; e++)
                {
                    if ((brokenBits & (1 << e)) != 0)
                    {
                        Vector2 mid = (_polyScratch[e] + _polyScratch[(e + 1) % count]) * 0.5f;
                        EffectDrawing.SpawnStigmataChainSnap(_polyScratch[e], _polyScratch[(e + 1) % count]);
                        SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.25f, Volume = 0.65f }, mid);
                    }
                }
            }
            _prevIntactEdgeMask[Projectile.owner] = curMask;
        }

        if (_chainCutCooldown > 0)
        {
            _chainCutCooldown--;
            return;
        }

        _chainCutCooldown = Math.Max(8, cfg.ChainTouchTickInterval);

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        int cutDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ChainTouchDamageMult));
        int critChance = (int)owner.GetTotalCritChance<OccultDamageClass>();

        _pinnedScratch.Clear();
        for (int nIdx = 0; nIdx < _chainCheckScratch.Count; nIdx++)
        {
            if (_chainCheckScratch[nIdx].ModProjectile is StigmataNailProjectile sn && sn.PinnedNpcIndex >= 0)
                _pinnedScratch.Add(sn.PinnedNpcIndex);
        }

        // 1. Связываем всех врагов внутри замкнутой площади + всех врагов с вбитыми кольями!
        if (count >= 3 && allIntact)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (IsNpcInsideNailPolygon(npc, _polyScratch, _pinnedScratch) && npc.TryGetGlobalNPC(out StigmataLinkGlobalNPC link))
                    link.ApplyLink(Projectile.owner, 45);
            }
        }

        // 2. Режущий урон и связывание работают по целым цепям
        for (int e = 0; e < edgeCount; e++)
        {
            Vector2 a = _polyScratch[e];
            Vector2 b = _polyScratch[(e + 1) % count];
            if (Vector2.DistanceSquared(a, b) > maxDistSq)
                continue;

            float segAngle = (b - a).ToRotation();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;

                float col = 0f;
                if (!Collision.CheckAABBvLineCollision(npc.Hitbox.TopLeft(), npc.Hitbox.Size(), a, b, 18f, ref col))
                    continue;

                if (npc.TryGetGlobalNPC(out StigmataLinkGlobalNPC link))
                    link.ApplyLink(Projectile.owner, 240);

                bool isPinnedInTarget = _pinnedScratch.Contains(i);
                int finalTickDmg = isPinnedInTarget ? Math.Max(1, (int)MathF.Round(cutDmg * 0.70f)) : cutDmg;
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= a.X ? 1 : -1;
                owner.ApplyDamageToNPC(npc, finalTickDmg, 0.5f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());

                if (!Main.dedServ)
                {
                    EffectDrawing.SpawnStigmataChainCutSpark(npc.Center, segAngle);
                    ParticleSystem.SpawnBurst(EffectDrawing.StigmataBloodParticle, npc.Center, 3, 2f, 7f, 0.65f, 1.1f);
                }
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_embedded)
            return;

        EmbedIntoTarget(target);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_embedded)
            return false;

        _nailRot = oldVelocity.SafeNormalize(Vector2.UnitX).ToRotation();
        EmbedIntoTile();
        return false;
    }

    private void EmbedIntoTarget(NPC target)
    {
        _embedded = true;
        _pinnedNpcIndex = target.whoAmI;
        _pinnedNpcStartRot = target.rotation;
        Vector2 rel = Projectile.Center - target.Center;
        float maxOff = MathF.Min(target.width, target.height) * 0.42f;
        if (rel.Length() > maxOff && rel.LengthSquared() > 1f)
            rel = rel.SafeNormalize(Vector2.Zero) * maxOff;
        _pinnedLocalOffset = rel;

        if (target.TryGetGlobalNPC(out StigmataLinkGlobalNPC link))
            link.ApplyLink(Projectile.owner, 240);

        FinalizeEmbedSetup();
    }

    private void EmbedIntoTile()
    {
        _embedded = true;
        _pinnedNpcIndex = -1;
        Projectile.Center += _nailRot.ToRotationVector2() * 6f;
        FinalizeEmbedSetup();
    }

    private void EmbedInSpace()
    {
        _embedded = true;
        _pinnedNpcIndex = -1;
        FinalizeEmbedSetup();
    }

    private void FinalizeEmbedSetup()
    {
        StigmataProfile cfg = Profile?.Stigmata ?? new StigmataProfile();
        _embedOrder = ++_globalEmbedCounter;
        _echoPulse = 1.0f;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = Math.Max(120, cfg.NailEmbedDurationTicks);
        Projectile.netUpdate = true;

        _chainCheckScratch.Clear();
        CollectOwnerEmbeddedNails(Projectile.owner, Type, _chainCheckScratch);
        int cap = Math.Max(2, cfg.MaxActiveNails);
        while (_chainCheckScratch.Count > cap)
        {
            _chainCheckScratch[0].Kill();
            _chainCheckScratch.RemoveAt(0);
        }

        if (_chainCheckScratch.Count >= 2)
            TriggerNetworkEchoPulse(cfg, _chainCheckScratch);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.35f, Volume = 0.85f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 0.65f }, Projectile.Center);
            EffectDrawing.SpawnStigmataEmbedRing(ShackleWorldPos, _nailRot);
            EffectDrawing.SpawnParallaxNeedleWave(
                Projectile.Center, 10, 7f, 22f,
                new Color(235, 20, 54), new Color(255, 232, 214), 0.88f, 7, 14, 0.85f,
                coneAngle: _nailRot + MathHelper.Pi, coneSpread: 1.1f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.StigmataBloodParticle, Projectile.Center, 8, 2.5f, 10f, 0.75f, 1.35f);
        }
    }

    private void TriggerNetworkEchoPulse(StigmataProfile cfg, List<Projectile> nails)
    {
        Player owner = Main.player[Projectile.owner];
        int echoDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * cfg.ChainEchoDamageMult));
        int critChance = Projectile.owner == Main.myPlayer && owner.active
            ? (int)owner.GetTotalCritChance<OccultDamageClass>()
            : 0;

        for (int i = 0; i < nails.Count; i++)
        {
            if (nails[i].whoAmI == Projectile.whoAmI)
                continue;

            if (nails[i].ModProjectile is not StigmataNailProjectile other)
                continue;
            if (Vector2.DistanceSquared(ShackleWorldPos, other.ShackleWorldPos) > cfg.MaxChainLinkDistancePx * cfg.MaxChainLinkDistancePx)
                continue;

            other.TriggerEchoFlash();

            if (Projectile.owner == Main.myPlayer && owner.active && other._pinnedNpcIndex >= 0 && other._pinnedNpcIndex < Main.maxNPCs)
            {
                NPC npc = Main.npc[other._pinnedNpcIndex];
                if (npc.active && !npc.friendly && !npc.dontTakeDamage && npc.life > 0)
                {
                    bool crit = Main.rand.Next(100) < critChance;
                    owner.ApplyDamageToNPC(npc, echoDmg, 1.0f, npc.Center.X >= owner.Center.X ? 1 : -1, crit, ModContent.GetInstance<OccultDamageClass>());
                }
            }
        }

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.45f + nails.Count * 0.14f, Volume = 0.72f }, Projectile.Center);
    }

    /// <summary>
    /// Проверяет, находится ли враг внутри площади между гвоздями:
    /// - Враг с вбитым в него колом (pinnedNpcIds) ВСЕГДА считается внутри области!
    /// - Также проверяются центр, углы, вершины и ребра многоугольника с допуском 36px (компенсирует вылет кольца -22px).
    /// </summary>
    public static bool IsNpcInsideNailPolygon(NPC npc, List<Vector2> rawPoints, HashSet<int>? pinnedNpcIds = null)
    {
        if (pinnedNpcIds != null && pinnedNpcIds.Contains(npc.whoAmI))
            return true;

        int n = rawPoints.Count;
        if (n < 3)
            return false;

        Vector2 centroid = Vector2.Zero;
        for (int i = 0; i < n; i++)
            centroid += rawPoints[i];
        centroid /= n;

        Span<Vector2> poly = stackalloc Vector2[Math.Min(n, 8)];
        Span<float> angles = stackalloc float[Math.Min(n, 8)];
        int m = poly.Length;
        for (int i = 0; i < m; i++)
        {
            poly[i] = rawPoints[i];
            angles[i] = MathF.Atan2(rawPoints[i].Y - centroid.Y, rawPoints[i].X - centroid.X);
        }

        for (int i = 1; i < m; i++)
        {
            Vector2 kp = poly[i];
            float ka = angles[i];
            int j = i - 1;
            while (j >= 0 && angles[j] > ka)
            {
                poly[j + 1] = poly[j];
                angles[j + 1] = angles[j];
                j--;
            }
            poly[j + 1] = kp;
            angles[j + 1] = ka;
        }

        Rectangle hb = npc.Hitbox;
        if (PointInPolygon(npc.Center, poly)
            || PointInPolygon(hb.TopLeft(), poly)
            || PointInPolygon(new Vector2(hb.Right, hb.Top), poly)
            || PointInPolygon(new Vector2(hb.Left, hb.Bottom), poly)
            || PointInPolygon(hb.BottomRight(), poly))
            return true;

        const float edgeTolerance = 36f;
        const float vertexTolSq = edgeTolerance * edgeTolerance;
        for (int i = 0; i < m; i++)
        {
            Vector2 closestToVert = Vector2.Clamp(poly[i], hb.TopLeft(), hb.BottomRight());
            if (Vector2.DistanceSquared(poly[i], closestToVert) <= vertexTolSq)
                return true;

            float col = 0f;
            if (Collision.CheckAABBvLineCollision(hb.TopLeft(), hb.Size(), poly[i], poly[(i + 1) % m], edgeTolerance, ref col))
                return true;
        }

        return false;
    }

    private static bool PointInPolygon(Vector2 pt, ReadOnlySpan<Vector2> poly)
    {
        bool inside = false;
        int n = poly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector2 pi = poly[i];
            Vector2 pj = poly[j];
            bool intersect = ((pi.Y > pt.Y) != (pj.Y > pt.Y))
                && (pt.X < (pj.X - pi.X) * (pt.Y - pi.Y) / ((pj.Y - pi.Y) + 0.0001f) + pi.X);
            if (intersect)
                inside = !inside;
        }
        return inside;
    }

    public static int CountEnemiesInsideNailPolygon(List<Vector2> points, HashSet<int>? pinnedNpcIds = null)
    {
        bool hasPoly = points.Count >= 3;
        bool hasPinned = pinnedNpcIds != null && pinnedNpcIds.Count > 0;
        if (!hasPoly && !hasPinned)
            return 0;

        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if ((pinnedNpcIds != null && pinnedNpcIds.Contains(i)) || (hasPoly && IsNpcInsideNailPolygon(npc, points)))
                count++;
        }
        return count;
    }

    public static void CollectOwnerEmbeddedNails(int ownerIndex, int nailProjType, List<Projectile> results)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == ownerIndex && p.type == nailProjType
                && p.ModProjectile is StigmataNailProjectile nail && nail.IsEmbedded)
            {
                results.Add(p);
            }
        }

        results.Sort((a, b) =>
        {
            int oa = ((StigmataNailProjectile)a.ModProjectile).EmbedOrder;
            int ob = ((StigmataNailProjectile)b.ModProjectile).EmbedOrder;
            return oa.CompareTo(ob);
        });
    }

    public static int CountOwnerEmbeddedNails(int ownerIndex)
    {
        int type = ModContent.ProjectileType<StigmataNailProjectile>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == ownerIndex && p.type == type
                && p.ModProjectile is StigmataNailProjectile nail && nail.IsEmbedded)
                count++;
        }
        return count;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Texture2D? glowTex = ModContent.HasAsset(GlowAssetPath)
            ? ModContent.Request<Texture2D>(GlowAssetPath, AssetRequestMode.ImmediateLoad).Value
            : null;

        bool isFull4 = _embedded && CountOwnerEmbeddedNails(Projectile.owner) >= (Profile?.Stigmata?.MaxActiveNails ?? 4);

        EffectDrawing.DrawStigmataNailVisual(
            Main.spriteBatch,
            tex,
            glowTex,
            _trail.AsSpan(0, _trailCount),
            Projectile.Center,
            ShackleWorldPos,
            _nailRot,
            _embedded,
            isFull4,
            _echoPulse,
            _execTension,
            lightColor,
            Main.GameViewMatrix.TransformationMatrix
        );
        return false;
    }
}
