#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent.Events;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.NPCs.Righteous;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Righteousness;

public sealed class AzureAmbushSystem : ModSystem
{
    public sealed class FallenPunisherRecord
    {
        public int NpcType;
        public Vector2 DeathWorldPos;
        public float CorruptionRatio;
        public int ReservingPriestNpcIndex = -1;
    }

    public static AzureAmbushState State { get; private set; } = AzureAmbushState.Inactive;
    public static Rectangle ArenaWorldRect { get; private set; }
    public static Vector2 PortalWorldPos { get; private set; }
    public static int TargetPlayerIndex { get; private set; } = -1;

    /// <summary>Индекс NPC (Bulwark или смелый Familiar), на котором сейчас сфокусирована камера с зумом 125%.</summary>
    public static int RoarFocusNpcIndex { get; private set; } = -1;

    /// <summary>Умирал ли Bulwark в текущем бою (триггер для God-given Courage у Familiar).</summary>
    public static bool HasBulwarkDiedInAmbush { get; private set; }

    private static int _stateTimer;
    private static int _cooldownTicks;
    private static int _checkTimer;
    private static int _punishersToSpawn;
    private static int _spawnCadenceTimer;
    private static float _cameraBlend;
    private static float _roarFocusBlend;
    private static float _shockwaveProgress = 1f;
    private static float _boundaryBumpFlash;

    private static readonly List<int> ActivePunisherIndices = new(8);
    private static readonly List<FallenPunisherRecord> FallenPunishers = new(8);
    private static readonly Queue<int> PendingSquadQueue = new(8);

    public static bool IsActive => State != AzureAmbushState.Inactive;
    public static bool IsArenaLocked => State is AzureAmbushState.Opening or AzureAmbushState.Combat;

    internal static void NotifyBoundaryBump() => _boundaryBumpFlash = 1f;

    internal static void NotifyBulwarkDied() => HasBulwarkDiedInAmbush = true;

    public static bool IsAnyBulwarkAlive()
    {
        int bulwarkType = ModContent.NPCType<AzureBulwarkNPC>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == bulwarkType)
                return true;
        }
        return false;
    }

    /// <summary>Проверяет, активен ли сейчас щит Рёва на Священнике (и возвращает индекс защитника).</summary>
    public static bool TryGetActiveGuardianRoarHost(out NPC? hostNpc, out BulwarkKitModule? kit)
    {
        hostNpc = null;
        kit = null;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.ModNPC is not IBulwarkKitHost host)
                continue;

            if (host.BulwarkKit.IsGuardianRoarActive)
            {
                hostNpc = n;
                kit = host.BulwarkKit;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Вызывается при получении урона Священником: запускает Рёв Bulwark (или смелого Familiar),
    /// навешивает щит и привязывает камеру с приближением до 125%.
    /// </summary>
    internal static bool TryTriggerGuardianRoarFromPriestHit()
    {
        if (TryGetActiveGuardianRoarHost(out _, out _))
            return false;

        // Сначала ищем живого Azure Bulwark, если его нет — смелого Familiar с God-given Courage
        NPC? chosenNpc = null;
        IBulwarkKitHost? chosenHost = null;

        for (int pass = 0; pass < 2 && chosenHost == null; pass++)
        {
            bool preferPrimaryBulwark = pass == 0;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.ModNPC is not IBulwarkKitHost host || !host.IsBulwarkKitEnabled)
                    continue;

                if (preferPrimaryBulwark && n.ModNPC is not AzureBulwarkNPC)
                    continue;

                if (host.BulwarkKit.CanTriggerGuardianRoar(host.HostSkillTier))
                {
                    chosenNpc = n;
                    chosenHost = host;
                    break;
                }
            }
        }

        if (chosenNpc == null || chosenHost == null)
            return false;

        chosenHost.BulwarkKit.ActivateGuardianRoar(chosenNpc);
        SetRoarCameraFocus(chosenNpc.whoAmI);
        return true;
    }

    internal static void SetRoarCameraFocus(int npcIndex)
    {
        RoarFocusNpcIndex = npcIndex;
        AzureAmbushPackets.BroadcastState();
    }

    internal static void ClearRoarCameraFocus(int npcIndex)
    {
        if (RoarFocusNpcIndex == npcIndex)
        {
            RoarFocusNpcIndex = -1;
            AzureAmbushPackets.BroadcastState();
        }
    }

    public override void PostSetupContent() => AzurePunisherRegistry.AutoDiscoverFromMod(Mod);

    public override void Unload()
    {
        AzurePunisherRegistry.Clear();
        ResetAll();
    }

    public override void OnWorldLoad()
    {
        ResetAll();
        _cooldownTicks = AzureAmbushConfig.WorldJoinGraceTicks;
    }

    public override void OnWorldUnload() => ResetAll();

    private static void ResetAll()
    {
        State = AzureAmbushState.Inactive;
        ArenaWorldRect = Rectangle.Empty;
        PortalWorldPos = Vector2.Zero;
        TargetPlayerIndex = -1;
        RoarFocusNpcIndex = -1;
        HasBulwarkDiedInAmbush = false;
        _stateTimer = 0;
        _checkTimer = 0;
        _punishersToSpawn = 0;
        _spawnCadenceTimer = 0;
        _cameraBlend = 0f;
        _roarFocusBlend = 0f;
        _shockwaveProgress = 1f;
        _boundaryBumpFlash = 0f;
        ActivePunisherIndices.Clear();
        FallenPunishers.Clear();
        PendingSquadQueue.Clear();
    }

    public static bool TryForceStart(Player target, bool ignoreEnvironmentGuards = false)
    {
        if (IsActive || !target.active || target.dead)
            return false;

        if (!ignoreEnvironmentGuards && !PassesEnvironmentGuards(target))
            return false;

        BeginAmbush(target);
        return true;
    }

    public override void PostUpdateWorld()
    {
        if (_boundaryBumpFlash > 0f)
            _boundaryBumpFlash = Math.Max(0f, _boundaryBumpFlash - 0.08f);

        if (_shockwaveProgress < 1f)
            _shockwaveProgress = Math.Min(1f, _shockwaveProgress + 0.022f);

        // Следим за валидностью цели фокуса камеры (125% зум при Рёве Bulwark)
        bool roarValid = IsRoarFocusValid();
        if (!roarValid && RoarFocusNpcIndex != -1)
            RoarFocusNpcIndex = -1;

        _roarFocusBlend = roarValid
            ? Math.Min(1f, _roarFocusBlend + 0.06f)
            : Math.Max(0f, _roarFocusBlend - 0.055f);

        if (State == AzureAmbushState.Inactive)
        {
            _cameraBlend = Math.Max(0f, _cameraBlend - 0.08f);

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_cooldownTicks > 0)
            {
                _cooldownTicks--;
                return;
            }

            _checkTimer++;
            if (_checkTimer >= AzureAmbushConfig.TriggerCheckIntervalTicks)
            {
                _checkTimer = 0;
                TryRollRandomAmbush();
            }
            return;
        }

        _stateTimer++;

        switch (State)
        {
            case AzureAmbushState.Opening:
                _cameraBlend = Math.Min(1f, _cameraBlend + 0.055f);
                if (_stateTimer >= AzureAmbushConfig.OpeningDurationTicks)
                    TransitionToCombat();
                break;

            case AzureAmbushState.Combat:
                _cameraBlend = Math.Min(1f, _cameraBlend + 0.08f);
                UpdateCombatServer();
                break;

            case AzureAmbushState.Victory:
                _cameraBlend = Math.Max(0f, _cameraBlend - 0.045f);
                if (_stateTimer >= AzureAmbushConfig.VictoryDurationTicks)
                    FinishAmbush();
                break;

            case AzureAmbushState.Failed:
                _cameraBlend = Math.Max(0f, _cameraBlend - 0.06f);
                if (_stateTimer >= AzureAmbushConfig.FailedDurationTicks)
                    FinishAmbush();
                break;
        }
    }

    private static bool IsRoarFocusValid()
    {
        if (RoarFocusNpcIndex < 0 || RoarFocusNpcIndex >= Main.maxNPCs)
            return false;

        NPC n = Main.npc[RoarFocusNpcIndex];
        if (!n.active || n.life <= 0)
            return false;

        return n.ModNPC is IBulwarkKitHost host && host.BulwarkKit.IsGuardianRoarActive;
    }

    // =========================================================================
    // ТРИГГЕР И ПРЕДОХРАНИТЕЛИ
    // =========================================================================

    private static void TryRollRandomAmbush()
    {
        if (IsWorldBusyWithBossOrEvent())
            return;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || !p.TryGetModPlayer(out RighteousnessPlayer rp))
                continue;

            if (rp.Phase > AlignmentPhase.Apostate)
                continue;

            float chance = rp.Phase == AlignmentPhase.Anathema
                ? AzureAmbushConfig.AnathemaTriggerChancePerCheck
                : AzureAmbushConfig.ApostateTriggerChancePerCheck;

            if (Main.rand.NextFloat() > chance)
                continue;

            if (!PassesEnvironmentGuards(p))
                continue;

            BeginAmbush(p);
            return;
        }
    }

    private static bool IsWorldBusyWithBossOrEvent()
    {
        if (Main.invasionType != 0 || Main.eclipse || Main.pumpkinMoon || Main.snowMoon || Main.bloodMoon || DD2Event.Ongoing)
            return true;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active)
                continue;

            if (n.boss || (n.type >= 0 && n.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[n.type]))
                return true;
        }

        return false;
    }

    private static bool PassesEnvironmentGuards(Player player)
    {
        if (IsWorldBusyWithBossOrEvent())
            return false;

        if (player.townNPCs >= 2f || player.ZoneUnderworldHeight)
            return false;

        Rectangle candidateArena = BuildArenaRectCenteredAt(player.Center);
        return HasEnoughOpenSpace(candidateArena);
    }

    private static bool HasEnoughOpenSpace(Rectangle arenaWorld)
    {
        int leftTile = Math.Clamp(arenaWorld.Left / 16, 10, Main.maxTilesX - 10);
        int rightTile = Math.Clamp(arenaWorld.Right / 16, 10, Main.maxTilesX - 10);
        int topTile = Math.Clamp(arenaWorld.Top / 16, 10, Main.maxTilesY - 10);
        int bottomTile = Math.Clamp(arenaWorld.Bottom / 16, 10, Main.maxTilesY - 10);

        const int step = 4;
        int totalSamples = 0;
        int solidSamples = 0;

        for (int tx = leftTile; tx <= rightTile; tx += step)
        {
            for (int ty = topTile; ty <= bottomTile; ty += step)
            {
                totalSamples++;
                Tile tile = Framing.GetTileSafely(tx, ty);
                if (tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                    solidSamples++;
            }
        }

        if (totalSamples == 0)
            return false;

        return (solidSamples / (float)totalSamples) <= AzureAmbushConfig.MaxSolidTileDensity;
    }

    private static Rectangle BuildArenaRectCenteredAt(Vector2 center)
    {
        int w = AzureAmbushConfig.ArenaWidthPx;
        int h = AzureAmbushConfig.ArenaHeightPx;

        float minX = 48f * 16f;
        float maxX = (Main.maxTilesX - 48) * 16f - w;
        float minY = 48f * 16f;
        float maxY = (Main.maxTilesY - 48) * 16f - h;

        int x = (int)Math.Clamp(center.X - w * 0.5f, minX, Math.Max(minX, maxX));
        int y = (int)Math.Clamp(center.Y - h * 0.5f, minY, Math.Max(minY, maxY));

        return new Rectangle(x, y, w, h);
    }

    // =========================================================================
    // СЦЕНАРИЙ ЗАСАДЫ И ВОСКРЕШЕНИЕ ПАВШИХ
    // =========================================================================

    private static void BuildAmbushSquad(bool isAnathema)
    {
        PendingSquadQueue.Clear();
        FallenPunishers.Clear();
        HasBulwarkDiedInAmbush = false;
        RoarFocusNpcIndex = -1;

        PendingSquadQueue.Enqueue(ModContent.NPCType<AzureBulwarkNPC>());
        PendingSquadQueue.Enqueue(ModContent.NPCType<AzurePriestNPC>());
        PendingSquadQueue.Enqueue(ModContent.NPCType<AzureInquisitorNPC>());
        PendingSquadQueue.Enqueue(ModContent.NPCType<AzureFamiliarNPC>());

        if (isAnathema)
        {
            PendingSquadQueue.Enqueue(ModContent.NPCType<AzureAdjudicatorNPC>());
            PendingSquadQueue.Enqueue(ModContent.NPCType<AzureFamiliarNPC>());
        }

        _punishersToSpawn = PendingSquadQueue.Count;
    }

    private static void BeginAmbush(Player target)
    {
        State = AzureAmbushState.Opening;
        _stateTimer = 0;
        TargetPlayerIndex = target.whoAmI;
        ArenaWorldRect = BuildArenaRectCenteredAt(target.Center);
        PortalWorldPos = new Vector2(ArenaWorldRect.Center.X, ArenaWorldRect.Top + ArenaWorldRect.Height * 0.34f);

        bool isAnathema = target.TryGetModPlayer(out RighteousnessPlayer rp) && rp.Phase == AlignmentPhase.Anathema;
        BuildAmbushSquad(isAnathema);
        _spawnCadenceTimer = 0;
        ActivePunisherIndices.Clear();

        TriggerOpeningFeedback();
        BroadcastAnnouncement("An Azure Rift tears the sky open — the Righteous Inquisition has found you!", new Color(115, 226, 255));
        AzureAmbushPackets.BroadcastState();
    }

    private static void TransitionToCombat()
    {
        State = AzureAmbushState.Combat;
        _stateTimer = 0;
        _spawnCadenceTimer = 15;
        AzureAmbushPackets.BroadcastState();
    }

    private static void UpdateCombatServer()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (IsWorldBusyWithBossOrEvent())
        {
            RetreatPunishers();
            TransitionToFailed(announce: false);
            return;
        }

        if (TargetPlayerIndex < 0 || TargetPlayerIndex >= Main.maxPlayers)
        {
            TransitionToFailed(announce: false);
            return;
        }

        Player target = Main.player[TargetPlayerIndex];
        if (!target.active || target.dead)
        {
            RetreatPunishers();
            TransitionToFailed(announce: true);
            return;
        }

        if (_punishersToSpawn > 0)
        {
            _spawnCadenceTimer--;
            if (_spawnCadenceTimer <= 0)
            {
                SpawnOnePunisher(target);
                _punishersToSpawn--;
                _spawnCadenceTimer = 50;
            }
        }

        for (int i = ActivePunisherIndices.Count - 1; i >= 0; i--)
        {
            int idx = ActivePunisherIndices[i];
            if (idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active)
                ActivePunisherIndices.RemoveAt(i);
        }

        if (_punishersToSpawn <= 0 && ActivePunisherIndices.Count == 0)
            TransitionToVictory();
    }

    private static void SpawnOnePunisher(Player target)
    {
        RighteousnessPlayer rp = target.GetModPlayer<RighteousnessPlayer>();
        int npcType = PendingSquadQueue.Count > 0
            ? PendingSquadQueue.Dequeue()
            : AzurePunisherRegistry.PickPunisherNpcType(rp.Phase);

        Vector2 spawnPos = PortalWorldPos + Main.rand.NextVector2Circular(36f, 24f);
        int idx = NPC.NewNPC(new EntitySource_Misc("AzureAmbush"), (int)spawnPos.X, (int)spawnPos.Y, npcType);
        if (idx < 0 || idx >= Main.maxNPCs)
            return;

        NPC npc = Main.npc[idx];
        npc.target = target.whoAmI;
        npc.velocity = (target.Center - spawnPos).SafeNormalize(Vector2.UnitY) * 6.5f;

        float dmgMult = MathHelper.Lerp(
            AzureAmbushConfig.MinCorruptionDamageScale,
            AzureAmbushConfig.MaxCorruptionDamageScale,
            rp.CorruptionRatio
        );
        npc.damage = Math.Max(1, (int)MathF.Round(npc.damage * dmgMult));

        if (npc.ModNPC is IAzurePunisherNPC punisher)
            punisher.OnSpawnedFromAzurePortal(target, rp.CorruptionRatio);

        ActivePunisherIndices.Add(idx);

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: idx);
    }

    internal static void RecordFallenPunisher(int npcType, Vector2 worldPos, float corruptionRatio)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || State != AzureAmbushState.Combat)
            return;

        FallenPunishers.Add(new FallenPunisherRecord
        {
            NpcType = npcType,
            DeathWorldPos = worldPos,
            CorruptionRatio = corruptionRatio
        });
    }

    internal static bool TryReserveCorpseForResurrection(int priestNpcIdx, out FallenPunisherRecord? record)
    {
        record = null;
        for (int i = 0; i < FallenPunishers.Count; i++)
        {
            var r = FallenPunishers[i];
            if (r.ReservingPriestNpcIndex == -1 || r.ReservingPriestNpcIndex == priestNpcIdx)
            {
                r.ReservingPriestNpcIndex = priestNpcIdx;
                record = r;
                return true;
            }
        }
        return false;
    }

    internal static void ReleaseResurrectionReservation(int priestNpcIdx)
    {
        for (int i = 0; i < FallenPunishers.Count; i++)
        {
            if (FallenPunishers[i].ReservingPriestNpcIndex == priestNpcIdx)
                FallenPunishers[i].ReservingPriestNpcIndex = -1;
        }
    }

    internal static int CompleteResurrection(int priestNpcIdx, FallenPunisherRecord record, Player target)
    {
        FallenPunishers.Remove(record);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return -1;

        int idx = NPC.NewNPC(
            new EntitySource_Misc("AzureResurrection"),
            (int)record.DeathWorldPos.X,
            (int)record.DeathWorldPos.Y,
            record.NpcType
        );
        if (idx < 0 || idx >= Main.maxNPCs)
            return -1;

        NPC npc = Main.npc[idx];
        npc.target = target.whoAmI;
        if (npc.ModNPC is AzurePunisherNpcBase punisher)
        {
            punisher.OnSpawnedFromAzurePortal(target, record.CorruptionRatio);
            punisher.ApplyPriestBenediction(300);
        }

        npc.life = Math.Max(1, (int)(npc.lifeMax * 0.75f));
        ActivePunisherIndices.Add(idx);

        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: idx);

        return idx;
    }

    private static void RetreatPunishers()
    {
        for (int i = 0; i < ActivePunisherIndices.Count; i++)
        {
            int idx = ActivePunisherIndices[i];
            if (idx >= 0 && idx < Main.maxNPCs && Main.npc[idx].active)
            {
                Main.npc[idx].active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: idx);
            }
        }
        ActivePunisherIndices.Clear();
        FallenPunishers.Clear();
    }

    private static void TransitionToVictory()
    {
        State = AzureAmbushState.Victory;
        _stateTimer = 0;
        RoarFocusNpcIndex = -1;
        _cooldownTicks = AzureAmbushConfig.PostAmbushCooldownTicks;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead)
                continue;

            if (i == TargetPlayerIndex || ArenaWorldRect.Contains(p.Center.ToPoint()))
                p.GetModPlayer<RighteousnessPlayer>().GrantPortalSanctuaryPass();
        }

        BroadcastAnnouncement("The Punishers fall silent. The Azure Portal stabilizes — Sanctuary passage granted!", new Color(255, 226, 148));
        AzureAmbushPackets.BroadcastState();
    }

    private static void TransitionToFailed(bool announce)
    {
        State = AzureAmbushState.Failed;
        _stateTimer = 0;
        RoarFocusNpcIndex = -1;
        _cooldownTicks = AzureAmbushConfig.PostAmbushCooldownTicks;

        if (announce)
            BroadcastAnnouncement("The Azure Rift seals behind the Inquisition.", new Color(160, 195, 235));

        AzureAmbushPackets.BroadcastState();
    }

    private static void FinishAmbush()
    {
        State = AzureAmbushState.Inactive;
        _stateTimer = 0;
        TargetPlayerIndex = -1;
        RoarFocusNpcIndex = -1;
        HasBulwarkDiedInAmbush = false;
        ActivePunisherIndices.Clear();
        FallenPunishers.Clear();
        PendingSquadQueue.Clear();
        AzureAmbushPackets.BroadcastState();
    }

    private static void TriggerOpeningFeedback()
    {
        _shockwaveProgress = 0.001f;

        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f, Volume = 1.0f }, PortalWorldPos);
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.25f, Volume = 0.90f }, PortalWorldPos);
        ScreenPostProcessSystem.TriggerFisheye(PortalWorldPos, strength: -0.45f, radius: 1.0f, decay: 0.12f);
        ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(115, 226, 255), 0.30f, 2, 22, PortalWorldPos);
    }

    private static void BroadcastAnnouncement(string text, Color color)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(text, color);
        else if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), color);
    }

    // =========================================================================
    // ФИКСАЦИЯ КАМЕРЫ, ПРИВЯЗКА К BULWARK (125% ЗУМ) И ОТРИСОВКА
    // =========================================================================

    private static bool IsLocalPlayerInAmbush()
    {
        Player local = Main.LocalPlayer;
        if (local == null || !local.active)
            return false;

        return local.whoAmI == TargetPlayerIndex || (!ArenaWorldRect.IsEmpty && ArenaWorldRect.Contains(local.Center.ToPoint()));
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || !IsLocalPlayerInAmbush())
            return;

        Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);

        if (_cameraBlend > 0.001f && !ArenaWorldRect.IsEmpty)
        {
            Vector2 arenaTarget = ArenaWorldRect.Center.ToVector2() - halfScreen;
            Main.screenPosition = Vector2.Lerp(Main.screenPosition, arenaTarget, MathHelper.SmoothStep(0f, 1f, _cameraBlend));
        }

        // Во время Рёва Bulwark (или смелого Familiar) смещаем центр камеры прямо на него
        if (_roarFocusBlend > 0.001f && RoarFocusNpcIndex >= 0 && RoarFocusNpcIndex < Main.maxNPCs)
        {
            NPC focusNpc = Main.npc[RoarFocusNpcIndex];
            if (focusNpc.active)
            {
                Vector2 focusTarget = focusNpc.Center - halfScreen;
                Main.screenPosition = Vector2.Lerp(Main.screenPosition, focusTarget, MathHelper.SmoothStep(0f, 1f, _roarFocusBlend));
            }
        }
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (Main.dedServ || _roarFocusBlend <= 0.001f || !IsLocalPlayerInAmbush())
            return;

        float zoomMult = MathHelper.Lerp(1f, AzureAmbushConfig.RoarFocusZoomMultiplier, MathHelper.SmoothStep(0f, 1f, _roarFocusBlend));
        transform.Zoom *= zoomMult;
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || (!IsActive && _shockwaveProgress >= 1f))
            return;

        Player local = Main.LocalPlayer;
        if (local == null || !local.active)
            return;

        SpriteBatch sb = Main.spriteBatch;
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, transform);

        float openRatio = State switch
        {
            AzureAmbushState.Opening => Math.Clamp(_stateTimer / (float)AzureAmbushConfig.OpeningDurationTicks, 0f, 1f),
            AzureAmbushState.Combat => 1f,
            AzureAmbushState.Victory => 1f - Math.Clamp((_stateTimer - 110f) / 70f, 0f, 1f),
            AzureAmbushState.Failed => 1f - Math.Clamp(_stateTimer / (float)AzureAmbushConfig.FailedDurationTicks, 0f, 1f),
            _ => 0f
        };

        float stability = State == AzureAmbushState.Victory ? 1f : 0f;

        if (_shockwaveProgress > 0f && _shockwaveProgress < 1f)
        {
            EffectDrawing.DrawBurningShockwave(
                sb, PortalWorldPos, _shockwaveProgress,
                in EffectDrawing.AzurePortalRuptureWave,
                opacity: 0.90f,
                transformMatrix: transform
            );
        }

        if (openRatio > 0.005f)
        {
            EffectDrawing.DrawAzureSanctuaryPortal(sb, PortalWorldPos, openRatio, stability, transform);
            EffectDrawing.DrawAzureArenaBounds(sb, ArenaWorldRect, local.Center, openRatio, _boundaryBumpFlash);
        }

        // Связывающий луч щита между Bulwark и Priest во время Рёва
        if (TryGetActiveGuardianRoarHost(out NPC? roarHost, out BulwarkKitModule? kit) && roarHost != null && kit != null)
        {
            int priestType = ModContent.NPCType<AzurePriestNPC>();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (n.active && n.type == priestType)
                {
                    EffectDrawing.DrawGuardianRoarLink(sb, roarHost.Center, n.Center, kit.GuardianRoarShieldRatio);
                }
            }
        }

        sb.End();
    }

    // =========================================================================
    // СЕТЕВАЯ СИНХРОНИЗАЦИЯ
    // =========================================================================

    internal static void ApplyNetworkState(AzureAmbushState state, int timer, int targetIdx, int roarFocusIdx, Rectangle arena, Vector2 portal)
    {
        bool justOpened = State == AzureAmbushState.Inactive && state == AzureAmbushState.Opening;
        State = state;
        _stateTimer = timer;
        TargetPlayerIndex = targetIdx;
        RoarFocusNpcIndex = roarFocusIdx;
        ArenaWorldRect = arena;
        PortalWorldPos = portal;

        if (justOpened)
            TriggerOpeningFeedback();
    }

    internal static void WriteState(BinaryWriter writer)
    {
        writer.Write((byte)State);
        writer.Write(_stateTimer);
        writer.Write((sbyte)TargetPlayerIndex);
        writer.Write((short)RoarFocusNpcIndex);
        writer.Write(ArenaWorldRect.X);
        writer.Write(ArenaWorldRect.Y);
        writer.Write(ArenaWorldRect.Width);
        writer.Write(ArenaWorldRect.Height);
        writer.WriteVector2(PortalWorldPos);
    }
}

internal static class AzureAmbushPackets
{
    internal static void BroadcastState()
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        ModPacket packet = ModContent.GetInstance<global::helluvia01.helluvia01>().GetPacket();
        packet.Write((byte)ModPacketType.AzureAmbush);
        AzureAmbushSystem.WriteState(packet);
        packet.Send();
    }

    internal static void Receive(BinaryReader reader)
    {
        AzureAmbushState state = (AzureAmbushState)reader.ReadByte();
        int timer = reader.ReadInt32();
        int targetIdx = reader.ReadSByte();
        int roarFocusIdx = reader.ReadInt16();
        Rectangle arena = new(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        Vector2 portal = reader.ReadVector2();

        if (Main.netMode == NetmodeID.MultiplayerClient)
            AzureAmbushSystem.ApplyNetworkState(state, timer, targetIdx, roarFocusIdx, arena, portal);
    }
}
