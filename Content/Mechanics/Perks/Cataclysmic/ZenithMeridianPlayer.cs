#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class ZenithMeridianPlayer : ModPlayer
{
    public enum MeridianState
    {
        Cooldown = 0,
        Telegraph = 1,
        Active = 2
    }

    private readonly struct DamageSample
    {
        public readonly uint Tick;
        public readonly int Damage;

        public DamageSample(uint tick, int damage)
        {
            Tick = tick;
            Damage = damage;
        }
    }

    private readonly List<DamageSample> _recentHits = new(128);
    private bool _isDealingBeamDamage;

    public int MeridianStacks =>
        Player.TryGetModPlayer(out PerkPlayer pp) ? pp.GetStacks(nameof(ZenithMeridianPerk)) : 0;

    public bool HasZenithMeridianPerk => MeridianStacks > 0;
    public bool HasHorizontalBeam => MeridianStacks >= 2;

    public MeridianState State { get; private set; } = MeridianState.Cooldown;
    public int StateTimer { get; private set; }
    public int CombatTicks { get; private set; }

    public float BeamWorldX { get; private set; }
    public float BeamFocusWorldY { get; private set; }
    public float BeamGroundWorldY { get; private set; }
    public float LastBeamWorldX { get; private set; }
    public float LastBeamFocusWorldY { get; private set; }

    public float TelegraphProgress
    {
        get
        {
            if (State != MeridianState.Telegraph)
                return 0f;

            int dur = Math.Max(1, ZenithMeridianPerk.DefaultProfile.TelegraphTicks);
            return MathHelper.Clamp(StateTimer / (float)dur, 0f, 1f);
        }
    }

    public float ActiveProgress
    {
        get
        {
            if (State != MeridianState.Active)
                return 0f;

            int dur = Math.Max(1, ZenithMeridianPerk.DefaultProfile.ActiveDurationTicks);
            return MathHelper.Clamp(StateTimer / (float)dur, 0f, 1f);
        }
    }

    public float ActiveEnvelope
    {
        get
        {
            if (State != MeridianState.Active)
                return 0f;

            float t = ActiveProgress;
            float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.12f, 0f, 1f));
            float fadeOut = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.84f) / 0.16f, 0f, 1f));
            return fadeIn * fadeOut;
        }
    }

    /// <summary>
    /// Точка контакта вертикального луча с поверхностью тайлов под курсором.
    /// </summary>
    public Vector2 ImpactWorldPos => new(BeamWorldX, BeamGroundWorldY);

    /// <summary>
    /// Точка пересечения вертикального и горизонтального лучей (на уровне курсора).
    /// </summary>
    public Vector2 CrossIntersectionWorldPos => new(BeamWorldX, BeamFocusWorldY);

    public override void OnEnterWorld()
    {
        ResetState();
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        ResetState();
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (HasZenithMeridianPerk && !Player.dead)
            RefreshCombat();
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!HasZenithMeridianPerk || _isDealingBeamDamage || target.friendly || target.lifeMax <= 5)
            return;

        RefreshCombat();
        RecordWeaponDamage(damageDone);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!HasZenithMeridianPerk || _isDealingBeamDamage || target.friendly || target.lifeMax <= 5)
            return;

        RefreshCombat();
        RecordWeaponDamage(damageDone);
    }

    public override void PostUpdate()
    {
        PruneOldDamageSamples();

        if (!HasZenithMeridianPerk || Player.dead || !Player.active)
        {
            ResetState();
            return;
        }

        ZenithMeridianProfile profile = ZenithMeridianPerk.DefaultProfile;

        if (IsAnyBossActive())
            CombatTicks = Math.Max(CombatTicks, 90);
        else if (CombatTicks > 0)
            CombatTicks--;

        bool inCombat = CombatTicks > 0;

        switch (State)
        {
            case MeridianState.Cooldown:
            {
                if (!inCombat)
                {
                    StateTimer = Math.Min(StateTimer, profile.CooldownTicks - 30);
                    return;
                }

                StateTimer++;
                if (StateTimer >= profile.CooldownTicks)
                    StartTelegraph();
                break;
            }

            case MeridianState.Telegraph:
            {
                StateTimer++;
                UpdateBeamTracking(lerpX: 0.24f, lerpY: 0.24f);
                BeamGroundWorldY = ResolveGroundWorldY(BeamWorldX, BeamFocusWorldY, profile.MaxGroundSearchPx);

                if (StateTimer >= profile.TelegraphTicks)
                    ActivateBeam();
                break;
            }

            case MeridianState.Active:
            {
                StateTimer++;
                LastBeamWorldX = BeamWorldX;
                LastBeamFocusWorldY = BeamFocusWorldY;
                UpdateBeamTracking(lerpX: profile.TrackingLerp, lerpY: profile.TrackingLerp);
                BeamGroundWorldY = ResolveGroundWorldY(BeamWorldX, BeamFocusWorldY, profile.MaxGroundSearchPx);

                if (StateTimer % profile.HitIntervalTicks == 0)
                    ApplyBeamTickEffects(profile);

                if (!Main.dedServ && Player.whoAmI == Main.myPlayer &&
                    StateTimer % profile.ScorchCrackIntervalTicks == 0)
                {
                    ScreenPostProcessSystem.AddScorchCrack(ImpactWorldPos, scale: 1.25f, lifeTicks: 240);
                }

                SubmitLocalImpactWarp();

                if (StateTimer >= profile.ActiveDurationTicks)
                {
                    State = MeridianState.Cooldown;
                    StateTimer = 0;
                }
                break;
            }
        }
    }

    private void StartTelegraph()
    {
        State = MeridianState.Telegraph;
        StateTimer = 0;

        Vector2 initialTarget = Player.whoAmI == Main.myPlayer && !Main.dedServ
            ? Main.MouseWorld
            : Player.MountedCenter + new Vector2(Player.direction * 140f, 0f);

        BeamWorldX = initialTarget.X;
        BeamFocusWorldY = initialTarget.Y;
        LastBeamWorldX = BeamWorldX;
        LastBeamFocusWorldY = BeamFocusWorldY;
        BeamGroundWorldY = ResolveGroundWorldY(BeamWorldX, BeamFocusWorldY, ZenithMeridianPerk.DefaultProfile.MaxGroundSearchPx);

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.65f, Pitch = 0.45f }, ImpactWorldPos);
    }

    private void ActivateBeam()
    {
        State = MeridianState.Active;
        StateTimer = 0;
        BeamGroundWorldY = ResolveGroundWorldY(BeamWorldX, BeamFocusWorldY, ZenithMeridianPerk.DefaultProfile.MaxGroundSearchPx);

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.92f, Pitch = HasHorizontalBeam ? -0.22f : -0.15f }, ImpactWorldPos);
            SoundEngine.PlaySound(SoundID.DD2_ExplosiveTrapExplode with { Volume = 0.68f, Pitch = 0.25f }, ImpactWorldPos);

            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                ImpactWorldPos,
                Vector2.UnitY,
                strength: HasHorizontalBeam ? 9.5f : 8.5f,
                vibrationCyclesPerSecond: 16f,
                frames: 15
            ));

            ScreenPostProcessSystem.TriggerFisheye(
                worldCenter: HasHorizontalBeam ? CrossIntersectionWorldPos : ImpactWorldPos,
                strength: HasHorizontalBeam ? 0.34f : 0.30f,
                radius: 0.52f,
                decay: 0.16f
            );

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: ImpactWorldPos,
                count: HasHorizontalBeam ? 26 : 20,
                minSpeed: 11f,
                maxSpeed: 24f,
                glowColor: new Color(255, 130, 32),
                coreColor: new Color(255, 245, 215),
                drag: 0.86f,
                minLife: 16,
                maxLife: 26,
                lengthScale: 1.05f
            );
        }
    }

    private void UpdateBeamTracking(float lerpX, float lerpY)
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        Vector2 mouseWorld = Main.MouseWorld;
        BeamWorldX = MathHelper.Lerp(BeamWorldX, mouseWorld.X, lerpX);
        BeamFocusWorldY = MathHelper.Lerp(BeamFocusWorldY, mouseWorld.Y, lerpY);
    }

    private static float ResolveGroundWorldY(float worldX, float cursorWorldY, float maxSearchPx)
    {
        int tileX = Math.Clamp((int)(worldX / 16f), 5, Main.maxTilesX - 6);
        int startTileY = Math.Clamp((int)(cursorWorldY / 16f), 5, Main.maxTilesY - 6);
        int maxSteps = Math.Max(8, (int)(maxSearchPx / 16f));
        int endTileY = Math.Min(Main.maxTilesY - 6, startTileY + maxSteps);

        for (int y = startTileY; y <= endTileY; y++)
        {
            Tile tile = Main.tile[tileX, y];
            if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                return y * 16f;
        }

        return Math.Max(cursorWorldY + 240f, Main.screenPosition.Y + Main.screenHeight + 120f);
    }

    private void ApplyBeamTickEffects(ZenithMeridianProfile profile)
    {
        bool hasHoriz = HasHorizontalBeam;

        float vertHalfW = profile.BeamHalfWidthPx;
        float vertTopY = Math.Min(BeamFocusWorldY, Main.screenPosition.Y - 240f) - ZenithMeridianPerk.DefaultVisualProfile.MinPillarHeightPx;
        float vertBottomY = BeamGroundWorldY + 12f;

        float horizHalfH = profile.HorizontalBeamHalfHeightPx;
        float horizLeftX = Math.Min(Player.MountedCenter.X, Main.screenPosition.X) - 1600f;
        float horizRightX = Math.Max(Player.MountedCenter.X, Main.screenPosition.X + Main.screenWidth) + 1600f;

        // 1. Урон врагам: вертикальный столб + горизонтальный луч (на 2-м уровне)
        if (Player.whoAmI == Main.myPlayer)
        {
            int baseTickDamage = ComputeBeamTickDamage(profile);
            if (baseTickDamage > 0)
            {
                _isDealingBeamDamage = true;
                try
                {
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal || npc.lifeMax <= 5)
                            continue;

                        Rectangle hb = npc.Hitbox;

                        bool hitVert =
                            hb.Right >= BeamWorldX - vertHalfW &&
                            hb.Left <= BeamWorldX + vertHalfW &&
                            hb.Bottom >= vertTopY &&
                            hb.Top <= vertBottomY;

                        bool hitHoriz = hasHoriz &&
                            hb.Bottom >= BeamFocusWorldY - horizHalfH &&
                            hb.Top <= BeamFocusWorldY + horizHalfH &&
                            hb.Right >= horizLeftX &&
                            hb.Left <= horizRightX;

                        if (!hitVert && !hitHoriz)
                            continue;

                        int finalDamage = (hitVert && hitHoriz)
                            ? (int)MathF.Round(baseTickDamage * profile.CrossIntersectionDamageMult)
                            : baseTickDamage;

                        NPC.HitInfo hitInfo = new()
                        {
                            Damage = finalDamage,
                            Knockback = 0f,
                            HitDirection = 0,
                            Crit = false,
                            DamageType = DamageClass.Default
                        };

                        npc.StrikeNPC(hitInfo);
                        if (Main.netMode != NetmodeID.SinglePlayer)
                            NetMessage.SendStrikeNPC(npc, hitInfo);
                    }
                }
                finally
                {
                    _isDealingBeamDamage = false;
                }
            }
        }

        // 2. Плата игрока: 12% Max Life в секунду при касании любого из лучей (без выдачи i-frames)
        Rectangle playerHb = Player.Hitbox;
        bool playerInVert =
            playerHb.Right >= BeamWorldX - vertHalfW &&
            playerHb.Left <= BeamWorldX + vertHalfW &&
            playerHb.Bottom >= vertTopY &&
            playerHb.Top <= vertBottomY;

        bool playerInHoriz = hasHoriz &&
            playerHb.Bottom >= BeamFocusWorldY - horizHalfH &&
            playerHb.Top <= BeamFocusWorldY + horizHalfH &&
            playerHb.Right >= horizLeftX &&
            playerHb.Left <= horizRightX;

        if (Player.whoAmI == Main.myPlayer && (playerInVert || playerInHoriz))
            ApplySelfBurnTick(profile);
    }

    private void ApplySelfBurnTick(ZenithMeridianProfile profile)
    {
        float ticksPerSecond = 60f / Math.Max(1, profile.HitIntervalTicks);
        float burnRate = PerkStatPipeline.ResolveDownside(Player, nameof(ZenithMeridianPerk), "BeamBurn", profile.PlayerSelfBurnMaxHpPerSecond);
        if (burnRate <= 0f)
            return;

        int burnDamage = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * burnRate / ticksPerSecond));

        if (Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            CombatText.NewText(
                Player.Hitbox,
                new Color(255, 92, 42),
                burnDamage,
                dramatic: false,
                dot: true
            );

            SoundEngine.PlaySound(SoundID.Item20 with { Volume = 0.42f, Pitch = 0.35f }, Player.Center);

            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(255, 95, 36),
                peakAlpha: 0.18f,
                fadeInTicks: 1,
                fadeOutTicks: 10,
                worldCenter: Player.MountedCenter
            );

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Player.MountedCenter,
                count: 5,
                minSpeed: 6f,
                maxSpeed: 13f,
                glowColor: new Color(255, 110, 28),
                coreColor: new Color(255, 235, 195),
                drag: 0.85f,
                minLife: 10,
                maxLife: 16,
                lengthScale: 0.65f
            );
        }

        if (Player.statLife > burnDamage)
        {
            Player.statLife -= burnDamage;
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.PlayerLifeMana, number: Player.whoAmI);
        }
        else
        {
            Player.statLife = 1;
            Player.KillMe(
                PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{Player.name} was cleaved by their own Zenith Meridian.")),
                burnDamage * 10.0,
                0
            );
        }
    }

    private int ComputeBeamTickDamage(ZenithMeridianProfile profile)
    {
        long totalWindowDamage = 0;
        for (int i = 0; i < _recentHits.Count; i++)
            totalWindowDamage += _recentHits[i].Damage;

        float windowSeconds = Math.Max(0.25f, profile.DpsWindowTicks / 60f);
        float dps = totalWindowDamage / windowSeconds;

        float ticksPerSecond = 60f / Math.Max(1, profile.HitIntervalTicks);
        float rawTickDamage = (dps * profile.DpsMultiplierPerSecond) / ticksPerSecond;

        int weaponBase = Math.Max(20, Player.GetWeaponDamage(Player.HeldItem));
        float minTick = Math.Max(profile.MinimumBaseTickDamage, weaponBase * 0.45f);
        float maxTick = Math.Max(minTick, weaponBase * profile.MaxTickDamageWeaponMult);

        return (int)MathF.Round(Math.Clamp(rawTickDamage, minTick, maxTick));
    }

    private void RecordWeaponDamage(int damageDone)
    {
        if (damageDone <= 0)
            return;

        _recentHits.Add(new DamageSample(Main.GameUpdateCount, damageDone));
        if (_recentHits.Count > 256)
            _recentHits.RemoveAt(0);
    }

    private void PruneOldDamageSamples()
    {
        if (_recentHits.Count == 0)
            return;

        uint maxAge = (uint)ZenithMeridianPerk.DefaultProfile.DpsWindowTicks;
        uint now = Main.GameUpdateCount;

        int removeCount = 0;
        while (removeCount < _recentHits.Count && now - _recentHits[removeCount].Tick > maxAge)
            removeCount++;

        if (removeCount > 0)
            _recentHits.RemoveRange(0, removeCount);
    }

    private void SubmitLocalImpactWarp()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        float env = ActiveEnvelope;
        if (env <= 0.01f)
            return;

        ZenithMeridianVisualProfile visual = ZenithMeridianPerk.DefaultVisualProfile;
        float screenH = Math.Max(360f, Main.screenHeight);
        float uvRadius = MathHelper.Clamp(visual.ImpactWarpRadiusPx / screenH, 0.05f, 0.48f);

        Vector2 warpCenter = HasHorizontalBeam
            ? Vector2.Lerp(ImpactWorldPos, CrossIntersectionWorldPos, 0.5f)
            : ImpactWorldPos;

        ScreenPostProcessSystem.RequestFocusWarp(
            worldCenter: warpCenter,
            strength: visual.ImpactFocusWarpStrength * env,
            powerScale: 0.22f,
            maxRadius: uvRadius,
            chroma: 0.0028f * env,
            rise: 0.35f,
            fall: 0.22f
        );
    }

    public void RefreshCombat()
    {
        CombatTicks = Math.Max(CombatTicks, ZenithMeridianPerk.DefaultProfile.CombatTimeoutTicks);
    }

    private void ResetState()
    {
        State = MeridianState.Cooldown;
        StateTimer = 0;
        CombatTicks = 0;
        _recentHits.Clear();
        _isDealingBeamDamage = false;
    }

    private static bool IsAnyBossActive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && (npc.boss || npc.type == NPCID.EaterofWorldsHead))
                return true;
        }

        return false;
    }
}