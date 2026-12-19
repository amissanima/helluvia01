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
    private const int Gather = 166, Dock = 36, Cooldown = 40 * 60;
    private const int StarCount = 34;
    private static readonly Color Ruby = new(246, 9, 39);
    private static readonly Color Blood = new(34, 0, 7);
    private Vector2 _from, _to, _fracture;
    private float _aim;
    private int Age => (int)Projectile.ai[2];
    private int Step => (Age - 1) % Cycle;
    private bool Hunting => SlotIndex == 0 && Age > 0 && Age <= Shots * Cycle;
    private bool Firing => Hunting && Step >= Jump + Telegraph;
    internal bool Scattered => SlotIndex == 0 && Age >= BreakAt && Age < GatherAt + Gather;

    internal void DebugStart(bool shatter)
    {
        Projectile.ai[2] = shatter ? Shots * Cycle : 0;
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(_from);
        writer.WriteVector2(_to);
        writer.WriteVector2(_fracture);
        writer.Write(_aim);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _from = reader.ReadVector2();
        _to = reader.ReadVector2();
        _fracture = reader.ReadVector2();
        _nodes = null;
        _aim = reader.ReadSingle();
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
            _fracture = Projectile.Center;
            // Reuse the synchronized jump endpoints after the final shot.
            _from = boss.NPC.target < Main.maxPlayers ? Main.player[boss.NPC.target].Center : _fracture;
            _to = Main.netMode == NetmodeID.SinglePlayer
                ? (new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f + new Vector2(500f)) / Main.GameViewMatrix.Zoom
                : new Vector2(1460f, 1040f);
            _nodes = null;
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
            if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Shatter, _fracture);
        }
        if (Age == BreakAt)
        {
            ScreenPostProcessSystem.MinaImpact(true);
            if (!Main.dedServ)
            {
                ShakeRuby(17f);
                ScreenPostProcessSystem.TriggerPixelSort(_fracture, 0.83f, _aim, 0.14f, 0.26f, 0.19f);
                ScreenPostProcessSystem.TriggerFisheye(_fracture, -0.34f, 0.74f, 0.17f);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f }, _fracture);
                EffectDrawing.SpawnParallaxNeedleWave(_fracture, 66, 13f, 46f, Ruby, Color.White);
            }
        }
        if (Scattered)
        {
            boss.OpenStars();
            EnsureNodes();
            if (!Main.dedServ && Age == GatherAt + Gather - 9)
            {
                ShakeRuby(9f);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.28f }, _fracture);
                EffectDrawing.SpawnParallaxNeedleWave(_fracture, 23, 5f, 18f, Ruby, Color.White);
            }
            if (Age == GatherAt && !Main.dedServ) SoundEngine.PlaySound(SoundID.Item29, _fracture);
            return;
        }
        if (Age < GatherAt + Gather) return;
        float back = (Age - GatherAt - Gather) / (float)Dock;
        Projectile.Center = Vector2.SmoothStep(_fracture, orbit, Math.Clamp(back, 0f, 1f));
        if (back >= 1f)
        {
            Projectile.ai[2] = -Cooldown;
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
        }
    }

    private void DrawWard(SpriteBatch sb)
    {
        if (Scattered) { DrawConstellation(sb); return; }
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
