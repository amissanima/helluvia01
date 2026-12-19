using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTransientVfxProjectile
{
    private const int ImpactCharge = 8;

    private void TickPierce()
    {
        int victim = (int)Projectile.ai[2] - 1;
        Vector2 axis = Angle.ToRotationVector2();
        if (Age <= ImpactCharge && victim >= 0 && victim < Main.maxPlayers)
        {
            Player p = Main.player[victim];
            if (p.active && !p.dead) Projectile.Center = p.Center + axis * 32f;
        }
        if (Main.dedServ) return;
        Vector2 at = Projectile.Center;
        int tick = Age - ImpactCharge;
        var palette = EffectDrawing.MinaBossPalette.Default;
        Lighting.AddLight(at + axis * 45f, 1.6f, 0.22f, 0.10f);
        if (Age == 0)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.34f }, at);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, axis, 11f, 22f, 7, 2200f, "MinaPrimer"));
            EffectDrawing.SpawnParallaxNeedleWave(at, 19, 5f, 16f, palette.AmuletRuby, Color.White,
                drag: 0.76f, minLife: 6, maxLife: 10, coneAngle: Angle, coneSpread: 1.45f);
        }
        if (tick < 0)
        {
            ScreenPostProcessSystem.RequestFocusWarp(at, 0.9f, powerScale: 0.17f, maxRadius: 0.13f);
            return;
        }
        if (tick == 0)
        {
            MinaAudio.PlayOneShot(MinaCue.ThroughPierceHit, at);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, axis, 39f, 17f, 28, 2600f, "MinaDischarge"));
            ScreenPostProcessSystem.TriggerFisheye(at, -0.57f, 1.18f, 0.15f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(palette.AmuletRuby, 0.31f, 1, 12, at);
            EffectDrawing.SpawnParallaxNeedleWave(at, 74, 25f, 78f, palette.AmuletRuby, palette.AmuletGold,
                drag: 0.94f, minLife: 16, maxLife: 34, lengthScale: 2.1f, coneAngle: Angle, coneSpread: 1.28f);
            EffectDrawing.SpawnParallaxNeedleWave(at, 38, 45f, 106f, palette.AmuletGold, Color.White,
                drag: 0.95f, minLife: 12, maxLife: 24, lengthScale: 2.7f, coneAngle: Angle, coneSpread: 0.39f);
        }
        if (tick is 0 or 5 or 11)
        {
            Vector2 focus = at + axis * (24f + tick * 28f);
            ScreenPostProcessSystem.TriggerPixelSort(focus, tick == 0 ? 1.25f : 0.95f, Angle,
                threshold: 0.065f, streakLength: tick == 0 ? 0.46f : 0.33f, decay: 0.16f);
            if (tick > 0)
                EffectDrawing.SpawnParallaxNeedleWave(focus, 20, 18f, 64f, palette.AmuletRuby, Color.White,
                    minLife: 10, maxLife: 21, lengthScale: 1.9f, coneAngle: Angle, coneSpread: 0.91f);
        }
        if (tick >= 14) return;
        for (int i = 0; i < 5; i++)
        {
            Vector2 direction = axis.RotatedByRandom(0.58f);
            Dust dust = Dust.NewDustPerfect(at + direction * (tick * 29f + 5f),
                i % 3 == 0 ? DustID.GoldFlame : DustID.CrimsonTorch,
                direction * Main.rand.NextFloat(15f, 50f), 12, Scale: Main.rand.NextFloat(1.4f, 3.2f));
            dust.noGravity = true;
        }
    }

    private void DrawCompression(SpriteBatch sb)
    {
        float t = Age / (float)ImpactCharge;
        Vector2 p = Projectile.Center - Main.screenPosition;
        Vector2 axis = Angle.ToRotationVector2();
        Vector2 side = new(-axis.Y, axis.X);
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        float size = 146f - 118f * t;
        sb.Draw(ring, p, null, new Color(255, 78, 50, 0), Angle, ring.Size() * 0.5f,
            new Vector2(size * 0.28f / ring.Width, size / ring.Height), SpriteEffects.None, 0f);
        for (int i = -4; i <= 4; i++)
        {
            Vector2 d = axis + side * (i * 0.33f);
            MinaTheWitchBoss.Stroke(sb, p + d * (size * 0.23f), p + d * (size * 0.46f),
                1.75f, new Color(255, 155, 98, 0));
        }
        EffectDrawing.DrawSharpCrossFlare(p, Angle, 0.16f, 57f + 83f * t, 8f + 6f * t,
            Color.Black, Color.Red, Color.White, 1f, 0.45f);
    }
}
