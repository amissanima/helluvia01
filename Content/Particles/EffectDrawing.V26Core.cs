#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

/// <summary>
/// Набор чередуемых магических печатей мода (чтобы оружия визуально отличались по стилю).
/// </summary>
public enum MagicSealStyle
{
    /// <summary>Классическая оккультная пентаграмма (Sanguine Vesper, Ossuary Scythe).</summary>
    SeraphicPentagram = 0,
    /// <summary>Астрально-оккультная печать (Starfall Halberd, Acheron Spire, Carnifex, Brimstone Executioner, Stormtalon, Jellyspear).</summary>
    CelestialOccult = 1,
    /// <summary>Герметический алхимический круг трансмутации (Gloomquartz, Monolith, Mycelium, Glacial Sorrow, Sulphur Maw).</summary>
    AlchemicalTransmutation = 2
}

public static partial class EffectDrawing
{
    public const string CelestialOccultSealPath = "helluvia01/Content/Assets/Vfx/CelestialOccultSeal";
    public const string AlchemicalTransmutationSealPath = "helluvia01/Content/Assets/Vfx/AlchemicalTransmutationSeal";

    private static Texture2D? _celestialSealCache;
    private static Texture2D? _alchemicalSealCache;

    /// <summary>
    /// Проработанная астрально-оккультная печать (512x512).
    /// </summary>
    public static Texture2D CelestialOccultSeal
    {
        get
        {
            if (Main.dedServ)
                return SeraphicRuneRing;

            if (_celestialSealCache is { IsDisposed: false })
                return _celestialSealCache;

            if (ModContent.HasAsset(CelestialOccultSealPath))
            {
                _celestialSealCache = ModContent.Request<Texture2D>(CelestialOccultSealPath, AssetRequestMode.ImmediateLoad).Value;
                return _celestialSealCache;
            }

            return SeraphicRuneRing;
        }
    }

    /// <summary>
    /// Герметический алхимический круг трансмутации (512x512).
    /// </summary>
    public static Texture2D AlchemicalTransmutationSeal
    {
        get
        {
            if (Main.dedServ)
                return SeraphicRuneRing;

            if (_alchemicalSealCache is { IsDisposed: false })
                return _alchemicalSealCache;

            if (ModContent.HasAsset(AlchemicalTransmutationSealPath))
            {
                _alchemicalSealCache = ModContent.Request<Texture2D>(AlchemicalTransmutationSealPath, AssetRequestMode.ImmediateLoad).Value;
                return _alchemicalSealCache;
            }

            return CelestialOccultSeal;
        }
    }

    public static Texture2D GetMagicSeal(MagicSealStyle style) => style switch
    {
        MagicSealStyle.SeraphicPentagram => SeraphicRuneRing,
        MagicSealStyle.AlchemicalTransmutation => AlchemicalTransmutationSeal,
        _ => CelestialOccultSeal
    };

    /// <summary>
    /// Детализированный многослойный кристаллический клинок-сосулька (для Glacial Sorrow и крио-оружий):
    /// тёмный силуэт + гранёное тело ArcanePrismSlash.fx + поток холода LiquidFlameArc.fx +
    /// скульптурные боковые зубцы-грани + центральное ребро + морозный разряд + звёздные блики.
    /// </summary>
    public static void DrawDetailedGlacialBladeExtension(
        SpriteBatch sb,
        Vector2 startWorld,
        float rotation,
        float lengthPx,
        float widthPx,
        float growth01,
        float opacity,
        float seed,
        Color darkColor,
        Color deepColor,
        Color frostColor,
        Color coreColor)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 8f)
            return;

        Vector2 dir = rotation.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 centerWorld = startWorld + dir * (lengthPx * 0.50f);
        Vector2 tipWorld = startWorld + dir * lengthPx;
        float time = Main.GlobalTimeWrappedHourly;

        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Vector2 dOrig = diamond.Size() * 0.5f;
        Vector2 sOrig = star.Size() * 0.5f;

        // 1. Тёмно-ледниковая подложка-силуэт клинка
        sb.Draw(
            diamond,
            centerWorld - Main.screenPosition,
            null,
            Surface(darkColor, 0.88f * opacity),
            rotation,
            dOrig,
            new Vector2((lengthPx * 1.12f) / diamond.Width, (widthPx * 0.96f) / diamond.Height),
            SpriteEffects.None,
            0f
        );

        // 2. Основное гранёное кристаллическое тело (ArcanePrismSlash.fx)
        DrawArcanePrismSlash(
            sb,
            worldCenter: centerWorld,
            rotation: rotation,
            lengthPx: lengthPx * 1.06f,
            widthPx: widthPx * 1.18f,
            opacity: 0.98f * opacity,
            seed: seed,
            darkColor: darkColor,
            facetColor: frostColor,
            specColor: coreColor,
            facetDensity: 7.4f + 2.2f * growth01,
            shimmerSpeed: 9.2f,
            shatter: 0.68f
        );

        // 3. Внутренний поток холода вдоль лезвия (LiquidFlameArc.fx)
        DrawLiquidElementArc(
            sb,
            worldCenter: startWorld + dir * (lengthPx * 0.44f),
            rotation: rotation,
            lengthPx: lengthPx * 0.92f,
            widthPx: widthPx * 0.72f,
            opacity: 0.62f * opacity,
            seed: seed + 3.17f,
            darkColor: deepColor,
            midColor: frostColor,
            coreColor: coreColor,
            flowSpeed: 10.5f,
            turbulence: 1.35f,
            heat: 0.64f + 0.25f * growth01
        );

        // 4. Скульптурные боковые ледяные грани-зубцы вдоль всей длины клинка
        int barbPairs = Math.Clamp(2 + (int)MathF.Round(growth01 * 4f), 2, 6);
        for (int i = 0; i < barbPairs; i++)
        {
            float frac = MathHelper.Lerp(0.16f, 0.82f, i / (float)Math.Max(1, barbPairs - 1));
            float taper = 1f - MathF.Pow(frac, 1.35f) * 0.62f;
            float barbLen = MathHelper.Lerp(18f, 44f, taper) * (0.72f + 0.35f * growth01);
            float barbThick = MathHelper.Lerp(4.2f, 9.2f, taper);

            Vector2 anchor = startWorld + dir * (lengthPx * frac);
            for (int side = -1; side <= 1; side += 2)
            {
                float barbAng = rotation + side * (0.34f + 0.08f * (i % 2));
                Vector2 barbCenter = anchor + perp * (side * widthPx * 0.20f * taper) + barbAng.ToRotationVector2() * (barbLen * 0.35f);
                Vector2 barbScreen = barbCenter - Main.screenPosition;

                sb.Draw(diamond, barbScreen, null, Surface(darkColor, 0.84f * opacity),
                    barbAng, dOrig, new Vector2((barbLen * 1.12f) / diamond.Width, (barbThick * 1.25f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, barbScreen, null, Emission(frostColor, 0.88f * opacity),
                    barbAng, dOrig, new Vector2(barbLen / diamond.Width, barbThick / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, barbScreen, null, Emission(coreColor, 0.90f * opacity),
                    barbAng, dOrig, new Vector2((barbLen * 0.72f) / diamond.Width, (barbThick * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // 5. Многослойное центральное ребро-лезвие
        Vector2 cScreen = centerWorld - Main.screenPosition;
        sb.Draw(diamond, cScreen, null, Emission(deepColor, 0.72f * opacity),
            rotation, dOrig, new Vector2((lengthPx * 1.02f) / diamond.Width, (widthPx * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, cScreen, null, Emission(frostColor, 0.94f * opacity),
            rotation, sOrig, new Vector2((lengthPx * 1.08f) / star.Width, (widthPx * 0.28f) / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, cScreen, null, Emission(coreColor, 0.98f * opacity),
            rotation, sOrig, new Vector2((lengthPx * 1.02f) / star.Width, MathF.Max(3.4f, widthPx * 0.13f) / star.Height), SpriteEffects.None, 0f);

        // 6. Морозные дуги напряжения вдоль длинного клинка
        if (growth01 >= 0.25f)
        {
            DrawUltraHDLightning(
                sb,
                (startWorld + dir * (lengthPx * 0.10f)) - Main.screenPosition,
                (tipWorld - dir * (lengthPx * 0.06f)) - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + seed * 13.1f,
                thicknessPx: 2.0f + 1.6f * growth01,
                maxDisplacementPx: 9f + 7f * growth01,
                opacity: 0.84f * opacity,
                darkShadowColor: darkColor,
                primaryGlowColor: frostColor,
                coreColor: coreColor,
                spawnBranches: false
            );
        }

        // 7. Кристаллическая гарда-узел в основании и острая звезда-блик на кончике сосульки
        DrawSharpCrossFlare(
            screenPos: (startWorld + dir * 6f) - Main.screenPosition,
            forwardRotation: rotation + MathHelper.PiOver4,
            progress: 0.22f,
            maxLengthPx: (56f + 42f * growth01) * opacity,
            maxThicknessPx: 8.5f,
            darkColor: darkColor,
            glowColor: frostColor,
            coreColor: coreColor,
            opacity: 0.78f * opacity,
            crossRatio: 0.80f
        );
        DrawSharpCrossFlare(
            screenPos: tipWorld - Main.screenPosition,
            forwardRotation: rotation,
            progress: 0.18f,
            maxLengthPx: (88f + 64f * growth01) * opacity,
            maxThicknessPx: 11f,
            darkColor: darkColor,
            glowColor: frostColor,
            coreColor: coreColor,
            opacity: 0.96f * opacity,
            crossRatio: 0.65f
        );
    }

    public static void DrawWeaponIn25DPlane(
        SpriteBatch sb,
        Texture2D tex,
        Texture2D? glowTex,
        Vector2 pivotWorld,
        float bladeAngleInPlane,
        float tipAngle,
        Vector2 gripOrigin,
        float uniformScale,
        bool flipVertically,
        float planeRotation,
        float scaleY,
        Color lightColor,
        Color glowPrimaryColor,
        float glowPrimaryIntensity,
        Color glowCoreColor,
        float glowCoreIntensity,
        float radialOffsetPx = 0f,
        Matrix? baseTransformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix activeMatrix = baseTransformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 pivotScreen = pivotWorld - Main.screenPosition;

        float safeSy = Math.Clamp(scaleY, 0.22f, 1.0f);
        float localAngle = bladeAngleInPlane - planeRotation;
        float depthScale = MathHelper.Lerp(0.90f, 1.12f, 0.5f + 0.5f * MathF.Sin(localAngle));
        float finalScale = uniformScale * depthScale;

        Vector2 origin = new(gripOrigin.X, flipVertically ? (tex.Height - gripOrigin.Y) : gripOrigin.Y);
        float drawRot = bladeAngleInPlane + (flipVertically ? tipAngle : -tipAngle);
        SpriteEffects fx = flipVertically ? SpriteEffects.FlipVertically : SpriteEffects.None;

        Vector2 localPivotOffset = radialOffsetPx != 0f
            ? bladeAngleInPlane.ToRotationVector2() * radialOffsetPx
            : Vector2.Zero;
        Vector2 drawPos = pivotScreen + localPivotOffset;

        Matrix planeMatrix =
            Matrix.CreateTranslation(-pivotScreen.X, -pivotScreen.Y, 0f)
            * Matrix.CreateRotationZ(-planeRotation)
            * Matrix.CreateScale(1f, safeSy, 1f)
            * Matrix.CreateRotationZ(planeRotation)
            * Matrix.CreateTranslation(pivotScreen.X, pivotScreen.Y, 0f);

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            planeMatrix * activeMatrix
        );

        sb.Draw(tex, drawPos, null, lightColor, drawRot, origin, finalScale, fx, 0f);
        if (glowTex != null)
        {
            if (glowPrimaryIntensity > 0.01f)
                sb.Draw(glowTex, drawPos, null, Emission(glowPrimaryColor, glowPrimaryIntensity), drawRot, origin, finalScale, fx, 0f);
            if (glowCoreIntensity > 0.01f)
                sb.Draw(glowTex, drawPos, null, Emission(glowCoreColor, glowCoreIntensity), drawRot, origin, finalScale, fx, 0f);
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            activeMatrix
        );
    }
}

public sealed class DaggerTrailAfterglowSystem : ModSystem
{
    private struct Entry
    {
        public bool Active;
        public int OwnerWhoAmI;
        public Vector2 LocalOffsetFromPlayer;
        public Vector2 FallbackPivot;
        public float RadiusPx;
        public float Angle;
        public float AngularDrift;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float InnerStrength;
        public float Seed;
        public Color DarkColor;
        public Color PrimaryColor;
        public Color CoreColor;
        public int Age;
        public int MaxAge;
    }

    private const int Capacity = 32;
    private static readonly Entry[] _entries = new Entry[Capacity];
    private static int _cursor;

    public static void Emit(
        int ownerWhoAmI,
        Vector2 pivotWorld,
        Vector2 localOffset,
        float radiusPx,
        float angle,
        float angularDrift,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float startOpacity,
        float innerStrength,
        float seed,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        int maxAge = 11)
    {
        if (Main.dedServ || startOpacity <= 0.03f)
            return;

        _entries[_cursor] = new Entry
        {
            Active = true,
            OwnerWhoAmI = ownerWhoAmI,
            LocalOffsetFromPlayer = localOffset,
            FallbackPivot = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            AngularDrift = angularDrift,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(startOpacity, 0f, 1f),
            InnerStrength = innerStrength,
            Seed = seed,
            DarkColor = darkColor,
            PrimaryColor = primaryColor,
            CoreColor = coreColor,
            Age = 0,
            MaxAge = Math.Max(4, maxAge)
        };
        _cursor = (_cursor + 1) % Capacity;
    }

    public override void OnWorldUnload() => Array.Clear(_entries, 0, _entries.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Capacity; i++)
        {
            if (!_entries[i].Active)
                continue;

            _entries[i].Age++;
            _entries[i].Angle += _entries[i].AngularDrift;
            _entries[i].AngularDrift *= 0.86f;

            if (_entries[i].Age >= _entries[i].MaxAge)
                _entries[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < Capacity; i++)
        {
            if (_entries[i].Active)
            {
                any = true;
                break;
            }
        }
        if (!any)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int i = 0; i < Capacity; i++)
        {
            ref readonly Entry e = ref _entries[i];
            if (!e.Active)
                continue;

            float p = Math.Clamp(e.Age / (float)e.MaxAge, 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.45f) * e.StartOpacity;
            if (fade <= 0.01f)
                continue;

            Vector2 pivot = e.FallbackPivot;
            if (e.OwnerWhoAmI >= 0 && e.OwnerWhoAmI < Main.maxPlayers && Main.player[e.OwnerWhoAmI].active)
                pivot = Main.player[e.OwnerWhoAmI].MountedCenter + e.LocalOffsetFromPlayer;

            EffectDrawing.DrawCrimsonShadowSweep(
                sb,
                pivotWorld: pivot,
                radiusPx: e.RadiusPx * (1f + 0.05f * p),
                currentAngle: e.Angle,
                swingDirection: e.SwingDir,
                arcLengthRadians: e.ArcLength,
                ellipseRotation: e.EllipseRot,
                scaleY: e.ScaleY,
                opacity: fade,
                innerStrength: e.InnerStrength * (1f - 0.35f * p),
                seed: e.Seed,
                voidColor: e.DarkColor,
                crimsonColor: e.PrimaryColor,
                coreColor: e.CoreColor
            );
        }

        sb.End();
    }
}
