using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Configs;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using helluvia01.Content.NPCs.Bosses.MestarienMestari;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    // Задержка перед выстрелом лазера увеличена на +20% (Telegraph: 29 -> 35 тиков, Locked: 21 -> 25 тиков)
    private const int Shots = 15, Jump = 9, Telegraph = 35, Locked = 25, Fire = 12;
    private const int Cycle = Jump + Telegraph + Fire, Crack = 24;
    private const int BreakAt = Shots * Cycle + Crack, GatherAt = BreakAt + 12 * 60;
    // Three two-tick accents with fourteen normal-color ticks between them.
    // The visible black-sky constellation starts at the fracture, after the beam hunt.
    private const int RubyAccentAt = 4 * 60, RubyAccentSpacing = 16;
    private const int Gather = 166, Dock = 36, Cooldown = 40 * 60;
    private const int InhaleTicks = 32;
    private float Inhale => Unit((Age - BlastAt + InhaleTicks) / (float)InhaleTicks);
    private const int BlastAt = GatherAt + Gather;
    private const int DockAt = BlastAt + ArbiterSafeZoneCircleProjectile.BlastTicks;
    internal const float RefugeRadius = 184f;
    internal bool Holding => _fieldAnchored && SlotIndex == 0 && Age >= GatherAt - 1 && Age < DockAt;
    internal Vector2 Core => _fracture;
    internal float Iris => Unit((Age - GatherAt) / (float)Gather);
    internal bool RefugeVisible => _fieldAnchored && SlotIndex == 0 && Age >= BreakAt && Age < DockAt;
    internal int RefugeAge => Age - BreakAt;
    internal float RubyAccentStretch => 0f;
    internal float RefugeUrgency => Unit((Age - GatherAt) / (float)ThreadTicks);
    internal float RefugePresence => Age < BlastAt ? 1f : 1f - Unit((Age - BlastAt) / (float)(DockAt - BlastAt));
    internal float Reform => _fieldAnchored && SlotIndex == 0
        ? MathHelper.SmoothStep(0f, 1f, Unit((Age - BlastAt - 9f) / (DockAt - BlastAt - 9f))) : 0f;
    private const int InnerStars = 40, OuterStars = 8;
    private const int StarCount = InnerStars + OuterStars;
    private static readonly Color Ruby = new(246, 9, 39);
    private static readonly Color Blood = new(34, 0, 7);
    private Vector2 _from, _to, _fracture;
    private Vector2 _returnMotion;
    private float _aim;
    private int Age => WardCasting ? 0 : (int)Projectile.ai[2];
    private int Step => (Age - 1) % Cycle;
    private bool Hunting => SlotIndex == 0 && Age > 0 && Age <= Shots * Cycle;
    private bool Firing => Hunting && Step >= Jump + Telegraph;
    internal bool Scattered => RefugeVisible && Age < BlastAt;

    private bool _fracturePlayed, _blastPlayed, _fieldAnchored;
    private ushort _fieldSequence;

    internal void DebugStart(string key, Player player)
    {
        _blastPlayed = false;
        _fieldAnchored = false;
        Projectile.ai[2] = key == "stars" ? Shots * Cycle : 0;
        if (key == "gather")
        {
            Projectile.Center = player.Center + new Vector2(355f * player.direction, -90f);
            AnchorField(player.Center);
            Projectile.ai[2] = GatherAt - 24;
        }
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(_from);
        writer.WriteVector2(_to);
        writer.WriteVector2(_fracture);
        writer.Write(_aim);
        writer.Write(_fieldAnchored);
        writer.Write(_fieldSequence);
        if (SlotIndex == 2) writer.Write(subject);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _from = reader.ReadVector2();
        _to = reader.ReadVector2();
        _fracture = reader.ReadVector2();
        _nodes = null;
        _aim = reader.ReadSingle();
        _fieldAnchored = reader.ReadBoolean();
        ushort sequence = reader.ReadUInt16();
        if (_fieldSequence != sequence) _fracturePlayed = _blastPlayed = false;
        _fieldSequence = sequence;
        if (SlotIndex == 2) subject = reader.ReadInt32();
    }

    private void AnchorField(Vector2 center)
    {
        _fracture = Projectile.Center;
        _from = center;
        _to = Main.netMode == NetmodeID.SinglePlayer
            ? (new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f + new Vector2(500f)) / Main.GameViewMatrix.Zoom
            : new Vector2(1460f, 1040f);
        _nodes = null;
        _fracturePlayed = _blastPlayed = false;
        _fieldAnchored = true;
        _fieldSequence++;
    }

    private void TickRuby(MinaTheWitchBoss boss, Vector2 orbit)
    {
        if (Age <= 0 && !PrepareWardLaunch(boss, orbit)) return;
        Projectile.ai[2]++;
        if (Hunting)
        {
            int step = Step;
            if (boss.NPC.target >= Main.maxPlayers) return;
            Player target = Main.player[boss.NPC.target];
            if (step == 0)
            {
                _from = Projectile.Center;
                float angle = (Age / Cycle) * 2.399963f + Projectile.identity * 0.71f;
                _to = target.Center + angle.ToRotationVector2() * new Vector2(535f, 336f);
                if (target.velocity.LengthSquared() > 4f &&
                    MathF.Abs(Vector2.Dot(Vector2.Normalize(target.velocity), Vector2.Normalize(_to - target.Center))) > 0.88f)
                    _to = target.Center + (_to - target.Center).RotatedBy(MathHelper.PiOver2) * 0.8f;
                Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
            }
            float t = Math.Clamp((step + 1f) / Jump, 0f, 1f);
            Projectile.Center = Vector2.Lerp(_from, _to, 1f - MathF.Pow(1f - t, 3f));
            if (step == Jump - 1)
                MinaTheWitchBoss.NeedlePath(_from, _to, true, true);
            if (step <= Jump + Telegraph - Locked)
            {
                _aim = (target.Center - Projectile.Center).ToRotation();
                if (step == Jump + Telegraph - Locked)
                    Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
            }
            if (step == Jump + Telegraph && !Main.dedServ)
            {
                int shotIdx = (Age - 1) / Cycle;
                bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.76f, Pitch = 0.28f }, Projectile.Center);
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 18, 10f, 32f, Ruby, Color.White,
                    minLife: 10, maxLife: 18, coneAngle: _aim, coneSpread: 0.52f);
                ScreenPostProcessSystem.TriggerPixelSort(Projectile.Center, 0.68f, _aim, 0.16f, 0.18f, 0.20f);
                if (shotIdx % 3 == 2)
                {
                    ScreenPostProcessSystem.TriggerEdgeDepth(Projectile.Center, 0.46f, 1.20f, 0.18f);
                    if (!reduce)
                        ScreenPostProcessSystem.RequestSoftScreenFlash(Ruby, 0.16f, 1, 10, Projectile.Center);
                }
            }
            return;
        }
        if (Age == Shots * Cycle + 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                AnchorField(boss.NPC.target < Main.maxPlayers ? Main.player[boss.NPC.target].Center : Projectile.Center);
                Projectile.netUpdate = true;
            }
            if (!Main.dedServ && _fieldAnchored) SoundEngine.PlaySound(SoundID.Shatter, _fracture);
        }
        // Фокус-варп оставляем только на финальном взрыве BlastAt, чтобы старт фазы звёзд не блюрил и не тряс небо!
        int blastImpactAge = Age - BlastAt;
        if (_fieldAnchored && !Main.dedServ && blastImpactAge >= 0 && blastImpactAge < 9)
        {
            float force = blastImpactAge < 3 ? 1f : 0.67f * (9 - blastImpactAge) / 6f;
            ScreenPostProcessSystem.RequestFocusWarp(_fracture, force, powerScale: 0.24f,
                maxRadius: 0.24f, chroma: 0.003f, rise: 0.85f, fall: 0.34f);
        }
        if (_fieldAnchored && Age == BreakAt && Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;
        if (_fieldAnchored && !_fracturePlayed && !Main.dedServ && Age >= BreakAt && Age < BreakAt + 9)
        {
            _fracturePlayed = true;
            bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
            if (!reduce)
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 118, 92), 0.22f, 1, 14, _fracture);
            ShakeRuby(9f);

            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f }, _fracture);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 0.95f }, _fracture);
            float span = (new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom).Length();
            float speed = Math.Clamp(span / 22f, 82f, 182f);
            for (int i = 0; i < 24; i++)
            {
                float angle = _aim + MathHelper.TwoPi * i / 24f;
                EffectDrawing.SpawnParallaxNeedleWave(_fracture, 6, speed * 0.52f, speed, new Color(190, 190, 190), Color.White,
                    drag: 0.965f, minLife: 30, maxLife: 51, lengthScale: 1.85f, coneAngle: angle, coneSpread: 0.28f);
            }
            EffectDrawing.SpawnParallaxNeedleWave(_fracture, 48, 14f, 48f, Ruby, new Color(255, 179, 192),
                drag: 0.93f, minLife: 19, maxLife: 38, lengthScale: 1.28f);
        }
        if (Scattered)
        {
            boss.OpenStars(Projectile.whoAmI);
            EnsureNodes();

            if (!Main.dedServ)
            {
                ScreenPostProcessSystem.TriggerFisheye(Main.LocalPlayer.Center, -0.15f, 1.18f, 0.14f);
                float pre = PreCollapseProgress;
                if (pre > 0f)
                {
                    // Мягкое затягивание включается только в финальные 10 тиков схлопывания CrossFlare!
                    bool snapping = pre >= 0.72f;
                    if (snapping)
                    {
                        float snapT = (pre - 0.72f) / 0.28f;
                        ScreenPostProcessSystem.TriggerEdgeDepth(_fracture, MathHelper.Lerp(0.35f, 1.35f, snapT), 1.15f, 0.16f);
                        ScreenPostProcessSystem.RequestFocusWarp(_fracture, snapT, powerScale: 0.22f, maxRadius: 0.36f, chroma: 0.004f, rise: 0.65f, fall: 0.28f);
                    }

                    if (Age == BlastAt - PreCollapseTicks + 1)
                        SoundEngine.PlaySound(SoundID.Item117 with { Pitch = -0.35f, Volume = 1.05f }, _fracture);

                    if (Age == BlastAt - 10)
                    {
                        ShakeRuby(14f);
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.34f, Volume = 1.15f }, _fracture);
                        EffectDrawing.SpawnParallaxNeedleWave(_fracture, 30, 8f, 30f, Ruby, Color.White, lengthScale: 1.45f);
                    }
                }

                if (Age == GatherAt) SoundEngine.PlaySound(SoundID.Item29, _fracture);
            }
            return;
        }
        if (Age < BlastAt || !_fieldAnchored) return;
        if (Age < DockAt)
        {
            boss.OpenStars(Projectile.whoAmI);
            if (Age == BlastAt && Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncProjectile, number: Projectile.whoAmI);
                ResolveRefugeBlast(boss);
            }
            if (!_blastPlayed && !Main.dedServ)
            {
                _blastPlayed = true;
                PlayRefugeBlast();
            }
            return;
        }
        float back = (Age - DockAt) / (float)Dock;
        Vector2 lastCenter = Projectile.Center;
        Projectile.Center = WardDockPosition(boss, orbit, back);
        _returnMotion = Projectile.Center - lastCenter;
        if (back >= 1f)
        {
            Projectile.ai[2] = -Cooldown;
            _fieldAnchored = false;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                boss.ReleaseWardSlot(0);
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
        }
    }

    private void RubyImpact(bool monochromeShatter = false)
    {
        if (Main.dedServ) return;
        Vector2 eye = Main.LocalPlayer.Center;
        bool reduce = ModContent.GetInstance<MinaVisualConfig>().ReduceFlashes;
        if (!reduce)
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                monochromeShatter ? new Color(255, 118, 92) : new Color(255, 208, 198),
                peakAlpha: monochromeShatter ? 0.24f : 0.48f,
                fadeInTicks: 1,
                fadeOutTicks: monochromeShatter ? 14 : 24,
                worldCenter: _fracture);
        ScreenPostProcessSystem.TriggerFisheye(eye, monochromeShatter ? -0.32f : -0.58f, 1.16f, 0.14f);
        ScreenPostProcessSystem.TriggerEdgeDepth(eye, monochromeShatter ? 0.45f : 1.35f, 1.22f, 0.13f);
    }

    private void PlayRefugeBlast()
    {
        ShakeRuby(38f);
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f, Volume = 1.35f }, _fracture);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.42f, Volume = 1.25f }, _fracture);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.12f, Volume = 1.15f }, _fracture);
        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 1.10f }, _fracture);

        RubyImpact(monochromeShatter: false);
        ScreenPostProcessSystem.ConfigureCoreSingularityWarp(threshold: 0.72f, powerScale: 0.54f, maxRadius: 0.20f);
        ScreenPostProcessSystem.RequestWorldSpaceWarp(_fracture, strength: 1.24f, powerScale: 0.30f, maxRadius: 1.35f, chroma: 0.010f, rise: 0.90f, fall: 0.08f);

        EffectDrawing.SpawnHoleCollapseLasers(_fracture, 24, 180f, 660f);

        Color solarGold = new(255, 206, 98);
        Color cosmicCyan = new(78, 214, 255);
        for (int i = 0; i < 28; i++)
        {
            float angle = i * MathHelper.TwoPi / 28f;
            Vector2 edge = _fracture + angle.ToRotationVector2() * (RefugeRadius + 10f);
            Color glowCol = (i % 4) switch { 0 => Ruby, 1 => solarGold, 2 => Ruby, _ => cosmicCyan };
            EffectDrawing.SpawnParallaxNeedleWave(edge, 7, 26f, 96f, glowCol, Color.White, drag: 0.954f,
                minLife: 22, maxLife: 44, lengthScale: 1.95f, coneAngle: angle, coneSpread: 0.44f);
        }
    }

    private void ResolveRefugeBlast(MinaTheWitchBoss boss)
    {
        ulong release = MinaRefugeHitPlayer.NewRelease();
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.creativeGodMode || InsideRefuge(player.Center)) continue;
            if (boss.NPC.target != player.whoAmI && Vector2.DistanceSquared(player.Center, boss.NPC.Center) > 4600f * 4600f &&
                Vector2.DistanceSquared(player.Center, _fracture) > 2800f * 2800f) continue;

            int damage = Projectile.damage * 3;
            int direction = Math.Sign(player.Center.X - _fracture.X);
            if (Main.netMode == NetmodeID.SinglePlayer)
                player.GetModPlayer<MinaRefugeHitPlayer>().Apply(release, boss.NPC.whoAmI, damage, direction);
            else
            {
                var packet = Mod.GetPacket();
                packet.Write((byte)global::helluvia01.ModPacketType.MinaRefugeHit);
                packet.Write(release);
                packet.Write((short)boss.NPC.whoAmI);
                packet.Write(damage);
                packet.Write((sbyte)direction);
                packet.Send(player.whoAmI);
            }
        }
    }

    private void DrawWard(SpriteBatch sb)
    {
        if (SlotIndex == 1)
        {
            DrawBlackWard(sb);
            return;
        }
        if (SlotIndex == 2)
        {
            DrawWhiteWard(sb);
            return;
        }

        if (RefugeVisible)
        {
            if (Main.drawToScreen) DrawRefugeSpectacle(sb, Main.GameViewMatrix.TransformationMatrix);
            if (Scattered) DrawConstellationStars(sb);
            return;
        }
        if (Hunting && Step >= Jump)
            ConclaveWatcherEyeProjectile.DrawConclaveRay(sb, Projectile.Center, _aim, Projectile.whoAmI,
                Step - Jump, Telegraph, Fire, Locked, Cycle - Step + 10, 0, false);

        Vector2 sc = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Color dark = Blood;
        Color mid = Ruby;
        Color core = Color.White;
        Color rim = Ruby;
        float charge = Hunting ? Math.Clamp((Step - Jump) / (float)Telegraph, 0f, 1f) : 0.45f;
        float size = Hunting ? 49f + 12f * charge : 42f;
        if (_fieldAnchored && Age >= DockAt)
            DrawRubyWake(sb, sc, Unit((Age - DockAt) / (float)Dock));
        EffectDrawing.DrawSolarPlanetSphere(sb, Projectile.Center, size, charge, 0f, dark, mid, core, 1f);
        EffectDrawing.DrawSphericalLightningCage(sb, sc, size * 0.57f, time * 2.1f, 0f,
            frontHalf: true, darkColor: dark, glowColor: rim, coreColor: core,
            arcCount: 3, opacity: 0.87f, thicknessPx: 1.6f);
        DrawCorona(sb, sc, size * 0.60f, time, 0.66f + 0.34f * charge);
        if (Hunting)
            EffectDrawing.DrawSharpCrossFlare(sc + _aim.ToRotationVector2() * size * 0.39f,
                _aim, 0.15f, 28f + 75f * charge, 6f, Blood, Ruby, Color.White, 0.8f);
        if (Age <= Shots * Cycle || Age >= BreakAt) return;
        float split = (Age - Shots * Cycle) / (float)Crack;
        Ring(sb, sc, 155f * (1f - split) + 28f, 0.83f, time, Color.White, split);
        for (int i = 0; i < 8; i++)
        {
            Vector2 d = (i * 2.4f).ToRotationVector2();
            Vector2 elbow = sc + d.RotatedBy(0.46f) * 11f * split;
            MinaTheWitchBoss.Stroke(sb, sc, elbow, 2f, new Color(255, 200, 175, 0));
            MinaTheWitchBoss.Stroke(sb, elbow, sc + d * 26f * split, 1.4f, new Color(255, 104, 83, 0));
        }
        EffectDrawing.DrawSharpCrossFlare(sc, 0f, 0.16f, 156f * split, 9f, Blood, Ruby, Color.White, split);
    }
}
