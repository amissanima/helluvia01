#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle HyperionVortexSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(10, 44, 58),
        MainColor = new Color(64, 242, 232),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle HyperionCyanNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 36, 52),
        MainColor = new Color(92, 248, 255),
        CoreColor = Color.White,
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.6f
    };

    private static readonly BurningShockwaveProfile HyperionLaserEndWave = BurningShockwaveProfile.CosmicAbyss with
    {
        CoreColor = Color.White,
        MidColor = new Color(76, 246, 238),
        TrailColor = new Color(255, 224, 128),
        StartRadiusPx = 14f,
        MaxRadiusPx = 148f,
        EdgeThicknessPx = 18f,
        TrailLengthPx = 72f,
        EdgeJaggednessPx = 12f,
        NoiseFrequency = 8.4f,
        TrailTurbulence = 0.45f,
        FlowSpeed = 5.2f,
        ExpandEasePower = 2.30f
    };

    private struct HyperionVfx
    {
        public bool Active;
        public byte Kind; // 1 = MuzzleShot, 2 = PrismaticHitscanLaser, 3 = RelayDeploy, 4 = HitSpark, 5 = TooCloseWarningRing
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float Angle;
        public int ChainHop; // 0 = 1st relay (+100%), 1+ = chained overcharge (+200%+, 100% Crit!)
        public float Scale;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxHypVfx = 72;
    private static readonly HyperionVfx[] _hypVfx = new HyperionVfx[MaxHypVfx];
    private static int _hypVfxCursor;

    private static Texture2D? _cachedRelayTex;
    private static Texture2D? _cachedRelayGlowTex;
    private static bool _loadedRelayAssets;

    private static (Texture2D? mainTex, Texture2D? glowTex) GetHyperionRelayTextures()
    {
        if (!_loadedRelayAssets)
        {
            _loadedRelayAssets = true;
            const string mainPath = "helluvia01/Content/Assets/Items/Weapons/HyperionRelay";
            const string glowPath = "helluvia01/Content/Assets/Items/Weapons/HyperionRelay_Glow";
            if (ModContent.HasAsset(mainPath))
                _cachedRelayTex = ModContent.Request<Texture2D>(mainPath, AssetRequestMode.ImmediateLoad).Value;
            if (ModContent.HasAsset(glowPath))
                _cachedRelayGlowTex = ModContent.Request<Texture2D>(glowPath, AssetRequestMode.ImmediateLoad).Value;
        }
        return (
            _cachedRelayTex is { IsDisposed: false } m ? m : null,
            _cachedRelayGlowTex is { IsDisposed: false } g ? g : null
        );
    }

    public static void SpawnHyperionMuzzle(Vector2 muzzleWorld, float aimAngle, bool isTachyon)
    {
        if (Main.dedServ) return;
        _hypVfx[_hypVfxCursor] = new HyperionVfx
        {
            Active = true, Kind = 1, StartWorld = muzzleWorld, Angle = aimAngle,
            Scale = isTachyon ? 1.38f : 1.0f, Age = 0, MaxAge = isTachyon ? 16 : 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hypVfxCursor = (_hypVfxCursor + 1) % MaxHypVfx;

        SpawnParallaxNeedleWave(muzzleWorld, isTachyon ? 18 : 10, 11f, isTachyon ? 38f : 28f, new Color(72, 244, 238), Color.White, 0.89f, 7, 15, isTachyon ? 1.28f : 1.02f, coneAngle: aimAngle, coneSpread: 0.72f);
        ParticleSystem.SpawnBurst(HyperionVortexSparkParticle, muzzleWorld, isTachyon ? 10 : 6, 3f, 13f, 0.65f, 1.30f);
    }

    public static void SpawnHyperionPrismaticLaser(Vector2 startWorld, Vector2 endWorld, float aimAngle, int chainHop)
    {
        if (Main.dedServ) return;
        _hypVfx[_hypVfxCursor] = new HyperionVfx
        {
            Active = true, Kind = 2, StartWorld = startWorld, EndWorld = endWorld,
            Angle = aimAngle, ChainHop = chainHop, Scale = 1f + 0.25f * chainHop,
            Age = 0, MaxAge = chainHop > 0 ? 24 : 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hypVfxCursor = (_hypVfxCursor + 1) % MaxHypVfx;

        Color c = chainHop > 0 ? new Color(255, 228, 132) : new Color(72, 246, 238);
        SpawnParallaxNeedleWave(startWorld, 16 + chainHop * 6, 12f, 40f, c, Color.White, 0.90f, 8, 16, 1.25f, coneAngle: aimAngle, coneSpread: 0.75f);
        SpawnParallaxNeedleWave(endWorld, 18 + chainHop * 8, 10f, 36f, c, Color.White, 0.90f, 8, 18, 1.28f);
        ParticleSystem.SpawnBurst(HyperionVortexSparkParticle, startWorld, 12, 3.5f, 14f, 0.75f, 1.45f);
        ParticleSystem.SpawnBurst(HyperionVortexSparkParticle, endWorld, 14, 3.5f, 15f, 0.80f, 1.55f);
    }

    public static void SpawnHyperionRelayDeploy(Vector2 relayWorld, float aimAngle)
    {
        if (Main.dedServ) return;
        _hypVfx[_hypVfxCursor] = new HyperionVfx
        {
            Active = true, Kind = 3, StartWorld = relayWorld, Angle = aimAngle,
            Scale = 1.0f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hypVfxCursor = (_hypVfxCursor + 1) % MaxHypVfx;
        ParticleSystem.SpawnBurst(HyperionVortexSparkParticle, relayWorld, 12, 3f, 13f, 0.70f, 1.35f);
    }

    public static void SpawnHyperionTooCloseRing(Vector2 blockingRelayWorld, float minDistPx = 400f)
    {
        if (Main.dedServ) return;
        _hypVfx[_hypVfxCursor] = new HyperionVfx
        {
            Active = true, Kind = 5, StartWorld = blockingRelayWorld, Angle = 0f,
            Scale = minDistPx, Age = 0, MaxAge = 24, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hypVfxCursor = (_hypVfxCursor + 1) % MaxHypVfx;
    }

    public static void SpawnHyperionHitSpark(Vector2 hitWorld, float angle, bool isBig)
    {
        if (Main.dedServ) return;
        _hypVfx[_hypVfxCursor] = new HyperionVfx
        {
            Active = true, Kind = 4, StartWorld = hitWorld, Angle = angle,
            Scale = isBig ? 1.35f : 0.95f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _hypVfxCursor = (_hypVfxCursor + 1) % MaxHypVfx;
    }

    internal static void ClearHyperionVfx() => Array.Clear(_hypVfx, 0, _hypVfx.Length);

    internal static void UpdateHyperionVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxHypVfx; i++)
        {
            if (!_hypVfx[i].Active) continue;
            _hypVfx[i].Age++;
            if (_hypVfx[i].Age >= _hypVfx[i].MaxAge)
                _hypVfx[i].Active = false;
        }
    }

    /// <summary>
    /// Уникальная геометрическая 6-гранная дифракционная призма-ворота (замена шаблонным руническим кольцам для Hyperion!).
    /// </summary>
    private static void DrawHexagonalAperture(SpriteBatch sb, Vector2 centerScreen, float radiusPx, float beamAngle, float spinPhase, float thickness, Color outerCol, Color coreCol, float opacity)
    {
        const int sides = 6;
        Vector2 fwd = beamAngle.ToRotationVector2();
        Vector2 perp = new(-fwd.Y, fwd.X);

        Span<Vector2> pts = stackalloc Vector2[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = spinPhase + i * (MathHelper.TwoPi / sides);
            // 2.5D перспектива: сплюснуто вдоль оси луча (0.34x), раскрыто поперёк луча (1.0x)!
            float localX = MathF.Cos(a) * radiusPx * 0.34f;
            float localY = MathF.Sin(a) * radiusPx;
            pts[i] = centerScreen + fwd * localX + perp * localY;
        }

        Color glowOuter = Emission(outerCol, 0.85f * opacity);
        Color glowCore = Emission(coreCol, 0.96f * opacity);
        for (int i = 0; i < sides; i++)
        {
            Vector2 pA = pts[i];
            Vector2 pB = pts[(i + 1) % sides];
            DrawBeamSegment(sb, pA, pB, thickness * 2.4f, glowOuter);
            DrawBeamSegment(sb, pA, pB, thickness, glowCore);
        }
    }

    /// <summary>
    /// Рисует острый голографический шеврон `>` вдоль линии телеграфа реле!
    /// </summary>
    private static void DrawTelemetryChevron(SpriteBatch sb, Vector2 tipScreen, float aimAngle, float armLen, float thick, Color col, float opacity)
    {
        Vector2 backL = (aimAngle + MathHelper.Pi - 0.62f).ToRotationVector2() * armLen;
        Vector2 backR = (aimAngle + MathHelper.Pi + 0.62f).ToRotationVector2() * armLen;
        Color c = Emission(col, opacity);
        DrawBeamSegment(sb, tipScreen, tipScreen + backL, thick, c);
        DrawBeamSegment(sb, tipScreen, tipScreen + backR, thick, c);
    }

    public static void DrawHyperionArrow(SpriteBatch sb, ReadOnlySpan<Vector2> trailWorld, Vector2 headWorld, float angle, bool isTachyon, Matrix? transformMatrix = null)
    {
        if (Main.dedServ) return;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color darkTeal = new(10, 44, 58);
        Color primary = isTachyon ? new Color(112, 255, 242) : new Color(56, 236, 228);

        if (trailWorld.Length >= 2)
        {
            DrawSeamlessTaperedTrailMesh(
                sb, headWorld, trailWorld,
                maxWidthPx: isTachyon ? 12.5f : 8.5f,
                darkOutlineColor: darkTeal,
                primaryGlowColor: primary,
                coreGlowColor: Color.White,
                opacity: isTachyon ? 0.95f : 0.88f,
                darkAlpha: 0.55f,
                widthTaperPower: 1.48f,
                alphaFadePower: 1.72f,
                coreWidthRatio: 0.40f,
                headOverlapPx: isTachyon ? 5f : 3f,
                transformMatrix: view
            );
        }

        Vector2 sc = headWorld - Main.screenPosition;
        Vector2 fwd = angle.ToRotationVector2();
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;

        float len = isTachyon ? 50f : 36f;
        float w = isTachyon ? 8.0f : 5.8f;

        sb.Draw(bloom, sc, null, Emission(primary, isTachyon ? 0.66f : 0.44f), 0f, bloom.Size() * 0.5f, (isTachyon ? 34f : 24f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Surface(darkTeal, 0.94f), angle, diamond.Size() * 0.5f, new Vector2((len * 1.12f) / diamond.Width, (w * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc + fwd * 3f, null, Emission(primary, 0.96f), angle, diamond.Size() * 0.5f, new Vector2(len / diamond.Width, w / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(star, sc + fwd * 4f, null, Emission(Color.White, 0.98f), angle, star.Size() * 0.5f, new Vector2((len * 0.84f) / star.Width, (w * 0.36f) / star.Height), SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Уникальный дизайн Призма-Реле Hyperion:
    /// - Кастомный пиксель-арт спрайт HyperionRelay.png + GlowMask, направленный по телеграфу;
    /// - Голографический прицельный телеграф с бегущими вперёд шевронами `> > >` (золотится при наведении в другое реле!);
    /// - Гексагональный коллиматор у дульных клешней (никаких шаблонных рунных кругов!).
    /// </summary>
    public static void DrawHyperionPrismRelay(
        SpriteBatch sb,
        Vector2 relayWorld,
        float aimAngle,
        float telegraphLenPx,
        bool isAimingNow,
        bool isLinkedToAnotherRelay,
        float open01,
        float pulse01,
        float seed)
    {
        if (Main.dedServ || open01 <= 0.01f) return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 sc = relayWorld - Main.screenPosition;
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 nozzleSc = sc + fwd * 28f;

        Color teal = new(56, 242, 232);
        Color linkGold = new(255, 226, 128);
        Color teleCol = isLinkedToAnotherRelay ? linkGold : teal;

        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Lighting.AddLight(relayWorld, (isLinkedToAnotherRelay ? new Vector3(1.15f, 1.05f, 0.62f) : new Vector3(0.45f, 1.25f, 1.28f)) * open01);

        // 1. Голографический телеграф направления реле (чётче при прицеливании ПКМ или стыковке в цепь!)
        float teleAlpha = (isAimingNow ? 0.78f : (isLinkedToAnotherRelay ? 0.52f : 0.30f)) * open01;
        float shownLen = isAimingNow ? MathF.Min(telegraphLenPx, 1150f) : MathF.Min(telegraphLenPx, 680f);

        sb.Draw(ribbon, nozzleSc, null, Emission(teleCol, teleAlpha * 0.65f), aimAngle, ribOrig, new Vector2(shownLen / ribbon.Width, (isAimingNow ? 5.2f : 2.8f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, nozzleSc, null, Emission(Color.White, teleAlpha * 0.85f), aimAngle, ribOrig, new Vector2(shownLen / ribbon.Width, (isAimingNow ? 1.8f : 1.0f) / ribbon.Height), SpriteEffects.None, 0f);

        // Бегущие вперёд голографические шевроны `> > >` по вектору телеграфа!
        int chevrons = isAimingNow ? 7 : 4;
        for (int c = 0; c < chevrons; c++)
        {
            float frac = ((c / (float)chevrons) + time * (isAimingNow ? 1.35f : 0.75f)) % 1f;
            float fade = MathF.Sin(frac * MathHelper.Pi);
            Vector2 cPos = nozzleSc + fwd * (24f + frac * (shownLen - 32f));
            DrawTelemetryChevron(sb, cPos, aimAngle, isAimingNow ? 14f : 10f, isAimingNow ? 2.4f : 1.7f, teleCol, teleAlpha * 1.15f * fade);
        }

        // 2. Гексагональный коллиматор перед клешнями реле + мягкое свечение кристалла
        DrawHexagonalAperture(sb, nozzleSc, (22f + 10f * pulse01) * open01, aimAngle, time * 2.2f + seed, 1.8f, teleCol, Color.White, (0.75f + 0.25f * pulse01) * open01);
        sb.Draw(bloom, sc, null, Emission(teleCol, (0.48f + 0.38f * pulse01) * open01), 0f, bloom.Size() * 0.5f, (76f + 22f * pulse01) / bloom.Width, SpriteEffects.None, 0f);

        // 3. Кастомный спрайт Призма-Реле (HyperionRelay.png + GlowMask)!
        (Texture2D? mainTex, Texture2D? glowTex) = GetHyperionRelayTextures();
        float spriteScale = 0.58f * open01 * (1f + 0.10f * pulse01);
        SpriteEffects fx = MathF.Cos(aimAngle) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

        if (mainTex != null)
        {
            sb.Draw(mainTex, sc, null, Color.White * open01, aimAngle, mainTex.Size() * 0.5f, spriteScale, fx, 0f);
            if (glowTex != null)
                sb.Draw(glowTex, sc, null, Emission(isLinkedToAnotherRelay ? linkGold : Color.White, 0.96f * open01), aimAngle, glowTex.Size() * 0.5f, spriteScale, fx, 0f);
        }
        else
        {
            DrawHexagonalAperture(sb, sc, 30f * open01, aimAngle, -time * 2.8f, 2.6f, teal, Color.White, open01);
        }
    }

    internal static void DrawAllHyperionWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

        bool any = false;
        for (int i = 0; i < MaxHypVfx; i++)
            if (_hypVfx[i].Active) { any = true; break; }
        if (!any) return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        Color darkTeal = new(10, 44, 58);
        Color teal = new(56, 242, 232);
        Color overGold = new(255, 228, 128);
        Color pureWhite = Color.White;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        for (int i = 0; i < MaxHypVfx; i++)
        {
            ref readonly HyperionVfx v = ref _hypVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sA = v.StartWorld - Main.screenPosition;

            if (v.Kind == 1)
            {
                float d = MathHelper.Lerp(16f, 92f * v.Scale, ease);
                Vector2 s25 = new((d * 0.34f) / shock.Width, d / shock.Height);
                Lighting.AddLight(v.StartWorld, new Vector3(0.45f, 1.22f, 1.25f) * fade);
                sb.Draw(bloom, sA, null, Emission(teal, 0.72f * fade), 0f, bloom.Size() * 0.5f, (d * 0.92f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sA, null, Emission(teal, 0.95f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
                DrawSharpCrossFlare(sA, v.Angle, p, 145f * v.Scale, 12f * v.Scale, darkTeal, teal, pureWhite, fade, 0.80f);
            }
            else if (v.Kind == 2)
            {
                // ПРИЗМАТИЧЕСКИЙ ХИТСКАН-ЛАЗЕР РЕЛЕ (+100% на 1-м, +200%+ и 100% КРИТ при цепи через реле!)
                bool chained = v.ChainHop > 0;
                Color outerC = chained ? overGold : teal;
                Color midC = chained ? new Color(255, 244, 186) : new Color(148, 252, 248);

                Vector2 sB = v.EndWorld - Main.screenPosition;
                float len = Vector2.Distance(sA, sB);
                if (len > 10f)
                {
                    int lSteps = Math.Clamp((int)(len / 88f), 2, 16);
                    Vector3 lCol = chained ? new Vector3(1.42f, 1.28f, 0.72f) : new Vector3(0.48f, 1.32f, 1.38f);
                    for (int li = 0; li <= lSteps; li++)
                        Lighting.AddLight(Vector2.Lerp(v.StartWorld, v.EndWorld, li / (float)lSteps), lCol * fade);

                    float beamW = MathHelper.Lerp(chained ? 56f : 38f, 8f, p);

                    // Широкое атмосферное сияние вдоль луча
                    int glowDots = Math.Clamp((int)(len / 60f), 2, 22);
                    for (int gi = 0; gi <= glowDots; gi++)
                    {
                        Vector2 gp = Vector2.Lerp(sA, sB, gi / (float)glowDots);
                        sb.Draw(bloom, gp, null, Emission(outerC, 0.26f * fade), 0f, bloom.Size() * 0.5f, (beamW * 3.1f) / bloom.Width, SpriteEffects.None, 0f);
                    }

                    // HD шейдерный поток призматического лазера!
                    Span<Vector2> pts = stackalloc Vector2[10];
                    for (int k = 0; k < 10; k++) pts[k] = Vector2.Lerp(v.StartWorld, v.EndWorld, k / 9f);
                    DrawCurvedRibbonMesh(pts, beamW * 1.35f, darkTeal, outerC, pureWhite, scrollSpeed: 11f, turbulence: 0.36f, opacity: 0.98f * fade, taperStart: false, taperEnd: true, transformMatrix: view);
                    DrawCurvedRibbonMesh(pts, beamW * 0.52f, outerC, midC, pureWhite, scrollSpeed: 14f, turbulence: 0.20f, opacity: 0.98f * fade, taperStart: false, taperEnd: true, transformMatrix: view);

                    // Уникальные гексагональные дифракционные ворота вдоль всего хитскан-луча!
                    int gates = chained ? 5 : 3;
                    for (int g = 0; g < gates; g++)
                    {
                        float frac = 0.08f + g * (0.76f / gates);
                        Vector2 gPos = Vector2.Lerp(sA, sB, frac);
                        float gRad = MathHelper.Lerp(26f, chained ? 86f : 62f, ease);
                        DrawHexagonalAperture(sb, gPos, gRad, v.Angle, time * 4f + g * 0.6f + v.Seed, chained ? 2.6f : 1.9f, outerC, pureWhite, fade);
                    }
                }

                // Ослепительный старт на призме + взрывная дифракционная вспышка на конце луча!
                DrawSharpCrossFlare(sA, v.Angle, p, (chained ? 235f : 175f), chained ? 18f : 14f, darkTeal, outerC, pureWhite, fade, 0.84f);

                BurningShockwaveProfile impW = HyperionLaserEndWave with { MidColor = outerC, MaxRadiusPx = chained ? 185f : 132f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.EndWorld, p, in impW, opacity: 1.24f, transformMatrix: view);
                sb.Draw(bloom, sB, null, Emission(outerC, 0.85f * fade), 0f, bloom.Size() * 0.5f, (chained ? 175f : 125f) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sB, MathHelper.Lerp(78f, chained ? 245f : 175f, ease), -v.Angle + p * 2f + v.Seed, darkTeal, outerC, pureWhite, 1.32f * fade, 1.65f, 0.16f, view);
                DrawSharpCrossFlare(sB, v.Angle, p, chained ? 230f : 175f, chained ? 18f : 14f, darkTeal, outerC, pureWhite, fade, 0.90f);
            }
            else if (v.Kind == 3)
            {
                DrawHexagonalAperture(sb, sA, MathHelper.Lerp(18f, 88f, ease), v.Angle, time * 3.5f + v.Seed, 2.2f, teal, pureWhite, fade);
                DrawSharpCrossFlare(sA, v.Angle, p, 145f, 11f, darkTeal, teal, pureWhite, fade, 0.82f);
            }
            else if (v.Kind == 4)
            {
                DrawSeraphicRiftSlash(sA, v.Angle, p, MathHelper.Lerp(42f, 125f * v.Scale, ease), MathHelper.Lerp(22f, 5f, p), darkTeal, teal, teal, pureWhite, fade);
                DrawSharpCrossFlare(sA, v.Angle, p, 120f * v.Scale, 10f * v.Scale, darkTeal, teal, pureWhite, fade, 0.80f);
            }
            else if (v.Kind == 5)
            {
                // Красное кольцо запрещённой зоны 400px вокруг ближайшего реле!
                Color warnRed = new(255, 68, 86);
                float diam = v.Scale * 2f;
                sb.Draw(shock, sA, null, Emission(warnRed, 0.65f * fade), p * 1.2f, shock.Size() * 0.5f, diam / shock.Width, SpriteEffects.None, 0f);
            }
        }

        sb.End();
    }
}

public sealed class HyperionVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawHypAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawHypAfterProjectiles;
        EffectDrawing.ClearHyperionVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearHyperionVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateHyperionVfx();

    private static void DrawHypAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllHyperionWorldVfx(Main.spriteBatch);
    }
}
