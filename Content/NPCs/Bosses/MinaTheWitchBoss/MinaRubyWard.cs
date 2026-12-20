using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using helluvia01.Content.NPCs.Bosses.MestarienMestari;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaAmuletWardOrbProjectile
{
    private const int Shots = 15, Jump = 9, Telegraph = 29, Locked = 21, Fire = 12;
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
    internal float RubyAccentStretch => !Scattered ? 0f : RefugeAge switch
    {
        RubyAccentAt - RubyAccentSpacing or RubyAccentAt or RubyAccentAt + RubyAccentSpacing => 1.8f,
        RubyAccentAt - RubyAccentSpacing + 1 or RubyAccentAt + 1 or RubyAccentAt + RubyAccentSpacing + 1 => 1.45f,
        _ => 0f
    };
    internal float RefugeUrgency => Unit((Age - GatherAt) / (float)ThreadTicks);
    internal float RefugePresence => Age < BlastAt ? 1f : 1f - Unit((Age - BlastAt) / (float)(DockAt - BlastAt));
    internal float Reform => _fieldAnchored && SlotIndex == 0
        ? MathHelper.SmoothStep(0f, 1f, Unit((Age - BlastAt - 9f) / (DockAt - BlastAt - 9f))) : 0f;
    private const int StarCount = 34;
    private static readonly Color Ruby = new(246, 9, 39);
    private static readonly Color Blood = new(34, 0, 7);
    private Vector2 _from, _to, _fracture;
    private Vector2 _returnMotion;
    private float _aim;
    private int Age => (int)Projectile.ai[2];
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
        if (Age <= 0)
        {
            Projectile.Center = orbit;
            if (Age < 0) { Projectile.ai[2]++; return; }
            if (!boss.CanSendRuby || Main.netMode == NetmodeID.MultiplayerClient) return;
        }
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
                // Avoid firing parallel to sustained horizontal or vertical movement.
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
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.68f, Pitch = 0.28f }, Projectile.Center);
                EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 12, 8f, 26f, Ruby, Color.White,
                    minLife: 8, maxLife: 15, coneAngle: _aim, coneSpread: 0.48f);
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
        int impactAge = Age >= BlastAt ? Age - BlastAt : Age - BreakAt;
        if (_fieldAnchored && !Main.dedServ && impactAge >= 0 && impactAge < 9)
        {
            float force = impactAge < 3 ? 1f : 0.67f * (9 - impactAge) / 6f;
            ScreenPostProcessSystem.RequestFocusWarp(_fracture, force, powerScale: 0.27f,
                maxRadius: 0.235f, chroma: 0.003f, rise: 0.90f, fall: 0.36f);
        }
        if (_fieldAnchored && Age == BreakAt && Main.netMode == NetmodeID.Server)
            Projectile.netUpdate = true;
        if (_fieldAnchored && !_fracturePlayed && !Main.dedServ && Age >= BreakAt && Age < BreakAt + 9)
        {
            _fracturePlayed = true;
            RubyImpact(monochromeShatter: true);
            ShakeRuby(17f);
            ScreenPostProcessSystem.TriggerPixelSort(_fracture, 0.83f, _aim, 0.14f, 0.26f, 0.19f);

            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f }, _fracture);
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
            if (!Main.dedServ)
                ScreenPostProcessSystem.TriggerFisheye(Main.LocalPlayer.Center, -0.105f, 1.13f, 0.16f);
            EnsureNodes();
            if (!Main.dedServ && Inhale > 0f)
                ScreenPostProcessSystem.RequestFocusWarp(_fracture, Inhale * Inhale,
                    powerScale: 0.19f, maxRadius: 0.32f, chroma: 0.001f, rise: 0.6f, fall: 0.36f);
            if (!Main.dedServ && Age == GatherAt + Gather - 9)
            {
                ShakeRuby(9f);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.28f }, _fracture);
                EffectDrawing.SpawnParallaxNeedleWave(_fracture, 23, 5f, 18f, Ruby, Color.White);
            }
            if (Age == GatherAt && !Main.dedServ) SoundEngine.PlaySound(SoundID.Item29, _fracture);
            return;
        }
        if (Age < BlastAt || !_fieldAnchored) return;
        if (Age < DockAt)
        {
            boss.OpenStars(Projectile.whoAmI);
            if (Age == BlastAt && Main.netMode != NetmodeID.MultiplayerClient)
            {
                // Put the phase snapshot ahead of the owner hit on the same ordered connection.
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncProjectile, number: Projectile.whoAmI);
                ResolveRefugeBlast(boss);
            }
            // Extra AI can advance a peer past the exact tick; do not tie hurt to this cue.
            if (!_blastPlayed && !Main.dedServ)
            {
                _blastPlayed = true;
                PlayRefugeBlast();
            }
            return;
        }
        float back = (Age - DockAt) / (float)Dock;
        Vector2 lastCenter = Projectile.Center;
        Projectile.Center = Vector2.SmoothStep(_fracture, orbit, Math.Clamp(back, 0f, 1f));
        _returnMotion = Projectile.Center - lastCenter;
        if (back >= 1f)
        {
            Projectile.ai[2] = -Cooldown;
            _fieldAnchored = false;
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
        }
    }

    private void RubyImpact(bool monochromeShatter = false)
    {
        if (Main.dedServ) return;
        Vector2 eye = Main.LocalPlayer.Center;
        ScreenPostProcessSystem.MinaImpact(true, monochromeShatter);
        ScreenPostProcessSystem.TriggerFisheye(eye, -0.51f, 1.13f, 0.21f);
        ScreenPostProcessSystem.TriggerEdgeDepth(eye, 0.64f, 1.19f, 0.18f);
    }

    private void PlayRefugeBlast()
    {
        ShakeRuby(31f);
        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.41f, Volume = 1.20f }, _fracture);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.18f }, _fracture);
        RubyImpact();
        ScreenPostProcessSystem.RubyRelease(_fracture);
        for (int i = 0; i < 24; i++)
        {
            float angle = i * MathHelper.TwoPi / 24f;
            Vector2 edge = _fracture + angle.ToRotationVector2() * (RefugeRadius + 12f);
            EffectDrawing.SpawnParallaxNeedleWave(edge, 6, 24f, 89f, Ruby, Color.White, drag: 0.954f,
                minLife: 18, maxLife: 36, lengthScale: 1.75f, coneAngle: angle, coneSpread: 0.43f);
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
                // Only the server classifies positions at BlastAt; the owner runs Terraria's Hurt once.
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
        Color dark = SlotIndex == 2 ? new Color(83, 88, 115) : SlotIndex == 1 ? Color.Black : Blood;
        Color mid = SlotIndex == 2 ? new Color(214, 224, 255) : SlotIndex == 1 ? new Color(13, 7, 24) : Ruby;
        Color core = SlotIndex == 1 ? new Color(68, 45, 82) : Color.White;
        Color rim = SlotIndex == 1 ? new Color(169, 131, 207) : mid;
        float charge = Hunting ? Math.Clamp((Step - Jump) / (float)Telegraph, 0f, 1f) : 0.45f;
        float size = Hunting ? 49f + 12f * charge : 42f;
        if (SlotIndex == 0 && _fieldAnchored && Age >= DockAt)
            DrawRubyWake(sb, sc, Unit((Age - DockAt) / (float)Dock));
        EffectDrawing.DrawSolarPlanetSphere(sb, Projectile.Center, size, charge, SlotIndex * 3.1f, dark, mid, core, 1f);
        EffectDrawing.DrawSphericalLightningCage(sb, sc, size * 0.57f, time * 2.1f, SlotIndex * 1.7f,
            frontHalf: true, darkColor: dark, glowColor: rim, coreColor: core,
            arcCount: 3, opacity: 0.87f, thicknessPx: 1.6f);
        if (SlotIndex == 0)
        {
            DrawCorona(sb, sc, size * 0.60f, time, 0.66f + 0.34f * charge);
            if (Hunting)
                EffectDrawing.DrawSharpCrossFlare(sc + _aim.ToRotationVector2() * size * 0.39f,
                    _aim, 0.15f, 28f + 75f * charge, 6f, Blood, Ruby, Color.White, 0.8f);
        }
        if (SlotIndex != 0 || Age <= Shots * Cycle || Age >= BreakAt) return;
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