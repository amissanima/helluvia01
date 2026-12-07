#nullable enable
using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class SolarRiftDash : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/SolarisExecutioner/SolarisStarGlow";

    private const int DashMoveTicks = 11;
    private const int FinisherDuration = 28;

    private Vector2 _dashStartPos;
    private Vector2 _dashEndPos;
    private float _dashAngle;
    private int _dashAge;
    private int _finishAge;
    private bool _dashStarted;

    private bool Empowered => Projectile.ai[0] > 0.5f;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 12;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = DashMoveTicks + FinisherDuration;
        Projectile.ownerHitCheck = false;
    }

    public override bool? CanCutTiles() => _finishAge <= 4;

    public override bool? CanDamage() => _finishAge <= 4 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_dashStartPos == Vector2.Zero || _dashEndPos == Vector2.Zero)
            return false;

        float width = Empowered ? 74f : 54f;
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            _dashStartPos,
            _dashEndPos,
            width,
            ref contact
        );
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        => MeleeHitEffects.OnHit(Projectile, target, hit, (int)Projectile.ai[1]);

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!_dashStarted)
        {
            _dashStartPos = player.MountedCenter;
            _dashEndPos = _dashStartPos;
            _dashAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * player.direction).ToRotation();
            Projectile.velocity = _dashAngle.ToRotationVector2();
            _dashStarted = true;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = Empowered ? 0.35f : 0.15f, Volume = 0.85f }, _dashStartPos);
                SpawnBurstDust(_dashStartPos, Empowered ? 22 : 14);
            }
        }

        _dashAge++;

        if (_dashAge <= DashMoveTicks)
        {
            float dashSpeed = Empowered ? 44f : 35f;
            Vector2 moveStep = _dashAngle.ToRotationVector2() * dashSpeed;

            // Учёт коллизий со стенами, чтобы игрок не застревал в блоках
            Vector2 safeStep = Collision.TileCollision(player.position, moveStep, player.width, player.height, fallThrough: true, fall2: true);
            player.position += safeStep;
            player.velocity = safeStep * 0.25f;
            player.fallStart = (int)(player.position.Y / 16f);
            player.immune = true;
            player.immuneTime = Math.Max(player.immuneTime, 14);
            player.direction = MathF.Cos(_dashAngle) >= 0f ? 1 : -1;

            Projectile.Center = player.MountedCenter;
            _dashEndPos = Projectile.Center;

            if (!Main.dedServ)
            {
                for (int i = 0; i < (Empowered ? 3 : 2); i++)
                {
                    Vector2 jitter = Main.rand.NextVector2Circular(14f, 14f);
                    Dust d = Dust.NewDustPerfect(
                        Projectile.Center + jitter,
                        Main.rand.NextBool(3) ? DustID.SolarFlare : DustID.GoldFlame,
                        -_dashAngle.ToRotationVector2() * Main.rand.NextFloat(2f, 6f),
                        Alpha: 30,
                        Scale: Main.rand.NextFloat(1.1f, 1.6f)
                    );
                    d.noGravity = true;
                }
            }

            // Если упёрлись в стену досрочно — сразу переходим к финальному разлому
            if (safeStep.LengthSquared() < moveStep.LengthSquared() * 0.25f)
                _dashAge = DashMoveTicks;
        }
        else
        {
            if (_finishAge == 0)
            {
                player.velocity *= 0.28f;
                if (!Main.dedServ)
                    SpawnBurstDust(_dashEndPos, Empowered ? 26 : 16);
            }

            _finishAge++;
            Projectile.Center = _dashEndPos;

            if (_finishAge >= FinisherDuration)
                Projectile.Kill();
        }

        if (!Main.dedServ)
            Lighting.AddLight(_dashEndPos, new Vector3(1.2f, 0.8f, 0.25f));
    }

    private static void SpawnBurstDust(Vector2 pos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            float spd = Main.rand.NextFloat(3f, 11f);
            Dust d = Dust.NewDustPerfect(
                pos,
                Main.rand.NextBool(3) ? DustID.SolarFlare : DustID.GoldFlame,
                ang.ToRotationVector2() * spd,
                Alpha: 25,
                Scale: Main.rand.NextFloat(1.2f, 1.75f)
            );
            d.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        bool empowered = Empowered;
        var profile = MeleeWeaponProfile.For((int)Projectile.ai[1]);

        Color darkColor = profile?.LaunchEffect?.FlashDarkColor ?? new Color(38, 15, 4);
        Color primaryGold = empowered
            ? new Color(255, 220, 85)
            : (profile?.LaunchEffect?.FlashColor ?? new Color(255, 175, 40));
        Color deepAmber = new(255, 95, 14);
        Color coreColor = profile?.LaunchEffect?.FlashCoreColor ?? new Color(255, 250, 210);

        Vector2 startScreen = _dashStartPos - Main.screenPosition;
        Vector2 endScreen = _dashEndPos - Main.screenPosition;
        Vector2 dashVec = endScreen - startScreen;
        float dashDist = dashVec.Length();

        float lifeFade = _finishAge == 0
            ? 1f
            : MathHelper.Clamp(1f - (_finishAge / (float)FinisherDuration), 0f, 1f);

        // 1. Световой трейсер рывка
        if (dashDist > 4f && lifeFade > 0.01f)
        {
            float beamAngle = dashVec.ToRotation();
            Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
            Vector2 ribbonOrigin = new(0f, ribbon.Height * 0.5f);
            float beamWidth = (empowered ? 54f : 36f) * lifeFade;

            Main.EntitySpriteDraw(
                ribbon, startScreen, null,
                EffectDrawing.Surface(darkColor, 0.72f * lifeFade),
                beamAngle, ribbonOrigin,
                new Vector2(dashDist / ribbon.Width, (beamWidth * 1.45f) / ribbon.Height),
                SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                ribbon, startScreen, null,
                EffectDrawing.Emission(primaryGold, 0.90f * lifeFade),
                beamAngle, ribbonOrigin,
                new Vector2(dashDist / ribbon.Width, beamWidth / ribbon.Height),
                SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                ribbon, startScreen, null,
                EffectDrawing.Emission(coreColor, 0.96f * lifeFade),
                beamAngle, ribbonOrigin,
                new Vector2(dashDist / ribbon.Width, (beamWidth * 0.36f) / ribbon.Height),
                SpriteEffects.None, 0f);
        }

        // 2. Жирный крестообразный разрез пространства в точке старта рывка
        const int startFlareDuration = 26;
        if (_dashAge <= startFlareDuration && _dashStartPos != Vector2.Zero)
        {
            float flareProgress = (_dashAge - 1) / (float)startFlareDuration;
            float flareFade = MathF.Pow(1f - flareProgress, 1.15f);
            float flareMult = empowered ? 1.35f : 1.05f;

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: startScreen,
                forwardRotation: _dashAngle,
                progress: flareProgress,
                maxLengthPx: 500f * flareMult,
                maxThicknessPx: 165f * flareMult,
                darkColor: darkColor,
                glowColor: primaryGold,
                coreColor: coreColor,
                opacity: 1.0f,
                crossRatio: 0.52f
            );

            // Опциональная текстура вспышки (если задана в LaunchEffect и FlashTexture != null)
            string? launchPath = profile?.LaunchEffect?.FlashTexture;
            float launchOpacity = profile?.LaunchEffect?.FlashOpacity ?? 1f;
            if (!string.IsNullOrEmpty(launchPath) && launchOpacity > 0.01f)
            {
                Texture2D launchTex = EffectDrawing.Texture(launchPath).Value;
                float texScale = (empowered ? 1.55f : 1.20f) * (0.85f + 0.35f * flareProgress);
                float texAlpha = flareFade * Math.Clamp(launchOpacity, 0f, 1f);

                Main.EntitySpriteDraw(
                    launchTex, startScreen, null,
                    EffectDrawing.Emission(primaryGold, 0.90f * texAlpha),
                    _dashAngle, launchTex.Size() * 0.5f, texScale * 1.12f,
                    SpriteEffects.None, 0f);

                Main.EntitySpriteDraw(
                    launchTex, startScreen, null,
                    EffectDrawing.Emission(coreColor, 1.0f * texAlpha),
                    _dashAngle, launchTex.Size() * 0.5f, texScale * 0.82f,
                    SpriteEffects.None, 0f);
            }
        }

        // 3A. В полёте: аэродинамический клин сжатого воздуха на острие
        if (_finishAge == 0 && lifeFade > 0.01f)
        {
            Texture2D shardTex = EffectDrawing.SoftDiamondShard;
            Vector2 tipOrigin = new(shardTex.Width * 0.65f, shardTex.Height * 0.5f);
            float tipMult = empowered ? 1.35f : 1.0f;

            Main.EntitySpriteDraw(
                shardTex, endScreen, null,
                EffectDrawing.Emission(primaryGold, 0.92f * lifeFade),
                _dashAngle, tipOrigin,
                new Vector2((130f * tipMult) / shardTex.Width, (34f * tipMult) / shardTex.Height),
                SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                shardTex, endScreen, null,
                EffectDrawing.Emission(coreColor, 1.0f * lifeFade),
                _dashAngle, tipOrigin,
                new Vector2((95f * tipMult) / shardTex.Width, (15f * tipMult) / shardTex.Height),
                SpriteEffects.None, 0f);
        }

        // 3B. Момент остановки: Конус инерции + Жирный процедурный Х-разлом
        if (_finishAge > 0 && _finishAge <= FinisherDuration)
        {
            float finT = (_finishAge - 1) / (float)FinisherDuration;
            float expandEase = 1f - MathF.Pow(1f - finT, 3.2f);
            float fadeOut = MathF.Pow(1f - finT, 1.25f);
            float mult = empowered ? 1.35f : 1.0f;
            Vector2 forwardDir = _dashAngle.ToRotationVector2();

            // Конус инерции (сплющенное ударное кольцо + веер из 7 плазменных осколков)
            Texture2D ringTex = EffectDrawing.SoftShockwaveRing;
            Vector2 ringOrigin = ringTex.Size() * 0.5f;
            Vector2 coneCenter = endScreen + forwardDir * (14f + 46f * expandEase * mult);
            float coneSpan = MathHelper.Lerp(36f, 250f * mult, expandEase);

            Main.EntitySpriteDraw(
                ringTex, coneCenter, null,
                EffectDrawing.Emission(deepAmber, 0.85f * fadeOut),
                _dashAngle, ringOrigin,
                new Vector2((coneSpan * 0.36f) / ringTex.Width, (coneSpan * 1.38f) / ringTex.Height),
                SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                ringTex, coneCenter, null,
                EffectDrawing.Emission(coreColor, 0.95f * fadeOut),
                _dashAngle, ringOrigin,
                new Vector2((coneSpan * 0.28f) / ringTex.Width, (coneSpan * 1.18f) / ringTex.Height),
                SpriteEffects.None, 0f);

            Texture2D shardTex = EffectDrawing.SoftDiamondShard;
            Vector2 shardOrigin = new(shardTex.Width * 0.15f, shardTex.Height * 0.5f);
            const int shardCount = 7;

            for (int i = 0; i < shardCount; i++)
            {
                float spreadT = (i / (float)(shardCount - 1)) * 2f - 1f;
                float edgeBoost = 1f - MathF.Abs(spreadT) * 0.32f;
                float shardAngle = _dashAngle + spreadT * 0.68f;

                float travel = (10f + 115f * expandEase * edgeBoost) * mult;
                Vector2 shardPos = endScreen + shardAngle.ToRotationVector2() * travel;

                float lenPx = (68f * edgeBoost * (1f - 0.3f * finT)) * mult;
                float thickPx = (13f * (1f - 0.55f * finT)) * mult;
                Vector2 shardScale = new(lenPx / shardTex.Width, thickPx / shardTex.Height);

                Main.EntitySpriteDraw(
                    shardTex, shardPos, null,
                    EffectDrawing.Emission(primaryGold, 0.88f * fadeOut),
                    shardAngle, shardOrigin, shardScale * new Vector2(1.15f, 1.35f), SpriteEffects.None, 0f);

                Main.EntitySpriteDraw(
                    shardTex, shardPos, null,
                    EffectDrawing.Emission(coreColor, 0.98f * fadeOut),
                    shardAngle, shardOrigin, shardScale * 0.65f, SpriteEffects.None, 0f);
            }

            // Жирный процедурный Х-разлом
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: endScreen,
                forwardRotation: _dashAngle + MathHelper.PiOver4,
                progress: finT,
                maxLengthPx: 440f * mult,
                maxThicknessPx: 155f * mult,
                darkColor: darkColor,
                glowColor: primaryGold,
                coreColor: coreColor,
                opacity: 1.0f,
                crossRatio: 0.95f
            );

            // Внутренний горячий ореол в центре креста
            float coreFlash = MathF.Pow(1f - Math.Clamp(finT / 0.55f, 0f, 1f), 1.4f);
            if (coreFlash > 0.01f)
            {
                Texture2D bloom = EffectDrawing.SoftBloomCircle;
                float coreDiam = (135f * (1f - 0.45f * finT)) * mult;

                Main.EntitySpriteDraw(
                    bloom, endScreen, null,
                    EffectDrawing.Emission(coreColor, 0.95f * coreFlash),
                    0f, bloom.Size() * 0.5f, coreDiam / bloom.Width, SpriteEffects.None, 0f);
            }
        }

        return false;
    }
}