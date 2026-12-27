#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Оккультная цепь арбалета Ossiarch с зональной физикой вокруг привязанного врага:
/// - Верхняя зелёная зона (конус ±45° строго над врагом): полностью невесомая, чёткая и мгновенно отзывчивая управляемость;
/// - Боковая и нижняя красная зона (остальные ~270°): +- обычное притяжение гравитации и приятная маятниковая инерция
///   при сохранении полного, отзывчивого контроля с WASD (легко раскачиваться и подниматься обратно в зелёную зону!).
/// </summary>
public sealed class OssiarchChainPlayer : ModPlayer
{
    private int _tetherNpcIndex = -1;
    private int _anchorProjIndex = -1;
    private Vector2 _anchorLocalOffset;
    private Vector2 _prevNpcCenter;
    private float _ropeLengthPx;
    private float _tension01;
    private int _tetherAge;
    private bool _wasJumpDown;

    public bool IsTethered => _tetherNpcIndex >= 0 && TryGetTetherAnchorWorld(out _, out _);
    public int TetherNpcIndex => _tetherNpcIndex;
    public float RopeLengthPx => _ropeLengthPx;
    public float Tension01 => _tension01;

    private OssiarchProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Ossiarch>())?.Ossiarch ?? new OssiarchProfile();

    public bool TryGetTetherAnchorWorld(out NPC? npc, out Vector2 anchorWorld)
    {
        if (_tetherNpcIndex >= 0 && _tetherNpcIndex < Main.maxNPCs)
        {
            NPC cand = Main.npc[_tetherNpcIndex];
            if (cand.active && !cand.friendly && !cand.dontTakeDamage && cand.life > 0)
            {
                npc = cand;
                anchorWorld = cand.Center + _anchorLocalOffset;
                return true;
            }
        }
        npc = null;
        anchorWorld = Vector2.Zero;
        return false;
    }

    public void AttachToNpc(NPC target, Vector2 impactWorld, int anchorProjWhoAmI)
    {
        OssiarchProfile cfg = GetConfig();

        if (_anchorProjIndex >= 0 && _anchorProjIndex < Main.maxProjectiles && _anchorProjIndex != anchorProjWhoAmI)
        {
            Projectile old = Main.projectile[_anchorProjIndex];
            if (old.active && old.owner == Player.whoAmI && old.type == ModContent.ProjectileType<OssiarchAnchorCross>())
                old.Kill();
        }

        _tetherNpcIndex = target.whoAmI;
        _anchorProjIndex = anchorProjWhoAmI;
        _prevNpcCenter = target.Center;

        Vector2 rel = impactWorld - target.Center;
        float maxOff = MathF.Min(target.width, target.height) * 0.42f;
        if (rel.Length() > maxOff && rel.LengthSquared() > 1f)
            rel = Vector2.Normalize(rel) * maxOff;
        _anchorLocalOffset = rel;

        float initDist = Vector2.Distance(Player.Center, target.Center + _anchorLocalOffset);
        _ropeLengthPx = Math.Clamp(initDist, cfg.MinRopeLengthPx, cfg.MaxRopeLengthPx);
        _tension01 = 0.75f;
        _tetherAge = 0;
        _wasJumpDown = Player.controlJump;

        Player.RemoveAllGrapplingHooks();
        Player.fallStart = (int)(Player.position.Y / 16f);

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            CombatText.NewText(Player.Hitbox, new Color(255, 86, 118), "CHAINED!", dramatic: false);
    }

    public void Detach(bool slingshotBoost = true)
    {
        if (_tetherNpcIndex < 0 && _anchorProjIndex < 0)
            return;

        Vector2 snapPos = Player.MountedCenter;
        if (TryGetTetherAnchorWorld(out _, out Vector2 anc))
            snapPos = anc;

        if (_anchorProjIndex >= 0 && _anchorProjIndex < Main.maxProjectiles)
        {
            Projectile p = Main.projectile[_anchorProjIndex];
            if (p.active && p.owner == Player.whoAmI && p.type == ModContent.ProjectileType<OssiarchAnchorCross>())
                p.Kill();
        }

        if (slingshotBoost && Player.velocity.LengthSquared() > 9f)
        {
            float spd = Player.velocity.Length();
            if (spd < 20f)
                Player.velocity *= 1.15f;
            Player.fallStart = (int)(Player.position.Y / 16f);
        }

        _tetherNpcIndex = -1;
        _anchorProjIndex = -1;
        _tension01 = 0f;
        _tetherAge = 0;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = 0.35f, Volume = 0.68f }, Player.Center);
            EffectDrawing.SpawnOssiarchChainBreak(Player.MountedCenter, snapPos);
        }
    }

    /// <summary>
    /// Вычисляет реальную скорость передвижения игрока с учётом ботинок, баффов скорости и аксессуаров.
    /// </summary>
    private float ComputePlayerMoveSpeed()
    {
        float bootCap = Player.accRunSpeed * MathF.Max(0.85f, Player.moveSpeed);
        float runCap = MathF.Max(Player.maxRunSpeed, bootCap);
        return Math.Clamp(runCap, 3.0f, 24.0f);
    }

    /// <summary>
    /// Возвращает вес «красной зоны» [0..1]:
    /// - 0.0 в верхнем зелёном секторе (конус ±45° строго над боссом: upDot = -radialOut.Y >= 0.76);
    /// - 1.0 в боковых и нижней красных зонах (upDot <= 0.58);
    /// - Плавный переход на границе ~45° без резких рывков.
    /// </summary>
    private static float EvaluateRedZoneWeight(Vector2 radialOut)
    {
        float upDot = -radialOut.Y; // +1.0 строго над боссом, 0.707 на ±45°, 0.0 сбоку, -1.0 снизу
        float green01 = MathHelper.SmoothStep(0f, 1f, Math.Clamp((upDot - 0.58f) / 0.18f, 0f, 1f));
        return 1f - green01;
    }

    public override void PreUpdateMovement()
    {
        if (_tetherNpcIndex < 0)
            return;

        OssiarchProfile cfg = GetConfig();

        if (!Player.active || Player.dead || Player.CCed || Player.HeldItem.type != ModContent.ItemType<Ossiarch>()
            || !TryGetTetherAnchorWorld(out NPC? host, out Vector2 anchorWorld) || host == null)
        {
            Detach(slingshotBoost: false);
            return;
        }

        float distFromHost = Vector2.Distance(Player.Center, anchorWorld);
        if (distFromHost > cfg.BreakRopeDistancePx)
        {
            Detach(slingshotBoost: false);
            return;
        }

        // Прыжок (Space) после 6 тиков сцепки — мгновенное отцепление
        bool jumpNow = Player.controlJump;
        bool jumpJustPressed = jumpNow && !_wasJumpDown;
        _wasJumpDown = jumpNow;

        _tetherAge++;
        if (_tetherAge > 6 && jumpJustPressed)
        {
            Detach(slingshotBoost: true);
            return;
        }

        Vector2 npcDelta = host.Center - _prevNpcCenter;
        _prevNpcCenter = host.Center;

        // Управляем гравитацией вручную, чтобы сохранить плавный переход между зелёной и красной зонами
        Player.gravity = 0f;
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.wingTime = MathF.Max(Player.wingTime, Player.wingTimeMax * 0.35f);

        Vector2 toPlayer = Player.Center - anchorWorld;
        float dist = toPlayer.Length();
        Vector2 radialOut = dist > 1f ? (toPlayer / dist) : -Vector2.UnitY; // От врага к игроку
        Vector2 radialIn = -radialOut;

        // 0 = верхняя зелёная зона (текущая невесомая физика), 1 = бока/низ красной зоны (гравитация + инерция)
        float redWeight = EvaluateRedZoneWeight(radialOut);

        // Скорость управления в цепи напрямую зависит от скорости передвижения игрока
        float effectiveMoveSpeed = ComputePlayerMoveSpeed();
        float maxControlSpeed = effectiveMoveSpeed * cfg.ChainSpeedFromPlayerMult;

        float ix = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
        float iy = (Player.controlDown ? 1f : 0f) - (Player.controlUp ? 1f : 0f);
        Vector2 input = new(ix, iy);
        bool hasInput = input.LengthSquared() > 0.01f;

        // 1. В красной зоне добавляем +- обычное притяжение гравитации (управляемое, с мягким потолком падения)
        if (redWeight > 0.01f)
        {
            float gravPull = cfg.RedZoneGravityPerTick * redWeight;
            Player.velocity.Y += gravPull;
            float maxFallSpeed = MathF.Max(13f, maxControlSpeed * 1.15f);
            if (Player.velocity.Y > maxFallSpeed)
                Player.velocity.Y = MathHelper.Lerp(Player.velocity.Y, maxFallSpeed, 0.25f);
        }

        // 2. Управление WASD + зональная инерция:
        //    - В зелёной зоне: чёткий ChainResponseLerp (0.26) и быстрая стабилизация;
        //    - В красной зоне: более мягкий RedZoneResponseLerp (0.135) и инерционный маятник при отпускании клавиш!
        float responseLerp = MathHelper.Lerp(cfg.ChainResponseLerp, cfg.RedZoneResponseLerp, redWeight);

        if (hasInput)
        {
            input.Normalize();
            Vector2 desiredVel = input * maxControlSpeed;
            Player.velocity = Vector2.Lerp(Player.velocity, desiredVel, responseLerp);

            // Управление длиной цепи
            float outwardInput = Vector2.Dot(input, radialOut);
            if (outwardInput > 0.25f && dist >= _ropeLengthPx - 28f)
            {
                _ropeLengthPx = MathF.Min(cfg.MaxRopeLengthPx, _ropeLengthPx + outwardInput * maxControlSpeed * cfg.ChainExtendSpeedRatio);
            }
            else if (outwardInput < -0.25f && dist < _ropeLengthPx)
            {
                _ropeLengthPx = MathF.Max(cfg.MinRopeLengthPx, MathF.Min(_ropeLengthPx, dist + 10f));
            }
        }
        else
        {
            float verticalAlign = MathF.Abs(radialOut.Y);
            float greenDamp = MathHelper.Lerp(0.86f, 0.78f, verticalAlign);
            float damp = MathHelper.Lerp(greenDamp, cfg.RedZoneIdleDamp, redWeight);
            Player.velocity *= damp;
            if (redWeight < 0.05f && Player.velocity.LengthSquared() < 0.04f)
                Player.velocity = Vector2.Zero;
        }

        // 3. ФИЗИКА ДИСТАНЦИИ И МАЯТНИКОВОЙ ЦЕПИ:
        //    - Если враг летит НА ИГРОКА (dist < _ropeLengthPx) -> цепь прослабляется и НЕ отталкивает;
        //    - Если цепь натянута (dist >= _ropeLengthPx) -> гасит радиальный уход, переводя гравитацию и инерцию
        //      в плавный маятниковый разгон по дуге, и тянет игрока за убегающим врагом!
        float npcMovingAway = Vector2.Dot(npcDelta, radialIn);

        if (dist >= _ropeLengthPx - 2f)
        {
            float stretch = MathF.Max(0f, dist - _ropeLengthPx);
            _tension01 = Math.Clamp(0.45f + stretch * 0.025f + MathF.Max(0f, npcMovingAway) * 0.06f, 0.45f, 1.0f);

            Vector2 relVel = Player.velocity - (npcMovingAway > 0f ? npcDelta : Vector2.Zero);
            float relOutSpeed = Vector2.Dot(relVel, radialOut);
            if (relOutSpeed > 0f && (!hasInput || Vector2.Dot(input, radialOut) <= 0.25f || _ropeLengthPx >= cfg.MaxRopeLengthPx - 1f))
                Player.velocity -= radialOut * relOutSpeed;

            if (npcMovingAway > 0.25f && npcDelta.LengthSquared() < 260f * 260f)
                Player.velocity += radialIn * MathF.Min(npcMovingAway * 0.85f, maxControlSpeed * 1.15f);

            if (stretch > 4f)
            {
                float pullStrength = MathF.Min(stretch * 0.36f, MathF.Max(14f, maxControlSpeed * 1.35f));
                Player.velocity += radialIn * MathF.Min(pullStrength, 7.5f);
                if (stretch > 28f)
                {
                    Vector2 targetPos = anchorWorld + radialOut * (_ropeLengthPx + 12f);
                    if (!Collision.SolidCollision(targetPos - Player.Size * 0.5f, Player.width, Player.height))
                        Player.Center = Vector2.Lerp(Player.Center, targetPos, 0.46f);
                }
            }
        }
        else
        {
            _tension01 = MathF.Max(0.14f, _tension01 * 0.88f);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(anchorWorld, new Vector3(0.95f, 0.12f, 0.28f));
            if (_tension01 > 0.60f && Main.rand.NextBool(3))
            {
                Vector2 mid = Vector2.Lerp(Player.MountedCenter, anchorWorld, Main.rand.NextFloat(0.15f, 0.85f));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.OssiarchBloodSparkParticle : EffectDrawing.OssiarchEctoSparkParticle,
                    mid,
                    Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.10f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override void UpdateDead() => Detach(slingshotBoost: false);
    public override void OnEnterWorld()
    {
        _tetherNpcIndex = -1;
        _anchorProjIndex = -1;
        _tension01 = 0f;
    }
}
