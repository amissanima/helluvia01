#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record LukkiGraftProfile(
    int LimbsRank1 = 4,                      // 4 паучьи лапы на 1-м ранге
    int LimbsRank2 = 6,                      // 6 паучьих лап на 2-м ранге
    float AnchorRangePx = 260f,              // Радиус поиска твёрдых тайлов для зацепа
    float DamageMultiplier = 1.24f,          // 1.24x урона оружия при опоре о камень
    float DrRank1 = 0.16f,                   // +16% DR на 1-м ранге при опоре
    float DrRank2 = 0.22f,                   // +22% DR на 2-м ранге при опоре
    int ImpaleIntervalTicks = 36,            // Удар свободными лапами каждые 0.6 сек
    float ImpaleRangePx = 225f,              // Радиус атаки лап по врагам
    float ImpaleRatioRank1 = 0.85f,          // 85% базового урона оружия на 1-м ранге
    float ImpaleRatioRank2 = 1.30f,          // 130% базового урона оружия на 2-м ранге
    float UntetheredWingPenalty = 0.50f      // -50% времени полёта крыльев без опоры рядом
);

public sealed class LukkiGraftPerk : PerkDefinition
{
    public static readonly LukkiGraftProfile DefaultProfile = new();

    public override string DisplayName => "Lukki Graft";
    public override PerkRarity Rarity => PerkRarity.Cataclysmic;
    public override int MaxStacks => 2;

    public override string FlavorQuote =>
        "\"Dark limbs sprout from the spine to grip the cavern walls—no longer bound to wings, yet tethered to the stone.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Sprouts 4 (Rank II: 6) arachnid limbs that anchor to solid tiles and walls within 260 px, granting infinite hover grip, +16% DR (Rank II: +22%), and 1.24x weapon damage.",
        "Every 0.6s, unanchored limbs impale nearby foes within 225 px for 85% weapon damage (Rank II: 130%) and slow them."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Wing flight time is reduced by 50% when no solid terrain is within 260 px, and skittering shadow limbs veil the edges of your sight."
    ];

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out LukkiGraftPlayer lp))
            return ScreenDistortionProfile.None;

        float scale = PerkStatPipeline.ResolveDownside(player, nameof(LukkiGraftPerk), "Vision", stacks >= 2 ? 1.2f : 1f);
        return new ScreenDistortionProfile(
            Desaturate: 0.10f * scale,
            BlindspotIntensity: 0.22f * scale,
            EdgeDepth: 0.24f * scale
        );
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.TriggerEdgeDepth(player.MountedCenter, strength: 0.32f, radius: 1.25f, decay: 0.14f);
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out LukkiGraftPlayer lp))
            return;

        LukkiGraftProfile cfg = DefaultProfile;
        if (lp.IsTerrainAnchored)
        {
            player.endurance += stacks >= 2 ? cfg.DrRank2 : cfg.DrRank1;
            player.wingTime = player.wingTimeMax;
            player.noFallDmg = true;
        }
        else if (player.wingTimeMax > 0)
        {
            float wingLoss = PerkStatPipeline.ResolveDownside(player, nameof(LukkiGraftPerk), "UntetheredWingTime", cfg.UntetheredWingPenalty);
            int minimumFlight = Math.Min(player.wingTimeMax, 15);
            player.wingTimeMax = Math.Max(minimumFlight, (int)MathF.Round(player.wingTimeMax * (1f - wingLoss)));
            if (player.wingTime > player.wingTimeMax)
                player.wingTime = player.wingTimeMax;
        }
    }

    public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
    {
        if (stacks > 0 && player.TryGetModPlayer(out LukkiGraftPlayer lp) && lp.IsTerrainAnchored)
            damage *= DefaultProfile.DamageMultiplier;
    }
}

public sealed class LukkiGraftPlayer : ModPlayer
{
    public struct ArachnidLimb
    {
        public Vector2 TipWorld;
        public Vector2 AnchorWorld;
        public bool IsAnchored;
        public float AttackFlash;
    }

    private readonly ArachnidLimb[] _limbs = new ArachnidLimb[6];
    private int _impaleTimer;
    private bool _initialized;

    public int Stacks =>
        Player.TryGetModPlayer(out PerkPlayer pp) ? pp.GetStacks(nameof(LukkiGraftPerk)) : 0;

    public int ActiveLimbCount =>
        Stacks <= 0 ? 0 : (Stacks >= 2 ? LukkiGraftPerk.DefaultProfile.LimbsRank2 : LukkiGraftPerk.DefaultProfile.LimbsRank1);

    public bool IsTerrainAnchored { get; private set; }
    public ReadOnlySpan<ArachnidLimb> Limbs => _limbs.AsSpan(0, ActiveLimbCount);

    public override void OnEnterWorld()
    {
        _initialized = false;
        _impaleTimer = 0;
        IsTerrainAnchored = false;
    }

    public override void PostUpdate()
    {
        int count = ActiveLimbCount;
        if (count <= 0 || Player.dead || !Player.active)
        {
            IsTerrainAnchored = false;
            _initialized = false;
            return;
        }

        LukkiGraftProfile cfg = LukkiGraftPerk.DefaultProfile;
        Vector2 spine = Player.MountedCenter;

        if (!_initialized)
        {
            _initialized = true;
            for (int i = 0; i < _limbs.Length; i++)
            {
                float ang = (MathHelper.TwoPi * i / 6f) + 0.4f;
                _limbs[i].TipWorld = spine + ang.ToRotationVector2() * 90f;
                _limbs[i].AnchorWorld = _limbs[i].TipWorld;
            }
        }

        int anchoredCount = 0;
        for (int i = 0; i < count; i++)
        {
            ref ArachnidLimb limb = ref _limbs[i];
            if (limb.AttackFlash > 0f)
                limb.AttackFlash = Math.Max(0f, limb.AttackFlash - 0.08f);

            float sectorAngle = ((i / (float)count) * MathHelper.TwoPi) - MathHelper.PiOver2 + 0.35f;
            bool stillValid = limb.IsAnchored &&
                              Vector2.DistanceSquared(spine, limb.AnchorWorld) <= cfg.AnchorRangePx * cfg.AnchorRangePx &&
                              IsSolidAnchorTile(limb.AnchorWorld);

            if (!stillValid)
            {
                if (TryFindAnchorPoint(spine, sectorAngle, cfg.AnchorRangePx, out Vector2 foundAnchor))
                {
                    limb.IsAnchored = true;
                    limb.AnchorWorld = foundAnchor;
                }
                else
                {
                    limb.IsAnchored = false;
                    float sway = MathF.Sin(Main.GlobalTimeWrappedHourly * 5f + i * 1.7f) * 0.25f;
                    limb.AnchorWorld = spine + (sectorAngle + sway).ToRotationVector2() * 112f;
                }
            }

            if (limb.IsAnchored)
                anchoredCount++;

            limb.TipWorld = Vector2.Lerp(limb.TipWorld, limb.AnchorWorld, 0.28f);
        }

        IsTerrainAnchored = anchoredCount >= 2;

        // Паучий захват за стены и потолки: удержание на месте без падения
        if (IsTerrainAnchored && !Player.controlDown && !Player.controlJump)
        {
            Player.gravity = 0f;
            if (Player.velocity.Y > 0f)
                Player.velocity.Y *= 0.72f;
        }

        // Периодический удар свободными лапами по ближайшим врагам
        _impaleTimer++;
        if (_impaleTimer >= cfg.ImpaleIntervalTicks)
        {
            _impaleTimer = 0;
            TryImpaleNearbyEnemies(cfg, count);
        }
    }

    private void TryImpaleNearbyEnemies(LukkiGraftProfile cfg, int count)
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        int weaponBase = Math.Max(20, Player.GetWeaponDamage(Player.HeldItem));
        float ratio = Stacks >= 2 ? cfg.ImpaleRatioRank2 : cfg.ImpaleRatioRank1;
        int strikeDamage = Math.Max(1, (int)MathF.Round(weaponBase * ratio));
        float rangeSq = cfg.ImpaleRangePx * cfg.ImpaleRangePx;

        int limbCursor = 0;
        for (int i = 0; i < Main.maxNPCs && limbCursor < count; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal || npc.lifeMax <= 5)
                continue;

            if (Vector2.DistanceSquared(Player.MountedCenter, npc.Center) > rangeSq)
                continue;

            ref ArachnidLimb limb = ref _limbs[limbCursor++];
            limb.TipWorld = npc.Center;
            limb.AttackFlash = 1.0f;

            int dir = Math.Sign(npc.Center.X - Player.MountedCenter.X);
            if (dir == 0) dir = Player.direction;

            NPC.HitInfo hit = new()
            {
                Damage = strikeDamage,
                Knockback = 2.5f,
                HitDirection = dir,
                Crit = false,
                DamageType = DamageClass.Generic
            };
            npc.StrikeNPC(hit);
            if (Main.netMode != NetmodeID.SinglePlayer)
                NetMessage.SendStrikeNPC(npc, hit);

            if (!npc.boss)
                npc.AddBuff(BuffID.Slow, 90);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.NPCHit19 with { Pitch = 0.35f, Volume = 0.55f }, npc.Center);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, npc.Center, 5, 3f, 8f);
            }
        }
    }

    private static bool TryFindAnchorPoint(Vector2 origin, float preferredAngle, float maxRangePx, out Vector2 anchorWorld)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            float spread = (attempt == 0) ? 0f : ((attempt % 2 == 1 ? 1f : -1f) * 0.24f * ((attempt + 1) / 2));
            Vector2 dir = (preferredAngle + spread).ToRotationVector2();

            for (float dist = 40f; dist <= maxRangePx; dist += 16f)
            {
                Vector2 sample = origin + dir * dist;
                if (IsSolidAnchorTile(sample))
                {
                    anchorWorld = sample;
                    return true;
                }
            }
        }

        anchorWorld = Vector2.Zero;
        return false;
    }

    private static bool IsSolidAnchorTile(Vector2 worldPos)
    {
        Point pt = worldPos.ToTileCoordinates();
        if (!WorldGen.InWorld(pt.X, pt.Y, 4))
            return false;

        Tile tile = Main.tile[pt.X, pt.Y];
        return (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType])) ||
               tile.WallType > WallID.None;
    }
}

public sealed class LukkiGraftVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 28;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out LukkiGraftPlayer lgp) &&
        lgp.ActiveLimbCount > 0;

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
    }

    public override void PostDrawTiles()
    {
        if (!IsActive || ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        DrawArachnidLimbs(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawArachnidLimbs(sb, targetTransform);
    }

    private static void DrawArachnidLimbs(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        LukkiGraftPlayer lgp = lp.GetModPlayer<LukkiGraftPlayer>();
        ReadOnlySpan<LukkiGraftPlayer.ArachnidLimb> limbs = lgp.Limbs;
        if (limbs.Length == 0)
            return;

        Vector2 spineScreen = lp.MountedCenter - Main.screenPosition;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 dOrigin = diamond.Size() * 0.5f;

        Color chitinBlack = new(10, 2, 6);
        Color arterialCrimson = new(195, 18, 48);
        Color scarletCore = new(245, 22, 58);

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        for (int i = 0; i < limbs.Length; i++)
        {
            LukkiGraftPlayer.ArachnidLimb limb = limbs[i];
            Vector2 tipScreen = limb.TipWorld - Main.screenPosition;
            Vector2 delta = tipScreen - spineScreen;
            float dist = delta.Length();
            if (dist < 8f)
                continue;

            // Вычисляем сустав-колено с изгибом вверх и в сторону от тела
            Vector2 mid = (spineScreen + tipScreen) * 0.5f;
            Vector2 perp = new(-delta.Y / dist, delta.X / dist);
            float bendSide = (tipScreen.X >= spineScreen.X) ? -1f : 1f;
            Vector2 kneeScreen = mid + perp * (bendSide * Math.Min(48f, dist * 0.34f)) + new Vector2(0f, -24f);

            DrawChitinSegment(sb, diamond, dOrigin, spineScreen, kneeScreen, 10.5f, chitinBlack, arterialCrimson, scarletCore, limb.AttackFlash);
            DrawChitinSegment(sb, diamond, dOrigin, kneeScreen, tipScreen, 7.5f, chitinBlack, arterialCrimson, scarletCore, limb.AttackFlash);

            // Узел крепления или острый коготь на конце
            sb.Draw(bloom, tipScreen, null, EffectDrawing.Emission(scarletCore, limb.IsAnchored ? 0.65f : 0.40f),
                0f, bloom.Size() * 0.5f, (limb.IsAnchored ? 22f : 16f) / bloom.Width, SpriteEffects.None, 0f);
        }

        sb.End();
    }

    private static void DrawChitinSegment(
        SpriteBatch sb,
        Texture2D diamond,
        Vector2 origin,
        Vector2 a,
        Vector2 b,
        float thickness,
        Color darkCol,
        Color crimsonCol,
        Color coreCol,
        float flash)
    {
        Vector2 seg = b - a;
        float len = seg.Length();
        if (len < 1f)
            return;

        float rot = seg.ToRotation();
        Vector2 mid = (a + b) * 0.5f;

        sb.Draw(diamond, mid, null, EffectDrawing.Surface(darkCol, 0.94f),
            rot, origin, new Vector2((len * 1.12f) / diamond.Width, (thickness * 1.35f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, mid, null, EffectDrawing.Emission(crimsonCol, 0.72f + 0.28f * flash),
            rot, origin, new Vector2(len / diamond.Width, (thickness * 0.58f) / diamond.Height), SpriteEffects.None, 0f);
        if (flash > 0.05f)
        {
            sb.Draw(diamond, mid, null, EffectDrawing.Emission(coreCol, 0.85f * flash),
                rot, origin, new Vector2((len * 0.9f) / diamond.Width, (thickness * 0.25f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }
}