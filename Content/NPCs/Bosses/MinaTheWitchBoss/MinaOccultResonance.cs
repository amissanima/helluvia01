#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

// One reusable alpha-only atlas, derived from Mina's existing sprite. No
// shader compilation, render target switches or extra sprite assets.
public sealed class MinaResonanceArt : ModSystem
{
    private static Texture2D? _source, _mask;

    internal static Texture2D? Mask(Texture2D source)
    {
        if (Main.dedServ) return null;
        if (ReferenceEquals(_source, source)) return _mask;
        _mask?.Dispose();
        _mask = null;
        _source = source;
        if (source.Format != SurfaceFormat.Color) return null;
        try
        {
            var pixels = new Color[source.Width * source.Height];
            source.GetData(pixels);
            for (int i = 0; i < pixels.Length; i++)
            {
                byte alpha = pixels[i].A;
                pixels[i] = new Color(alpha, alpha, alpha, alpha);
            }
            _mask = new Texture2D(source.GraphicsDevice, source.Width, source.Height);
            _mask.SetData(pixels);
        }
        catch (Exception)
        {
            _mask?.Dispose();
            _mask = null; // The normal sprite and colored effects remain available.
        }
        return _mask;
    }

    public override void Unload()
    {
        var mask = _mask;
        _mask = _source = null;
        if (mask != null) Main.QueueMainThreadAction(mask.Dispose);
    }
}

public sealed partial class MinaTheWitchBoss
{
    private const float ResonanceRise = 0.13f, ResonanceFall = 0.075f;
    private readonly float[] _resonance = new float[3];
    private ulong _resonanceSeen;
    private int _resonanceSlot = -1;
    private float _resonanceTarget;

    private static readonly EffectDrawing.MinaBossPalette[] WardPalettes =
    [
        new(new(25, 2, 9), new(103, 6, 28), new(246, 35, 68), new(255, 25, 43),
            new(255, 165, 132), new(255, 132, 119), new(255, 240, 231)),
        new(new(4, 2, 11), new(27, 19, 52), new(133, 110, 192), new(87, 65, 135),
            new(230, 231, 255), new(200, 192, 246), new(253, 251, 255)),
        new(new(13, 21, 39), new(87, 137, 178), new(190, 231, 255), new(228, 242, 255),
            new(255, 235, 248), new(225, 245, 255), Color.White)
    ];

    internal void ObserveWardResonance(int slot, float strength)
    {
        if (Main.dedServ || (uint)slot >= 3) return;
        _resonanceSlot = slot;
        _resonanceSeen = Main.GameUpdateCount;
        _resonanceTarget = Math.Clamp(strength, 0f, 1f);
    }

    private void TickWardResonance()
    {
        if (Main.dedServ) return;
        bool live = _resonanceSlot >= 0 && Main.GameUpdateCount - _resonanceSeen <= 2 &&
            _state != BossPhaseState.DeathSupernova;
        for (int i = 0; i < 3; i++)
        {
            float target = live && _resonanceSlot == i ? _resonanceTarget : 0f;
            _resonance[i] = MathHelper.Lerp(_resonance[i], target,
                target > _resonance[i] ? ResonanceRise : ResonanceFall);
            if (_resonance[i] < 0.004f) _resonance[i] = 0f;
        }
    }

    private EffectDrawing.MinaBossPalette ResonantPalette()
    {
        var p = Visuals.Palette;
        for (int i = 0; i < 3; i++)
        {
            float t = _resonance[i];
            if (t <= 0f) continue;
            var q = WardPalettes[i];
            p = new EffectDrawing.MinaBossPalette(
                Color.Lerp(p.ObsidianVoid, q.ObsidianVoid, t),
                Color.Lerp(p.DeepViolet, q.DeepViolet, t),
                Color.Lerp(p.ArcaneViolet, q.ArcaneViolet, t),
                Color.Lerp(p.AmuletRuby, q.AmuletRuby, t),
                Color.Lerp(p.AmuletGold, q.AmuletGold, t),
                Color.Lerp(p.EyeAmber, q.EyeAmber, t),
                Color.Lerp(p.HotCore, q.HotCore, t));
        }
        return p;
    }

    private void ResonantNeedlePath(Vector2 from, Vector2 to, bool palm) =>
        NeedlePath(from, to, palm, palette: _resonance[0] + _resonance[1] + _resonance[2] > 0.01f
            ? ResonantPalette() : null);

    // Local-only accents, deliberately kept within roughly one sprite height
    // so they cannot be mistaken for a ward's damaging area or refuge ring.
    private void DrawResonanceAura(SpriteBatch sb, Vector2 center, Vector2 amulet, float time)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ray = EffectDrawing.SoftSharpDiamond;
        float ruby = _resonance[0], umbra = _resonance[1], ivory = _resonance[2];
        float speed = Math.Clamp(NPC.velocity.Length() / 42f, 0f, 1f);
        Vector2 wake = -NPC.velocity.SafeNormalize(Vector2.UnitY) * (25f * speed);

        if (ruby > 0.01f)
        {
            Color red = WardPalettes[0].AmuletRuby;
            sb.Draw(bloom, amulet, null, EffectDrawing.Emission(red, ruby * 0.34f),
                0f, bloom.Size() * 0.5f, 96f / bloom.Width, SpriteEffects.None, 0f);
            for (int i = 0; i < 5; i++)
            {
                float cycle = (Main.GameUpdateCount % 22) / 22f + i * 0.2f;
                float u = cycle - MathF.Floor(cycle);
                float pulse = MathF.Sin(u * MathHelper.Pi) * ruby;
                float angle = time * 2.1f + i * 2.399963f;
                Vector2 a = center + angle.ToRotationVector2() * (34f + 15f * u);
                Vector2 b = center + (angle + 0.66f).ToRotationVector2() * (52f + 15f * u) + wake;
                EffectDrawing.DrawUltraHDLightning(sb, a, b, i * 8.3f + 2f, 1.8f,
                    13f + 8f * speed, pulse * 0.66f, new Color(46, 0, 9), red,
                    new Color(255, 218, 198), spawnBranches: false, tetherTime: time);
            }
        }

        if (umbra > 0.01f)
        {
            sb.Draw(bloom, center, null, Color.Black * (0.50f * umbra), 0f,
                bloom.Size() * 0.5f, 164f / bloom.Width, SpriteEffects.None, 0f);
            for (int i = 0; i < 9; i++)
            {
                float u = (time * 0.7f + i / 9f) % 1f;
                float a = i * 2.399963f + time * 1.25f + u * 0.9f;
                Vector2 axis = a.ToRotationVector2();
                Vector2 p = center + axis * (86f - 48f * u) + wake * (1f - u);
                float light = umbra * MathF.Sin(u * MathHelper.Pi);
                sb.Draw(ray, p, null, EffectDrawing.Emission(new Color(214, 221, 255), 0.60f * light),
                    a, ray.Size() * 0.5f, new Vector2(22f + 10f * speed, 3.5f) / ray.Size(), SpriteEffects.None, 0f);
            }
        }

        if (ivory > 0.01f)
        {
            Color cool = new(145, 217, 255), rose = new(255, 174, 222);
            sb.Draw(bloom, center, null, EffectDrawing.Emission(Color.White, 0.20f * ivory),
                0f, bloom.Size() * 0.5f, 115f / bloom.Width, SpriteEffects.None, 0f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.399963f - time * 1.35f;
                float depth = 0.5f + 0.5f * MathF.Sin(a);
                Vector2 p = center + new Vector2(MathF.Cos(a) * 60f, MathF.Sin(a) * 43f) + wake * depth;
                float len = 24f + 18f * depth + 20f * speed;
                float alpha = ivory * (0.3f + 0.52f * depth);
                Vector2 normal = (a + MathHelper.PiOver2).ToRotationVector2();
                sb.Draw(ray, p + normal * 2f, null, EffectDrawing.Emission(cool, alpha * 0.64f),
                    a, ray.Size() * 0.5f, new Vector2(len, 5f) / ray.Size(), SpriteEffects.None, 0f);
                sb.Draw(ray, p - normal * 2f, null, EffectDrawing.Emission(rose, alpha * 0.58f),
                    a, ray.Size() * 0.5f, new Vector2(len, 5f) / ray.Size(), SpriteEffects.None, 0f);
                sb.Draw(ray, p, null, EffectDrawing.Emission(Color.White, alpha),
                    a, ray.Size() * 0.5f, new Vector2(len, 2f) / ray.Size(), SpriteEffects.None, 0f);
            }
        }
    }

    private void DrawResonanceContour(SpriteBatch sb, Texture2D? mask, Vector2 center,
        Rectangle frame, Vector2 origin, float scale)
    {
        if (mask == null) return;
        float umbra = _resonance[1], ivory = _resonance[2];
        if (umbra > 0.01f)
        {
            for (int k = 0; k < 6; k++)
                sb.Draw(mask, center + (k * MathHelper.TwoPi / 6f).ToRotationVector2() * 2.3f,
                    frame, EffectDrawing.Emission(new Color(228, 233, 255), 0.45f * umbra),
                    NPC.rotation, origin, scale, CurrentSpriteEffects, 0f);
            sb.Draw(mask, center, frame, Color.Black * umbra, NPC.rotation, origin, scale,
                CurrentSpriteEffects, 0f);
        }
        if (ivory > 0.01f)
        {
            Vector2 side = new Vector2(2.2f, 0f).RotatedBy(NPC.rotation);
            sb.Draw(mask, center - side, frame, EffectDrawing.Emission(new Color(129, 214, 255), 0.72f * ivory),
                NPC.rotation, origin, scale, CurrentSpriteEffects, 0f);
            sb.Draw(mask, center + side, frame, EffectDrawing.Emission(new Color(255, 182, 218), 0.67f * ivory),
                NPC.rotation, origin, scale, CurrentSpriteEffects, 0f);
        }
    }
}
