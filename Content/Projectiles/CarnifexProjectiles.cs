#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Полупрозрачный чёрный теневой клинок, резко вырывающийся из земли (ShadowBladeEruption.fx)
/// с дрожащим красным CrossFlare в основании и по всей длине, и дрожащей теневой печатью в земле.
/// DrawScreenCheckFluff = 2200 гарантирует стабильный рендер даже у самого края экрана!
/// </summary>
public sealed class CarnifexShadowBladeEruption : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TelegraphTicks = 6;
    private const int EruptBurstTicks = 6;
    private const int HoldTicks = 12;
    private const int FadeTicks = 12;
    private const int TotalLifetime = TelegraphTicks + EruptBurstTicks + HoldTicks + FadeTicks;

    private static readonly Color AbyssVoid = new(5, 2, 7);
    private static readonly Color DarkBloodEdge = new(118, 10, 26);
    private static readonly Color CrimsonCore = new(242, 24, 52);

    private int DelayTicks => Math.Max(0, (int)Projectile.ai[0]);
    private int TrackNpcIndex => (int)Projectile.ai[1];
    private float TiltAngle => Projectile.ai[2]; // Лёгкий наклон для веера/каскада из 9 ударов

    private int _waitElapsed;
    private int _age;
    private bool _anchored;
    private Vector2 _baseWorld;
    private float _bladeAngle = -MathHelper.PiOver2;
    private float _bladeLength = 320f;
    private float _bladeWidth = 96f;
    private float _seed;
    private bool _burstTriggered;

    public override void SetStaticDefaults()
    {
        // Огромный запас отсечения — клинок НИКОГДА не пропадёт у края экрана!
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalLifetime + 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_waitElapsed < DelayTicks)
            return false;

        int activeAge = _age - TelegraphTicks;
        return (activeAge >= 0 && activeAge <= EruptBurstTicks + 4) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_anchored || _waitElapsed < DelayTicks)
            return false;

        float erupt01 = Math.Clamp((_age - TelegraphTicks) / (float)EruptBurstTicks, 0f, 1f);
        if (erupt01 <= 0.05f)
            return false;

        Vector2 dir = _bladeAngle.ToRotationVector2();
        Vector2 start = _baseWorld - dir * 16f;
        Vector2 end = _baseWorld + dir * (_bladeLength * MathF.Min(1.06f, erupt01 + 0.15f));
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, _bladeWidth * 0.72f, ref contact);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 14;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<Carnifex>());
    }

    /// <summary>
    /// Находит землю под целью (сканируя до 220px вниз); если враг высоко в воздухе, ставит печать ~125px под ним.
    /// </summary>
    private static Vector2 ResolveGroundBaseBelow(Vector2 targetCenter, float lateralOffsetX)
    {
        float x = targetCenter.X + lateralOffsetX;
        int tileX = Math.Clamp((int)(x / 16f), 2, Main.maxTilesX - 3);
        int startY = Math.Clamp((int)(targetCenter.Y / 16f), 2, Main.maxTilesY - 3);
        int maxScanY = Math.Min(Main.maxTilesY - 3, startY + 14); // ~224px вниз

        for (int ty = startY; ty <= maxScanY; ty++)
        {
            Tile tile = Framing.GetTileSafely(tileX, ty);
            if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                return new Vector2(x, ty * 16f + 6f);
        }

        return new Vector2(x, targetCenter.Y + 125f);
    }

    public override void AI()
    {
        if (_seed == 0f)
            _seed = Projectile.identity * 13.7f + 3.1f;

        if (_waitElapsed < DelayTicks)
        {
            _waitElapsed++;
            Projectile.timeLeft = TotalLifetime + 10;

            // Пока ждём своей очереди в каскаде из 9 ударов, следим за актуальной позицией цели!
            if (TrackNpcIndex >= 0 && TrackNpcIndex < Main.maxNPCs)
            {
                NPC npc = Main.npc[TrackNpcIndex];
                if (npc.active && !npc.friendly && npc.life > 0)
                    Projectile.Center = npc.Center;
            }
            return;
        }

        if (!_anchored)
        {
            _anchored = true;
            Vector2 aimCenter = Projectile.Center;
            if (TrackNpcIndex >= 0 && TrackNpcIndex < Main.maxNPCs)
            {
                NPC npc = Main.npc[TrackNpcIndex];
                if (npc.active && !npc.friendly && npc.life > 0)
                    aimCenter = npc.Center;
            }

            float lateral = MathF.Sin(TiltAngle) * 34f;
            _baseWorld = ResolveGroundBaseBelow(aimCenter, lateral);
            _bladeAngle = -MathHelper.PiOver2 + TiltAngle;
            // Клинок гарантированно прошивает цель снизу насквозь с запасом вверх!
            float verticalDistToTarget = MathF.Max(110f, _baseWorld.Y - aimCenter.Y);
            float sizeMult = Math.Clamp(Projectile.scale, 0.75f, 1.6f);
            _bladeLength = Math.Clamp(verticalDistToTarget + 185f, 290f, 430f) * sizeMult;
            _bladeWidth = 96f * sizeMult;
            Projectile.Center = _baseWorld;
            Projectile.timeLeft = TotalLifetime;
        }

        _age++;

        if (!_burstTriggered && _age == TelegraphTicks)
        {
            _burstTriggered = true;
            if (!Main.dedServ)
            {
                Vector2 dir = _bladeAngle.ToRotationVector2();
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.30f, Volume = 0.85f }, _baseWorld);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 0.55f }, _baseWorld);

                EffectDrawing.SpawnParallaxNeedleWave(
                    _baseWorld + dir * 24f, 18, 10f, 36f, CrimsonCore, new Color(255, 224, 230),
                    0.89f, 8, 17, 1.30f, coneAngle: _bladeAngle, coneSpread: 0.95f
                );
                ParticleSystem.SpawnBurst(EffectDrawing.CarnifexShadowWispParticle, _baseWorld + dir * 20f, 14, 3.5f, 13f, 0.85f, 1.60f);
                ParticleSystem.SpawnBurst(EffectDrawing.CarnifexBloodNeedleParticle, _baseWorld + dir * 40f, 14, 6.0f, 18f, 0.75f, 1.40f);

                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _baseWorld, dir, 3.6f, 8f, 8, 900f
                    ));
                }
            }
        }

        if (!Main.dedServ && _age >= TelegraphTicks && _age <= TelegraphTicks + EruptBurstTicks + HoldTicks)
        {
            Vector2 dir = _bladeAngle.ToRotationVector2();
            Lighting.AddLight(_baseWorld + dir * (_bladeLength * 0.45f), new Vector3(0.85f, 0.10f, 0.20f));

            if (_age % 2 == 0)
            {
                float h = Main.rand.NextFloat(0.12f, 0.92f) * _bladeLength;
                Vector2 pos = _baseWorld + dir * h + Main.rand.NextVector2Circular(22f, 18f);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.CarnifexShadowWispParticle : EffectDrawing.CarnifexBloodNeedleParticle,
                    pos,
                    dir * Main.rand.NextFloat(4f, 11f) + Main.rand.NextVector2Circular(1.8f, 1.8f),
                    scaleMult: Main.rand.NextFloat(0.70f, 1.30f),
                    lifetimeOverride: 15
                );
            }
        }

        if (_age >= TotalLifetime)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_anchored || _waitElapsed < DelayTicks)
            return false;

        float sealOpen = MathHelper.Clamp(_age / (float)TelegraphTicks, 0f, 1f);
        float fadeOut = _age <= TelegraphTicks + EruptBurstTicks + HoldTicks
            ? 1f
            : 1f - MathHelper.Clamp((_age - (TelegraphTicks + EruptBurstTicks + HoldTicks)) / (float)FadeTicks, 0f, 1f);

        // 1. Дрожащая теневая печать-разлом в земле в месте спавна клинка
        EffectDrawing.DrawTremblingShadowSeal(
            Main.spriteBatch,
            groundWorld: _baseWorld,
            radiusPx: 68f * Math.Clamp(Projectile.scale, 0.75f, 1.6f),
            open01: sealOpen,
            opacity: fadeOut,
            seed: _seed
        );

        // 2. Полупрозрачный чёрный теневой клинок + дрожащий красный CrossFlare в основании и по всей оси
        if (_age >= TelegraphTicks)
        {
            float eruptRaw = MathHelper.Clamp((_age - TelegraphTicks) / (float)EruptBurstTicks, 0f, 1f);
            float eruptEased = 1f - MathF.Pow(1f - eruptRaw, 3.0f);
            float tremor = MathHelper.Lerp(1.0f, 0.45f, MathHelper.Clamp((_age - TelegraphTicks) / (float)(EruptBurstTicks + HoldTicks), 0f, 1f));

            EffectDrawing.DrawShadowBladeEruption(
                Main.spriteBatch,
                baseWorld: _baseWorld,
                bladeAngle: _bladeAngle,
                lengthPx: _bladeLength,
                widthPx: _bladeWidth,
                erupt01: eruptEased,
                opacity: fadeOut,
                tremor01: tremor,
                seed: _seed,
                voidColor: AbyssVoid,
                edgeColor: DarkBloodEdge,
                coreColor: CrimsonCore
            );
        }

        return false;
    }
}

/// <summary>
/// Холдаут двуручного меча Carnifex:
/// - ЛКМ (ai0 == 0): Замах 0.6 сек (36 тиков) -> резкий мощный вертикальный удар ВСЕГДА снизу вверх ->
///   из земли под ближайшим к курсору врагом вырывается теневой клинок CarnifexShadowBladeEruption!
/// - ПКМ (ai0 == 1): Зарядка до 3.0 сек (180 тиков): 1с = 2 удара, 2с = 4 удара, 3с = 9 ударов!
///   Удары равномерно делятся между ближайшими врагами (если босс один — все 9 летят прямо в него!).
/// </summary>
public sealed class CarnifexHoldout : ModProjectile
{
    public override string Texture => Carnifex.AssetPath;

    private const int BaseLmbWindupTicks = 36;    // Ровно 0.6 сек замаха!
    private const int LmbSwingTicks = 18;
    private const int BaseRmbMaxChargeTicks = 180; // Ровно 3.0 сек полной зарядки ПКМ!
    private const int RmbMinHoldTicks = 42;        // Обязательное удержание ПКМ >= 0.7 сек (42 тика), иначе удар отменяется!
    private const int RmbReleaseSwingTicks = 18;
    private const float TargetSearchRangePx = 950f;

    private static readonly Color AbyssVoid = new(6, 2, 8);
    private static readonly Color DarkBlood = new(126, 12, 30);
    private static readonly Color BloodCrimson = new(235, 22, 48);
    private static readonly Color BoneWhite = new(255, 232, 236);

    private static readonly EffectDrawing.SwingTrailProfile RisingAbyssTrail = new(
        OuterColor: AbyssVoid,
        MidColor: BloodCrimson,
        CoreColor: BoneWhite,
        InnerRadiusRatio: 0.22f,
        OuterRadiusRatio: 1.32f,
        ArcLengthRadians: 4.55f,
        Opacity: 0.98f
    );

    private static readonly EffectDrawing.SilkSteelTrailProfile RisingSilkTrail = new(
        OuterInkColor: AbyssVoid,
        MidSteelColor: BloodCrimson,
        CoreEdgeColor: BoneWhite,
        InnerRadiusRatio: 0.48f,
        OuterRadiusRatio: 1.26f,
        ArcLengthRadians: 3.45f,
        FlowSpeed: 2.6f,
        InkTurbulence: 0.90f,
        SilkThreadDensity: 28f,
        EdgeSharpness: 6.4f,
        Opacity: 0.88f
    );

    private bool IsRmb => Projectile.ai[0] > 0.5f;
    private int ItemType => (int)Projectile.ai[1];

    private int _scaledWindupTicks;
    private int _phaseTicks;
    private bool _releasing;
    private int _facing = 1;
    private float _aimAngle;
    private float _bladeAngle;
    private int _lockedRmbStrikes;
    private int _lastPipSoundTier;
    private bool _erupted;

    private const float BladeScale = 0.64f;
    private float BladeLength => 265f * BladeScale;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (!_releasing)
            return false;

        int dur = IsRmb ? RmbReleaseSwingTicks : LmbSwingTicks;
        float t = _phaseTicks / (float)dur;
        return (t >= 0.08f && t <= 0.72f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_releasing)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 dir = _bladeAngle.ToRotationVector2();
        float reach = BladeLength * 1.38f;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - dir * 16f,
            owner.MountedCenter + dir * reach,
            78f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsRmb ? 1.15f : 1.35f;
        modifiers.ArmorPenetration += 12;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 16, 9f, 30f, BloodCrimson, BoneWhite, 0.89f, 8, 16, 1.25f,
                coneAngle: _bladeAngle, coneSpread: 1.2f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.CarnifexBloodNeedleParticle, target.Center, 10, 4f, 14f, 0.75f, 1.35f);
        }
    }

    private static int ComputeRmbStrikeCount(float ratio01)
    {
        if (ratio01 >= 0.995f)
            return 9; // Полные 3.0 сек зарядки = 9 ударов!
        if (ratio01 >= 2f / 3f)
            return 4; // 2.0 сек = 4 удара (2 за каждую секунду)
        if (ratio01 >= 1f / 3f)
            return 2; // 1.0 сек = 2 удара
        return 1;     // Быстрый ранний срыв (< 1с) даёт 1 теневой удар
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 6;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_releasing)
        {
            if (_phaseTicks == 0)
            {
                int baseTicks = IsRmb ? BaseRmbMaxChargeTicks : BaseLmbWindupTicks;
                _scaledWindupTicks = MeleeChargeHelper.GetScaledChargeTicks(owner, baseTicks, DamageClass.Melee);
            }

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                _aimAngle = toCursor.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
                _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            }
            else if (_phaseTicks == 0)
            {
                _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction).ToRotation();
                _facing = MathF.Cos(_aimAngle) >= 0f ? 1 : -1;
            }

            owner.ChangeDir(_facing);
            _phaseTicks++;
            owner.velocity.X *= IsRmb ? 0.90f : 0.95f;

            float ratio = MathHelper.Clamp(_phaseTicks / (float)Math.Max(1, _scaledWindupTicks), 0f, 1f);
            float forward = _facing > 0 ? 0f : MathHelper.Pi;

            // Низкий тяжёлый замах назад-вниз для мощного вертикального удара СНИЗУ ВВЕРХ!
            _bladeAngle = forward + MathHelper.Lerp(1.38f, 2.24f, MathHelper.SmoothStep(0f, 1f, ratio)) * _facing;
            Projectile.rotation = _bladeAngle;
            Projectile.Center = owner.MountedCenter + new Vector2(-_facing * (6f + 8f * ratio), 6f);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

            if (!Main.dedServ)
            {
                Vector2 bladeMid = Projectile.Center + _bladeAngle.ToRotationVector2() * (BladeLength * 0.54f);
                Lighting.AddLight(bladeMid, new Vector3(0.92f, 0.12f, 0.22f) * (0.45f + 0.85f * ratio));

                int interval = ratio > 0.65f ? 2 : 4;
                if (_phaseTicks % interval == 0)
                {
                    Vector2 off = Main.rand.NextVector2CircularEdge(58f + 54f * ratio, 58f + 54f * ratio);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(2) ? EffectDrawing.CarnifexShadowWispParticle : EffectDrawing.CarnifexBloodNeedleParticle,
                        bladeMid + off,
                        -off * 0.10f,
                        scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                        lifetimeOverride: 15
                    );
                }

                // Звуковые ступени зарядки ПКМ (0.7с -> готов 1, 1с -> 2, 2с -> 4, 3с -> 9 OVERLOAD!)
                if (IsRmb && _phaseTicks >= RmbMinHoldTicks)
                {
                    int tier = ComputeRmbStrikeCount(ratio);
                    if (tier > _lastPipSoundTier && tier >= 1)
                    {
                        _lastPipSoundTier = tier;
                        float pitch = tier == 9 ? 0.35f : (tier == 4 ? 0.05f : (tier == 2 ? -0.14f : -0.32f));
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = pitch, Volume = 0.85f }, owner.MountedCenter);
                        EffectDrawing.SpawnParallaxNeedleWave(bladeMid, tier == 9 ? 22 : 12, 8f, tier == 9 ? 34f : 22f, BloodCrimson, BoneWhite, 0.89f, 8, 16, tier == 9 ? 1.32f : 1.0f);
                        if (Projectile.owner == Main.myPlayer && tier == 9)
                            CombatText.NewText(owner.Hitbox, BloodCrimson, "9 SHADOW BLADES!", dramatic: true);
                    }
                }
            }

            if (IsRmb)
            {
                bool holdingRmb = Projectile.owner == Main.myPlayer
                    ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
                    : owner.channel;

                // Отпустил ПКМ раньше 0.7 сек (42 тика) -> отмена без удара и призыва мечей!
                if (!holdingRmb && _phaseTicks < RmbMinHoldTicks)
                {
                    Projectile.Kill();
                    return;
                }

                if ((!holdingRmb && _phaseTicks >= RmbMinHoldTicks) || _phaseTicks >= _scaledWindupTicks)
                {
                    _releasing = true;
                    _lockedRmbStrikes = ComputeRmbStrikeCount(ratio);
                    _phaseTicks = 0;
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.42f, Volume = 1.0f }, owner.MountedCenter);
                }
            }
            else if (_phaseTicks >= _scaledWindupTicks)
            {
                // ЛКМ ровно после 0.6с замаха резко рвёт снизу вверх!
                _releasing = true;
                _phaseTicks = 0;
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 0.96f }, owner.MountedCenter);
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: РЕЗКИЙ МОЩНЫЙ ВЕРТИКАЛЬНЫЙ УДАР ВСЕГДА СНИЗУ ВВЕРХ + ТЕНЕВЫЕ КЛИНКИ ИЗ ЗЕМЛИ!
        // =====================================================================
        _phaseTicks++;
        int duration = IsRmb ? RmbReleaseSwingTicks : LmbSwingTicks;
        float t = MathHelper.Clamp(_phaseTicks / (float)duration, 0f, 1f);
        float riseEase = t < 0.56f ? (1f - MathF.Pow(1f - (t / 0.56f), 2.85f)) : 1f;

        float forwardAng = _facing > 0 ? 0f : MathHelper.Pi;
        // ВСЕГДА снизу (+2.20 рад) вверх-назад над головой (-2.18 рад)!
        _bladeAngle = forwardAng + MathHelper.Lerp(2.20f, -2.18f, riseEase) * _facing;
        float extend = MathF.Sin(Math.Min(1f, t / 0.68f) * MathHelper.Pi) * 26f;

        owner.ChangeDir(_facing);
        Projectile.rotation = _bladeAngle;
        Projectile.Center = owner.MountedCenter + _bladeAngle.ToRotationVector2() * extend;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.14f * _facing);

        if (!_erupted && _phaseTicks == 4)
        {
            _erupted = true;
            if (Projectile.owner == Main.myPlayer)
            {
                if (IsRmb)
                    SpawnRmbShadowSalvo(owner, _lockedRmbStrikes);
                else
                    SpawnLmbSingleShadowBlade(owner);
            }

            if (!Main.dedServ && Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    owner.MountedCenter, -Vector2.UnitY, IsRmb ? 6.2f : 4.2f, 9f, 10, 900f
                ));
            }
        }

        if (_phaseTicks >= duration)
            Projectile.Kill();
    }

    private void SpawnLmbSingleShadowBlade(Player owner)
    {
        Vector2 cursor = Main.MouseWorld;
        int nearestNpc = FindNearestEnemyToPoint(cursor, TargetSearchRangePx);
        Vector2 spawnAnchor = nearestNpc >= 0 ? Main.npc[nearestNpc].Center : cursor;
        // ЛКМ фантомный меч: +10% урона (1.18 -> 1.30) и +15% размера (scale = 1.15f)!
        int bladeDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.30f));

        int idx = Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            spawnAnchor,
            Vector2.Zero,
            ModContent.ProjectileType<CarnifexShadowBladeEruption>(),
            bladeDmg,
            Projectile.knockBack * 0.85f,
            Projectile.owner,
            ai0: 0f,
            ai1: nearestNpc,
            ai2: Main.rand.NextFloat(-0.08f, 0.08f)
        );
        if (idx >= 0 && idx < Main.maxProjectiles)
            Main.projectile[idx].scale = 1.15f;
    }

    private void SpawnRmbShadowSalvo(Player owner, int totalStrikes)
    {
        Vector2 cursor = Main.MouseWorld;
        List<int> targets = CollectNearbyEnemiesSortedByCursor(cursor, owner.MountedCenter, TargetSearchRangePx);
        int strikeDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (totalStrikes >= 9 ? 1.15f : 1.05f)));

        for (int k = 0; k < totalStrikes; k++)
        {
            int npcIdx = targets.Count > 0 ? targets[k % targets.Count] : -1;
            Vector2 anchor = npcIdx >= 0
                ? Main.npc[npcIdx].Center
                : cursor + new Vector2((k - (totalStrikes - 1) * 0.5f) * 48f, 0f);

            // Если цель одна (босс) — все 9 ударов каскадом каждые 4 тика с красивым веером наклонов!
            int delay = targets.Count <= 1 ? (k * 4) : ((k / targets.Count) * 6 + (k % targets.Count) * 2);
            float tilt = totalStrikes <= 1
                ? 0f
                : MathHelper.Lerp(-0.24f, 0.24f, k / (float)(totalStrikes - 1)) * (k % 2 == 0 ? 1f : -1f);

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                anchor,
                Vector2.Zero,
                ModContent.ProjectileType<CarnifexShadowBladeEruption>(),
                strikeDmg,
                Projectile.knockBack * 0.70f,
                Projectile.owner,
                ai0: delay,
                ai1: npcIdx,
                ai2: tilt
            );
        }
    }

    private static int FindNearestEnemyToPoint(Vector2 refPoint, float maxRangePx)
    {
        int bestIdx = -1;
        float bestDistSq = maxRangePx * maxRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            float dSq = Vector2.DistanceSquared(refPoint, npc.Center);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private static List<int> CollectNearbyEnemiesSortedByCursor(Vector2 cursorWorld, Vector2 playerWorld, float maxRangePx)
    {
        var list = new List<(int Idx, float DistSq)>(16);
        float maxSq = maxRangePx * maxRangePx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.CanBeChasedBy() && npc.type != NPCID.TargetDummy)
                continue;

            float dPlayerSq = Vector2.DistanceSquared(playerWorld, npc.Center);
            float dCursorSq = Vector2.DistanceSquared(cursorWorld, npc.Center);
            if (dPlayerSq <= maxSq || dCursorSq <= maxSq)
                list.Add((i, dCursorSq));
        }

        list.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));
        var result = new List<int>(list.Count);
        for (int i = 0; i < list.Count; i++)
            result.Add(list[i].Idx);
        return result;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(Carnifex.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        bool flip = _facing < 0;
        Vector2 origin = new(61f, flip ? (tex.Height - 195f) : 195f);
        const float tipAngle = -0.786f;
        float drawRot = _bladeAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float ratio = _releasing
            ? 1f
            : MathHelper.Clamp(_phaseTicks / (float)Math.Max(1, _scaledWindupTicks), 0f, 1f);

        Vector2 bladeDir = _bladeAngle.ToRotationVector2();
        Vector2 bladeMid = Projectile.Center + bladeDir * (BladeLength * 0.54f);
        Vector2 jitter = !_releasing && ratio > 0.30f
            ? Main.rand.NextVector2Circular(2.4f * ratio, 2.4f * ratio)
            : Vector2.Zero;

        if (_releasing)
        {
            int dur = IsRmb ? RmbReleaseSwingTicks : LmbSwingTicks;
            float t = MathHelper.Clamp(_phaseTicks / (float)dur, 0f, 1f);
            float fade = t < 0.62f ? 1f : 1f - ((t - 0.62f) / 0.38f);

            // Мощный восходящий вертикальный шлейф (снизу вверх -> swingDirection = -_facing!)
            EffectDrawing.DrawSwingTrail(
                pivotWorldPos: Projectile.Center,
                currentAngle: _bladeAngle,
                swingDirection: -_facing,
                bladeLength: BladeLength * 1.24f,
                perspectiveTilt: 0.08f,
                profile: RisingAbyssTrail,
                fadeMultiplier: fade
            );
            EffectDrawing.DrawSilkSteelTrail(
                pivotWorldPos: Projectile.Center,
                currentAngle: _bladeAngle,
                swingDirection: -_facing,
                bladeLength: BladeLength * 1.20f,
                perspectiveTilt: 0.08f,
                profile: RisingSilkTrail,
                fadeMultiplier: fade
            );

            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: Projectile.Center + bladeDir * (BladeLength * 0.65f),
                rotation: _bladeAngle,
                lengthPx: BladeLength * 1.38f,
                widthPx: 62f * fade,
                opacity: 0.94f * fade,
                seed: Projectile.identity * 5.7f,
                darkColor: AbyssVoid,
                midColor: BloodCrimson,
                coreColor: BoneWhite,
                flowSpeed: 9.8f,
                turbulence: 1.20f,
                heat: 0.68f
            );
        }
        else if (ratio > 0.08f)
        {
            // Замах/зарядка: тёмный вихрь + втягивающиеся теневые рукава
            EffectDrawing.DrawAccretionVortex(
                worldCenter: bladeMid,
                diameterPx: 68f + 78f * ratio,
                intensity: 0.85f * ratio,
                suctionSpeed: 2.0f + 2.2f * ratio,
                darkColor: AbyssVoid,
                primaryColor: DarkBlood,
                coreColor: BloodCrimson
            );

            if (IsRmb)
            {
                EffectDrawing.DrawVortexSuctionArms(
                    Main.spriteBatch,
                    bladeMid - Main.screenPosition,
                    time * (1.6f + 1.5f * ratio),
                    armCount: 5,
                    outerRadiusPx: 46f + 56f * ratio,
                    innerRadiusPx: 8f,
                    twistRadians: 2.7f,
                    maxThicknessPx: 4.5f + 3.0f * ratio,
                    darkColor: AbyssVoid,
                    glowColor: BloodCrimson,
                    coreColor: BoneWhite,
                    opacity: 0.85f * ratio
                );
            }
        }

        // Сам двуручный меч + мощная багровая glow-маска
        Vector2 screenPos = Projectile.Center - Main.screenPosition + jitter;
        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, BladeScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BloodCrimson, 1.45f + 1.45f * ratio), drawRot, origin, BladeScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BoneWhite, 0.35f + 0.75f * ratio), drawRot, origin, BladeScale, fx);

        // Полоска зарядки и ступени (1с=2, 2с=4, 3с=9!) под игроком
        if (!_releasing && Projectile.owner == Main.myPlayer)
        {
            EffectDrawing.DrawMeleeChargeBar(
                Main.spriteBatch,
                owner.Bottom + new Vector2(0f, 18f),
                ratio,
                widthPx: IsRmb ? 72f : 48f,
                darkColor: AbyssVoid,
                fillColor: BloodCrimson,
                coreColor: BoneWhite
            );

            if (IsRmb && _phaseTicks >= RmbMinHoldTicks)
            {
                int strikes = ComputeRmbStrikeCount(ratio);
                Texture2D pip = EffectDrawing.SoftSharpDiamond;
                Vector2 pipOrig = pip.Size() * 0.5f;
                int shownPips = strikes >= 9 ? 9 : strikes;
                float spacing = shownPips >= 9 ? 8.5f : 11f;
                Vector2 pipBase = owner.Bottom + new Vector2(0f, 30f) - Main.screenPosition;

                for (int i = 0; i < shownPips; i++)
                {
                    float xOff = (i - (shownPips - 1) * 0.5f) * spacing;
                    Vector2 p = pipBase + new Vector2(xOff, 0f);
                    Main.spriteBatch.Draw(pip, p, null, EffectDrawing.Emission(BloodCrimson, 0.95f), MathHelper.PiOver2, pipOrig,
                        new Vector2(10f / pip.Width, 4.5f / pip.Height), SpriteEffects.None, 0f);
                    Main.spriteBatch.Draw(pip, p, null, EffectDrawing.Emission(BoneWhite, 0.90f), MathHelper.PiOver2, pipOrig,
                        new Vector2(7f / pip.Width, 2.0f / pip.Height), SpriteEffects.None, 0f);
                }
            }
        }

        return false;
    }
}
