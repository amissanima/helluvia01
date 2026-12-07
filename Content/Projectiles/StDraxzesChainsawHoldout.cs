#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class StDraxzesChainsawHoldout : ModProjectile
{
    public override string Texture => StDraxzesDoubleChainsaw.AssetPath;

    private const int DashMoveTicks = 10;       // Длительность рывка ПКМ
    private const int LatchMaxTicks = 32;       // Длительность вгрызания в цель после ПКМ
    private const string FeatherTexturePath = "helluvia01/Content/Assets/Absolute/Particles/FeatherB";

    private float _aimAngle;
    private float _visualSwingOffset;
    private int _cycleTimer;
    private int _soundTimer;
    private float _zeal;                        // 0f..1f — уровень освящения/оборотов
    private bool _nextSlashVertical;

    // Состояния ПКМ (рывок + вгрызание)
    private bool _isDashMode;
    private int _dashAge;
    private int _latchedNpc = -1;
    private int _latchTimer;
    private Vector2 _latchOffset;
    private bool _finishingVisualsOnly;

    private struct DashFeather
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public float Rotation;
        public float Spin;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    private readonly List<DashFeather> _dashFeathers = new(48);

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
    }

    public override bool? CanCutTiles() => !_finishingVisualsOnly;

    public override bool? CanDamage() => _finishingVisualsOnly ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_finishingVisualsOnly)
            return false;

        Player player = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        float bladeReach = tex.Width * 0.78f * Projectile.scale;

        Vector2 dir = (_aimAngle + _visualSwingOffset).ToRotationVector2();
        Vector2 start = player.MountedCenter + dir * 14f;
        Vector2 end = player.MountedCenter + dir * (14f + bladeReach);
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            tex.Height * 0.75f * Projectile.scale,
            ref contact
        );
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        _zeal = Math.Clamp(_zeal + 0.055f, 0f, 1f);

        if (_isDashMode && _latchedNpc == -1 && target.CanBeChasedBy())
        {
            _latchedNpc = target.whoAmI;
            _latchTimer = 0;
            _latchOffset = Main.player[Projectile.owner].MountedCenter - target.Center;
            if (_latchOffset.Length() > 54f)
                _latchOffset = _latchOffset.SafeNormalize(Vector2.UnitX) * 54f;
        }

        if (!Main.dedServ)
        {
            Vector2 dir = (_aimAngle + _visualSwingOffset).ToRotationVector2();
            Vector2 tangent = new Vector2(-dir.Y, dir.X) * Main.player[Projectile.owner].direction;

            for (int i = 0; i < 4; i++)
            {
                Vector2 sparkVel = tangent * Main.rand.NextFloat(4f, 10f) + Main.rand.NextVector2Circular(2.5f, 2.5f);
                Dust d = Dust.NewDustPerfect(
                    target.Hitbox.ClosestPointInRect(Projectile.Center),
                    Main.rand.NextBool(3) ? DustID.IceTorch : DustID.GoldFlame,
                    sparkVel,
                    Alpha: 20,
                    Scale: Main.rand.NextFloat(1.0f, 1.45f)
                );
                d.noGravity = true;
            }
        }
    }

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.scale = MeleeWeaponProfile.For((int)Projectile.ai[1])?.Scale ?? 0.42f;
            _isDashMode = Projectile.ai[0] > 0.5f;
            _aimAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX * player.direction).ToRotation();

            if (_isDashMode && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.4f, Volume = 0.85f }, player.MountedCenter);
        }

        if (!Main.dedServ)
            UpdateDashFeathers();

        // Пассивная фаза: рывок и атака завершены, отпускаем руки игрока и ждём пока долетят перья
        if (_finishingVisualsOnly)
        {
            if (_dashFeathers.Count == 0)
            {
                Projectile.Kill();
                return;
            }

            Projectile.timeLeft = 2;
            Projectile.Center = player.MountedCenter;
            return;
        }

        bool keepActive = _isDashMode
            ? (_dashAge < DashMoveTicks || (_latchedNpc != -1 && _latchTimer < LatchMaxTicks))
            : (player.channel && !player.noItems && !player.CCed);

        if (!keepActive)
        {
            if (_dashFeathers.Count > 0)
            {
                _finishingVisualsOnly = true;
                Projectile.friendly = false;
                Projectile.timeLeft = 2;
                return;
            }

            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 2;
        player.heldProj = Projectile.whoAmI;
        player.itemTime = 2;
        player.itemAnimation = 2;

        if (_isDashMode)
        {
            HandleDashAndLatch(player);
        }
        else if (player.whoAmI == Main.myPlayer)
        {
            Vector2 toMouse = Main.MouseWorld - player.MountedCenter;
            if (toMouse.LengthSquared() > 4f)
                _aimAngle = MathHelper.WrapAngle(_aimAngle.AngleLerp(toMouse.ToRotation(), 0.32f));
        }

        _soundTimer++;
        if (_soundTimer >= 6 && !Main.dedServ)
        {
            _soundTimer = 0;
            SoundEngine.PlaySound(
                SoundID.Item22 with { Pitch = 0.25f + _zeal * 0.45f, Volume = 0.52f },
                Projectile.Center
            );
        }
        _zeal = Math.Max(0f, _zeal - 0.0018f);

        _visualSwingOffset = MathF.Sin(_cycleTimer * 0.65f) * 0.16f * player.direction;

        // Пульс разрезов каждые 4 тика
        _cycleTimer++;
        if (_cycleTimer >= 4)
        {
            _cycleTimer = 0;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(
                    SoundID.Item71 with { Pitch = _zeal >= 0.99f ? 0.5f : 0.25f, Volume = 0.48f },
                    player.MountedCenter
                );
            }
            TriggerScreenSlash(player);
        }

        float finalAngle = _aimAngle + _visualSwingOffset;
        player.direction = MathF.Cos(finalAngle) >= 0f ? 1 : -1;
        player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, finalAngle - MathHelper.PiOver2);

        float vibAmp = 1.1f + _zeal * 1.4f;
        Vector2 vibration = Main.rand.NextVector2Circular(vibAmp, vibAmp);
        Projectile.rotation = finalAngle;
        Projectile.Center = player.MountedCenter + finalAngle.ToRotationVector2() * 54f + vibration;

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.92f, 1.15f) * (0.65f + 0.35f * _zeal));
    }

    private void HandleDashAndLatch(Player player)
    {
        player.GetModPlayer<StDraxzesDashPlayer>().IsDashing = true;

        if (_latchedNpc != -1)
        {
            NPC target = Main.npc[_latchedNpc];
            if (!target.active || target.dontTakeDamage || _latchTimer >= LatchMaxTicks)
            {
                TriggerScreenSlash(player);
                _cycleTimer = 0;
                player.velocity = -_aimAngle.ToRotationVector2() * 9.5f + new Vector2(0f, -3.5f);
                _latchedNpc = -1;
                _isDashMode = false;
                return;
            }

            _latchTimer++;
            _zeal = Math.Clamp(_zeal + 0.025f, 0f, 1f);
            player.Center = target.Center + _latchOffset;
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16f);
            _aimAngle = (target.Center - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction).ToRotation();

            if (_latchTimer % 3 == 0 && !Main.dedServ)
                SpawnDashFeathers(player.MountedCenter, 1);
            return;
        }

        if (_dashAge < DashMoveTicks)
        {
            _dashAge++;
            Vector2 dir = _aimAngle.ToRotationVector2();
            const float dashSpeed = 34f;
            const int subSteps = 4;
            Vector2 step = dir * (dashSpeed / subSteps);

            for (int i = 0; i < subSteps; i++)
            {
                Vector2 safe = Collision.TileCollision(player.position, step, player.width, player.height, true, true);
                player.position += safe;
                Vector4 slope = Collision.SlopeCollision(player.position, safe, player.width, player.height, 0f, true);
                player.position = new Vector2(slope.X, slope.Y);

                if (!Main.dedServ && i % 2 == 0)
                    SpawnDashFeathers(player.MountedCenter, 1);

                if (safe.LengthSquared() < step.LengthSquared() * 0.25f)
                {
                    _dashAge = DashMoveTicks;
                    break;
                }
            }

            player.velocity = dir * 8f;
            player.fallStart = (int)(player.position.Y / 16f);
        }
        else
        {
            _isDashMode = false;
        }
    }

    private void SpawnDashFeathers(Vector2 worldPos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _dashFeathers.Add(new DashFeather
            {
                WorldPos = worldPos + Main.rand.NextVector2Circular(18f, 18f),
                Velocity = -_aimAngle.ToRotationVector2() * Main.rand.NextFloat(1.5f, 4.0f)
                           + Main.rand.NextVector2Circular(2.2f, 2.2f),
                Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
                Spin = Main.rand.NextFloat(-0.12f, 0.12f),
                Scale = Main.rand.NextFloat(0.15f, 0.35f),
                Age = 0,
                MaxAge = Main.rand.Next(24, 38)
            });
        }
    }

    private void UpdateDashFeathers()
    {
        for (int i = _dashFeathers.Count - 1; i >= 0; i--)
        {
            DashFeather f = _dashFeathers[i];
            f.Age++;
            if (f.Age >= f.MaxAge)
            {
                _dashFeathers.RemoveAt(i);
                continue;
            }

            f.Velocity.X = f.Velocity.X * 0.94f + MathF.Sin(f.Age * 0.25f) * 0.08f;
            f.Velocity.Y = MathHelper.Lerp(f.Velocity.Y, 1.35f, 0.06f);
            f.WorldPos += f.Velocity;
            f.Rotation += f.Spin * (1f - f.Age / (float)f.MaxAge);
            _dashFeathers[i] = f;
        }
    }

    private void DrawDashFeathers()
    {
        if (_dashFeathers.Count == 0 || !ModContent.HasAsset(FeatherTexturePath))
            return;

        Texture2D tex = ModContent.Request<Texture2D>(FeatherTexturePath, AssetRequestMode.ImmediateLoad).Value;
        Vector2 origin = tex.Size() * 0.5f;

        for (int i = 0; i < _dashFeathers.Count; i++)
        {
            DashFeather f = _dashFeathers[i];
            float t = f.Age / (float)f.MaxAge;
            float alpha = MathF.Sin(t * MathHelper.Pi);
            if (alpha <= 0.02f)
                continue;

            Vector2 screenPos = f.WorldPos - Main.screenPosition;

            Main.EntitySpriteDraw(
                tex, screenPos, null,
                EffectDrawing.Emission(new Color(255, 220, 120), 0.55f * alpha),
                f.Rotation, origin, f.Scale * 1.15f, SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                tex, screenPos, null,
                Color.White * alpha,
                f.Rotation, origin, f.Scale, SpriteEffects.None, 0f
            );
        }
    }

    private void TriggerScreenSlash(Player player)
    {
        if (player.whoAmI != Main.myPlayer)
            return;

        bool overSanctified = _zeal >= 0.99f;
        int slashMode = overSanctified ? 2 : (_nextSlashVertical ? 1 : 0);
        int slashDamage = (int)(Projectile.damage * (overSanctified ? 1.25f : 0.55f));

        Vector2 anchor = (_latchedNpc != -1 && Main.npc[_latchedNpc].active)
            ? Main.npc[_latchedNpc].Center
            : Main.MouseWorld;
        Vector2 jitter = new(Main.rand.NextFloat(-75f, 75f), Main.rand.NextFloat(-75f, 75f));

        Projectile.NewProjectile(
            Projectile.GetSource_FromThis(),
            anchor + jitter,
            _aimAngle.ToRotationVector2(),
            ModContent.ProjectileType<StDraxzesScreenSlash>(),
            slashDamage,
            Projectile.knockBack * 0.35f,
            player.whoAmI,
            ai0: slashMode,
            ai1: 1f
        );

        if (overSanctified)
            _zeal = 0f;
        else
            _nextSlashVertical = !_nextSlashVertical;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        DrawDashFeathers();

        // Если осталась только анимация догорающих перьев, саму пилу больше не рисуем
        if (_finishingVisualsOnly)
            return false;

        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Player player = Main.player[Projectile.owner];
        bool flipY = MathF.Cos(Projectile.rotation) < 0f;
        SpriteEffects effects = flipY ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 origin = new(tex.Width * 0.22f, tex.Height * 0.5f);
        Vector2 drawPos = player.MountedCenter + Projectile.rotation.ToRotationVector2() * 14f - Main.screenPosition;

        if (_zeal > 0.05f)
        {
            Color haloColor = Color.Lerp(new Color(175, 230, 255), new Color(255, 225, 115), _zeal);
            Main.EntitySpriteDraw(
                tex,
                drawPos,
                null,
                EffectDrawing.Emission(haloColor, 0.55f * _zeal),
                Projectile.rotation,
                origin,
                Projectile.scale * (1.04f + 0.03f * MathF.Sin(Main.GlobalTimeWrappedHourly * 18f)),
                effects,
                0f
            );
        }

        Main.EntitySpriteDraw(
            tex,
            drawPos,
            null,
            lightColor,
            Projectile.rotation,
            origin,
            Projectile.scale,
            effects,
            0f
        );

        if (_zeal >= 0.99f)
        {
            Vector2 tipPos = drawPos + Projectile.rotation.ToRotationVector2() * (tex.Width * 0.62f * Projectile.scale);
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float pulse = 0.85f + 0.2f * MathF.Sin(Main.GlobalTimeWrappedHourly * 24f);

            Main.EntitySpriteDraw(
                bloom,
                tipPos,
                null,
                EffectDrawing.Emission(new Color(255, 235, 150), 0.75f * pulse),
                0f,
                bloom.Size() * 0.5f,
                (52f * pulse) / bloom.Width,
                SpriteEffects.None,
                0f
            );
        }

        return false;
    }
}