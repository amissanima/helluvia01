#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed class GrandMasterTeleportLockPlayer : ModPlayer
{
    private Vector2 _lastValidCenter;
    private bool _hasValidCenter;
    private int _warnCooldown;

    private const float MaxAllowedStepPx = 155f;

    public override void ResetEffects()
    {
        if (_warnCooldown > 0)
            _warnCooldown--;
    }

    public override void OnRespawn()
    {
        _hasValidCenter = false;
    }

    public override void PostUpdate()
    {
        if (Player.dead || !Player.active || !MestarienMestari.TryGetActiveTransitionArena(out Vector2 arenaCenter, out float outerRadius, out bool armed))
        {
            _hasValidCenter = false;
            return;
        }

        if (!armed)
        {
            _lastValidCenter = Player.Center;
            _hasValidCenter = true;
            return;
        }

        if (_hasValidCenter)
        {
            float movedSq = Vector2.DistanceSquared(Player.Center, _lastValidCenter);
            if (movedSq > MaxAllowedStepPx * MaxAllowedStepPx)
            {
                // Возвращаем игрока обратно до телепорта (ловит RoD, RoH, Normality Relocator, зелья, порталы)
                Vector2 safePos = _lastValidCenter;
                Vector2 fromCenter = safePos - arenaCenter;
                float safeLimit = outerRadius - 36f;
                if (fromCenter.Length() > safeLimit)
                    safePos = arenaCenter + fromCenter.SafeNormalize(Vector2.UnitY) * safeLimit;

                Player.Center = safePos;
                Player.velocity = Vector2.Zero;
                Player.fallStart = (int)(Player.position.Y / 16f);
                Player.RemoveAllGrapplingHooks();

                if (Player.whoAmI == Main.myPlayer && _warnCooldown <= 0)
                {
                    _warnCooldown = 45;
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.55f }, Player.Center);
                    ScreenPostProcessSystem.TriggerPureInvert(2);
                    CombatText.NewText(Player.Hitbox, new Color(245, 22, 58), "SPACE SEALED", dramatic: true);
                    Main.NewText("[Mestarien Mestari]: Clever trick. The salt remembers where your feet belong.", new Color(245, 22, 58));
                }

                return;
            }
        }

        // Запоминаем позицию только пока игрок находится внутри допустимого круга
        if (Vector2.Distance(Player.Center, arenaCenter) <= outerRadius - 29f)
        {
            _lastValidCenter = Player.Center;
            _hasValidCenter = true;
        }
    }
}

public sealed class GrandMasterTeleportLockItem : GlobalItem
{
    public override bool CanUseItem(Item item, Player player)
    {
        bool isTeleportItem = item.type is ItemID.RodofDiscord
            or ItemID.RodOfHarmony
            or ItemID.TeleportationPotion
            or ItemID.PotionOfReturn
            or ItemID.PortalGun;

        if (isTeleportItem && MestarienMestari.TryGetActiveTransitionArena(out _, out _, out bool armed) && armed)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.25f, Volume = 0.65f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(245, 22, 58), "SEALED", dramatic: false);
            }
            return false;
        }

        return base.CanUseItem(item, player);
    }
}