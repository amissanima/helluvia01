#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    internal const int RhythmTicks = 900; // 15.0 с — Акт 1
    internal const int SqueezeTicks = 66; // 1.1 с — кинематографичный слом арены -> Акт 2
    internal const int TunnelStart = RhythmTicks + SqueezeTicks; // 966
    private const int TunnelMaxTicks = 1800; // 30 с максимум на оба забега (страховка)
    private const int DockWhite = 60000;

    internal const float TunnelHeightPx = 222f;
    internal const float TunnelFloorRaisePx = 32f;
    internal const float Lap2NarrowPerSidePx = 16f;
    internal const float SpikeVisualHeight = 36f;
    internal const float SpikeHitDepth = 26f;

    private const int Act1LeadInTicks = 18;
    private const int Act1WindupTicks = 50;
    internal const int Act1RushTicks = 12;
    private const int Act1HitTick = 5;
    private const int Act1CycleTicks = Act1WindupTicks + Act1RushTicks; // 62 тика (~1.03 с)
    private const int Act1FogAlertLeadTicks = 38;
    private const int RhythmCueLeadTicks = 24;

    private const int ObstacleStartTick = 22;
    private const int ObstacleIntervalTicks = 64;
    private const int ObstacleTravelTicks = 235;
    private const int ObstacleStopMarginTicks = 110;
    private const int LasersPerPhrase = 3;
    private const int PhraseBreatherTicks = 18;

    private static readonly byte[,] Act1Phrases =
    {
        { 3, 2, 0 },
        { 1, 3, 2 },
        { 4, 5, 2 },
        { 6, 8, 7 }
    };

    internal const int Act2RushTicks = 10;
    private const int Act2HitTick = 5;
    private static readonly int[] Act2PauseSchedule =
    [
        52, 44, 36, 29, 23, 18, 14, 10, 8, 7, 6
    ];

    private int subject = -1;
    internal int ArenaTick => Age - 1;
    internal int ArenaOwner => subject;
    internal ushort ArenaSequence => _fieldSequence;
    internal bool WhiteFieldActive => SlotIndex == 2 && _fieldAnchored && Age > 0 && Age < DockWhite;
    internal bool WhiteTunnelActive => WhiteFieldActive && ArenaTick >= TunnelStart;
    internal bool WhiteHolding => WhiteFieldActive;
    internal bool WhiteSpectacleVisible => WhiteFieldActive;
    internal bool WhiteGuidesVisible => WhiteFieldActive;
    internal int ArenaBoss => BossIndex;

    internal float WhiteSkyPresence => !WhiteFieldActive
        ? 0f
        : MathHelper.SmoothStep(0f, 1f, Math.Clamp(ArenaTick / 16f, 0f, 1f));

    internal float WhiteGatherProgress => !WhiteFieldActive
        ? 0f
        : (ArenaTick >= TunnelStart ? Act2Heat01 : MathHelper.Lerp(0.05f, 0.25f, Math.Clamp(ArenaTick / (float)RhythmTicks, 0f, 1f)));

    internal Vector2 ReturnPoint => _from;
    internal float BaseFloor => _fracture.Y;
    internal float Floor =>
        MathHelper.Lerp(BaseFloor, BaseFloor - TunnelFloorRaisePx, Compression) - _lapNarrowPx;
    internal float Left => _fracture.X - _to.X * 0.5f;
    internal float Span => _to.X;
    internal float ViewHeight => _to.Y;

    internal float SideFogWidth => Span * 0.145f;
    internal float InnerLeft => Left + SideFogWidth;
    internal float InnerRight => Left + Span - SideFogWidth;

    internal float TunnelLength => Math.Clamp(Span * 2.95f, 2750f, 4100f);

    internal float Compression => MathHelper.SmoothStep(0f, 1f,
        Math.Clamp((ArenaTick - RhythmTicks) / (float)Math.Max(1, SqueezeTicks - 14), 0f, 1f));

    internal float Stage1Height => Math.Clamp(ViewHeight - 108f, 440f, 650f);
    internal float Ceiling(Player p) =>
        MathHelper.Lerp(BaseFloor - Stage1Height, BaseFloor - TunnelFloorRaisePx - TunnelHeightPx, Compression) + _lapNarrowPx;
    internal float TunnelMidY => BaseFloor - TunnelFloorRaisePx - TunnelHeightPx * 0.5f;
    internal float SpikeGrow => MathHelper.SmoothStep(0f, 1f,
        Math.Clamp((ArenaTick - (RhythmTicks + 24)) / (float)(SqueezeTicks - 24), 0f, 1f));
    internal bool SpikesArmed => WhiteFieldActive && ArenaTick >= TunnelStart + 8;

    internal float LeftSpawnX => Left + 88f;
    internal float RightGateX => LeftSpawnX + TunnelLength;
    internal Vector2 RightGatePos => new(RightGateX, TunnelMidY);
    internal Vector2 LeftSpawnGatePos => new(LeftSpawnX, TunnelMidY);

    internal bool IsReverseLap => _tunnelLap >= 1;
    internal Vector2 Gate(Player p) => IsReverseLap ? LeftSpawnGatePos : RightGatePos;
    internal float Right(Player p) => ArenaTick < TunnelStart ? InnerRight : RightGateX + 96f;
    internal float PlayableLeft => ArenaTick < TunnelStart ? InnerLeft : Left;

    internal Vector2 CameraCenter(Player p)
    {
        float camX = ArenaTick < TunnelStart
            ? _fracture.X
            : Math.Clamp(p.Center.X + _cameraLeadX, Left + Span * 0.5f, Right(p) - Span * 0.5f);
        float stage1CamY = BaseFloor - Stage1Height * 0.5f;
        float camY = MathHelper.Lerp(stage1CamY, TunnelMidY, Compression);
        return new Vector2(camX, camY);
    }

    internal float TunnelProgress(Player p) => IsReverseLap
        ? Math.Clamp((RightGateX - p.Center.X) / Math.Max(1f, TunnelLength), 0f, 1f)
        : Math.Clamp((p.Center.X - LeftSpawnX) / Math.Max(1f, TunnelLength), 0f, 1f);

    internal float Act2Heat01
    {
        get
        {
            if (!WhiteFieldActive || ArenaTick < TunnelStart)
                return 0f;
            var (_, _, _, _, beatId) = Beat();
            int act2Idx = Math.Max(0, beatId - 100);
            float paceHeat = Math.Clamp(act2Idx / (float)(Act2PauseSchedule.Length - 1), 0f, 1f);
            return IsReverseLap ? Math.Max(0.82f, Math.Clamp(paceHeat + 0.25f, 0f, 1f)) : paceHeat * 0.88f;
        }
    }

    internal bool IsMinaHiddenInAbyss
    {
        get
        {
            if (!WhiteFieldActive)
                return false;
            var (dir, phase, _, _, _) = Beat();
            if (dir == 0)
                return true;
            return phase < 0;
        }
    }

    private struct IvoryScarEntry
    {
        public Vector2 Start;
        public Vector2 End;
        public int Age;
        public int MaxAge;
        public bool Vertical;
    }

    private readonly IvoryScarEntry[] _ivoryScars = new IvoryScarEntry[10];
    private int _ivoryScarCount;
    private int _ivoryWaveAge = -1;
    private int _ivoryWaveStyle;
    private Vector2 _ivoryWaveOrigin;

    private int _tunnelLap;
    private float _lapNarrowPx;
    private int _fakeGateCollapseAge = -1;
    private float _cameraLeadX;
    private bool _shatterPlayed;
    private bool _lockSlamPlayed;

    internal Vector2 PreviousMina;
    private Vector2 _dashOriginWorld;
    private Vector2 _act1CrossPt;
    private float _act1LaneY;
    private float _act2DashX;
    private int _lastHitBeat = -1;
    private int _lastRhythmCueBeat = -1;
    private int _lastGrazedObstacle = -1;
    private int _laserHitCooldown;

    private void ResetWhiteRuntimeState(bool startInTunnel)
    {
        _ivoryScarCount = 0;
        _ivoryWaveAge = -1;
        _lastHitBeat = -1;
        _lastRhythmCueBeat = -1;
        _lastGrazedObstacle = -1;
        _laserHitCooldown = 0;
        _tunnelLap = 0;
        _lapNarrowPx = 0f;
        _fakeGateCollapseAge = -1;
        _cameraLeadX = Span * 0.16f;
        _act1LaneY = BaseFloor - Stage1Height * 0.5f;
        _shatterPlayed = startInTunnel;
        _lockSlamPlayed = startInTunnel;
    }

    internal void DebugStartWhite(string key, Player player)
    {
        subject = player.whoAmI;
        Projectile.Center = player.Center - new Vector2(0, 180);
        SetStage(player);
        bool inTunnel = key == "verdict";
        ResetWhiteRuntimeState(inTunnel);
        Projectile.ai[2] = inTunnel ? TunnelStart : key == "prism" ? RhythmTicks : 0;
        Projectile.netUpdate = true;
    }

    internal void FinishArena()
    {
        if (!WhiteFieldActive || Main.netMode == NetmodeID.MultiplayerClient) return;
        if ((uint)BossIndex < Main.maxNPCs && Main.npc[BossIndex].ModNPC is MinaTheWitchBoss boss)
        {
            boss.NPC.hide = false;
            boss.NPC.ShowNameOnHover = true;
            boss.NPC.Center = ReturnPoint + new Vector2(320f, -140f);
            boss.NPC.velocity = Vector2.Zero;
            boss.NPC.rotation = 0f;
            boss.SetAnimState(MinaTheWitchBoss.MinaAnimState.Hover, forceRestart: true);
            boss.NPC.netUpdate = true;
        }
        Projectile.ai[2] = DockWhite;
        Projectile.netUpdate = true;
    }

    private void TriggerIvoryWave(Vector2 origin, int style)
    {
        _ivoryWaveOrigin = origin;
        _ivoryWaveStyle = style;
        _ivoryWaveAge = 0;
    }

    private void RecordIvoryScar(Vector2 start, Vector2 end, bool vertical)
    {
        if (Main.dedServ) return;
        var entry = new IvoryScarEntry
        {
            Start = start,
            End = end,
            Age = 0,
            MaxAge = vertical ? 38 : 34,
            Vertical = vertical
        };
        if (_ivoryScarCount < _ivoryScars.Length)
            _ivoryScars[_ivoryScarCount++] = entry;
        else
        {
            for (int i = 1; i < _ivoryScars.Length; i++)
                _ivoryScars[i - 1] = _ivoryScars[i];
            _ivoryScars[^1] = entry;
        }
    }

    private void TickIvoryVfx()
    {
        if (_laserHitCooldown > 0)
            _laserHitCooldown--;

        if (_ivoryWaveAge >= 0)
        {
            _ivoryWaveAge++;
            if (_ivoryWaveAge >= 42)
                _ivoryWaveAge = -1;
        }

        if (_fakeGateCollapseAge >= 0)
        {
            _fakeGateCollapseAge++;
            if (_fakeGateCollapseAge >= 38)
                _fakeGateCollapseAge = -1;
        }

        float targetNarrow = IsReverseLap ? Lap2NarrowPerSidePx : 0f;
        _lapNarrowPx = MathHelper.Lerp(_lapNarrowPx, targetNarrow, 0.16f);
        if (MathF.Abs(_lapNarrowPx - targetNarrow) < 0.1f)
            _lapNarrowPx = targetNarrow;

        float targetLead = IsReverseLap ? -Span * 0.16f : Span * 0.16f;
        _cameraLeadX = MathHelper.Lerp(_cameraLeadX, targetLead, 0.085f);

        for (int i = _ivoryScarCount - 1; i >= 0; i--)
        {
            _ivoryScars[i].Age++;
            if (_ivoryScars[i].Age >= _ivoryScars[i].MaxAge)
            {
                for (int j = i + 1; j < _ivoryScarCount; j++)
                    _ivoryScars[j - 1] = _ivoryScars[j];
                _ivoryScarCount--;
            }
        }
    }

    private void TriggerFakeGateCollapse(Player actor)
    {
        _tunnelLap = 1;
        _fakeGateCollapseAge = 0;

        if (!Main.dedServ)
        {
            Vector2 fakePos = RightGatePos;
            Vector2 realPos = LeftSpawnGatePos;
            TriggerIvoryWave(fakePos, style: 2);

            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = -0.15f }, fakePos);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.0f, Pitch = -0.20f }, fakePos);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.95f, Pitch = 0.15f }, fakePos);
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.90f, Pitch = -0.30f }, actor.Center);

            ScreenPostProcessSystem.TriggerPixelSort(fakePos, 1.15f, MathHelper.Pi, 0.10f, 0.34f, 0.16f);
            ScreenPostProcessSystem.TriggerFisheye(fakePos, -0.46f, 1.22f, 0.14f);
            ScreenPostProcessSystem.TriggerEdgeDepth(actor.Center, 1.10f, 1.24f, 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 32, 72), 0.34f, 1, 18, fakePos);

            EffectDrawing.SpawnHoleCollapseLasers(fakePos, 20, 120f, 440f);
            EffectDrawing.SpawnParallaxNeedleWave(fakePos, 48, 12f, 46f,
                new Color(255, 28, 68), new Color(255, 224, 142), drag: 0.90f, minLife: 16, maxLife: 32, lengthScale: 1.55f);

            EffectDrawing.SpawnParallaxNeedleWave(realPos, 32, 10f, 34f,
                new Color(255, 214, 112), Color.White, drag: 0.90f, minLife: 16, maxLife: 32, lengthScale: 1.40f);

            CombatText.NewText(actor.Hitbox, new Color(255, 58, 92), "NOT YET!", dramatic: true);
        }
    }

    private void TickWhite(MinaTheWitchBoss boss, Vector2 orbit)
    {
        TickIvoryVfx();

        if (Age <= 0 && !PrepareWardLaunch(boss, orbit)) return;
        Projectile.ai[2]++;
        if (Age == 1 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            subject = boss.NPC.target;
            if ((uint)subject >= Main.maxPlayers) { Projectile.ai[2] = 0; return; }
            SetStage(Main.player[subject]);
            ResetWhiteRuntimeState(startInTunnel: false);
            Projectile.netUpdate = true;
        }
        if (!_fieldAnchored) return;
        if (Age < DockWhite && ((uint)subject >= Main.maxPlayers || !Main.player[subject].active || Main.player[subject].dead))
        {
            if (Main.netMode == NetmodeID.MultiplayerClient) return;
            boss.NPC.hide = false;
            boss.NPC.ShowNameOnHover = true;
            Projectile.ai[2] = DockWhite;
            Projectile.netUpdate = true;
        }
        if (Age < DockWhite)
        {
            boss.OpenIvorySky(Projectile.whoAmI);
            Player actor = Main.player[subject];
            if (_to.X <= 0f)
            {
                if (Main.netMode != NetmodeID.MultiplayerClient) Projectile.ai[2] = DockWhite;
                return;
            }

            if (ArenaTick < RhythmTicks && !Main.dedServ)
            {
                float act1P = Math.Clamp(ArenaTick / (float)RhythmTicks, 0f, 1f);

                float flickerRamp = MathHelper.Lerp(0.14f, 0.94f, MathF.Pow(act1P, 1.55f));
                float flickerFreq = MathHelper.Lerp(5.5f, 15.5f, act1P);
                float flickerExposure = MathHelper.Lerp(0.15f, 0.38f, act1P);
                Color flickerTint = Color.Lerp(new Color(205, 232, 255), new Color(255, 244, 248), act1P * 0.65f);
                ScreenPostProcessSystem.RequestScreenFlicker(
                    intensity: flickerRamp,
                    frequencyHz: flickerFreq,
                    exposureBoost: flickerExposure,
                    vignetteBias: 0.35f,
                    tint: flickerTint
                );

                if (ArenaTick == 310 || ArenaTick == 680)
                {
                    ScreenPostProcessSystem.TriggerBwFlicker(durationTicks: 11, threshold: 0.14f, contrast: 22f);
                    SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.58f, Pitch = ArenaTick == 680 ? 0.42f : 0.22f }, actor.Center);
                }

                if (act1P > 0.52f)
                {
                    float stretchT = MathHelper.SmoothStep(0f, 1f, (act1P - 0.52f) / 0.48f);
                    float edgeStrength = MathHelper.Lerp(0.10f, 1.52f, stretchT * stretchT);
                    float edgeRadius = MathHelper.Lerp(1.26f, 0.84f, stretchT);
                    ScreenPostProcessSystem.TriggerEdgeDepth(actor.Center, strength: edgeStrength, radius: edgeRadius, decay: 0.18f);
                }
            }

            if (ArenaTick >= RhythmTicks && !_shatterPlayed && !Main.dedServ)
            {
                _shatterPlayed = true;
                TriggerIvoryWave(actor.Center, style: 0);
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = 0.05f }, actor.Center);
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.95f, Pitch = 0.28f }, actor.Center);
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.85f, Pitch = -0.15f }, actor.Center);
                ScreenPostProcessSystem.TriggerPixelSort(actor.Center, 1.05f, 0f, 0.12f, 0.30f, 0.18f);
                ScreenPostProcessSystem.TriggerFisheye(actor.Center, -0.42f, 1.18f, 0.14f);
                ScreenPostProcessSystem.TriggerEdgeDepth(actor.Center, 0.95f, 1.24f, 0.14f);
                ScreenPostProcessSystem.RequestFocusWarp(actor.Center, 0.90f, powerScale: 0.24f, maxRadius: 0.30f, chroma: 0.005f);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(176, 232, 255), 0.30f, 1, 16, actor.Center);
                EffectDrawing.SpawnHoleCollapseLasers(actor.Center, 16, 140f, 460f);
                EffectDrawing.SpawnParallaxNeedleWave(actor.Center, 48, 12f, 44f,
                    new Color(145, 220, 255), Color.White, drag: 0.90f, minLife: 16, maxLife: 34, lengthScale: 1.60f);
            }

            if (ArenaTick >= RhythmTicks + 40 && !_lockSlamPlayed && !Main.dedServ)
            {
                _lockSlamPlayed = true;
                TriggerIvoryWave(actor.Center, style: 1);
                SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.95f, Pitch = -0.35f }, actor.Center);
                SoundEngine.PlaySound(SoundID.Item74 with { Volume = 0.88f, Pitch = 0.15f }, actor.Center);
                ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, 0.22f, 1, 12, actor.Center);

                float ceilY = Ceiling(actor);
                for (int k = -4; k <= 4; k++)
                {
                    float wx = actor.Center.X + k * 140f;
                    EffectDrawing.SpawnParallaxNeedleWave(new Vector2(wx, ceilY), 5, 6f, 20f,
                        new Color(145, 224, 255), new Color(255, 42, 82), drag: 0.88f, minLife: 12, maxLife: 22, lengthScale: 1.1f,
                        coneAngle: MathHelper.PiOver2, coneSpread: 0.95f);
                    EffectDrawing.SpawnParallaxNeedleWave(new Vector2(wx, Floor), 5, 6f, 20f,
                        new Color(145, 224, 255), new Color(255, 42, 82), drag: 0.88f, minLife: 12, maxLife: 22, lengthScale: 1.1f,
                        coneAngle: -MathHelper.PiOver2, coneSpread: 0.95f);
                }
            }

            if (ArenaTick >= TunnelStart && !Main.dedServ)
            {
                float heat = Act2Heat01;
                if (heat > 0.12f)
                {
                    float beatPulse = 0.72f + 0.28f * MathF.Sin(Main.GlobalTimeWrappedHourly * (8f + heat * 14f));
                    ScreenPostProcessSystem.TriggerEdgeDepth(actor.Center, (0.28f + 0.68f * heat) * beatPulse, 1.24f, 0.16f);
                }
            }

            Projectile.Center = ArenaTick < TunnelStart ? _fracture : Gate(actor);
            DirectPass(boss, actor);

            if (ArenaTick < RhythmTicks && actor.whoAmI == Main.myPlayer && !Main.dedServ)
                CheckAct1LaserCollisions(actor);

            if (ArenaTick >= TunnelStart)
            {
                if (_tunnelLap == 0)
                {
                    bool nearFakeGate = actor.Center.X >= RightGateX - 135f
                        || Vector2.DistanceSquared(actor.Center, RightGatePos) < 145f * 145f;
                    if (nearFakeGate)
                        TriggerFakeGateCollapse(actor);
                }
                else
                {
                    bool reachedRealGate = actor.Center.X <= LeftSpawnX + 36f
                        || Vector2.DistanceSquared(actor.Center, LeftSpawnGatePos) < 76f * 76f;
                    if (reachedRealGate)
                    {
                        if (!Main.dedServ)
                        {
                            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.98f, Pitch = 0.35f }, LeftSpawnGatePos);
                            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.88f, Pitch = 0.40f }, LeftSpawnGatePos);
                            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 240, 198), 0.32f, 1, 18, LeftSpawnGatePos);
                            EffectDrawing.SpawnParallaxNeedleWave(LeftSpawnGatePos, 54, 12f, 48f,
                                new Color(255, 224, 150), Color.White, drag: 0.89f, minLife: 16, maxLife: 34, lengthScale: 1.55f);
                        }
                        FinishArena();
                        return;
                    }
                }

                if (ArenaTick >= TunnelStart + TunnelMaxTicks)
                    FinishArena();
            }
            return;
        }

        boss.NPC.hide = false;
        boss.NPC.ShowNameOnHover = true;
        float back = (Age - DockWhite) / 36f;
        Projectile.Center = WardDockPosition(boss, orbit, back);
        if (back >= 1f)
        {
            Projectile.ai[2] = -36 * 60;
            _fieldAnchored = false;
            if (Main.netMode != NetmodeID.MultiplayerClient) { boss.ReleaseWardSlot(2); Projectile.netUpdate = true; }
        }
    }

    private void DrawWhiteWard(SpriteBatch sb)
    {
        if (WhiteFieldActive) return;
        var pal = EffectDrawing.MinaIvoryWardPalette.Default;
        Vector2 sc = Projectile.Center - Main.screenPosition;
        if (!EffectDrawing.DrawMinaIvoryPrismCore(sb, sc, 44, 0.6f, 1, Projectile.identity, Main.GameViewMatrix.TransformationMatrix))
            EffectDrawing.DrawSolarPlanetSphere(sb, Projectile.Center, 44, 0.6f, 6, pal.SlateShadow, pal.SeraphAzure, pal.PureWhite);
        EffectDrawing.DrawMinaIvoryOrbitCrown(sb, sc, 36, Main.GlobalTimeWrappedHourly, 0.45f, 1);
    }

    private void SetStage(Player p)
    {
        AnchorField(p.Center);
        Vector2 zoom = Main.netMode == NetmodeID.SinglePlayer
            ? Vector2.Max(new Vector2(0.75f), Main.GameViewMatrix.Zoom)
            : Vector2.One;
        _to = Main.netMode == NetmodeID.SinglePlayer
            ? new Vector2(Main.screenWidth, Main.screenHeight) / zoom
            : new Vector2(1280f, 720f);
        _to.X = Math.Clamp(_to.X, 960f, 1920f);
        _to.Y = Math.Clamp(_to.Y, 560f, 1120f);

        float tunnelLen = TunnelLength;
        float limit = Main.maxTilesX * 16f - tunnelLen - 760f;
        if (limit < 640f) { _to = Vector2.Zero; return; }
        float left = Math.Clamp(p.Center.X - Span * 0.5f, 640f, limit);
        int checkLen = (int)Math.Ceiling(tunnelLen) + 160;
        int checkHeight = (int)Math.Ceiling(TunnelHeightPx + TunnelFloorRaisePx) + 60;

        for (int step = 0; step < 160; step++)
        {
            float y = MathF.Max(820f, MathF.Floor(p.Bottom.Y)) - step * 28f;
            if (y < 680f) break;
            Vector2 start = new(left, y - checkHeight);
            if (Collision.SolidCollision(start, checkLen, checkHeight, true) ||
                Collision.WetCollision(start, checkLen, checkHeight))
                continue;
            _fracture = new Vector2(left + Span * 0.5f, y);
            return;
        }

        _fracture = new Vector2(left + Span * 0.5f, Math.Clamp(p.Bottom.Y - 420f, 800f, (Main.maxTilesY - 120) * 16f));
    }

    internal (int dir, int phase, int delay, int rushLen, int beatId) Beat()
    {
        int age = ArenaTick;

        if (age >= TunnelStart)
        {
            int t = age - TunnelStart;
            int idx = 0;
            while (true)
            {
                int pause = idx < Act2PauseSchedule.Length
                    ? Act2PauseSchedule[idx]
                    : Act2PauseSchedule[^1];
                int total = pause + Act2RushTicks;
                if (t < total)
                {
                    int dir = (idx & 1) == 0 ? 1 : -1;
                    return (dir, t - pause, pause, Act2RushTicks, 100 + idx);
                }
                t -= total;
                idx++;
                if (idx > 600) break;
            }
            return (1, 0, 6, Act2RushTicks, 700);
        }

        if (age < Act1LeadInTicks || age >= RhythmTicks - 10)
            return (0, 0, 1, Act1RushTicks, -1);

        int local = age - Act1LeadInTicks;
        int beatIdx = local / Act1CycleTicks;
        int inCycle = local % Act1CycleTicks;
        int cycleEnd = Act1LeadInTicks + (beatIdx + 1) * Act1CycleTicks;
        if (cycleEnd > RhythmTicks - 4)
            return (0, 0, 1, Act1RushTicks, -1);

        int sideDir = (beatIdx & 1) == 0 ? 1 : -1;
        return (sideDir, inCycle - Act1WindupTicks, Act1WindupTicks, Act1RushTicks, beatIdx);
    }

    private static uint Act1PhraseHash(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return x;
    }

    private void PickAct1Phrase(int phraseIndex, out int phraseId, out bool flipY)
    {
        uint baseSeed = (uint)(_fieldSequence * 73856093 ^ (int)_fracture.X * 19349663 ^ Projectile.identity * 83492791);
        int prev = -1;
        phraseId = 0;
        for (int p = 0; p <= phraseIndex; p++)
        {
            uint h = Act1PhraseHash(baseSeed + (uint)(p * 2654435761u));
            int cand = (int)(h & 3u);
            if (cand == prev)
                cand = (cand + 1 + (int)((h >> 3) % 3u)) & 3;
            prev = cand;
            phraseId = cand;
        }

        uint flipHash = Act1PhraseHash(baseSeed ^ (uint)(phraseIndex * 97531 + 17));
        flipY = (flipHash & 1u) != 0;
    }

    private static void PushAct1LaserSegment(
        Span<EffectDrawing.IvoryLaserSegment> output,
        Span<int> obstacleIds,
        ref int written,
        float ceilY,
        float h,
        float x0, float y0Frac, float x1, float y1Frac,
        float alpha, bool topGap, bool botGap, int obsIdx)
    {
        if (written >= output.Length) return;
        output[written] = new EffectDrawing.IvoryLaserSegment(
            new Vector2(x0, ceilY + h * y0Frac),
            new Vector2(x1, ceilY + h * y1Frac),
            alpha, topGap, botGap
        );
        obstacleIds[written] = obsIdx;
        written++;
    }

    private static void PushAct1MirroredSegment(
        Span<EffectDrawing.IvoryLaserSegment> output,
        Span<int> obstacleIds,
        ref int written,
        float ceilY,
        float h,
        bool flipY,
        float x0, float y0Frac, float x1, float y1Frac,
        float alpha, bool topGap, bool botGap, int obsIdx)
    {
        if (!flipY)
        {
            PushAct1LaserSegment(output, obstacleIds, ref written, ceilY, h, x0, y0Frac, x1, y1Frac, alpha, topGap, botGap, obsIdx);
            return;
        }

        PushAct1LaserSegment(output, obstacleIds, ref written, ceilY, h, x1, 1f - y1Frac, x0, 1f - y0Frac, alpha, botGap, topGap, obsIdx);
    }

    private int CollectAct1LaserSegments(Player p, Span<EffectDrawing.IvoryLaserSegment> output, Span<int> obstacleIds)
    {
        if (ArenaTick < ObstacleStartTick || ArenaTick >= RhythmTicks + 10)
            return 0;

        float ceilY = Ceiling(p);
        float floorY = Floor;
        float h = Math.Max(120f, floorY - ceilY);
        float startX = InnerRight + SideFogWidth * 0.55f;
        float endX = InnerLeft - SideFogWidth * 0.55f;

        int maxSpawnTick = RhythmTicks - ObstacleStopMarginTicks;
        int written = 0;

        for (int idx = 0; idx < 32; idx++)
        {
            int phraseIdx = idx / LasersPerPhrase;
            int stepInPhrase = idx % LasersPerPhrase;
            int spawnTick = ObstacleStartTick + idx * ObstacleIntervalTicks + phraseIdx * PhraseBreatherTicks;
            if (spawnTick > maxSpawnTick) break;

            int age = ArenaTick - spawnTick;
            if (age < 0) break;
            if (age > ObstacleTravelTicks) continue;

            float u = age / (float)ObstacleTravelTicks;
            float x = MathHelper.Lerp(startX, endX, u);
            float alpha = MathHelper.SmoothStep(0f, 1f, Math.Clamp(u / 0.08f, 0f, 1f))
                * MathHelper.SmoothStep(1f, 0f, Math.Clamp((u - 0.92f) / 0.08f, 0f, 1f))
                * MathHelper.SmoothStep(1f, 0f, Math.Clamp((ArenaTick - (RhythmTicks - 12)) / 12f, 0f, 1f));
            if (alpha <= 0.02f) continue;

            PickAct1Phrase(phraseIdx, out int phraseId, out bool flipY);
            int laserKind = Act1Phrases[phraseId, stepInPhrase];

            switch (laserKind)
            {
                case 0:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.00f, x, 0.15f, alpha, false, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.40f, x, 1.00f, alpha, true, false, idx);
                    break;

                case 1:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.28f, x, 1.00f, alpha, true, false, idx);
                    break;

                case 2:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.00f, x, 0.37f, alpha, false, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.63f, x, 1.00f, alpha, true, false, idx);
                    break;

                case 3:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.00f, x, 0.72f, alpha, false, true, idx);
                    break;

                case 4:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.26f, x, 0.74f, alpha, true, true, idx);
                    break;

                case 5:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.00f, x, 0.13f, alpha, false, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.37f, x, 0.63f, alpha, true, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x, 0.87f, x, 1.00f, alpha, true, false, idx);
                    break;

                case 6:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x - 64f, 0.00f, x - 15f, 0.37f, alpha, false, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x + 15f, 0.63f, x + 64f, 1.00f, alpha, true, false, idx);
                    break;

                case 8:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x + 64f, 0.00f, x + 15f, 0.37f, alpha, false, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x - 15f, 0.63f, x - 64f, 1.00f, alpha, true, false, idx);
                    break;

                default:
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x - 78f, 0.00f, x - 78f, 0.52f, alpha, false, true, idx);
                    PushAct1MirroredSegment(output, obstacleIds, ref written, ceilY, h, flipY, x + 78f, 0.48f, x + 78f, 1.00f, alpha, true, false, idx);
                    break;
            }
        }

        return written;
    }

    private void CheckAct1LaserCollisions(Player p)
    {
        if (p.dead || p.creativeGodMode)
            return;

        Span<EffectDrawing.IvoryLaserSegment> segs = stackalloc EffectDrawing.IvoryLaserSegment[36];
        Span<int> obsIds = stackalloc int[36];
        int count = CollectAct1LaserSegments(p, segs, obsIds);
        if (count == 0) return;

        var arena = p.GetModPlayer<MinaArenaPlayer>();
        bool dashing = arena.Dodged(0, false);

        for (int i = 0; i < count; i++)
        {
            if (segs[i].Alpha < 0.35f) continue;
            float hitPoint = 0f;
            if (!Collision.CheckAABBvLineCollision(p.position, p.Size, segs[i].StartWorld, segs[i].EndWorld, 10f, ref hitPoint))
                continue;

            if (dashing)
            {
                if (_lastGrazedObstacle != obsIds[i])
                {
                    _lastGrazedObstacle = obsIds[i];
                    SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.42f, Pitch = 0.68f }, p.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(p.Center, 10, 5f, 18f,
                        new Color(142, 232, 255), Color.White, drag: 0.87f, minLife: 8, maxLife: 16, lengthScale: 0.82f);
                }
                return;
            }

            if (_laserHitCooldown <= 0)
            {
                _laserHitCooldown = 30;
                PlayerDeathReason reason = (uint)BossIndex < Main.maxNPCs
                    ? PlayerDeathReason.ByNPC(BossIndex)
                    : PlayerDeathReason.ByOther(3);
                p.Hurt(reason, 80, -1, dodgeable: false);
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.72f, Pitch = 0.25f }, p.Center);
                EffectDrawing.SpawnParallaxNeedleWave(p.Center, 16, 6f, 22f,
                    new Color(255, 36, 78), new Color(255, 224, 142), drag: 0.87f, minLife: 10, maxLife: 18, lengthScale: 1.0f);
                return;
            }
        }
    }

    private void DirectPass(MinaTheWitchBoss boss, Player p)
    {
        var (dir, phase, delay, rushLen, beatId) = Beat();
        bool vertical = ArenaTick >= TunnelStart;
        NPC npc = boss.NPC;
        PreviousMina = npc.Center;

        float ceilY = Ceiling(p);
        float minLaneY = ceilY + 52f;
        float maxLaneY = Floor - 52f;

        if (dir == 0)
        {
            if (ArenaTick < RhythmTicks)
            {
                _act1LaneY = Math.Clamp(p.Center.Y, minLaneY, maxLaneY);
                npc.Center = new Vector2(Left + SideFogWidth * 0.42f, _act1LaneY);
                npc.velocity = Vector2.Zero;
            }
            else
            {
                Vector2 holdFrom = new(Left + Span - SideFogWidth * 0.42f, _act1LaneY);
                Vector2 holdTo = new(Left + 260f, ceilY - 125f);
                Vector2 targetPos = Vector2.SmoothStep(holdFrom, holdTo, Compression);
                npc.velocity = targetPos - PreviousMina;
                npc.Center = targetPos;
            }
            return;
        }

        if (vertical)
        {
            float topAbyssY = ceilY - 128f;
            float botAbyssY = Floor + 128f;
            float startY = dir > 0 ? topAbyssY : botAbyssY;
            float endY = dir > 0 ? botAbyssY : topAbyssY;

            if (phase < 0)
            {
                _act2DashX = p.Center.X;
                npc.Center = new Vector2(_act2DashX, startY);
                npc.velocity = Vector2.Zero;
            }
            else
            {
                if (phase == 0)
                {
                    _act2DashX = p.Center.X;
                    _dashOriginWorld = new Vector2(_act2DashX, startY);
                }
                else if (phase <= Act2HitTick)
                {
                    _act2DashX = p.Center.X;
                }

                float nextY;
                if (phase <= Act2HitTick)
                    nextY = MathHelper.Lerp(startY, p.Center.Y, phase / (float)Act2HitTick);
                else
                    nextY = MathHelper.Lerp(p.Center.Y, endY, (phase - Act2HitTick) / (float)Math.Max(1, rushLen - 1 - Act2HitTick));

                Vector2 nextPos = new(_act2DashX, nextY);
                npc.velocity = nextPos - PreviousMina;
                npc.Center = nextPos;
                boss.DriveWhiteStagePose(dir, vertical: true, phase, delay, isTransition: false, PreviousMina, nextPos);
            }
        }
        else
        {
            float leftFogX = Left + SideFogWidth * 0.42f;
            float rightFogX = Left + Span - SideFogWidth * 0.42f;
            float startX = dir > 0 ? leftFogX : rightFogX;
            float endX = dir > 0 ? rightFogX : leftFogX;

            if (phase < 0)
            {
                _act1LaneY = MathHelper.Lerp(_act1LaneY, Math.Clamp(p.Center.Y, minLaneY, maxLaneY), 0.24f);
                Vector2 perch = new(startX, _act1LaneY);
                npc.Center = perch;
                npc.velocity = Vector2.Zero;
                _dashOriginWorld = perch;
            }
            else
            {
                Vector2 nextPos;
                if (phase == 0)
                {
                    _dashOriginWorld = new Vector2(startX, Math.Clamp(p.Center.Y, minLaneY, maxLaneY));
                    _act1CrossPt = p.Center;
                    nextPos = _dashOriginWorld;
                }
                else if (phase <= Act1HitTick)
                {
                    _act1CrossPt = p.Center;
                    float t0 = phase / (float)Act1HitTick;
                    nextPos = Vector2.Lerp(_dashOriginWorld, _act1CrossPt, t0);
                }
                else
                {
                    float t1 = (phase - Act1HitTick) / (float)Math.Max(1, rushLen - 1 - Act1HitTick);
                    float exitY = Math.Clamp(_act1CrossPt.Y + (_act1CrossPt.Y - _dashOriginWorld.Y) * 0.55f, minLaneY, maxLaneY);
                    nextPos = Vector2.Lerp(_act1CrossPt, new Vector2(endX, exitY), t1);
                }

                npc.velocity = nextPos - PreviousMina;
                npc.Center = nextPos;
                boss.DriveWhiteStagePose(dir, vertical: false, phase, delay, isTransition: false, PreviousMina, nextPos);
            }
        }

        int cuePhase = -Math.Min(delay, RhythmCueLeadTicks);
        if (!Main.dedServ && phase == cuePhase && _lastRhythmCueBeat != beatId)
        {
            _lastRhythmCueBeat = beatId;
            float urgencyPitch = vertical ? Math.Clamp((52 - delay) / 46f * 0.52f, 0f, 0.52f) : 0f;
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = vertical ? 0.66f : 0.60f,
                Pitch = (vertical ? 0.36f : 0.44f) + urgencyPitch
            }, p.Center);
            SoundEngine.PlaySound(SoundID.Tink with
            {
                Volume = 0.48f,
                Pitch = (vertical ? 0.56f : 0.50f) + urgencyPitch
            }, p.Center);
        }

        if (phase == 0)
        {
            float launchAngle = vertical
                ? (dir > 0 ? MathHelper.PiOver2 : -MathHelper.PiOver2)
                : (p.Center - _dashOriginWorld).SafeNormalize(new Vector2(dir, 0f)).ToRotation();
            boss.EmitSignatureDashLaunchVfx(_dashOriginWorld, launchAngle, isSuddenStrike: true, suppressScreenDistort: true);
        }

        if (phase > 0 && !Main.dedServ)
        {
            boss.EmitWhiteDashTrail(PreviousMina, npc.Center, _dashOriginWorld);

            if (vertical && (phase == 2 || phase == rushLen - 2))
            {
                bool piercingCeil = (dir > 0 && phase == 2) || (dir < 0 && phase == rushLen - 2);
                Vector2 wallPt = new(_act2DashX, piercingCeil ? ceilY : Floor);
                float inwardAngle = piercingCeil ? MathHelper.PiOver2 : -MathHelper.PiOver2;
                EffectDrawing.SpawnParallaxNeedleWave(wallPt, 14, 7f, 24f,
                    new Color(145, 220, 255), new Color(255, 42, 82),
                    drag: 0.87f, minLife: 10, maxLife: 18, lengthScale: 1.05f,
                    coneAngle: inwardAngle, coneSpread: 1.15f);
            }
        }

        if (phase == rushLen - 1)
        {
            RecordIvoryScar(_dashOriginWorld, npc.Center, vertical);
            boss.EmitWhiteDashFinish(_dashOriginWorld, npc.Center);

            if (vertical && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.55f, Pitch = 0.28f }, new Vector2(_act2DashX, dir > 0 ? Floor : ceilY));
        }

        if (Main.netMode == NetmodeID.Server && (phase == -delay || phase == cuePhase || phase == 0 || phase == rushLen - 1))
            npc.netUpdate = true;

        if (phase <= 0 || p.whoAmI != Main.myPlayer || Main.dedServ || _lastHitBeat == beatId)
            return;

        bool hitConnects = vertical ? (phase == Act2HitTick) : (phase == Act1HitTick);
        if (!hitConnects)
            return;

        _lastHitBeat = beatId;
        var arenaPlayer = p.GetModPlayer<MinaArenaPlayer>();
        float strikeAngle = vertical
            ? (dir > 0 ? MathHelper.PiOver2 : -MathHelper.PiOver2)
            : (_act1CrossPt - _dashOriginWorld).SafeNormalize(new Vector2(dir, 0f)).ToRotation();

        if (arenaPlayer.Dodged(dir, vertical))
        {
            arenaPlayer.PlayIvoryEvadeClash(boss, strikeAngle);
        }
        else if (!p.dead && !p.creativeGodMode)
        {
            double dmg = p.Hurt(PlayerDeathReason.ByNPC(npc.whoAmI), 110, vertical ? 0 : dir, dodgeable: false);
            if (dmg > 0)
            {
                p.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
                ScreenPostProcessSystem.MinaImpact(false);
                boss.TriggerThroughPierceEruption(p, strikeAngle.ToRotationVector2(), confirmedDashHit: true);
            }
        }
    }

    internal void DrawWhiteBackgroundLayer(SpriteBatch sb, Matrix worldToViewport)
    {
        if (!WhiteFieldActive || Main.LocalPlayer is not { active: true } lp)
            return;

        EffectDrawing.DrawIvorySanctumBackground(
            sb: sb,
            ceilingWorld: Ceiling(lp),
            floorWorld: Floor,
            heat01: Act2Heat01,
            opacity: WhiteSkyPresence,
            worldToViewport: worldToViewport
        );
    }

    internal void DrawWhiteSpectacle(SpriteBatch sb, Matrix targetTransform)
    {
        if (!WhiteFieldActive || Main.LocalPlayer is not { active: true } lp)
            return;

        Span<EffectDrawing.IvoryDashScar> scarSpan = stackalloc EffectDrawing.IvoryDashScar[_ivoryScarCount];
        for (int i = 0; i < _ivoryScarCount; i++)
        {
            ref readonly IvoryScarEntry e = ref _ivoryScars[i];
            scarSpan[i] = new EffectDrawing.IvoryDashScar(
                e.Start, e.End,
                Math.Clamp(e.Age / (float)Math.Max(1, e.MaxAge), 0f, 1f),
                e.Vertical
            );
        }

        Span<EffectDrawing.IvoryLaserSegment> laserBuf = stackalloc EffectDrawing.IvoryLaserSegment[36];
        Span<int> obsIdBuf = stackalloc int[36];
        int laserCount = ArenaTick < TunnelStart ? CollectAct1LaserSegments(lp, laserBuf, obsIdBuf) : 0;

        bool isTunnel = ArenaTick >= TunnelStart;
        Vector2? collapsingFake = _fakeGateCollapseAge >= 0 ? RightGatePos : null;
        float collapse01 = _fakeGateCollapseAge >= 0 ? Math.Clamp(_fakeGateCollapseAge / 38f, 0f, 1f) : 0f;

        EffectDrawing.DrawIvorySanctumStage(
            sb: sb,
            leftWorld: Left,
            rightWorld: Right(lp),
            ceilingWorld: Ceiling(lp),
            floorWorld: Floor,
            spikeGrow: SpikeGrow,
            spikeHeightPx: SpikeVisualHeight,
            isTunnel: isTunnel,
            isReverseLap: IsReverseLap,
            heat01: Act2Heat01,
            opacity: WhiteSkyPresence,
            scars: scarSpan,
            lasers: laserBuf[..laserCount],
            gateWorld: isTunnel ? Gate(lp) : null,
            collapsingFakeGateWorld: collapsingFake,
            fakeGateCollapse01: collapse01,
            tunnelProgress01: isTunnel ? TunnelProgress(lp) : 0f,
            transformMatrix: targetTransform
        );

        if (ArenaTick >= RhythmTicks && ArenaTick < TunnelStart)
        {
            float trans01 = (ArenaTick - RhythmTicks) / (float)SqueezeTicks;
            EffectDrawing.DrawIvoryActTransitionSpectacle(
                sb, lp.Center, Ceiling(lp), Floor, trans01, targetTransform
            );
        }

        if (_ivoryWaveAge >= 0 && _ivoryWaveAge < 42)
        {
            float wp = _ivoryWaveAge / 42f;
            var waveProfile = _ivoryWaveStyle switch
            {
                0 => EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
                {
                    CoreColor = Color.White,
                    MidColor = new Color(132, 224, 255),
                    TrailColor = new Color(34, 84, 178),
                    StartRadiusPx = 28f,
                    MaxRadiusPx = 1360f,
                    EdgeThicknessPx = 32f,
                    TrailLengthPx = 320f,
                    EdgeJaggednessPx = 26f,
                    Seed = 7.3f
                },
                1 => EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
                {
                    CoreColor = Color.White,
                    MidColor = new Color(242, 249, 255),
                    TrailColor = new Color(188, 224, 255),
                    StartRadiusPx = 26f,
                    MaxRadiusPx = 1280f,
                    EdgeThicknessPx = 28f,
                    TrailLengthPx = 260f,
                    EdgeJaggednessPx = 22f,
                    Seed = 13.7f
                },
                _ => EffectDrawing.BurningShockwaveProfile.RubyConstellation with
                {
                    CoreColor = Color.White,
                    MidColor = new Color(255, 24, 62),
                    TrailColor = new Color(84, 20, 128),
                    StartRadiusPx = 24f,
                    MaxRadiusPx = 1040f,
                    EdgeThicknessPx = 34f,
                    TrailLengthPx = 310f,
                    EdgeJaggednessPx = 28f,
                    Seed = 21.5f
                }
            };
            EffectDrawing.DrawBurningShockwave(sb, _ivoryWaveOrigin, wp, waveProfile, opacity: 0.96f, transformMatrix: targetTransform);
        }
    }

    internal void DrawWhiteGuides(SpriteBatch sb) { }

    internal void DrawWhiteMirrorVeilOverlay(SpriteBatch sb, Matrix worldToOutput, Vector2 viewportOrigin, Vector2 viewportSize)
    {
        if (!WhiteFieldActive || Main.LocalPlayer is not { active: true, dead: false } lp)
            return;

        var (dir, phase, delay, _, _) = Beat();

        if (ArenaTick < TunnelStart)
        {
            Vector2 leftInnerOut = Vector2.Transform(new Vector2(InnerLeft, _act1LaneY) - Main.screenPosition, worldToOutput);
            Vector2 rightInnerOut = Vector2.Transform(new Vector2(InnerRight, _act1LaneY) - Main.screenPosition, worldToOutput);

            float alert = 0f;
            if (dir != 0 && ArenaTick < RhythmTicks)
            {
                if (phase < 0 && phase >= -Act1FogAlertLeadTicks)
                {
                    float p = (phase + Act1FogAlertLeadTicks) / (float)Act1FogAlertLeadTicks;
                    alert = MathHelper.SmoothStep(0.18f, 1.0f, Math.Clamp(p, 0f, 1f));
                }
                else if (phase >= 0 && phase < 6)
                {
                    alert = 1f - phase / 6f;
                }
            }

            float leftAlert = dir > 0 ? alert : 0f;
            float rightAlert = dir < 0 ? alert : 0f;
            float fogFade = WhiteSkyPresence * MathHelper.SmoothStep(1f, 0f, Math.Clamp((ArenaTick - (RhythmTicks - 4)) / 18f, 0f, 1f));

            if (fogFade > 0.01f)
            {
                EffectDrawing.DrawIvorySideFog(
                    sb: sb,
                    viewportOrigin: viewportOrigin,
                    viewportSize: viewportSize,
                    leftFogInnerX: leftInnerOut.X,
                    rightFogInnerX: rightInnerOut.X,
                    opacity: fogFade,
                    leftAlert: leftAlert,
                    rightAlert: rightAlert,
                    alertY: leftInnerOut.Y
                );
            }
            return;
        }

        if (dir == 0)
            return;

        int flashLead = Math.Min(delay, 28);
        float abyssAlert = 0f;
        if (phase < 0 && phase >= -flashLead)
        {
            float p = (phase + flashLead) / (float)Math.Max(1, flashLead);
            abyssAlert = MathHelper.SmoothStep(0.28f, 1.0f, Math.Clamp(p, 0f, 1f));
        }
        else if (phase >= 0 && phase < 5)
        {
            abyssAlert = 1f - phase / 5f;
        }

        if (abyssAlert > 0.01f)
        {
            EffectDrawing.DrawIvoryAbyssFlash(
                sb: sb,
                playerWorld: lp.Center,
                ceilingWorld: Ceiling(lp),
                floorWorld: Floor,
                fromTop: dir > 0,
                intensity: abyssAlert,
                heat01: Act2Heat01,
                worldToOutput: worldToOutput
            );
        }
    }
}

public sealed partial class MinaTheWitchBoss
{
    private const int PostWhiteArenaDelayTicks = 120; // 2.00 с чистая передышка после выхода из коридора шипов!
    private bool _holdingWhiteArena;
    private int _postWhiteArenaDelayTicks;

    internal bool IsHiddenInWhiteAbyss => WhiteWard is { IsMinaHiddenInAbyss: true };
    internal bool IsInPostWhiteArenaDelay => _postWhiteArenaDelayTicks > 0;

    private bool HoldForWhiteArena()
    {
        if (WhiteWard is not { WhiteFieldActive: true } || _state == BossPhaseState.DeathSupernova)
        {
            if (_holdingWhiteArena)
            {
                _holdingWhiteArena = false;
                ResetAttackTransientState();
                _palmAge = 0;
                _palmAuraIntensity = 0f;
                _spriteBlurIntensity = 0f;
                _amuletPower = 0.14f;
                _afterimages.Clear();
                _postWhiteArenaDelayTicks = _state == BossPhaseState.Phase1_HexWaltz ? PostWhiteArenaDelayTicks : 0;
                NPC.hide = false;
                NPC.ShowNameOnHover = true;
                NPC.damage = Balance.BaseContactDamage;
                NPC.rotation = 0f;
                _idleSnapCooldown = PostWhiteArenaDelayTicks;
                SetAnimState(MinaAnimState.Hover, forceRestart: true);
                NPC.netUpdate = true;
            }

            // 2.00 с чистая пауза после выхода из коридора шипов:
            // сбрасываем все счётчики/ауры/контратаки каждый тик -> алая звезда НЕ зависает и атака НЕ запускается сама!
            if (_postWhiteArenaDelayTicks > 0)
            {
                if (_state != BossPhaseState.Phase1_HexWaltz)
                {
                    _postWhiteArenaDelayTicks = 0;
                    return false;
                }

                _postWhiteArenaDelayTicks--;
                _palmAge = 0;
                _counterTarget = -1;
                _counterTick = 0;
                _charge = 0;
                _palmAuraIntensity = 0f;
                _spriteBlurIntensity = 0f;
                _amuletPower = MathHelper.Lerp(_amuletPower, 0.14f, 0.25f);
                NPC.damage = 0;
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.22f);
                SetAnimState(MinaAnimState.Hover);

                if ((uint)NPC.target < Main.maxPlayers && Main.player[NPC.target] is { active: true } t)
                {
                    Vector2 vantage = t.Center + new Vector2(360f * (NPC.Center.X >= t.Center.X ? 1f : -1f), -190f + MathF.Sin(_stateTimer * 0.06f) * 24f);
                    Vector2 delta = vantage - NPC.Center;
                    if (delta.Length() > 14f)
                        delta = Vector2.Normalize(delta) * 14f;
                    NPC.velocity = Vector2.Lerp(NPC.velocity, delta, 0.12f);
                    NPC.spriteDirection = t.Center.X >= NPC.Center.X ? 1 : -1;
                }
                else
                {
                    NPC.velocity *= 0.88f;
                }

                if (_postWhiteArenaDelayTicks == 0)
                    NPC.damage = Balance.BaseContactDamage;
                return true;
            }

            return false;
        }

        if (!_holdingWhiteArena)
        {
            _holdingWhiteArena = true;
            _postWhiteArenaDelayTicks = 0;
            ResetAttackTransientState();
            ClearTransientAttackProjectiles(includeWards: false);
            NPC.netUpdate = true;
        }

        NPC.damage = 0;
        _sanctumRotation += 0.022f;

        bool hidden = IsHiddenInWhiteAbyss;
        NPC.hide = hidden;
        NPC.ShowNameOnHover = !hidden;

        if (hidden)
        {
            _afterimages.Clear();
            _spriteBlurIntensity = 0f;
            _palmAuraIntensity = 0f;
            return true;
        }

        if (!Main.dedServ)
        {
            bool movingFast = NPC.velocity.LengthSquared() > 36f;
            float targetBlur = movingFast ? 0.95f : 0.12f;
            _spriteBlurIntensity = MathHelper.Lerp(_spriteBlurIntensity, targetBlur, targetBlur > _spriteBlurIntensity ? 0.55f : 0.25f);
            _palmAuraIntensity = MathHelper.Lerp(_palmAuraIntensity, movingFast ? 0.95f : 0.22f, 0.30f);
            _amuletPower = MathHelper.Lerp(_amuletPower, movingFast ? 1.0f : 0.65f, 0.20f);

            if (movingFast)
            {
                Texture2D tex = TextureAssets.Npc[Type].Value;
                Rectangle frameRect = GetFrameRect(tex, _currentFrameIndex);
                float scale = GetDrawScale(frameRect);
                _afterimages.Record(NPC.Center, NPC.rotation, new Vector2(scale), CurrentSpriteEffects, frameRect, minIntervalSeconds: 0.014f);
            }
        }

        Lighting.AddLight(NPC.Center, new Vector3(0.75f, 0.88f, 1.15f));
        return true;
    }

    internal void DriveWhiteStagePose(int dir, bool vertical, int phase, int delay, bool isTransition, Vector2 prevPos, Vector2 nextPos)
    {
        if (isTransition)
        {
            NPC.spriteDirection = (nextPos.X - prevPos.X) >= 0f ? 1 : -1;
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.25f);
            SetAnimFrameDirect(MinaAnimState.SnapDash, 2);
            return;
        }

        if (vertical)
        {
            NPC.spriteDirection = 1;
            NPC.rotation = dir > 0 ? MathHelper.PiOver2 : -MathHelper.PiOver2;
            _strikeAngle = NPC.rotation;
        }
        else
        {
            Vector2 move = nextPos - prevPos;
            NPC.spriteDirection = dir >= 0 ? 1 : -1;
            float moveAng = move.LengthSquared() > 4f ? move.ToRotation() : (dir >= 0 ? 0f : MathHelper.Pi);
            float tilt = NPC.spriteDirection == 1 ? moveAng : MathHelper.WrapAngle(moveAng - MathHelper.Pi);
            NPC.rotation = MathHelper.Clamp(tilt * 0.45f, -0.38f, 0.38f);
            _strikeAngle = moveAng;
        }

        if (phase < -delay + 8)
            SetAnimFrameDirect(MinaAnimState.SnapDash, 1);
        else if (phase < -10)
            SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);
        else if (phase < 0)
            SetAnimFrameDirect(MinaAnimState.PalmStrike, 1);
        else if (phase < 7)
            SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);
        else
            SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
    }

    internal void EmitWhiteDashTrail(Vector2 from, Vector2 to, Vector2 origin)
    {
        MovingNeedles(from, to, palm: true);
        MinaRupture.Trace(origin, to, true);
    }

    internal void EmitWhiteDashFinish(Vector2 from, Vector2 to)
    {
        ResonantNeedlePath(from, to, palm: true);
    }
}
