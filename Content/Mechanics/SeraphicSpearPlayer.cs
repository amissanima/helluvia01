#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Players;

public sealed class SeraphicSpearPlayer : ModPlayer
{
    // === ЛЕГКО НАСТРАИВАЕМЫЕ ПАРАМЕТРЫ СТОЙКИ ===
    public const int MaxPhantomAngels = 3;              // Максимум ангелов-помощников
    public const float AngelSearchRange = 900f;        // Радиус поиска врагов (почти во весь экран)
    public const int UnleashMinDurationTicks = 30 * 60; // 30 секунд до возможности выйти из стойки
    public const int UnleashReenterCooldownTicks = 15 * 60; // КД на повторный вход после выхода (15 сек)
    public const int DamageThresholdToLoseAngel = 1;   // Порог урона (> 50), при котором сгорает 1 ангел

    public bool IsUnleashed;
    public int UnleashedTimer;
    public int UnleashReenterCooldown;
    public int RemainingUnleashAngels;

    public bool CanToggleUnleash =>
        IsUnleashed
            ? UnleashedTimer >= UnleashMinDurationTicks
            : UnleashReenterCooldown <= 0;

    public override void ResetEffects()
    {
        if (UnleashReenterCooldown > 0)
            UnleashReenterCooldown--;

        if (IsUnleashed)
        {
            UnleashedTimer++;

            // Аура вокруг персонажа во время раскрытой стойки
            if (!Main.dedServ && UnleashedTimer % 3 == 0)
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(34f, 44f);
                Dust d = Dust.NewDustPerfect(
                    Player.MountedCenter + offset,
                    Main.rand.NextBool() ? DustID.GoldFlame : DustID.IceTorch,
                    new Vector2(0f, -1.2f),
                    Alpha: 40,
                    Scale: 1.15f
                );
                d.noGravity = true;
            }
        }
    }

    public void ToggleUnleashStance(int weaponDamage, float weaponKnockback)
    {
        if (!CanToggleUnleash)
            return;

        if (!IsUnleashed)
        {
            // Вход в стойку: раскрываем копьё и высвобождаем 3 автономных ангелов
            IsUnleashed = true;
            UnleashedTimer = 0;
            RemainingUnleashAngels = MaxPhantomAngels;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.9f }, Player.MountedCenter);
                BladeParticles.Burst(Player.MountedCenter, 28);
            }

            if (Player.whoAmI == Main.myPlayer)
            {
                int projType = ModContent.ProjectileType<SeraphicPhantomAngel>();
                // Удаляем старых обычных ангелов перед призывом автономной тройки
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (p.active && p.owner == Player.whoAmI && p.type == projType)
                        p.Kill();
                }

                for (int slot = 0; slot < MaxPhantomAngels; slot++)
                {
                    Projectile.NewProjectile(
                        Player.GetSource_ItemUse(Player.HeldItem),
                        Player.MountedCenter,
                        Vector2.Zero,
                        projType,
                        weaponDamage,
                        weaponKnockback,
                        Player.whoAmI,
                        ai0: 1f,      // 1f = автономный режим стойки ПКМ
                        ai1: slot     // Индекс слота (0, 1, 2)
                    );
                }
            }
        }
        else
        {
            // Выход из стойки спустя 30+ секунд
            ExitUnleashStance(applyCooldown: true);
        }
    }

    public void ExitUnleashStance(bool applyCooldown)
    {
        IsUnleashed = false;
        UnleashedTimer = 0;
        RemainingUnleashAngels = 0;
        if (applyCooldown)
            UnleashReenterCooldown = UnleashReenterCooldownTicks;

        int projType = ModContent.ProjectileType<SeraphicPhantomAngel>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType)
                p.Kill();
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!IsUnleashed)
            return;

        // Если получено больше 50 урона за удар — один ангел взрывается светом
        if (info.Damage > DamageThresholdToLoseAngel)
            SacrificeOneAngel();
    }

    private void SacrificeOneAngel()
    {
        if (RemainingUnleashAngels <= 0)
            return;

        RemainingUnleashAngels--;

        // Находим одного из активных ангелов и взрываем его
        int projType = ModContent.ProjectileType<SeraphicPhantomAngel>();
        Vector2 burstPos = Player.MountedCenter;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType)
            {
                burstPos = p.Center;
                p.Kill();
                break;
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.45f, Volume = 0.95f }, burstPos);
            BladeParticles.Burst(burstPos, 32);
        }

        // Вспышка света SeraphicRiftSlash на месте исчезнувшего ангела
        if (Player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Player.GetSource_Misc("SeraphicAngelSacrifice"),
                burstPos,
                Vector2.Zero,
                ModContent.ProjectileType<StDraxzesScreenSlash>(),
                0, // Визуальный световой взрыв без самоурона
                0f,
                Player.whoAmI,
                ai0: 2f,
                ai1: 0f
            );
        }

        // Как только последний ангел исчезает — герой умирает вместе с ним
        if (RemainingUnleashAngels <= 0)
        {
            ExitUnleashStance(applyCooldown: false);
            if (Player.whoAmI == Main.myPlayer)
            {
                Player.KillMe(
                    PlayerDeathReason.ByCustomReason($"{Player.name} исчерпал свет серафимов."),
                    9999.0,
                    0
                );
            }
        }
    }

    /// <summary>
    /// Возвращает список ID целей, уже занятых ангелами в обычном режиме (1 ангел = 1 цель).
    /// </summary>
    public HashSet<int> GetLockedTargetsByNormalAngels()
    {
        HashSet<int> locked = new();
        int projType = ModContent.ProjectileType<SeraphicPhantomAngel>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType && p.ai[0] < 0.5f)
            {
                int targetId = (int)p.ai[1];
                if (targetId >= 0)
                    locked.Add(targetId);
            }
        }

        return locked;
    }

    public int CountActiveNormalAngels()
    {
        int count = 0;
        int projType = ModContent.ProjectileType<SeraphicPhantomAngel>();

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == projType && p.ai[0] < 0.5f)
                count++;
        }

        return count;
    }
}

/// <summary>
/// Визуальная аура и раскрытые крылья вокруг героя в стойке ПКМ.
/// </summary>
public sealed class SeraphicSpearAuraLayer : PlayerDrawLayer
{
    private const string WingsTexturePath = "helluvia01/Content/Assets/Absolute/Particles/SeraphicWings";

    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f && drawInfo.drawPlayer.GetModPlayer<SeraphicSpearPlayer>().IsUnleashed;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        var spearPlayer = player.GetModPlayer<SeraphicSpearPlayer>();
        Vector2 center = player.MountedCenter - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        Color holyGold = new(255, 220, 110);
        Color celestialBlue = new(175, 230, 255);

        // Вращающийся рунический ореол ауры (яркость зависит от числа оставшихся ангелов)
        float lifeRatio = spearPlayer.RemainingUnleashAngels / (float)SeraphicSpearPlayer.MaxPhantomAngels;
        Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
        float scale = 148f / runeRing.Width;

        drawInfo.DrawDataCache.Add(new DrawData(
            runeRing, center, null,
            EffectDrawing.Emission(holyGold, (0.45f + 0.45f * lifeRatio)),
            time * 1.4f, runeRing.Size() * 0.5f, scale,
            SpriteEffects.None, 0
        ));

        drawInfo.DrawDataCache.Add(new DrawData(
            runeRing, center, null,
            EffectDrawing.Emission(celestialBlue, 0.55f * lifeRatio),
            -time * 0.9f, runeRing.Size() * 0.5f, scale * 1.15f,
            SpriteEffects.None, 0
        ));

        // Крылья за спиной пока жив хотя бы 1 ангел
        if (spearPlayer.RemainingUnleashAngels > 0 && ModContent.HasAsset(WingsTexturePath))
        {
            Texture2D wingsTex = ModContent.Request<Texture2D>(WingsTexturePath, AssetRequestMode.ImmediateLoad).Value;
            bool faceLeft = player.direction == -1;
            SpriteEffects fx = faceLeft ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            Vector2 origin = new(faceLeft ? wingsTex.Width * 0.10f : wingsTex.Width * 0.90f, wingsTex.Height * 0.48f);

            float wScale = 72f / wingsTex.Width;
            float flap = 1f + MathF.Sin(time * 12f) * 0.05f;

            drawInfo.DrawDataCache.Add(new DrawData(
                wingsTex, center + new Vector2(-player.direction * 3f, -2f), null,
                EffectDrawing.Emission(holyGold, 0.65f * lifeRatio),
                player.fullRotation, origin, new Vector2(wScale, wScale * flap) * 1.06f,
                fx, 0
            ));
        }
    }
}