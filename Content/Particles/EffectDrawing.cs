#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

// Both materials use a premultiplied texture in Terraria's AlphaBlend batch.
public static class EffectDrawing
{
    public static class GlowPresets
    {
        // 1. SolarisExecutioner — раскалённое золото + глубокий солнечный янтарь
        public static readonly GlowStyleProfile SolarisBlade = new(
            ShaderKey: null,
            PrimaryColor: new Color(255, 205, 70),
            SecondaryColor: new Color(255, 110, 18),
            Intensity: 1.25f,
            Spread: 0.30f,
            BloomOpacity: 0.48f,
            HaloRadiusMult: 1.25f,
            CenterBias: 0.15f,
            PulseSpeed: 5.5f,
            PulseAmplitude: 0.12f,
            TightContour: true
        );

        public static readonly GlowStyleProfile SolarisRift = new(
            ShaderKey: "helluvia01:SolarRiftShader",
            PrimaryColor: new Color(255, 200, 56),
            SecondaryColor: new Color(255, 92, 10),
            Intensity: 1.75f,
            Spread: 0.75f
        );

        // 2. CrimsonAvenger — кровавый багрянец + тёмно-вишнёвый ореол
        public static readonly GlowStyleProfile CrimsonBlade = new(
            ShaderKey: null,
            PrimaryColor: new Color(235, 35, 55),
            SecondaryColor: new Color(130, 10, 25),
            Intensity: 1.15f,
            Spread: 0.35f,
            BloomOpacity: 0.45f,
            HaloRadiusMult: 1.20f,
            CenterBias: 0.15f,
            PulseSpeed: 4.0f,
            PulseAmplitude: 0.10f,
            TightContour: true
        );

        // 3. SakuraKatana — нежно-розовый цвет сакуры + сиреневый отблеск
        public static readonly GlowStyleProfile SakuraBlade = new(
            ShaderKey: null,
            PrimaryColor: new Color(245, 145, 220),
            SecondaryColor: new Color(175, 95, 235),
            Intensity: 1.05f,
            Spread: 0.32f,
            BloomOpacity: 0.42f,
            HaloRadiusMult: 1.15f,
            CenterBias: 0.15f,
            PulseSpeed: 3.2f,
            PulseAmplitude: 0.08f,
            TightContour: true
        );

        // 4. SolarisExecutioner — полумесяц 4-го удара и звёздные взрывы
        public static readonly GlowStyleProfile SolarisCrescent = new(
            ShaderKey: null,
            PrimaryColor: new Color(255, 195, 55),
            SecondaryColor: new Color(255, 95, 12),
            Intensity: 1.18f,
            Spread: 0.50f
        );

        // 5. Cataclysmic — огненный луч в духе Moon Lord и ядро взрыва
        public static readonly GlowStyleProfile CataclysmicBeam = new(
            ShaderKey: null,
            PrimaryColor: new Color(255, 130, 28),
            SecondaryColor: new Color(235, 35, 10),
            Intensity: 2.45f,
            Spread: 0.42f,
            BloomOpacity: 0.55f,
            HaloRadiusMult: 1.55f,
            CenterBias: 0.5f,
            CoreWhiteness: 0.65f,
            CoreOpacity: 1.0f,
            PulseSpeed: 36f,
            PulseAmplitude: 0.28f,
            WorldLight: new Vector3(1.25f, 0.45f, 0.12f)
        );

        // 6. Chrono — бирюзовая энергия времени и пространственные разломы
        public static readonly GlowStyleProfile ChronoStasis = new(
            ShaderKey: null,
            PrimaryColor: new Color(80, 245, 225),
            SecondaryColor: new Color(25, 110, 235),
            Intensity: 1.40f,
            Spread: 0.45f,
            BloomOpacity: 0.55f,
            HaloRadiusMult: 1.50f,
            CenterBias: 0.5f,
            CoreWhiteness: 0.72f,
            CoreOpacity: 1.0f,
            PulseSpeed: 24f,
            PulseAmplitude: 0.10f,
            WorldLight: new Vector3(0.25f, 1.05f, 0.95f)
        );

        // 7. Voidborn — глубокий ультрафиолет, пурпурная плазма и белое разрывное ядро
        public static readonly GlowStyleProfile VoidEclipse = new(
            ShaderKey: null,
            PrimaryColor: new Color(185, 75, 255),
            SecondaryColor: new Color(65, 15, 135),
            Intensity: 1.45f,
            Spread: 0.50f,
            BloomOpacity: 0.60f,
            HaloRadiusMult: 1.60f,
            CenterBias: 0.5f,
            CoreWhiteness: 0.78f,
            CoreOpacity: 1.0f,
            PulseSpeed: 18f,
            PulseAmplitude: 0.12f,
            WorldLight: new Vector3(0.65f, 0.20f, 1.15f)
        );
    }

    public sealed record GlowStyleProfile(
        string? ShaderKey = null,               // null = SoftBloomCircle, иначе ключ HLSL-шейдера
        Color PrimaryColor = default,           // Основной цвет свечения
        Color SecondaryColor = default,         // Цвет внешнего мягкого ореола
        float Intensity = 1.15f,                // Общий множитель яркости
        float Spread = 0.45f,                   // Ширина контурного ореола
        float BloomOpacity = 0.40f,             // Прозрачность фонового круглого блума (0 = без фонового круга)
        float HaloRadiusMult = 1.35f,           // Диаметр фонового круглого блума относительно размера объекта
        float CenterBias = 0.45f,               // Сдвиг центра блума: 0 = геометрический центр спрайта, 1 = точка origin (рукоять)
        float CoreWhiteness = 0.38f,            // Насколько сильно ядро уходит в белый (0..1)
        float CoreOpacity = 0.92f,              // Яркость центрального ядра
        float PulseSpeed = 0f,                  // Скорость пульсации
        float PulseAmplitude = 0.12f,           // Амплитуда пульсации
        Vector3? WorldLight = null,             // Цвет динамического света Terraria (null = не светить в мир)
        bool TightContour = false,     
        Vector2? BloomAnchor = null // Нормализованная точка (0..1, 0..1) на текстуре для центра круглого блума; null = авто          // true = плотный контур без растяжения от рукояти (для пиксельного оружия)
    );

    private static readonly Dictionary<string, Asset<Texture2D>> textures = new(StringComparer.Ordinal);
    private static Texture2D? _softBloomCircle;
    private static Texture2D? _softBeamRibbon;
    private static Texture2D? _softVortexSwirl;
    private static Texture2D? _softDiamondShard;



    internal static Asset<Texture2D> Texture(string path)
    {
        if (!textures.TryGetValue(path, out var asset))
        {
            asset = ModContent.Request<Texture2D>(path);
            textures.Add(path, asset);
        }
        return asset;
    }

    private static Texture2D softSpot;
    private static Texture2D ray;
    internal static Texture2D TaperedRay
    {
        get
        {
            if (ray != null) return ray;
            const int w = 128, h = 64;
            var pixels = new Color[w * h];
            for (int x = 0; x < w; x++)
            {
                float width = 1f - x / (float)w;
                for (int y = 0; y < h; y++)
                {
                    float edge = Math.Max(0, 1 - Math.Abs(2f * y / (h - 1) - 1) / width);
                    pixels[y * w + x] = Color.White * (edge * edge);
                }
            }
            ray = new Texture2D(Main.instance.GraphicsDevice, w, h);
            ray.SetData(pixels);
            return ray;
        }
    }
    internal static Texture2D SoftSpot
    {
        get
        {
            if (softSpot != null) return softSpot;
            const int size = 96;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) * (2f / (size - 1)) - Vector2.One;
                    float weight = Math.Max(0, 1 - p.LengthSquared());
                    pixels[y * size + x] = Color.White * (weight * weight * weight);
                }
            softSpot = new Texture2D(Main.instance.GraphicsDevice, size, size);
            softSpot.SetData(pixels);
            return softSpot;
        }
    }

    internal static void Clear()
    {
        textures.Clear();
        var owned = softSpot;
        softSpot = null;
        if (owned != null) Main.QueueMainThreadAction(owned.Dispose);
        var ownedRay = ray;
        ray = null;
        if (ownedRay != null) Main.QueueMainThreadAction(ownedRay.Dispose);

        if (_softBloomCircle != null)
        {
            Texture2D texToDispose = _softBloomCircle;
            _softBloomCircle = null;

            Main.QueueMainThreadAction(() =>
            {
                if (!texToDispose.IsDisposed)
                    texToDispose.Dispose();
            }); 
        }
        if (_softBeamRibbon != null)
        {
            Texture2D texToDispose = _softBeamRibbon;
            _softBeamRibbon = null;

            Main.QueueMainThreadAction(() =>
            {
                if (!texToDispose.IsDisposed)
                    texToDispose.Dispose();
            });
        }
    }

    internal static Color Surface(Color straight, float opacity) =>
        Color.FromNonPremultiplied(straight.R, straight.G, straight.B, straight.A) * Math.Clamp(opacity, 0f, 1f);

    internal static Color Emission(Color straight, float intensity)
    {
        Color color = Surface(straight, intensity);
        color.A = 0;
        return color;
    }

    public static void DrawWithGlow(
        Texture2D baseTex,
        Texture2D? glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 scale,
        Color baseTint,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;

        // 1. Основной непрозрачный спрайт
        Main.EntitySpriteDraw(
            baseTex, screenPos, null,
            Surface(baseTint, opacity),
            rotation, origin, scale, effects, 0f);

        if (glowTex == null || finalIntensity <= 0.01f)
            return;

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : Color.Lerp(style.PrimaryColor, new Color(255, 110, 15), 0.45f);

        // 2. Рендер через HLSL-шейдер (если указан в профиле и загружен)
        if (!string.IsNullOrEmpty(style.ShaderKey) &&
            Terraria.Graphics.Shaders.GameShaders.Misc.TryGetValue(style.ShaderKey, out var shader))
        {
            SpriteBatch sb = Main.spriteBatch;
            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            Effect fx = shader.Shader;
            fx.Parameters["uColor"]?.SetValue(style.PrimaryColor.ToVector3());
            fx.Parameters["uSecondaryColor"]?.SetValue(secondary.ToVector3());
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uIntensity"]?.SetValue(finalIntensity);
            shader.Apply();

            Main.EntitySpriteDraw(
                glowTex, screenPos, null, Color.White,
                rotation, origin, scale, effects, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return;
        }

        // 3. Универсальный многослойный блум через SoftBloomCircle
        DrawProceduralGlow(
            glowTex, screenPos, origin, rotation, scale,
            style, opacity, effects, worldPosForLight);
    }

    public static Texture2D SoftBloomCircle
    {
        get
        {
            if (_softBloomCircle != null && !_softBloomCircle.IsDisposed)
                return _softBloomCircle;

            const int size = 256;
            _softBloomCircle = new Texture2D(Main.instance.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r2 = dx * dx + dy * dy;

                    if (r2 >= 1f)
                    {
                        data[y * size + x] = Color.Transparent;
                    }
                    else
                    {
                        float falloff = MathF.Exp(-r2 * 4.8f) * (1f - r2);
                        byte a = (byte)Math.Clamp(falloff * 255f, 0f, 255f);
                        data[y * size + x] = new Color(a, a, a, a);
                    }
                }
            }

            _softBloomCircle.SetData(data);
            return _softBloomCircle;
        }
    }

    public static void DrawProceduralGlow(
        Texture2D glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 baseScale,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;
        if (finalIntensity <= 0.01f)
            return;

        if (style.WorldLight is Vector3 lightRGB && worldPosForLight is Vector2 worldPos)
            Lighting.AddLight(worldPos, lightRGB * Math.Min(finalIntensity, 1.8f));

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : Color.Lerp(style.PrimaryColor, new Color(255, 110, 15), 0.45f);

        // 1. Фоновый мягкий круглый блум (честное масштабирование без жёсткого потолка)
        if (style.BloomOpacity > 0.005f && style.HaloRadiusMult > 0.05f)
        {
            Texture2D bloom = SoftBloomCircle;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            Vector2 worldSize = glowTex.Size() * baseScale;

            // При TightContour центр ореола по умолчанию ближе к середине клинка, а не к рукояти
            float effectiveBias = style.TightContour ? Math.Min(style.CenterBias, 0.25f) : style.CenterBias;
            Vector2 targetPoint = style.BloomAnchor is Vector2 anchor
                ? glowTex.Size() * anchor
                : glowTex.Size() * 0.5f;

            Vector2 centerOffset = Vector2.Lerp(targetPoint - origin, Vector2.Zero, style.CenterBias) * baseScale;
            if ((effects & SpriteEffects.FlipVertically) != 0)
                centerOffset.Y = -centerOffset.Y;
            if ((effects & SpriteEffects.FlipHorizontally) != 0)
                centerOffset.X = -centerOffset.X;

            Vector2 bloomPos = screenPos + centerOffset.RotatedBy(rotation);


            float refSize = MathF.Sqrt(worldSize.X * worldSize.Y);
            float haloDiameter = refSize * (style.HaloRadiusMult + style.Spread * 0.35f);
            Vector2 outerScale = new(haloDiameter / bloom.Width, haloDiameter / bloom.Height);

            Main.EntitySpriteDraw(
                bloom, bloomPos, null,
                Emission(secondary, style.BloomOpacity * finalIntensity),
                rotation, bloomOrigin, outerScale, SpriteEffects.None, 0f);
        }

        // 2. Контурные слои по форме Glow-маски
        // В режиме TightContour не растягиваем пиксельный спрайт от рукояти и не раздуваем его при высоком Intensity
        if (style.Spread > 0.01f)
        {
            float outerMult = style.TightContour ? 0.06f : 0.28f;
            float innerMult = style.TightContour ? 0.025f : 0.12f;
            float contourIntensity = style.TightContour ? MathF.Sqrt(finalIntensity) : finalIntensity;

            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(secondary, 0.34f * contourIntensity),
                rotation, origin, baseScale * (1f + style.Spread * outerMult), effects, 0f);

            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(style.PrimaryColor, 0.52f * contourIntensity),
                rotation, origin, baseScale * (1f + style.Spread * innerMult), effects, 0f);
        }

        // 3. Раскалённое ядро
        if (style.CoreOpacity > 0.005f)
        {
            Color coreColor = Color.Lerp(style.PrimaryColor, Color.White, Math.Clamp(style.CoreWhiteness, 0f, 1f));
            Main.EntitySpriteDraw(
                glowTex, screenPos, null,
                Emission(coreColor, style.CoreOpacity * finalIntensity),
                rotation, origin, baseScale, effects, 0f);
        }
    }

    public static void DrawGlowOnly(
        Texture2D glowTex,
        Vector2 screenPos,
        Vector2 origin,
        float rotation,
        Vector2 scale,
        GlowStyleProfile style,
        float opacity = 1f,
        SpriteEffects effects = SpriteEffects.None,
        Vector2? worldPosForLight = null)
    {
        float pulse = style.PulseSpeed > 0f
            ? 1f + MathF.Sin(Main.GlobalTimeWrappedHourly * style.PulseSpeed) * style.PulseAmplitude
            : 1f;
        float finalIntensity = style.Intensity * opacity * pulse;
        if (finalIntensity <= 0.01f)
            return;

        Color secondary = style.SecondaryColor != default
            ? style.SecondaryColor
            : Color.Lerp(style.PrimaryColor, new Color(255, 110, 15), 0.45f);

        if (style.WorldLight is Vector3 lightRGB && worldPosForLight is Vector2 worldPos)
            Lighting.AddLight(worldPos, lightRGB * Math.Min(finalIntensity, 1.8f));

        if (!string.IsNullOrEmpty(style.ShaderKey) &&
            Terraria.Graphics.Shaders.GameShaders.Misc.TryGetValue(style.ShaderKey, out var shader))
        {
            SpriteBatch sb = Main.spriteBatch;
            sb.End();
            sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

            Effect fx = shader.Shader;
            fx.Parameters["uColor"]?.SetValue(style.PrimaryColor.ToVector3());
            fx.Parameters["uSecondaryColor"]?.SetValue(secondary.ToVector3());
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uIntensity"]?.SetValue(finalIntensity);
            shader.Apply();

            Main.EntitySpriteDraw(
                glowTex, screenPos, null, Color.White,
                rotation, origin, scale, effects, 0f);

            sb.End();
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            return;
        }

        DrawProceduralGlow(glowTex, screenPos, origin, rotation, scale, style, opacity, effects, worldPosForLight);
    }

    public static Texture2D SoftBeamRibbon
    {
        get
        {
            if (_softBeamRibbon != null && !_softBeamRibbon.IsDisposed)
                return _softBeamRibbon;

            const int width = 16;
            const int height = 128;
            _softBeamRibbon = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];
            float halfY = (height - 1) * 0.5f;

            for (int y = 0; y < height; y++)
            {
                float dy = (y - halfY) / halfY;
                float d2 = dy * dy;
                float falloff = d2 >= 1f ? 0f : MathF.Exp(-d2 * 4.5f) * (1f - d2);
                byte a = (byte)Math.Clamp(falloff * 255f, 0f, 255f);
                Color rowColor = new Color(a, a, a, a);

                for (int x = 0; x < width; x++)
                    data[y * width + x] = rowColor;
            }

            _softBeamRibbon.SetData(data);
            return _softBeamRibbon;
        }
    }


    public static Texture2D SoftDiamondShard
    {
        get
        {
            if (_softDiamondShard != null && !_softDiamondShard.IsDisposed)
                return _softDiamondShard;

            const int width = 96;
            const int height = 32;
            _softDiamondShard = new Texture2D(Main.instance.GraphicsDevice, width, height);
            Color[] data = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                float ny = (y - (height - 1) * 0.5f) / ((height - 1) * 0.5f); // -1..1
                for (int x = 0; x < width; x++)
                {
                    float nx = x / (float)(width - 1); // 0 (хвост) .. 1 (остриё)
                    // Асимметричный ромб: пик ширины на 65% длины, длинный хвост и острое лезвие
                    float profile = nx < 0.65f
                        ? MathF.Pow(nx / 0.65f, 0.75f)
                        : MathF.Pow((1f - nx) / 0.35f, 0.85f);

                    if (profile <= 0.001f)
                    {
                        data[y * width + x] = Color.Transparent;
                        continue;
                    }

                    float distFromSpine = MathF.Abs(ny) / profile;
                    if (distFromSpine >= 1f)
                    {
                        data[y * width + x] = Color.Transparent;
                    }
                    else
                    {
                        float alpha = MathF.Exp(-distFromSpine * distFromSpine * 3.2f) * (1f - distFromSpine * distFromSpine);
                        byte a = (byte)Math.Clamp(alpha * 255f, 0f, 255f);
                        data[y * width + x] = new Color(a, a, a, a);
                    }
                }
            }

            _softDiamondShard.SetData(data);
            return _softDiamondShard;
        }
    }

    public static Texture2D SoftVortexSwirl
    {
        get
        {
            if (_softVortexSwirl != null && !_softVortexSwirl.IsDisposed)
                return _softVortexSwirl;

            const int size = 256;
            _softVortexSwirl = new Texture2D(Main.instance.GraphicsDevice, size, size);
            Color[] data = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = MathF.Sqrt(dx * dx + dy * dy);

                    // Вырезаем внешний край и внутреннюю дыру (оставляем кольцо аккреции)
                    if (r >= 1f || r <= 0.16f)
                    {
                        data[y * size + x] = Color.Transparent;
                        continue;
                    }

                    float angle = MathF.Atan2(dy, dx);

                    // 3 закрученных спиральных рукава: с ростом радиуса r угол закручивается на 4.2 радиана
                    float spiralPhase = angle * 3f + r * 4.2f;
                    float arm = MathF.Pow(0.5f + 0.5f * MathF.Cos(spiralPhase), 2.4f);

                    // Мягкое затухание у центра и к внешнему краю
                    float innerFade = Math.Clamp((r - 0.16f) / 0.14f, 0f, 1f);
                    float outerFade = MathF.Pow(1f - r, 1.6f);

                    float alpha = arm * innerFade * outerFade;
                    byte a = (byte)Math.Clamp(alpha * 255f, 0f, 255f);
                    data[y * size + x] = new Color(a, a, a, a);
                }
            }

            _softVortexSwirl.SetData(data);
            return _softVortexSwirl;
        }
    }
}
