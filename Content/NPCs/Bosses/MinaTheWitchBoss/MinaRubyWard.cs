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
    private const int Gather = 78, Dock = 36, Cooldown = 40 * 60;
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
            Projectile.netUpdate = Main.netMode != NetmodeID.MultiplayerClient;
            if (!Main.dedServ) SoundEngine.PlaySound(SoundID.Shatter, _fracture);
        }
        if (Age == BreakAt)
        {
            ScreenPostProcessSystem.MinaImpact(true);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f }, _fracture);
                EffectDrawing.SpawnParallaxNeedleWave(_fracture, 66, 13f, 46f, Ruby, Color.White);
            }
        }
        if (Scattered)
        {
            boss.OpenStars();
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
        if (SlotIndex != 0 || Age <= Shots * Cycle || Age >= BreakAt) return;
        float split = (Age - Shots * Cycle) / (float)Crack;
        for (int i = 0; i < 8; i++)
        {
            Vector2 d = (i * 2.4f).ToRotationVector2();
            Vector2 elbow = sc + d.RotatedBy(0.46f) * 11f * split;
            MinaTheWitchBoss.Stroke(sb, sc, elbow, 2f, new Color(255, 200, 175, 0));
            MinaTheWitchBoss.Stroke(sb, elbow, sc + d * 26f * split, 1.4f, new Color(255, 104, 83, 0));
        }
        EffectDrawing.DrawSharpCrossFlare(sc, 0f, 0.16f, 156f * split, 9f, Blood, Ruby, Color.White, split);
    }

    private void DrawConstellation(SpriteBatch sb)
    {
        int age = Age - BreakAt;
        float recall = Math.Clamp((Age - GatherAt) / (float)Gather, 0f, 1f);
        float pull = MathHelper.SmoothStep(0f, 1f, Math.Clamp((recall - 0.24f) / 0.76f, 0f, 1f));
        Vector2 origin = _fracture - Main.screenPosition;
        Vector2 center = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 extent = (center + new Vector2(500f)) / Main.GameViewMatrix.Zoom;
        Span<Vector2> points = stackalloc Vector2[StarCount];
        for (int i = 0; i < StarCount; i++)
        {
            float phase = i * 2.399963f + Projectile.identity * 0.27f;
            Vector2 dir = phase.ToRotationVector2();
            float radius = MathF.Sqrt((i + 0.5f) / StarCount);
            float flight = 1f - MathF.Pow(1f - Math.Clamp(age / (32f + i % 13), 0f, 1f), 4f);
            Vector2 goal = center + dir * extent * radius + (phase + age * 0.013f).ToRotationVector2() * 14f;
            points[i] = Vector2.Lerp(origin, goal, flight * (1f - pull));
        }
        if (recall > 0f)
        {
            float join = Math.Clamp(recall * 5f, 0f, 1f);
            for (int i = 1; i < StarCount; i++)
            {
                int parent = Math.Max(0, i - (i > 13 ? 13 : i > 5 ? 5 : 3));
                Vector2 end = Vector2.Lerp(points[i], points[parent], join);
                MinaTheWitchBoss.Stroke(sb, points[i], end, 2.5f, new Color(168, 0, 22, 0) * (0.34f * (1f - pull)));
                MinaTheWitchBoss.Stroke(sb, points[i], end, 0.95f, new Color(255, 63, 79, 0) * (0.85f * (1f - pull)));
            }
        }
        Texture2D glow = EffectDrawing.SoftBloomCircle;
        for (int i = 0; i < StarCount; i++)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(age * (0.085f + i % 4 * 0.019f) + i * 4.3f);
            Vector2 p = points[i];
            float opacity = (0.42f + 0.58f * pulse) * (1f - pull);
            sb.Draw(glow, p, null, EffectDrawing.Emission(Ruby, 0.32f * opacity), 0f,
                glow.Size() * 0.5f, (23f + pulse * 16f) / glow.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(p, i * 0.11f, 0.15f, 19f + pulse * 30f,
                2.5f + pulse * 2.3f, Blood, Ruby, new Color(255, 151, 147), opacity, 0.69f);
        }
        if (pull > 0f)
            EffectDrawing.DrawSolarPlanetSphere(sb, _fracture, 42f * pull, pull, 0f, Blood, Ruby, Color.White, pull);
    }
}
