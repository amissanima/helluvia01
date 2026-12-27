#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle GelspireRubyGelParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(84, 8, 36),
        MainColor = new Color(245, 42, 112),
        CoreColor = new Color(255, 220, 234),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle GelspireVioletGelParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(48, 12, 92),
        MainColor = new Color(176, 62, 255),
        CoreColor = new Color(242, 218, 255),
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    private struct GelspireTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = BounceRing, 2 = PrismSplitBurst
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public bool IsRuby;
        public int Age;
        public int MaxAge;
    }

    private const int MaxGelspireVfx = 48;
    private static readonly GelspireTransientVfx[] _gelspireVfx = new GelspireTransientVfx[MaxGelspireVfx];
    private static int _gelspireVfxCursor;

    public static void SpawnGelspireBounceRing(Vector2 worldPos, float angle, bool isRuby, int bounceLevel)
    {
        if (Main.dedServ)
            return;

        _gelspireVfx[_gelspireVfxCursor] = new GelspireTransientVfx
        {
            Active = true, Kind = 1, WorldPos = worldPos, Angle = angle,
            RadiusPx = 36f + bounceLevel * 12f, IsRuby = isRuby, Age = 0, MaxAge = 14
        };
        _gelspireVfxCursor = (_gelspireVfxCursor + 1) % MaxGelspireVfx;
    }

    public static void SpawnGelspirePrismSplit(Vector2 worldPos, float angle)
    {
        if (Main.dedServ)
            return;

        _gelspireVfx[_gelspireVfxCursor] = new GelspireTransientVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = angle,
            RadiusPx = 92f, IsRuby = false, Age = 0, MaxAge = 18
        };
        _gelspireVfxCursor = (_gelspireVfxCursor + 1) % MaxGelspireVfx;
    }

    internal static void ClearGelspireVfx() => Array.Clear(_gelspireVfx, 0, _gelspireVfx.Length);

    internal static void UpdateGelspireVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxGelspireVfx; i++)
        {
            if (!_gelspireVfx[i].Active) continue;
            _gelspireVfx[i].Age++;
            if (_gelspireVfx[i].Age >= _gelspireVfx[i].MaxAge)
                _gelspireVfx[i].Active = false;
        }
    }

    public static void DrawGelspireDrawVfx(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        bool isPrismShot)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.0f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = crossbowWorld - Main.screenPosition + fwd * 28f;

        Color ruby = new(245, 42, 112);
        Color violet = new(176, 62, 255);
        Color whiteCore = new(255, 236, 250);
        Color col = isPrismShot ? violet : Color.Lerp(ruby, violet, t);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        sb.Draw(bloom, muzzle, null, Emission(col, 0.55f * ease), 0f, bloom.Size() * 0.5f, MathHelper.Lerp(18f, 44f, ease) / bloom.Width, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(62f, 16f, ease);
        Vector2 s25 = new((ringD * 0.36f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(col, 0.85f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        if (isPrismShot)
        {
            sb.Draw(diamond, muzzle, null, Emission(whiteCore, 0.90f * ease), aimAngle + MathHelper.PiOver4, diamond.Size() * 0.5f, new Vector2(26f / diamond.Width, 14f / diamond.Height), SpriteEffects.None, 0f);
        }
        else
        {
            float sightLen = MathHelper.Lerp(80f, 340f, ease);
            sb.Draw(ribbon, muzzle, null, Emission(col, 0.42f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, 3.5f / ribbon.Height), SpriteEffects.None, 0f);
        }

        Vector2 barPos = crossbowWorld - Main.screenPosition + new Vector2(-16f, 28f);
        sb.Draw(ribbon, barPos, null, Surface(new Color(14, 6, 20), 0.82f), 0f, ribOrig, new Vector2(32f / ribbon.Width, 4.5f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barPos, null, Emission(col, 0.95f), 0f, ribOrig, new Vector2((32f * t) / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
    }

    public static void DrawGelspireBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        int bounces,
        bool isSplitChild,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        bool isRuby = (bounces % 2 == 0);
        Color darkCol = isRuby ? new Color(58, 6, 26) : new Color(34, 8, 68);
        Color mainCol = isRuby ? new Color(248, 42, 114) : new Color(178, 62, 255);
        Color coreCol = new(255, 236, 252);

        float widthBoost = 1f + bounces * 0.08f;

        DrawSeamlessTaperedTrailMesh(
            sb,
            headWorld: headWorld,
            trailWorld: trailWorld,
            maxWidthPx: (isSplitChild ? 7.5f : 9.5f) * widthBoost,
            darkOutlineColor: darkCol,
            primaryGlowColor: mainCol,
            coreGlowColor: coreCol,
            opacity: 0.84f,
            darkAlpha: 0.62f,
            widthTaperPower: 1.50f,
            alphaFadePower: 1.75f,
            coreWidthRatio: 0.34f,
            headOverlapPx: 3.5f,
            transformMatrix: view
        );

        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Texture2D star = PointedStarRay;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();

        float lenHead = (32f + bounces * 3.0f) * (isSplitChild ? 0.86f : 1f);
        float wHead = (6.0f + bounces * 0.7f) * (isSplitChild ? 0.86f : 1f);

        sb.Draw(bloom, headScreen, null, Emission(mainCol, 0.52f + bounces * 0.06f), 0f, bloom.Size() * 0.5f, (24f + bounces * 4f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 2f, null, Surface(darkCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((lenHead * 1.12f) / diamond.Width, (wHead * 1.46f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 2f, null, Emission(mainCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(lenHead / diamond.Width, wHead / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 4f, null, Emission(coreCol, 0.98f), angle, star.Size() * 0.5f, new Vector2((lenHead * 0.78f) / star.Width, (wHead * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    public static void DrawGelspirePrism(
        SpriteBatch sb,
        Vector2 prismWorld,
        float open01,
        float splitFlash,
        float seed)
    {
        if (Main.dedServ || open01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = prismWorld - Main.screenPosition;

        Color darkBg = new(24, 6, 44);
        Color ruby = new(248, 42, 114);
        Color violet = new(176, 62, 255);
        Color whiteCore = new(255, 240, 252);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float pulse = 1f + 0.08f * MathF.Sin(time * 7.5f + seed) + 0.32f * splitFlash;
        float r = 34f * open01 * pulse;

        sb.Draw(bloom, center, null, Surface(darkBg, 0.55f * open01), 0f, bloom.Size() * 0.5f, (r * 2.8f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, center, null, Emission(violet, (0.45f + 0.38f * splitFlash) * open01), 0f, bloom.Size() * 0.5f, (r * 2.5f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, center, null, Emission(Color.Lerp(violet, ruby, 0.5f + 0.5f * MathF.Sin(time * 4f)), (0.72f + 0.25f * splitFlash) * open01), time * 1.4f, shock.Size() * 0.5f, (112f * open01) / shock.Width, SpriteEffects.None, 0f);

        float rot = time * 1.8f + seed;
        sb.Draw(diamond, center, null, Surface(darkBg, 0.96f * open01), rot, diamond.Size() * 0.5f, new Vector2((r * 1.85f) / diamond.Width, (r * 1.15f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(violet, 0.92f * open01), rot, diamond.Size() * 0.5f, new Vector2((r * 1.62f) / diamond.Width, (r * 0.92f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, Emission(ruby, 0.88f * open01), rot + MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((r * 1.38f) / diamond.Width, (r * 0.72f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, center, null, Emission(whiteCore, (0.85f + 0.15f * splitFlash) * open01), -rot * 1.5f, star.Size() * 0.5f, new Vector2((r * 1.55f) / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, center, null, Emission(whiteCore, (0.85f + 0.15f * splitFlash) * open01), -rot * 1.5f + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((r * 1.55f) / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllGelspireWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        Texture2D shock = SoftShockwaveRing;
        for (int i = 0; i < MaxGelspireVfx; i++)
        {
            ref readonly GelspireTransientVfx v = ref _gelspireVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.3f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.3f);
            Vector2 sc = v.WorldPos - Main.screenPosition;
            Color mainCol = v.IsRuby ? new Color(248, 42, 114) : new Color(178, 62, 255);
            Color coreCol = new(255, 236, 252);

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(16f, v.RadiusPx * 2f, ease);
                sb.Draw(shock, sc, null, Emission(mainCol, 0.88f * fade), 0f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 1.65f, 7f, new Color(36, 8, 52), mainCol, coreCol, fade, 0.55f);
            }
            else if (v.Kind == 2)
            {
                float d = MathHelper.Lerp(26f, v.RadiusPx * 2.2f, ease);
                sb.Draw(shock, sc, null, Emission(new Color(178, 62, 255), 0.92f * fade), 0f, shock.Size() * 0.5f, d / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sc, null, Emission(new Color(248, 42, 114), 0.85f * fade), 0f, shock.Size() * 0.5f, (d * 0.72f) / shock.Width, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sc, v.Angle, p, v.RadiusPx * 2.0f, 13f, new Color(36, 8, 52), new Color(248, 42, 114), coreCol, fade, 0.82f);
            }
        }

        sb.End();
    }
}

public sealed class GelspireVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawGelspireAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawGelspireAfterProjectiles;
        EffectDrawing.ClearGelspireVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearGelspireVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateGelspireVfx();

    private static void DrawGelspireAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllGelspireWorldVfx(Main.spriteBatch);
    }
}
