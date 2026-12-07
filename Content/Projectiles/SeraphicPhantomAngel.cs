#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using helluvia01.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class SeraphicPhantomAngel : ModProjectile
{
    public override string Texture => SeraphicWingedSpear.AssetPath;

    private const string WingsTexturePath = "helluvia01/Content/Assets/Absolute/Particles/SeraphicWings";

    // === НАСТРАИВАЕМЫЕ ПАРАМЕТРЫ АНГЕЛОВ ===
    private const int NormalLungeWindupTicks = 12;      // Задержка прицеливания перед рывком (обычный режим)
    private const int NormalLungeDurationTicks = 16;    // Длительность сквозного выпада (обычный режим)
    private const float NormalLungeSpeed = 34f;         // Скорость влёта во врага
    private const float NormalDamageMult = 0.75f;       // Множитель урона в обычном режиме

    private const int UnleashedAttackInterval = 22;     // Частота выпадов в стойке ПКМ (в тиках)
    private const float UnleashedDamageMult = 0.95f;    // Множитель урона в стойке ПКМ
    private const float UnleashedOrbitRadius = 115f;    // Дистанция парения вокруг цели в стойке ПКМ

    private bool IsUnleashedMode => Projectile.ai[0] > 0.5f;
    private int TargetNpcIndex
    {
        get => (int)Projectile.ai[1];
        set => Projectile.ai[1] = value;
    }

    private float _spearAngle;
    private float _thrustOffset;
    private int _stateTimer;

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (IsUnleashedMode)
            RunUnleashedAutonomousAI(owner);
        else
            RunNormalSingleTargetLungeAI(owner);

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.0f, 0.92f, 0.65f) * 0.7f);
    }

    // Обычный режим (ЛКМ): влетел в свою уникальную цель и исчез
    private void RunNormalSingleTargetLungeAI(Player owner)
    {
        int npcId = TargetNpcIndex;
        if (npcId < 0 || npcId >= Main.maxNPCs || !Main.npc[npcId].active || !Main.npc[npcId].CanBeChasedBy())
        {
            Projectile.Kill();
            return;
        }

        NPC target = Main.npc[npcId];
        _stateTimer++;

        if (_stateTimer <= NormalLungeWindupTicks)
        {
            // Появление сбоку от цели и наведение копья
            Vector2 toTarget = target.Center - Projectile.Center;
            _spearAngle = toTarget.SafeNormalize(Vector2.UnitX).ToRotation();
            Projectile.velocity *= 0.85f;
            _thrustOffset = MathHelper.Lerp(-18f, -6f, _stateTimer / (float)NormalLungeWindupTicks);
        }
        else if (_stateTimer <= NormalLungeWindupTicks + NormalLungeDurationTicks)
        {
            // Стремительный рывок сквозь цель
            if (_stateTimer == NormalLungeWindupTicks + 1)
            {
                Vector2 dashDir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                _spearAngle = dashDir.ToRotation();
                Projectile.velocity = dashDir * NormalLungeSpeed;

                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f, Volume = 0.55f }, Projectile.Center);
            }

            _thrustOffset = 18f;
        }
        else
        {
            Projectile.Kill();
        }
    }

    // Стойка ПКМ: автономные ангелы парят и бьют без ЛКМ, могут фокусить одну цель
    private void RunUnleashedAutonomousAI(Player owner)
    {
        var spearPlayer = owner.GetModPlayer<SeraphicSpearPlayer>();
        if (!spearPlayer.IsUnleashed)
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 2;
        int slotIndex = (int)Projectile.ai[1]; // 0, 1, 2

        NPC? target = FindBestTargetNearMouseOrPlayer(owner);
        if (target == null)
        {
            // Парим треугольником вокруг игрока, если рядом нет врагов
            float idleAngle = Main.GlobalTimeWrappedHourly * 2.2f + slotIndex * (MathHelper.TwoPi / 3f);
            Vector2 desiredPos = owner.MountedCenter + idleAngle.ToRotationVector2() * 76f;
            Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, 0.14f);
            Projectile.velocity = Vector2.Zero;
            _spearAngle = MathHelper.WrapAngle(_spearAngle.AngleLerp(-MathHelper.PiOver2, 0.15f));
            _thrustOffset = MathHelper.Lerp(_thrustOffset, 0f, 0.2f);
            return;
        }

        // Все 3 ангела окружают приоритетную цель и поочерёдно пронзают её
        _stateTimer++;
        int cycle = (_stateTimer + slotIndex * 7) % UnleashedAttackInterval;
        float orbitAngle = Main.GlobalTimeWrappedHourly * 1.8f + slotIndex * (MathHelper.TwoPi / 3f);
        Vector2 standPos = target.Center + orbitAngle.ToRotationVector2() * UnleashedOrbitRadius;

        if (cycle < UnleashedAttackInterval - 8)
        {
            Projectile.Center = Vector2.Lerp(Projectile.Center, standPos, 0.18f);
            Projectile.velocity = Vector2.Zero;
            _spearAngle = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();
            _thrustOffset = MathHelper.Lerp(_thrustOffset, -10f, 0.2f);
        }
        else
        {
            // Выпад в цель
            Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            _spearAngle = dir.ToRotation();
            Projectile.Center = Vector2.Lerp(Projectile.Center, target.Center + dir * 24f, 0.38f);
            Projectile.velocity = dir * 18f;
            _thrustOffset = 22f;

            if (cycle == UnleashedAttackInterval - 8 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.5f, Volume = 0.42f }, Projectile.Center);
        }
    }

    private static NPC? FindBestTargetNearMouseOrPlayer(Player owner)
    {
        NPC? best = null;
        float bestScore = float.MaxValue;
        float maxDistSq = SeraphicSpearPlayer.AngelSearchRange * SeraphicSpearPlayer.AngelSearchRange;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || !npc.CanBeChasedBy())
                continue;

            float distToPlayerSq = Vector2.DistanceSquared(owner.Center, npc.Center);
            if (distToPlayerSq > maxDistSq)
                continue;

            // Приоритет целям ближе к курсору (или к игроку), боссам даём бонус приоритета
            float distToMouse = Vector2.Distance(Main.MouseWorld, npc.Center);
            float score = distToMouse * (npc.boss ? 0.55f : 1.0f);
            if (score < bestScore)
            {
                bestScore = score;
                best = npc;
            }
        }

        return best;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsUnleashedMode ? UnleashedDamageMult : NormalDamageMult;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Main.dedServ)
        {
            for (int i = 0; i < 5; i++)
            {
                Dust d = Dust.NewDustPerfect(
                    target.Center,
                    DustID.GoldFlame,
                    Main.rand.NextVector2Circular(4.5f, 4.5f),
                    Alpha: 30,
                    Scale: 1.2f
                );
                d.noGravity = true;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Color holyGold = new(255, 225, 125);
        Color celestialBlue = new(175, 230, 255);

        // 1. Крылья фантома-ангела
        if (ModContent.HasAsset(WingsTexturePath))
        {
            Texture2D wingsTex = ModContent.Request<Texture2D>(WingsTexturePath, AssetRequestMode.ImmediateLoad).Value;
            bool faceLeft = MathF.Cos(_spearAngle) < 0f;
            SpriteEffects wFx = faceLeft ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            Vector2 wOrigin = new(faceLeft ? wingsTex.Width * 0.10f : wingsTex.Width * 0.90f, wingsTex.Height * 0.48f);
            float wScale = 62f / wingsTex.Width;

            Main.EntitySpriteDraw(
                wingsTex, screenPos, null,
                EffectDrawing.Emission(celestialBlue, 0.65f),
                0f, wOrigin, wScale, wFx, 0f
            );
        }

        // 2. Фантомный силуэт ангела (свечение в центре)
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Main.EntitySpriteDraw(
            bloom, screenPos, null,
            EffectDrawing.Emission(holyGold, 0.72f),
            0f, bloom.Size() * 0.5f, 46f / bloom.Width, SpriteEffects.None, 0f
        );

        // 3. Копьё в руках фантома (тот же спрайт, направлен на цель)
        Texture2D spearTex = TextureAssets.Projectile[Type].Value;
        float spearScale = 0.36f;
        // Спрайт копья нарисован по диагонали снизу-слева вверх-вправо (+PiOver4 к углу)
        float drawRot = _spearAngle + MathHelper.PiOver4;
        Vector2 spearPos = screenPos + _spearAngle.ToRotationVector2() * _thrustOffset;

        Main.EntitySpriteDraw(
            spearTex, spearPos, null,
            EffectDrawing.Emission(holyGold, 0.85f),
            drawRot, spearTex.Size() * 0.5f, spearScale * 1.06f, SpriteEffects.None, 0f
        );

        Main.EntitySpriteDraw(
            spearTex, spearPos, null,
            new Color(235, 245, 255, 210),
            drawRot, spearTex.Size() * 0.5f, spearScale, SpriteEffects.None, 0f
        );

        return false;
    }
}