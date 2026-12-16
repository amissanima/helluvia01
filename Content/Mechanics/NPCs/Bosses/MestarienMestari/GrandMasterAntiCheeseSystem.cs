#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

/// <summary>
/// Глобальная защита боя с Mestarien Mestari от телепортов и абузов (в стиле Calamity / Infernum).
/// Перехватывает On_Player.Teleport (включая хоткей Normality Relocator, проводные телепорты и пилоны).
/// </summary>
public sealed class GrandMasterAntiCheeseSystem : ModSystem
{
    private const float BossAntiCheeseRangeSq = 4600f * 4600f;
    private static bool _allowingBossRelocation;

    public override void Load()
    {
        On_Player.Teleport += BlockTeleportsDuringBoss;
    }

    public override void Unload()
    {
        On_Player.Teleport -= BlockTeleportsDuringBoss;
        _allowingBossRelocation = false;
    }

    public static bool IsBossActiveFor(Player player)
    {
        if (!player.active || player.dead)
            return false;

        int bossType = ModContent.NPCType<MestarienMestari>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && Vector2.DistanceSquared(npc.Center, player.Center) <= BossAntiCheeseRangeSq)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Штатный перенос игрока самим боссом (например, в центр звёздного коридора) без срабатывания анти-чита.
    /// </summary>
    public static void RelocatePlayerByBoss(Player player, Vector2 newCenter)
    {
        _allowingBossRelocation = true;
        try
        {
            player.RemoveAllGrapplingHooks();
            player.Center = newCenter;
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16f);
            player.GetModPlayer<GrandMasterAntiCheesePlayer>().SyncRelocatedPosition(newCenter);
        }
        finally
        {
            _allowingBossRelocation = false;
        }
    }

    private static void BlockTeleportsDuringBoss(On_Player.orig_Teleport orig, Player self, Vector2 newPos, int Style, int extraInfo)
    {
        if (!_allowingBossRelocation && IsBossActiveFor(self))
        {
            self.GetModPlayer<GrandMasterAntiCheesePlayer>().NotifyBlockedAction("SPATIAL SEAL");
            return;
        }

        orig(self, newPos, Style, extraInfo);
    }
}

public sealed class GrandMasterAntiCheesePlayer : ModPlayer
{
    private const float MaxLegitMovePerTick = 360f;

    private static readonly HashSet<int> BlockedVanillaItems =
    [
        ItemID.RodofDiscord,
        ItemID.RodOfHarmony,
        ItemID.TeleportationPotion,
        ItemID.PortalGun,
        ItemID.MagicMirror,
        ItemID.IceMirror,
        ItemID.CellPhone,
        ItemID.Shellphone,
        ItemID.ShellphoneSpawn,
        ItemID.ShellphoneOcean,
        ItemID.ShellphoneHell,
        ItemID.ShellphoneDummy,
        ItemID.MagicConch,
        ItemID.DemonConch,
        ItemID.RecallPotion,
        ItemID.PotionOfReturn,
        ItemID.WormholePotion
    ];

    // Известные телепорт-предметы из Calamity / Fargo's / сторонних контент-модов
    private static readonly HashSet<string> BlockedModdedItemNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "NormalityRelocator",
        "WulfrumTranslocator",
        "ChaosRod",
        "SpectralVeil",
        "ReturnPotion",
        "WormholeMirror"
    };

    private Vector2 _lastValidCenter;
    private bool _trackingPosition;
    private bool _relocatedByBossThisTick;
    private int _warnCooldown;

    internal void SyncRelocatedPosition(Vector2 newCenter)
    {
        _lastValidCenter = newCenter;
        _relocatedByBossThisTick = true;
    }

    internal void NotifyBlockedAction(string label)
    {
        if (_warnCooldown > 0 || Main.dedServ)
            return;

        _warnCooldown = 45;
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.55f, Volume = 0.85f }, Player.Center);
        CombatText.NewText(Player.Hitbox, new Color(245, 32, 68), label, dramatic: true);

        for (int i = 0; i < 12; i++)
        {
            Vector2 dir = Main.rand.NextVector2Unit();
            Dust d = Dust.NewDustPerfect(Player.Center + dir * 16f, DustID.CrimsonTorch, dir * Main.rand.NextFloat(3f, 8f), Alpha: 30, Scale: 1.5f);
            d.noGravity = true;
        }
    }

    public override void OnRespawn()
    {
        _trackingPosition = false;
        _lastValidCenter = Player.Center;
    }

    public override bool CanUseItem(Item item)
    {
        if (!GrandMasterAntiCheeseSystem.IsBossActiveFor(Player))
            return base.CanUseItem(item);

        bool blocked = BlockedVanillaItems.Contains(item.type)
            || item.shoot == ProjectileID.PortalGunBolt
            || item.shoot == ProjectileID.PortalGunGate
            || (item.ModItem != null && BlockedModdedItemNames.Contains(item.ModItem.Name));

        if (blocked)
        {
            NotifyBlockedAction("SPATIAL SEAL");
            return false;
        }

        return base.CanUseItem(item);
    }

    public override void PostUpdateMiscEffects()
    {
        if (_warnCooldown > 0)
            _warnCooldown--;

        if (!GrandMasterAntiCheeseSystem.IsBossActiveFor(Player))
        {
            _trackingPosition = false;
            return;
        }

        // 1. Запрет хила у Медсестры во время боя
        if (Player.talkNPC >= 0 && Player.talkNPC < Main.maxNPCs)
        {
            NPC talked = Main.npc[Player.talkNPC];
            if (talked.active && talked.type == NPCID.Nurse)
            {
                Player.SetTalkNPC(-1);
                if (Player.whoAmI == Main.myPlayer)
                    Main.npcChatText = string.Empty;
                NotifyBlockedAction("NO SANCTUARY");
            }
        }

        // 2. Запрет абуза вагонеток (бесконечные рельсы через весь мир)
        if (Player.mount.Active && Player.mount.Cart)
        {
            Player.mount.Dismount(Player);
            NotifyBlockedAction("RAILS SEALED");
        }

        // 3. Запрет ухода в неуязвимость через Шиммер
        if (Player.shimmering)
            Player.shimmering = false;
    }

    public override void PostUpdate()
    {
        if (!GrandMasterAntiCheeseSystem.IsBossActiveFor(Player))
        {
            _trackingPosition = false;
            _relocatedByBossThisTick = false;
            return;
        }

        if (!_trackingPosition)
        {
            _lastValidCenter = Player.Center;
            _trackingPosition = true;
            _relocatedByBossThisTick = false;
            return;
        }

        // Перехват модовых блинков, меняющих Player.Center напрямую в обход Player.Teleport()
        if (!_relocatedByBossThisTick)
        {
            float distSq = Vector2.DistanceSquared(Player.Center, _lastValidCenter);
            if (distSq > MaxLegitMovePerTick * MaxLegitMovePerTick)
            {
                Player.Center = _lastValidCenter;
                Player.velocity = Vector2.Zero;
                NotifyBlockedAction("SPATIAL SEAL");
            }
            else
            {
                _lastValidCenter = Player.Center;
            }
        }
        else
        {
            _lastValidCenter = Player.Center;
        }

        _relocatedByBossThisTick = false;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!GrandMasterAntiCheeseSystem.IsBossActiveFor(Player))
            return;

        // Анти-абуз i-frames на шипах Данжа, лаве и ловушках (урон не от NPC и не от снаряда)
        bool fromEnvironment = info.DamageSource.SourceNPCIndex < 0
            && info.DamageSource.SourceProjectileLocalIndex < 0
            && info.DamageSource.SourcePlayerIndex < 0;

        if (fromEnvironment)
            Player.immuneTime = Math.Min(Player.immuneTime, 4);
    }
}