#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Режим стойки лука в покое (Idle / Walk / Jump).
/// </summary>
public enum BowIdlePoseMode : byte
{
    /// <summary>Стандартный пресет: лук свободно опущен вниз-поперёк пояса в руке (дугой вниз, как у лучника в покое).</summary>
    LowCradle = 0,
    /// <summary>Боевая готовность: лук приподнят наперевес под углом вперёд.</summary>
    HunterReady = 1,
    /// <summary>Лук перекинут за спину по диагонали.</summary>
    BackSlung = 2,
    /// <summary>Мистическая левитирующая стойка: лук парит чуть сбоку/позади с мягким свечением.</summary>
    ArcaneHover = 3
}

/// <summary>
/// Декларативный профиль стойки покоя для любого лука (BowWeaponProfile.BowIdleStance).
/// </summary>
public sealed record BowIdleStanceProfile(
    BowIdlePoseMode Mode = BowIdlePoseMode.LowCradle,
    float BaseAngleRad = 1.44f,            // ~82° вниз-вперёд -> лук лежит дугой вниз поперёк талии/руки
    Vector2 HandOffset = default,          // Дополнительное смещение в координатах игрока (X вперёд, Y вниз)
    float ScaleMultiplier = 0.92f,         // Аккуратный масштаб в покое
    float BreathAmplitudeRad = 0.045f,
    float BreathSpeed = 2.6f,
    float RunTiltMultiplier = 0.022f,
    float ArmAngleRad = 0.24f,
    bool PoseFrontArm = true,
    bool ShowGlowMask = true,
    float GlowPulseIntensity = 0.90f,
    bool SubtleAuraBloom = false,
    float HoverBobAmplitudePx = 3.2f
);

/// <summary>
/// Готовые переиспользуемые пресеты стоек для всех луков мода.
/// </summary>
public static class BowIdleStancePresets
{
    /// <summary>
    /// Базовый пресет для обычных луков: лук опущен вниз-горизонтально у пояса (дугой вниз, тетивой к телу),
    /// мягко покачивается при беге и дыхании.
    /// </summary>
    public static readonly BowIdleStanceProfile LowCradle = new(
        Mode: BowIdlePoseMode.LowCradle,
        BaseAngleRad: 1.46f,
        HandOffset: new Vector2(2f, 8f),
        ScaleMultiplier: 0.90f,
        BreathAmplitudeRad: 0.040f,
        BreathSpeed: 2.5f,
        RunTiltMultiplier: 0.020f,
        ArmAngleRad: 0.16f,
        PoseFrontArm: true,
        ShowGlowMask: true,
        GlowPulseIntensity: 0.88f,
        SubtleAuraBloom: false
    );

    /// <summary>
    /// Боевой патрульный хват: лук держится чуть выше и под углом вперёд.
    /// </summary>
    public static readonly BowIdleStanceProfile HunterReady = new(
        Mode: BowIdlePoseMode.HunterReady,
        BaseAngleRad: 0.58f,
        HandOffset: new Vector2(7f, 3f),
        ScaleMultiplier: 0.94f,
        BreathAmplitudeRad: 0.032f,
        BreathSpeed: 2.8f,
        RunTiltMultiplier: 0.016f,
        ArmAngleRad: -0.42f,
        PoseFrontArm: true,
        ShowGlowMask: true,
        GlowPulseIntensity: 0.94f,
        SubtleAuraBloom: false
    );

    /// <summary>
    /// Лук перекинут за спину по диагонали.
    /// </summary>
    public static readonly BowIdleStanceProfile BackSlung = new(
        Mode: BowIdlePoseMode.BackSlung,
        BaseAngleRad: -2.28f,
        HandOffset: new Vector2(-5f, -3f),
        ScaleMultiplier: 0.88f,
        BreathAmplitudeRad: 0.018f,
        BreathSpeed: 2.0f,
        RunTiltMultiplier: 0.012f,
        ArmAngleRad: 0f,
        PoseFrontArm: false,
        ShowGlowMask: true,
        GlowPulseIntensity: 0.80f,
        SubtleAuraBloom: false
    );

    /// <summary>
    /// Стойка для штормовых / оккультных луков: низкий хват с усиленным дыханием свечения и ореолом.
    /// </summary>
    public static readonly BowIdleStanceProfile ArcaneLowCradle = LowCradle with
    {
        BaseAngleRad = 1.42f,
        HandOffset = new Vector2(3f, 7f),
        ScaleMultiplier = 0.92f,
        GlowPulseIntensity = 1.0f,
        SubtleAuraBloom = true
    };

    /// <summary>
    /// Горизонтальная стойка покоя для под-класса арбалетов: арбалет держится наперевес с лёгким наклоном вперёд-вниз.
    /// </summary>
    public static readonly BowIdleStanceProfile CrossbowLowReady = new(
        Mode: BowIdlePoseMode.LowCradle,
        BaseAngleRad: 0.24f,
        HandOffset: new Vector2(4f, 5f),
        ScaleMultiplier: 0.96f,
        BreathAmplitudeRad: 0.025f,
        BreathSpeed: 2.2f,
        RunTiltMultiplier: 0.014f,
        ArmAngleRad: 0.34f,
        PoseFrontArm: true,
        ShowGlowMask: true,
        GlowPulseIntensity: 0.90f,
        SubtleAuraBloom: false
    );

    /// <summary>
    /// Левитирующая стойка (лук парит рядом со спиной/плечом и слегка дышит вверх-вниз).
    /// </summary>
    public static readonly BowIdleStanceProfile StormHover = new(
        Mode: BowIdlePoseMode.ArcaneHover,
        BaseAngleRad: 0.24f,
        HandOffset: new Vector2(-14f, -6f),
        ScaleMultiplier: 0.92f,
        BreathAmplitudeRad: 0.06f,
        BreathSpeed: 3.1f,
        RunTiltMultiplier: 0.018f,
        ArmAngleRad: 0f,
        PoseFrontArm: false,
        ShowGlowMask: true,
        GlowPulseIntensity: 1.0f,
        SubtleAuraBloom: true,
        HoverBobAmplitudePx: 4.5f
    );
}

public sealed class BowIdleStancePlayer : ModPlayer
{
    public bool IsInBowIdle(out CustomBowWeapon bow, out BowIdleStanceProfile stance)
    {
        bow = null!;
        stance = null!;

        if (!Player.active || Player.dead || Player.invis || Player.frozen || Player.stoned || Player.webbed)
            return false;

        // Во время выстрела, удержания (channel / heldProj) или полёта чёрной стрелой стойка покоя уступает место боевой анимации
        if (Player.itemAnimation > 0 || Player.heldProj >= 0)
            return false;

        if ((Player.TryGetModPlayer(out AbyssalNadirFlightPlayer flight) && flight.IsFlyingAsArrow)
            || (Player.TryGetModPlayer(out TenebrisHarpoonDashPlayer thDash) && thDash.IsDashing))
            return false;

        if (Player.HeldItem?.ModItem is not CustomBowWeapon heldBow)
            return false;

        BowIdleStanceProfile? s = heldBow.Profile.BowIdleStance;
        if (s == null)
            return false;

        bow = heldBow;
        stance = s;
        return true;
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || !IsInBowIdle(out _, out BowIdleStanceProfile stance))
            return;

        if (!stance.PoseFrontArm)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float breath = MathF.Sin(time * stance.BreathSpeed) * stance.BreathAmplitudeRad;
        float runSway = MathHelper.Clamp(Player.velocity.X * stance.RunTiltMultiplier, -0.22f, 0.22f);
        float armRot = (stance.ArmAngleRad + breath) * Player.direction - runSway;

        Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot);
    }
}

/// <summary>
/// Отрисовка лука за спиной (для BackSlung и ArcaneHover).
/// </summary>
public sealed class BowIdleBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.TryGetModPlayer(out BowIdleStancePlayer bp)
        && bp.IsInBowIdle(out _, out BowIdleStanceProfile stance)
        && stance.Mode is BowIdlePoseMode.BackSlung or BowIdlePoseMode.ArcaneHover;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out BowIdleStancePlayer bp)
            || !bp.IsInBowIdle(out CustomBowWeapon bow, out BowIdleStanceProfile stance))
            return;

        BowIdleDrawHelper.AppendBowIdleDraw(ref drawInfo, bow, stance);
    }
}

/// <summary>
/// Отрисовка лука в передней руке (для LowCradle и HunterReady — стандартная стойка всех луков).
/// </summary>
public sealed class BowIdleFrontLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.TryGetModPlayer(out BowIdleStancePlayer bp)
        && bp.IsInBowIdle(out _, out BowIdleStanceProfile stance)
        && stance.Mode is BowIdlePoseMode.LowCradle or BowIdlePoseMode.HunterReady;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out BowIdleStancePlayer bp)
            || !bp.IsInBowIdle(out CustomBowWeapon bow, out BowIdleStanceProfile stance))
            return;

        BowIdleDrawHelper.AppendBowIdleDraw(ref drawInfo, bow, stance);
    }
}

internal static class BowIdleDrawHelper
{
    public static void AppendBowIdleDraw(ref PlayerDrawSet drawInfo, CustomBowWeapon bow, BowIdleStanceProfile stance)
    {
        Player p = drawInfo.drawPlayer;
        BowWeaponProfile prof = bow.Profile;
        float time = Main.GlobalTimeWrappedHourly;

        Main.instance.LoadItem(bow.Type);
        Texture2D tex = TextureAssets.Item[bow.Type].Value;

        int dir = p.direction;
        float grav = p.gravDir;
        float breath = MathF.Sin(time * stance.BreathSpeed) * stance.BreathAmplitudeRad;
        float runLag = MathHelper.Clamp(-p.velocity.X * stance.RunTiltMultiplier, -0.26f, 0.26f);
        float hoverBob = stance.Mode == BowIdlePoseMode.ArcaneHover
            ? MathF.Sin(time * stance.BreathSpeed * 1.15f) * stance.HoverBobAmplitudePx
            : MathF.Sin(time * stance.BreathSpeed) * 0.7f;

        Vector2 anchor = drawInfo.Position - Main.screenPosition + p.Size * 0.5f + p.bodyPosition
            + new Vector2(stance.HandOffset.X * dir, (stance.HandOffset.Y + hoverBob) * grav + drawInfo.seatYOffset);

        float localAngle = stance.BaseAngleRad + breath;
        float worldRot = dir >= 0
            ? (localAngle * grav + runLag)
            : (-localAngle * grav + runLag);
        worldRot += p.bodyRotation;

        SpriteEffects fx = SpriteEffects.None;
        if (dir < 0)
            fx |= SpriteEffects.FlipHorizontally;
        if (grav < 0f)
            fx |= SpriteEffects.FlipVertically;

        float scale = (prof.Scale ?? 1f) * stance.ScaleMultiplier;
        Vector2 origin = tex.Size() * 0.5f;

        if (stance.SubtleAuraBloom)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float pulse = 0.78f + 0.22f * MathF.Sin(time * 4.5f);
            drawInfo.DrawDataCache.Add(new DrawData(
                bloom,
                anchor,
                null,
                EffectDrawing.Emission(prof.PrimaryColor, 0.26f * pulse),
                0f,
                bloom.Size() * 0.5f,
                (MathF.Max(tex.Width, tex.Height) * scale * 0.92f) / bloom.Width,
                SpriteEffects.None,
                0
            ));
        }

        drawInfo.DrawDataCache.Add(new DrawData(
            tex,
            anchor,
            null,
            drawInfo.colorArmorBody,
            worldRot,
            origin,
            scale,
            fx,
            0
        ));

        if (stance.ShowGlowMask && !string.IsNullOrEmpty(prof.BladeGlowTexture) && ModContent.HasAsset(prof.BladeGlowTexture))
        {
            Texture2D glowTex = ModContent.Request<Texture2D>(prof.BladeGlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = (0.82f + 0.18f * MathF.Sin(time * 5.2f)) * stance.GlowPulseIntensity;

            // Для Caelum Sanctum добавляем нежное усиленное рассеянное свечение поверх GlowMask
            if (prof.AmbientVfx == BowAmbientVfxKind.CaelumSanctumGrace)
            {
                drawInfo.DrawDataCache.Add(new DrawData(
                    glowTex,
                    anchor,
                    null,
                    EffectDrawing.Emission(new Color(235, 242, 255), 0.34f * pulse),
                    worldRot,
                    glowTex.Size() * 0.5f,
                    scale * 1.035f,
                    fx,
                    0
                ));
            }

            drawInfo.DrawDataCache.Add(new DrawData(
                glowTex,
                anchor,
                null,
                Color.White * pulse,
                worldRot,
                glowTex.Size() * 0.5f,
                scale,
                fx,
                0
            ));
        }

        // Если это арбалет с предзаряженным вне боя Тройным Залпом — показываем мягкий стальной блик готовности!
        if (prof.Crossbow != null
            && p.TryGetModPlayer(out CrossbowPlayer cbPlayer)
            && cbPlayer.IsBurstPrecharged(bow.Type))
        {
            Texture2D star = EffectDrawing.PointedStarRay;
            float glint = 0.65f + 0.35f * MathF.Sin(time * 7.5f);
            Vector2 glintPos = anchor + new Vector2(dir * 12f, -12f * grav);
            drawInfo.DrawDataCache.Add(new DrawData(
                star,
                glintPos,
                null,
                EffectDrawing.Emission(new Color(210, 232, 255), 0.78f * glint),
                0f,
                star.Size() * 0.5f,
                new Vector2(26f / star.Width, 3.2f / star.Height),
                SpriteEffects.None,
                0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                star,
                glintPos,
                null,
                EffectDrawing.Emission(Color.White, 0.72f * glint),
                MathHelper.PiOver2,
                star.Size() * 0.5f,
                new Vector2(18f / star.Width, 2.8f / star.Height),
                SpriteEffects.None,
                0
            ));
        }
    }
}

/// <summary>
/// Живые атмосферные эффекты прямо на самом луке (в покое И во время прицеливания/стрельбы):
/// - GodOfLightning: маленькие трещащие бело-голубые побеги молнии по дуге и тетиве лука;
/// - AbyssalNadir: бегущие маленькие красные CrossFlare и вылетающие чёрные маленькие needle;
/// - CaelumSanctum: нежные жемчужные искорки и святые блики.
/// </summary>
public sealed class BowAmbientVfxLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (drawInfo.shadow != 0f || !p.active || p.dead || p.invis)
            return false;

        if (p.TryGetModPlayer(out AbyssalNadirFlightPlayer fp) && fp.IsFlyingAsArrow)
            return false;

        return p.HeldItem?.ModItem is CustomBowWeapon { Profile.AmbientVfx: not BowAmbientVfxKind.None };
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not CustomBowWeapon bow)
            return;

        BowWeaponProfile prof = bow.Profile;
        if (prof.AmbientVfx == BowAmbientVfxKind.None)
            return;

        // Вычисляем текущую мировую позицию и угол лука (из стойки покоя, из heldProj или из боевого itemRotation)
        Vector2 bowWorldCenter;
        float bowRotation;
        float halfSpan = MathF.Max(22f, (prof.ItemSize?.Y ?? 220) * (prof.Scale ?? 0.4f) * 0.44f);

        if (p.heldProj >= 0 && p.heldProj < Main.maxProjectiles && Main.projectile[p.heldProj].active)
        {
            Projectile hp = Main.projectile[p.heldProj];
            bowWorldCenter = hp.Center;
            bowRotation = hp.rotation;
        }
        else if (p.itemAnimation > 0)
        {
            float aim = p.itemRotation + (p.direction < 0 ? MathHelper.Pi : 0f);
            bowWorldCenter = CustomBowWeapon.GetPlayerVisualAnchor(p) + aim.ToRotationVector2() * 14f;
            bowRotation = aim;
        }
        else
        {
            BowIdleStanceProfile stance = prof.BowIdleStance ?? BowIdleStancePresets.LowCradle;
            float time = Main.GlobalTimeWrappedHourly;
            int dir = p.direction;
            float grav = p.gravDir;
            float breath = MathF.Sin(time * stance.BreathSpeed) * stance.BreathAmplitudeRad;
            float runLag = MathHelper.Clamp(-p.velocity.X * stance.RunTiltMultiplier, -0.26f, 0.26f);
            float hoverBob = stance.Mode == BowIdlePoseMode.ArcaneHover
                ? MathF.Sin(time * stance.BreathSpeed * 1.15f) * stance.HoverBobAmplitudePx
                : MathF.Sin(time * stance.BreathSpeed) * 0.7f;

            bowWorldCenter = p.position + p.Size * 0.5f + p.bodyPosition
                + new Vector2(stance.HandOffset.X * dir, (stance.HandOffset.Y + hoverBob) * grav + drawInfo.seatYOffset);

            float localAngle = stance.BaseAngleRad + breath;
            bowRotation = (dir >= 0 ? (localAngle * grav + runLag) : (-localAngle * grav + runLag)) + p.bodyRotation;
        }

        EffectDrawing.DrawBowAmbientOnWeapon(
            Main.spriteBatch,
            prof.AmbientVfx,
            bowWorldCenter,
            bowRotation,
            halfSpan,
            p.direction,
            p.whoAmI
        );
    }
}

/// <summary>
/// Рисует расходящиеся белые лучи (RadialRays / EdgeRays) строго ИЗ-ПОД лука Caelum Sanctum в покое и при прицеливании!
/// </summary>
public sealed class BowUnderRaysLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (drawInfo.shadow != 0f || !p.active || p.dead || p.invis)
            return false;

        // Во время heldProj (Holdout) лучи из-под лука рисуются прямо в Holdout.PreDraw перед спрайтом лука!
        if (p.heldProj >= 0)
            return false;

        return p.HeldItem?.ModItem is CustomBowWeapon { Profile.AmbientVfx: BowAmbientVfxKind.CaelumSanctumGrace };
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (p.HeldItem?.ModItem is not CustomBowWeapon bow)
            return;

        BowWeaponProfile prof = bow.Profile;
        BowIdleStanceProfile stance = prof.BowIdleStance ?? BowIdleStancePresets.LowCradle;
        float time = Main.GlobalTimeWrappedHourly;
        int dir = p.direction;
        float grav = p.gravDir;
        float breath = MathF.Sin(time * stance.BreathSpeed) * stance.BreathAmplitudeRad;
        float runLag = MathHelper.Clamp(-p.velocity.X * stance.RunTiltMultiplier, -0.26f, 0.26f);
        float hoverBob = stance.Mode == BowIdlePoseMode.ArcaneHover
            ? MathF.Sin(time * stance.BreathSpeed * 1.15f) * stance.HoverBobAmplitudePx
            : MathF.Sin(time * stance.BreathSpeed) * 0.7f;

        Vector2 bowWorldCenter = p.position + p.Size * 0.5f + p.bodyPosition
            + new Vector2(stance.HandOffset.X * dir, (stance.HandOffset.Y + hoverBob) * grav + drawInfo.seatYOffset);
        float localAngle = stance.BaseAngleRad + breath;
        float bowRotation = (dir >= 0 ? (localAngle * grav + runLag) : (-localAngle * grav + runLag)) + p.bodyRotation;

        EffectDrawing.DrawCaelumBowUnderRays(
            Main.spriteBatch,
            bowWorldCenter,
            bowRotation,
            scale: 0.95f,
            opacity: 0.92f,
            transformMatrix: Main.GameViewMatrix.TransformationMatrix
        );
    }
}
