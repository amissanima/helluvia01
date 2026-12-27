#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    private struct MainspringSparkRing
    {
        public bool Active;
        public Vector2 WorldPos;
        public float Angle;
        public bool IsPerfect;
        public int Age;
        public int MaxAge;
    }

    private const int MaxMainspringRings = 32;
    private static readonly MainspringSparkRing[] _mainspringRings = new MainspringSparkRing[MaxMainspringRings];
    private static int _mainspringRingCursor;

    public static void SpawnMainspringPerfectFlash(Vector2 worldPos, float angle, bool isPerfect = true)
    {
        if (Main.dedServ)
            return;

        _mainspringRings[_mainspringRingCursor] = new MainspringSparkRing
        {
            Active = true, WorldPos = worldPos, Angle = angle,
            IsPerfect = isPerfect, Age = 0, MaxAge = isPerfect ? 16 : 11
        };
        _mainspringRingCursor = (_mainspringRingCursor + 1) % MaxMainspringRings;
    }

    internal static void ClearMainspringVfx() => Array.Clear(_mainspringRings, 0, _mainspringRings.Length);

    internal static void UpdateMainspringVfx()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < MaxMainspringRings; i++)
        {
            if (!_mainspringRings[i].Active) continue;
            _mainspringRings[i].Age++;
            if (_mainspringRings[i].Age >= _mainspringRings[i].MaxAge)
                _mainspringRings[i].Active = false;
        }
    }

    /// <summary>
    /// Механическая шкала Sweet-Spot (расширяется при 10/10!) + 10 компактных пипсов зарядок (1–8 циан, 9–10 золото)!
    /// </summary>
    public static void DrawMainspringGaugeVfx(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        float sweetMin,
        float sweetMax,
        int springStacks,
        int maxStacks)
    {
        if (Main.dedServ)
            return;

        float t = Math.Clamp(charge01, 0f, 1f);
        bool inSweet = t >= sweetMin && t <= sweetMax;
        bool isMaxOverdrive = springStacks >= maxStacks;
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzle = crossbowWorld - Main.screenPosition + fwd * 30f;

        Color darkSteel = new(14, 18, 28);
        Color cyan = new(68, 224, 255);
        Color gold = new(255, 212, 92);
        Color pureWhite = Color.White;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Color glowCol = (inSweet || isMaxOverdrive) ? gold : cyan;
        sb.Draw(bloom, muzzle, null, Emission(glowCol, inSweet ? 0.85f : 0.45f * t), 0f, bloom.Size() * 0.5f, (inSweet ? 52f : MathHelper.Lerp(16f, 38f, t)) / bloom.Width, SpriteEffects.None, 0f);
        float ringD = MathHelper.Lerp(64f, 18f, t);
        Vector2 s25 = new((ringD * 0.34f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzle, null, Emission(glowCol, inSweet ? 0.98f : 0.72f * t), aimAngle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        if (inSweet)
            DrawSymmetricStar(sb, muzzle, 44f, 4.8f, gold, 0.96f);

        const float barW = 84f;
        Vector2 barLeft = crossbowWorld - Main.screenPosition + new Vector2(-barW * 0.5f, -42f);

        sb.Draw(ribbon, barLeft - new Vector2(2f, 0f), null, Surface(darkSteel, 0.92f), 0f, ribOrig, new Vector2((barW + 4f) / ribbon.Width, 9.2f / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, barLeft, null, Emission(inSweet ? gold : cyan, 0.78f), 0f, ribOrig, new Vector2((barW * t) / ribbon.Width, 4.8f / ribbon.Height), SpriteEffects.None, 0f);

        float swStart = barW * sweetMin;
        float swWidth = barW * (sweetMax - sweetMin);
        sb.Draw(ribbon, barLeft + new Vector2(swStart, 0f), null, Emission(gold, inSweet ? 1.0f : (isMaxOverdrive ? 0.92f : 0.78f)), 0f, ribOrig, new Vector2(swWidth / ribbon.Width, (inSweet ? 8.6f : 6.6f) / ribbon.Height), SpriteEffects.None, 0f);

        Vector2 cursorPos = barLeft + new Vector2(barW * t, 0f);
        sb.Draw(diamond, cursorPos, null, Surface(darkSteel, 0.96f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(16f / diamond.Width, 5.2f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, cursorPos, null, Emission(inSweet ? pureWhite : cyan, 0.98f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(13f / diamond.Width, 2.8f / diamond.Height), SpriteEffects.None, 0f);

        // 10 пипсов накопленных зарядок: 1–8 циановые, 9–10 золотые (оверчардж!)
        int cap = Math.Max(1, maxStacks);
        float step = cap > 6 ? 8.4f : 11f;
        Vector2 pipBase = barLeft + new Vector2(barW * 0.5f, 11f);
        for (int i = 0; i < cap; i++)
        {
            float xOff = (i - (cap - 1) * 0.5f) * step;
            Vector2 pp = pipBase + new Vector2(xOff, 0f);
            bool filled = i < springStacks;
            bool isOverchargePip = i >= 8;
            float outerSize = isOverchargePip ? 8.8f : 7.8f;
            float innerSize = isOverchargePip ? 6.4f : 5.4f;

            sb.Draw(diamond, pp, null, Surface(darkSteel, 0.90f), 0f, diamond.Size() * 0.5f, new Vector2(outerSize / diamond.Width, outerSize / diamond.Height), SpriteEffects.None, 0f);
            if (filled)
            {
                Color pipCol = (isMaxOverdrive || isOverchargePip) ? gold : cyan;
                sb.Draw(diamond, pp, null, Emission(pipCol, 0.96f), 0f, diamond.Size() * 0.5f, new Vector2(innerSize / diamond.Width, innerSize / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    /// <summary>
    /// Рисует мощный пробивной ПКМ-лазер арбалета Mainspring (цианово-золотой часовой рельсотрон с молниями и 2.5D-кольцами)!
    /// </summary>
    public static void DrawMainspringOverdriveLaser(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float lifeProgress,
        float powerScale,
        bool isOvercharged9Plus,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || lifeProgress >= 1f)
            return;

        float fade = MathF.Pow(1f - Math.Clamp(lifeProgress, 0f, 1f), 1.32f);
        if (fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 sA = startWorld - Main.screenPosition;
        Vector2 sB = endWorld - Main.screenPosition;
        Vector2 delta = sB - sA;
        float len = delta.Length();
        if (len < 8f)
            return;

        float angle = delta.ToRotation();
        Vector2 fwd = delta / len;
        float w = MathHelper.Lerp(92f, 16f, lifeProgress) * powerScale;

        Color darkSteel = new(10, 18, 36);
        Color cyan = new(62, 226, 255);
        Color gold = new(255, 214, 96);
        Color outerCol = isOvercharged9Plus ? gold : cyan;
        Color midCol = isOvercharged9Plus ? cyan : gold;

        Texture2D ribbon = SoftBeamRibbon;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int li = 0; li <= 8; li++)
            Lighting.AddLight(Vector2.Lerp(startWorld, endWorld, li / 8f), new Vector3(0.55f, 0.95f, 1.25f) * fade);

        // 1. Многослойный луч рельсотрона
        sb.Draw(ribbon, sA, null, Surface(darkSteel, 0.86f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 1.15f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, sA, null, Emission(outerCol, 0.92f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.86f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, sA, null, Emission(midCol, 0.96f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.42f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, sA, null, Emission(Color.White, 0.98f * fade), angle, ribOrig, new Vector2(len / ribbon.Width, (w * 0.16f) / ribbon.Height), SpriteEffects.None, 0f);

        // 2. Двойные молнии напряжения вдоль всей траектории лазера!
        float snap = MathF.Floor(time * 32f);
        DrawPureWhiteStormLightning(sb, sA, sB, 14, 24f * powerScale, 3.2f * fade, cyan, snap * 7.3f + seed, withFork: true, opacity: 0.92f * fade);
        DrawPureWhiteStormLightning(sb, sA, sB, 12, 18f * powerScale, 2.4f * fade, gold, snap * 11.1f + seed + 19f, withFork: false, opacity: 0.88f * fade);

        // 3. Каскад 2.5D-колец ускорения по длине луча (как ствольные катушки часового рельсотрона!)
        for (int r = 0; r < 6; r++)
        {
            float rf = (r / 6f) + lifeProgress * 0.12f;
            if (rf > 0.95f) continue;
            Vector2 rSc = Vector2.Lerp(sA + fwd * 28f, sB, rf);
            float rd = w * MathHelper.Lerp(1.65f, 0.95f, rf);
            Vector2 s25 = new((rd * 0.30f) / shock.Width, rd / shock.Height);
            sb.Draw(shock, rSc, null, Emission(r % 2 == 0 ? gold : cyan, 0.92f * fade), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        }

        // 4. Дульная вспышка
        sb.Draw(bloom, sA, null, Emission(outerCol, 0.85f * fade), 0f, bloom.Size() * 0.5f, (165f * powerScale) / bloom.Width, SpriteEffects.None, 0f);
        Draw3DGyroscopeQuad(sb, SeraphicRuneRing, startWorld + fwd * 14f, 64f * powerScale, time * 7.5f + seed, 0.32f, 1.12f, angle, gold * (0.92f * fade), true, view, passes: 2);
        DrawSharpCrossFlare(sA, angle, lifeProgress, 240f * powerScale, 18f * powerScale, darkSteel, outerCol, Color.White, fade, 0.82f);
    }

    public static void DrawMainspringBolt(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        bool isOverclocked,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Color darkSteel = new(12, 22, 42);
        Color cyan = new(68, 224, 255);
        Color gold = new(255, 214, 96);
        Color mainCol = isOverclocked ? gold : cyan;
        Color coreCol = Color.White;

        if (isOverclocked)
        {
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: headWorld,
                trailWorld: trailWorld,
                maxWidthPx: 14.5f,
                darkOutlineColor: darkSteel,
                primaryGlowColor: cyan,
                coreGlowColor: gold,
                opacity: 0.80f,
                darkAlpha: 0.55f,
                widthTaperPower: 1.50f,
                alphaFadePower: 1.75f,
                coreWidthRatio: 0.42f,
                headOverlapPx: 4f,
                transformMatrix: view
            );
        }
        else
        {
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: headWorld,
                trailWorld: trailWorld,
                maxWidthPx: 8.5f,
                darkOutlineColor: darkSteel,
                primaryGlowColor: cyan,
                coreGlowColor: coreCol,
                opacity: 0.78f,
                darkAlpha: 0.58f,
                widthTaperPower: 1.48f,
                alphaFadePower: 1.72f,
                coreWidthRatio: 0.32f,
                headOverlapPx: 3.5f,
                transformMatrix: view
            );
        }

        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();

        float headLen = isOverclocked ? 46f : 34f;
        float headW = isOverclocked ? 7.8f : 5.4f;

        if (isOverclocked)
        {
            sb.Draw(bloom, headScreen, null, Emission(cyan, 0.56f), 0f, bloom.Size() * 0.5f, 30f / bloom.Width, SpriteEffects.None, 0f);
            Vector2 s25 = new((24f * 0.32f) / shock.Width, 24f / shock.Height);
            sb.Draw(shock, headScreen - fwd * 7f, null, Emission(cyan, 0.84f), angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
            if (trailWorld.Length >= 4)
            {
                Vector2 tail = trailWorld[Math.Min(trailWorld.Length - 1, 5)] - Main.screenPosition;
                DrawPureWhiteStormLightning(sb, tail, headScreen, 4, 8f, 1.5f, cyan, MathF.Floor(Main.GlobalTimeWrappedHourly * 26f), withFork: false, opacity: 0.75f);
            }
        }

        sb.Draw(diamond, headScreen + fwd * 4f, null, Surface(darkSteel, 0.96f), angle, diamond.Size() * 0.5f, new Vector2((headLen * 1.12f) / diamond.Width, (headW * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, headScreen + fwd * 4f, null, Emission(mainCol, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(headLen / diamond.Width, headW / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen + fwd * 6f, null, Emission(coreCol, 0.98f), angle, star.Size() * 0.5f, new Vector2((headLen * 0.84f) / star.Width, (headW * 0.34f) / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllMainspringWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ)
            return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        // Аура 10/10 Overdrive вокруг игрока (+25% скорости, -50% получаемого урона)!
        Player local = Main.LocalPlayer;
        if (local != null && local.active && !local.dead
            && local.TryGetModPlayer(out MainspringPlayer mp) && mp.IsAtMaxOverdrive)
        {
            Vector2 pSc = local.MountedCenter - Main.screenPosition;
            float pulse = 0.90f + 0.10f * MathF.Sin(time * 9f);
            sb.Draw(bloom, pSc, null, Emission(new Color(255, 214, 96), 0.24f * pulse), 0f, bloom.Size() * 0.5f, 96f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, pSc, null, Emission(new Color(255, 214, 96), 0.55f * pulse), time * 2.2f, shock.Size() * 0.5f, (72f * pulse) / shock.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, pSc, null, Emission(new Color(68, 224, 255), 0.45f * pulse), -time * 3.0f, shock.Size() * 0.5f, (62f * pulse) / shock.Width, SpriteEffects.None, 0f);
        }

        for (int i = 0; i < MaxMainspringRings; i++)
        {
            ref readonly MainspringSparkRing v = ref _mainspringRings[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.3f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.3f);
            Vector2 sc = v.WorldPos - Main.screenPosition;
            Color col = v.IsPerfect ? new Color(255, 214, 96) : new Color(68, 224, 255);
            float d = MathHelper.Lerp(18f, v.IsPerfect ? 104f : 56f, ease);
            Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);

            sb.Draw(shock, sc, null, Emission(col, 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(sc, v.Angle, p, v.IsPerfect ? 132f : 72f, v.IsPerfect ? 11f : 6.5f, new Color(18, 42, 82), col, Color.White, fade, 0.70f);
        }

        sb.End();
    }
}

public sealed class MainspringVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawMainspringAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawMainspringAfterProjectiles;
        EffectDrawing.ClearMainspringVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearMainspringVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateMainspringVfx();

    private static void DrawMainspringAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllMainspringWorldVfx(Main.spriteBatch);
    }
}
