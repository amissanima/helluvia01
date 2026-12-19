#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Защита боя с MinaTheWitchBoss от телепортов и абузов (зеркало GrandMasterAntiCheeseSystem).
/// Не конфликтует с MestarienMestari — активна только когда рядом активна ведьма-босс.
/// </summary>
public sealed class MinaAntiCheeseSystem : ModSystem
{
    private const float RangeSq = 4600f * 4600f;
    private static bool _allowingBossRelocation;

    public override void Load()
    {
        On_Player.Teleport += BlockTeleportsDuringMina;
    }

    public override void Unload()
    {
        On_Player.Teleport -= BlockTeleportsDuringMina;
        _allowingBossRelocation = false;
    }

    public static bool IsBossActiveFor(Player player)
    {
        if (!player.active || player.dead)
            return false;

        int bossType = ModContent.NPCType<MinaTheWitchBoss>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && Vector2.DistanceSquared(npc.Center, player.Center) <= RangeSq)
                return true;
        }
        return false;
    }

    public static void RelocatePlayerByBoss(Player player, Vector2 newCenter)
    {
        _allowingBossRelocation = true;
        try
        {
            player.RemoveAllGrapplingHooks();
            player.Center = newCenter;
            player.velocity = Vector2.Zero;
            player.fallStart = (int)(player.position.Y / 16f);
            player.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(newCenter);
        }
        finally
        {
            _allowingBossRelocation = false;
        }
    }

    private static void BlockTeleportsDuringMina(On_Player.orig_Teleport orig, Player self, Vector2 newPos, int style, int extraInfo)
    {
        if (!_allowingBossRelocation && IsBossActiveFor(self))
        {
            self.GetModPlayer<MinaAntiCheesePlayer>().NotifyBlocked("AXIOM SEAL");
            return;
        }

        orig(self, newPos, style, extraInfo);
    }
}

public sealed class MinaAntiCheesePlayer : ModPlayer
{
    private const float MaxLegitStepPerTick = 360f;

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

    private static readonly HashSet<string> BlockedModdedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "NormalityRelocator",
        "WulfrumTranslocator",
        "ChaosRod",
        "SpectralVeil",
        "ReturnPotion",
        "WormholeMirror"
    };

    private Vector2 _lastValidCenter;
    private bool _tracking;
    private bool _relocatedThisTick;
    private int _warnCooldown;

    internal void SyncRelocatedPosition(Vector2 pos)
    {
        _lastValidCenter = pos;
        _relocatedThisTick = true;
    }

    internal void NotifyBlocked(string label)
    {
        if (_warnCooldown > 0 || Main.dedServ)
            return;

        _warnCooldown = 45;
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.35f, Volume = 0.85f }, Player.Center);
        CombatText.NewText(Player.Hitbox, new Color(188, 72, 255), label, dramatic: true);

        for (int i = 0; i < 12; i++)
        {
            Vector2 dir = Main.rand.NextVector2Unit();
            Dust d = Dust.NewDustPerfect(Player.Center + dir * 16f, DustID.PurpleTorch, dir * Main.rand.NextFloat(3f, 8f), Alpha: 30, Scale: 1.5f);
            d.noGravity = true;
        }
    }

    public override void OnRespawn()
    {
        _tracking = false;
        _lastValidCenter = Player.Center;
    }

    public override bool CanUseItem(Item item)
    {
        if (!MinaAntiCheeseSystem.IsBossActiveFor(Player))
            return base.CanUseItem(item);

        bool blocked = BlockedVanillaItems.Contains(item.type)
            || item.shoot == ProjectileID.PortalGunBolt
            || item.shoot == ProjectileID.PortalGunGate
            || (item.ModItem != null && BlockedModdedNames.Contains(item.ModItem.Name));

        if (blocked)
        {
            NotifyBlocked("AXIOM SEAL");
            return false;
        }

        return base.CanUseItem(item);
    }

    public override void PostUpdateMiscEffects()
    {
        if (_warnCooldown > 0)
            _warnCooldown--;

        if (!MinaAntiCheeseSystem.IsBossActiveFor(Player))
        {
            _tracking = false;
            return;
        }

        if (Player.talkNPC >= 0 && Player.talkNPC < Main.maxNPCs && Main.npc[Player.talkNPC].type == NPCID.Nurse)
        {
            Player.SetTalkNPC(-1);
            if (Player.whoAmI == Main.myPlayer)
                Main.npcChatText = string.Empty;
            NotifyBlocked("NO SANCTUARY");
        }

        if (Player.mount.Active && Player.mount.Cart)
        {
            Player.mount.Dismount(Player);
            NotifyBlocked("RAILS SEALED");
        }

        if (Player.shimmering)
            Player.shimmering = false;
    }

    public override void PostUpdate()
    {
        if (!MinaAntiCheeseSystem.IsBossActiveFor(Player))
        {
            _tracking = false;
            _relocatedThisTick = false;
            return;
        }

        if (!_tracking)
        {
            _lastValidCenter = Player.Center;
            _tracking = true;
            _relocatedThisTick = false;
            return;
        }

        if (!_relocatedThisTick)
        {
            float distSq = Vector2.DistanceSquared(Player.Center, _lastValidCenter);
            if (distSq > MaxLegitStepPerTick * MaxLegitStepPerTick)
            {
                Player.Center = _lastValidCenter;
                Player.velocity = Vector2.Zero;
                NotifyBlocked("AXIOM SEAL");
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

        _relocatedThisTick = false;
    }
}
