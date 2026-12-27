#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static readonly ParticleSystemStyle StigmataBloodParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(12, 1, 5),
        MainColor = new Color(235, 20, 54),
        CoreColor = new Color(255, 224, 214),
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.93f
    };

    private static readonly BurningShockwaveProfile StigmataCrucifixionWave = BurningShockwaveProfile.RubyConstellation with
    {
        CoreColor = new Color(255, 244, 232),
        MidColor = new Color(235, 20, 54),
        TrailColor = new Color(18, 2, 8),
        StartRadiusPx = 22f,
        MaxRadiusPx = 460f,
        EdgeThicknessPx = 24f,
        TrailLengthPx = 145f,
        EdgeJaggednessPx = 22f,
        NoiseFrequency = 8.4f,
        TrailTurbulence = 0.70f,
        FlowSpeed = 3.8f,
        ExpandEasePower = 2.30f
    };

    private struct StigmataTransientVfx
    {
        public bool Active;
        public byte Kind; // 1 = NailEmbedRing, 2 = ChainTouchSlash, 3 = NailCrossExecution, 4 = FullCrucifixionFinale, 5 = SoulImpact
        public Vector2 WorldPos;
        public float Angle;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct StigmataChainSnapArc
    {
        public bool Active;
        public byte Kind; // 0 = RMB Chain Snap, 1 = Shared Damage Pulse
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxStigmataVfx = 56;
    private const int MaxStigmataSnaps = 32;
    private static readonly StigmataTransientVfx[] _stigmataVfxPool = new StigmataTransientVfx[MaxStigmataVfx];
    private static readonly StigmataChainSnapArc[] _stigmataSnaps = new StigmataChainSnapArc[MaxStigmataSnaps];
    private static int _stigmataVfxCursor;
    private static int _stigmataSnapCursor;
    private static Texture2D? _cachedBloodyChainTex;
    private static bool _checkedBloodyChainTex;
    private static readonly List<Projectile> _stigmataScratchNails = new(8);
    private static BasicEffect? _stigmataZoneEffect;
    private static readonly VertexPositionColor[] _stigmataZoneVerts = new VertexPositionColor[18];

    private static Texture2D? GetStigmataChainLinkTexture()
    {
        if (!_checkedBloodyChainTex)
        {
            _checkedBloodyChainTex = true;
            if (ModContent.HasAsset(ChainLinkSpritePath))
                _cachedBloodyChainTex = ModContent.Request<Texture2D>(ChainLinkSpritePath, AssetRequestMode.ImmediateLoad).Value;
        }
        return _cachedBloodyChainTex is { IsDisposed: false } t ? t : null;
    }

    public static void SpawnStigmataEmbedRing(Vector2 worldPos, float nailAngle)
    {
        if (Main.dedServ)
            return;
        _stigmataVfxPool[_stigmataVfxCursor] = new StigmataTransientVfx
        {
            Active = true, Kind = 1, WorldPos = worldPos, Angle = nailAngle,
            RadiusPx = 64f, Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataVfxCursor = (_stigmataVfxCursor + 1) % MaxStigmataVfx;
    }

    public static void SpawnStigmataChainCutSpark(Vector2 worldPos, float chainAngle)
    {
        if (Main.dedServ)
            return;
        _stigmataVfxPool[_stigmataVfxCursor] = new StigmataTransientVfx
        {
            Active = true, Kind = 2, WorldPos = worldPos, Angle = chainAngle,
            RadiusPx = 78f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataVfxCursor = (_stigmataVfxCursor + 1) % MaxStigmataVfx;
    }

    public static void SpawnStigmataNailCrossExecution(Vector2 worldPos, float nailAngle)
    {
        if (Main.dedServ)
            return;
        _stigmataVfxPool[_stigmataVfxCursor] = new StigmataTransientVfx
        {
            Active = true, Kind = 3, WorldPos = worldPos, Angle = nailAngle,
            RadiusPx = 215f, Age = 0, MaxAge = 22, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataVfxCursor = (_stigmataVfxCursor + 1) % MaxStigmataVfx;
    }

    public static void SpawnStigmataFullCrucifixionFinale(Vector2 centroidWorld, float radiusPx)
    {
        if (Main.dedServ)
            return;
        _stigmataVfxPool[_stigmataVfxCursor] = new StigmataTransientVfx
        {
            Active = true, Kind = 4, WorldPos = centroidWorld, Angle = 0f,
            RadiusPx = radiusPx, Age = 0, MaxAge = 44, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataVfxCursor = (_stigmataVfxCursor + 1) % MaxStigmataVfx;
    }

    public static void SpawnStigmataSoulImpact(Vector2 worldPos, float angle)
    {
        if (Main.dedServ)
            return;
        _stigmataVfxPool[_stigmataVfxCursor] = new StigmataTransientVfx
        {
            Active = true, Kind = 5, WorldPos = worldPos, Angle = angle,
            RadiusPx = 140f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataVfxCursor = (_stigmataVfxCursor + 1) % MaxStigmataVfx;
    }

    public static void SpawnStigmataChainSnap(Vector2 startWorld, Vector2 endWorld)
    {
        if (Main.dedServ)
            return;
        _stigmataSnaps[_stigmataSnapCursor] = new StigmataChainSnapArc
        {
            Active = true, Kind = 0, StartWorld = startWorld, EndWorld = endWorld,
            Age = 0, MaxAge = 16, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataSnapCursor = (_stigmataSnapCursor + 1) % MaxStigmataSnaps;
    }

    public static void SpawnStigmataSharePulse(Vector2 startWorld, Vector2 endWorld)
    {
        if (Main.dedServ)
            return;
        _stigmataSnaps[_stigmataSnapCursor] = new StigmataChainSnapArc
        {
            Active = true, Kind = 1, StartWorld = startWorld, EndWorld = endWorld,
            Age = 0, MaxAge = 10, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _stigmataSnapCursor = (_stigmataSnapCursor + 1) % MaxStigmataSnaps;
    }

    internal static void ClearStigmataVfx()
    {
        Array.Clear(_stigmataVfxPool, 0, _stigmataVfxPool.Length);
        Array.Clear(_stigmataSnaps, 0, _stigmataSnaps.Length);
    }

    internal static void UnloadStigmataResources()
    {
        ClearStigmataVfx();
        if (!Main.dedServ && _stigmataZoneEffect != null)
        {
            BasicEffect? fx = _stigmataZoneEffect;
            _stigmataZoneEffect = null;
            Main.QueueMainThreadAction(() => fx?.Dispose());
        }
    }

    internal static void UpdateStigmataVfx()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxStigmataVfx; i++)
        {
            if (!_stigmataVfxPool[i].Active) continue;
            _stigmataVfxPool[i].Age++;
            if (_stigmataVfxPool[i].Age >= _stigmataVfxPool[i].MaxAge)
                _stigmataVfxPool[i].Active = false;
        }

        for (int i = 0; i < MaxStigmataSnaps; i++)
        {
            if (!_stigmataSnaps[i].Active) continue;
            _stigmataSnaps[i].Age++;
            if (_stigmataSnaps[i].Age >= _stigmataSnaps[i].MaxAge)
                _stigmataSnaps[i].Active = false;
        }
    }

    public static void DrawStigmataDrawCharge(
        SpriteBatch sb,
        Vector2 crossbowWorld,
        float aimAngle,
        float charge01,
        bool bloodChoir,
        int activeNailCount,
        int maxNails,
        float seed)
    {
        if (Main.dedServ || charge01 <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float t = Math.Clamp(charge01, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 2.1f);
        Vector2 fwd = aimAngle.ToRotationVector2();
        Vector2 muzzleScreen = crossbowWorld - Main.screenPosition + fwd * 28f;

        Color inkBlack = new(7, 1, 4);
        Color arterial = new(235, 20, 54);
        Color antiqueGold = new(230, 180, 90);
        Color boneIvory = new(255, 242, 226);

        Texture2D hex = CursedHexSeal;
        Texture2D shock = SoftShockwaveRing;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        float sealD = MathHelper.Lerp(24f, bloodChoir ? 64f : 52f, ease);
        Vector2 s25 = new((sealD * 0.42f) / hex.Width, sealD / hex.Height);
        sb.Draw(hex, muzzleScreen, null, Surface(inkBlack, 0.85f * ease), aimAngle + time * 2.8f + seed, hex.Size() * 0.5f, s25 * 1.08f, SpriteEffects.None, 0f);
        sb.Draw(hex, muzzleScreen, null, Emission(bloodChoir ? antiqueGold : arterial, (0.68f + 0.30f * t) * ease), aimAngle + time * 2.8f + seed, hex.Size() * 0.5f, s25, SpriteEffects.None, 0f);

        float ringD = MathHelper.Lerp(74f, 18f, ease);
        Vector2 r25 = new((ringD * 0.36f) / shock.Width, ringD / shock.Height);
        sb.Draw(shock, muzzleScreen, null, Emission(arterial, 0.78f * t), aimAngle, shock.Size() * 0.5f, r25, SpriteEffects.None, 0f);

        float sightLen = MathHelper.Lerp(100f, 460f, ease);
        float sightW = MathHelper.Lerp(6.5f, 1.6f, t);
        sb.Draw(ribbon, muzzleScreen, null, Emission(arterial, 0.35f + 0.50f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, (sightW * 1.8f) / ribbon.Height), SpriteEffects.None, 0f);
        sb.Draw(ribbon, muzzleScreen, null, Emission(boneIvory, 0.45f + 0.52f * t), aimAngle, ribOrig, new Vector2(sightLen / ribbon.Width, sightW / ribbon.Height), SpriteEffects.None, 0f);

        Vector2 counterBase = crossbowWorld - Main.screenPosition + new Vector2(0f, -46f);
        int cap = Math.Max(1, maxNails);
        for (int i = 0; i < cap; i++)
        {
            float xOff = (i - (cap - 1) * 0.5f) * 14f;
            Vector2 p = counterBase + new Vector2(xOff, 0f);
            bool filled = i < activeNailCount;
            sb.Draw(diamond, p, null, Surface(inkBlack, 0.88f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(14f / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
            if (filled)
            {
                Color pipCol = activeNailCount >= cap ? antiqueGold : arterial;
                sb.Draw(diamond, p, null, Emission(pipCol, 0.96f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(11f / diamond.Width, 4.2f / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    public static void DrawStigmataNailVisual(
        SpriteBatch sb,
        Texture2D nailTex,
        Texture2D? glowTex,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        Vector2 shackleWorld,
        float angle,
        bool isEmbedded,
        bool isFullNetwork4,
        float echoFlash,
        float executionTension,
        Color lightColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;

        Color inkBlack = new(7, 1, 4);
        Color arterial = new(235, 20, 54);
        Color antiqueGold = new(230, 180, 90);
        Color boneIvory = new(255, 242, 226);

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D star = PointedStarRay;

        if (!isEmbedded && trailWorld.Length >= 2)
        {
            // Более лёгкий, воздушный, каплевидно-заострённый шлейф вместо плотной сплошной полосы!
            DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: headWorld,
                trailWorld: trailWorld,
                maxWidthPx: 11.5f,
                darkOutlineColor: inkBlack,
                primaryGlowColor: arterial,
                coreGlowColor: boneIvory,
                opacity: 0.52f,
                darkAlpha: 0.42f,
                widthTaperPower: 1.65f,
                alphaFadePower: 1.95f,
                coreWidthRatio: 0.24f,
                headOverlapPx: 2f,
                transformMatrix: view
            );
        }

        Vector2 headScreen = headWorld - Main.screenPosition;
        Vector2 shackleScreen = shackleWorld - Main.screenPosition;
        Vector2 nailFwd = angle.ToRotationVector2();
        if (isEmbedded)
        {
            float beat = EvaluateHeartbeatPulse(time, isFullNetwork4 ? 2.4f : 1.5f);
            float haloR = 24f + 8f * beat + 20f * echoFlash + 22f * executionTension;
            Color haloCol = isFullNetwork4 ? Color.Lerp(arterial, antiqueGold, 0.45f) : arterial;

            // 1. Якорь-разлом пространства ровно в точке, куда вонзился кол (чтобы кол не висел просто в пустом воздухе!)
            Vector2 anchorWorld = headWorld + nailFwd * 12f;
            Vector2 anchorScreen = anchorWorld - Main.screenPosition;
            float tearLen = 48f + 10f * beat + 16f * executionTension;
            float tearWid = 16f + 4f * beat + 8f * executionTension;

            DrawDimensionalTear(
                worldCenter: anchorWorld,
                rotation: angle + MathHelper.PiOver2,
                lengthPx: tearLen,
                widthPx: tearWid,
                openProgress: 0.88f,
                seed: (headWorld.X * 0.03f + headWorld.Y * 0.07f),
                abyssColor: inkBlack,
                nebulaColor: haloCol,
                rimColor: isFullNetwork4 ? antiqueGold : arterial,
                intensity: 1.05f + 0.35f * MathF.Max(echoFlash, executionTension),
                transformMatrix: view
            );

            // Наклонное 2.5D-кольцо фиксации и тонкая кровавая трещина вокруг точки входа кола
            float clampD = 34f + 6f * beat;
            Vector2 clamp25 = new((clampD * 0.32f) / shock.Width, clampD / shock.Height);
            sb.Draw(bloom, anchorScreen, null, Surface(inkBlack, 0.78f), 0f, bloom.Size() * 0.5f, (clampD * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, anchorScreen, null, Emission(haloCol, 0.68f + 0.25f * beat), angle, shock.Size() * 0.5f, clamp25, SpriteEffects.None, 0f);

            // 2. Тёмно-багровый ореол под кандалом-кольцом
            sb.Draw(bloom, shackleScreen, null, Surface(inkBlack, 0.65f), 0f, bloom.Size() * 0.5f, (haloR * 1.32f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, shackleScreen, null, Emission(haloCol, 0.42f + 0.36f * MathF.Max(echoFlash, executionTension)), 0f, bloom.Size() * 0.5f, (haloR * 1.22f) / bloom.Width, SpriteEffects.None, 0f);

            if (echoFlash > 0.04f)
            {
                float ringD = MathHelper.Lerp(20f, 82f, 1f - echoFlash);
                sb.Draw(shock, shackleScreen, null, Emission(antiqueGold, 0.88f * echoFlash), 0f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);
            }
        }

        const float scale = 0.54f;
        float spriteRot = angle + MathHelper.PiOver2;
        sb.Draw(nailTex, headScreen, null, lightColor, spriteRot, nailTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        if (glowTex != null)
        {
            float glowPulse = 0.85f + 0.15f * MathF.Sin(time * 9f) + 0.42f * MathF.Max(echoFlash, executionTension);
            sb.Draw(glowTex, headScreen, null, Color.White * Math.Min(1.2f, glowPulse), spriteRot, glowTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }

        if (isEmbedded && (isFullNetwork4 || executionTension > 0.05f))
        {
            float s = MathHelper.Lerp(16f, 34f, MathF.Max(executionTension, isFullNetwork4 ? 0.42f : 0f));
            sb.Draw(star, shackleScreen, null, Emission(boneIvory, 0.90f), angle, star.Size() * 0.5f, new Vector2(s / star.Width, 2.6f / star.Height), SpriteEffects.None, 0f);
            sb.Draw(star, shackleScreen, null, Emission(antiqueGold, 0.85f), angle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((s * 0.82f) / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
        }
    }

    public static void DrawStigmataLinkedNpcBrand(SpriteBatch sb, NPC npc, float fade, float sharePulse)
    {
        if (Main.dedServ || fade <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 center = npc.Center - Main.screenPosition;
        Texture2D hex = CursedHexSeal;
        Texture2D bloom = SoftBloomCircle;

        float r = Math.Clamp(MathF.Max(npc.width, npc.height) * 0.42f, 20f, 44f) * (1f + 0.22f * sharePulse);
        Color arterial = new(235, 20, 54);
        Color boneIvory = new(255, 240, 224);

        sb.Draw(bloom, center, null, Emission(arterial, (0.26f + 0.38f * sharePulse) * fade), 0f, bloom.Size() * 0.5f, (r * 2.1f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(hex, center, null, Surface(new Color(7, 1, 4), 0.72f * fade), time * 1.4f, hex.Size() * 0.5f, (r * 2.06f) / hex.Width, SpriteEffects.None, 0f);
        sb.Draw(hex, center, null, Emission(sharePulse > 0.2f ? boneIvory : arterial, (0.66f + 0.34f * sharePulse) * fade), time * 1.4f, hex.Size() * 0.5f, (r * 2.0f) / hex.Width, SpriteEffects.None, 0f);
    }

    public static void DrawStigmataDeathSoul(
        SpriteBatch sb,
        ReadOnlySpan<Vector2> trailWorld,
        Vector2 headWorld,
        float angle,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ)
            return;

        Matrix view = transformMatrix ?? Main.GameViewMatrix.TransformationMatrix;
        Vector2 headScreen = headWorld - Main.screenPosition;
        Color inkBlack = new(7, 1, 4);
        Color arterial = new(235, 20, 54);
        Color soulIvory = new(255, 246, 232);

        if (trailWorld.Length >= 2)
        {
            DrawCurvedRibbonMesh(
                worldPoints: trailWorld,
                maxWidthPx: 26f,
                darkColor: inkBlack,
                primaryColor: arterial,
                coreColor: soulIvory,
                scrollSpeed: 5.5f,
                turbulence: 0.85f,
                opacity: 0.95f,
                taperStart: false,
                taperEnd: true,
                transformMatrix: view
            );
        }

        Texture2D bloom = SoftBloomCircle;
        Texture2D star = PointedStarRay;
        sb.Draw(bloom, headScreen, null, Surface(inkBlack, 0.85f), 0f, bloom.Size() * 0.5f, 44f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(arterial, 0.88f), 0f, bloom.Size() * 0.5f, 42f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, headScreen, null, Emission(soulIvory, 0.96f), 0f, bloom.Size() * 0.5f, 20f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(star, headScreen, null, Emission(soulIvory, 0.95f), angle, star.Size() * 0.5f, new Vector2(46f / star.Width, 5.5f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, headScreen, null, Emission(arterial, 0.88f), angle + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(30f / star.Width, 4.2f / star.Height), SpriteEffects.None, 0f);
    }

    internal static void DrawAllStigmataWorldVfx(SpriteBatch sb)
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

        DrawActiveNailChainNetworks(sb, time, view);

        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        for (int i = 0; i < MaxStigmataSnaps; i++)
        {
            ref readonly StigmataChainSnapArc s = ref _stigmataSnaps[i];
            if (!s.Active) continue;

            float p = Math.Clamp(s.Age / (float)Math.Max(1, s.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.35f);
            if (fade <= 0.01f) continue;

            Vector2 a = s.StartWorld - Main.screenPosition;
            Vector2 b = s.EndWorld - Main.screenPosition;
            if (s.Kind == 0)
            {
                // ПКМ разрыв цепи — на 30% компактнее и острее!
                DrawCrimsonLightning(s.StartWorld, s.EndWorld, p, s.Seed, 0.48f * fade, blackMode: false, tint: new Color(255, 198, 128), transformMatrix: view);
                DrawUltraHDLightning(sb, a, b, MathF.Floor(time * 28f) + s.Seed, 2.2f * fade, 16f, fade, new Color(7, 1, 4), new Color(235, 20, 54), new Color(255, 242, 226), spawnBranches: false);
            }
            else
            {
                // Импульс делёжки 30% урона между связанными врагами
                Vector2 d = b - a;
                float len = d.Length();
                if (len > 4f)
                {
                    float rot = d.ToRotation();
                    sb.Draw(ribbon, a, null, Emission(new Color(235, 20, 54), 0.72f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (7.5f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, a, null, Emission(new Color(255, 240, 224), 0.90f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (2.4f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                }
            }
        }

        for (int i = 0; i < MaxStigmataVfx; i++)
        {
            ref readonly StigmataTransientVfx v = ref _stigmataVfxPool[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            if (v.Kind == 1) DrawEmbedRingVfx(sb, in v, p);
            else if (v.Kind == 2) DrawChainCutSparkVfx(sb, in v, p);
            else if (v.Kind == 3) DrawNailCrossExecutionVfx(sb, in v, p, view);
            else if (v.Kind == 4) DrawFullCrucifixionFinaleVfx(sb, in v, p, view);
            else if (v.Kind == 5) DrawSoulImpactVfx(sb, in v, p);
        }

        sb.End();
    }

    private static void DrawActiveNailChainNetworks(SpriteBatch sb, float time, Matrix view)
    {
        Texture2D? chainTex = GetStigmataChainLinkTexture();
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D hex = CursedHexSeal;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Color inkBlack = new(7, 1, 4);
        Color arterial = new(235, 20, 54);
        Color antiqueGold = new(230, 180, 90);
        Color boneIvory = new(255, 242, 226);

        int nailType = ModContent.ProjectileType<StigmataNailProjectile>();
        int execType = ModContent.ProjectileType<StigmataExcommunication>();

        for (int owner = 0; owner < Main.maxPlayers; owner++)
        {
            Player p = Main.player[owner];
            if (!p.active) continue;

            _stigmataScratchNails.Clear();
            StigmataNailProjectile.CollectOwnerEmbeddedNails(owner, nailType, _stigmataScratchNails);
            int count = _stigmataScratchNails.Count;
            if (count == 0) continue;

            float execTension = 0f;
            for (int e = 0; e < Main.maxProjectiles; e++)
            {
                Projectile ep = Main.projectile[e];
                if (ep.active && ep.owner == owner && ep.type == execType && ep.ModProjectile is StigmataExcommunication ex)
                {
                    execTension = MathF.Max(execTension, ex.StringTension01);
                    break;
                }
            }

            const float maxChainDist = 420f;
            var polyPts = new List<Vector2>(count);
            bool allIntact = StigmataNailProjectile.BuildPerimeterAndCheckIntact(_stigmataScratchNails, polyPts, maxChainDist);
            bool isFull4 = count >= 4 && allIntact;

            Vector2 centroidWorld = Vector2.Zero;
            for (int i = 0; i < count; i++)
            {
                var nail = (StigmataNailProjectile)_stigmataScratchNails[i].ModProjectile;
                centroidWorld += nail.ShackleWorldPos;

                if (execTension > 0.02f)
                {
                    Vector2 ns = nail.ShackleWorldPos - Main.screenPosition;
                    float ringR = MathHelper.Lerp(18f, 82f, execTension);
                    DrawDemonicHexSeal(sb, ns, ringR, time * 3.8f + i * 1.4f, 0.82f * execTension, arterial, antiqueGold, blackOuterRing: true, includePentagram: false, transformMatrix: view);

                    float teleLen = MathHelper.Lerp(64f, 238f, execTension);
                    float teleW = MathHelper.Lerp(5.2f, 1.3f, execTension);
                    for (int axis = 0; axis < 2; axis++)
                    {
                        float a = nail.NailRotation + MathHelper.PiOver4 + axis * MathHelper.PiOver2;
                        Vector2 dir = a.ToRotationVector2();
                        Vector2 start = ns - dir * (teleLen * 0.5f);
                        sb.Draw(ribbon, start, null, Emission(arterial, 0.70f * execTension), a, ribOrig, new Vector2(teleLen / ribbon.Width, (teleW * 2.0f) / ribbon.Height), SpriteEffects.None, 0f);
                        sb.Draw(ribbon, start, null, Emission(boneIvory, 0.92f * execTension), a, ribOrig, new Vector2(teleLen / ribbon.Width, teleW / ribbon.Height), SpriteEffects.None, 0f);
                    }
                }
            }

            if (count < 2) continue;

            centroidWorld /= count;
            int edgeCount = count == 2 ? 1 : count;

            for (int i = 0; i < edgeCount; i++)
            {
                var nailA = (StigmataNailProjectile)_stigmataScratchNails[i].ModProjectile;
                var nailB = (StigmataNailProjectile)_stigmataScratchNails[(i + 1) % count].ModProjectile;

                Vector2 wA = nailA.ShackleWorldPos;
                Vector2 wB = nailB.ShackleWorldPos;
                float dist = Vector2.Distance(wA, wB);
                // Строгий радиус соединения цепей: > 300px -> цепь порвана!
                if (dist < 10f || dist > maxChainDist) continue;

                Vector2 sA = wA - Main.screenPosition;
                Vector2 sB = wB - Main.screenPosition;

                float pulse = MathF.Max(nailA.EchoPulse01, nailB.EchoPulse01);
                // При приближении к 300px (235..300px) цепь заметно натягивается и подрагивает!
                float strain01 = Math.Clamp((dist - 340f) / 80f, 0f, 1f);
                float sag = MathHelper.Lerp(Math.Clamp(dist * 0.085f, 5f, 22f) * (1f - 0.75f * strain01), 0f, execTension);
                Color chainGlow = isFull4
                    ? Color.Lerp(arterial, antiqueGold, 0.42f + 0.35f * execTension)
                    : Color.Lerp(arterial, boneIvory, 0.32f * strain01);

                float linkScale = MathHelper.Lerp(0.54f, 0.44f, execTension);

                DrawVoidSlackTether(sb, sA, sB, time, 0.76f, inkBlack, chainGlow, sagPx: sag);

                if (chainTex != null)
                {
                    DrawChainTether(
                        sb, chainTex, sA, sB, time,
                        sagPx: sag,
                        scale: linkScale,
                        overlapRatio: 0.28f,
                        tintColor: Color.Lerp(new Color(165, 138, 136), boneIvory, 0.35f * MathF.Max(MathF.Max(pulse, execTension), strain01)),
                        crimsonGlowColor: chainGlow,
                        opacity: 0.95f,
                        maxLinks: 56,
                        sway: execTension < 0.35f && strain01 < 0.55f
                    );
                }

                if (pulse > 0.05f || execTension > 0.05f || isFull4 || strain01 > 0.15f)
                {
                    float strAlpha = Math.Clamp(MathF.Max(MathF.Max(pulse, execTension), MathF.Max(isFull4 ? 0.40f : 0f, strain01 * 0.55f)), 0f, 1f);
                    Vector2 delta = sB - sA;
                    float rot = delta.ToRotation();
                    Vector2 perp = new(-delta.Y / dist, delta.X / dist);
                    float vib = (execTension > 0.05f || strain01 > 0.35f)
                        ? MathF.Sin(time * 95f + i * 2.1f) * (2.2f * MathF.Max(execTension, strain01 * 0.65f))
                        : 0f;

                    sb.Draw(ribbon, sA + perp * vib, null, Emission(chainGlow, 0.68f * strAlpha), rot, ribOrig, new Vector2(dist / ribbon.Width, (4.4f + 3.2f * execTension) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, sA + perp * vib, null, Emission(boneIvory, 0.86f * strAlpha), rot, ribOrig, new Vector2(dist / ribbon.Width, (1.4f + 1.4f * execTension) / ribbon.Height), SpriteEffects.None, 0f);

                    if (isFull4 || execTension > 0.2f)
                    {
                        DrawUltraHDLightning(
                            sb, sA, sB,
                            seed: MathF.Floor(time * 22f) * 5.7f + i * 19.3f,
                            thicknessPx: 1.5f + 1.2f * execTension,
                            maxDisplacementPx: MathHelper.Lerp(12f, 5f, execTension),
                            opacity: (isFull4 ? 0.50f : 0.0f) + 0.42f * execTension,
                            darkShadowColor: inkBlack,
                            primaryGlowColor: chainGlow,
                            coreColor: boneIvory,
                            spawnBranches: false,
                            sagPx: sag,
                            tetherTime: time
                        );
                    }
                }
            }

            // Опасная центральная область "Адского Заточения Сущности" для любого целого замкнутого контура (3–4 кола, <=300px)!
            if (count >= 3 && allIntact)
            {
                DrawStigmataInfernalContainmentZone(sb, polyPts, centroidWorld, isFull4, execTension, time, view);
            }
        }
    }


    /// <summary>
    /// Отрисовывает центральную область между 3–4 кольями как опасное «Адское Заточение Сущности»:
    /// 1) GPU-заливка точного многоугольника тёмной багрово-обсидиановой мглой (видно всю зону Blood Choir!);
    /// 2) Диагональные нити-решётки заточения и пульсирующая кровавая миазма (SumiInkBleed.fxb);
    /// 3) В центре — запечатанная трещина-вихрь Бездны (AccretionVortex + AbyssWindow + 3D DemonicRuneRing + всходящие искры)!
    /// </summary>
    private static void DrawStigmataInfernalContainmentZone(
        SpriteBatch sb,
        List<Vector2> polyWorldPts,
        Vector2 centroidWorld,
        bool isFull4,
        float execTension,
        float time,
        Matrix view)
    {
        int n = polyWorldPts.Count;
        if (n < 3)
            return;

        Color inkBlack = new(6, 0, 5);
        Color arterial = new(235, 18, 52);
        Color antiqueGold = new(236, 182, 88);
        Color boneIvory = new(255, 240, 224);

        float beat = EvaluateHeartbeatPulse(time, isFull4 ? 2.1f : 1.45f);
        float avgRadius = 0f;
        for (int i = 0; i < n; i++)
            avgRadius += Vector2.Distance(centroidWorld, polyWorldPts[i]);
        avgRadius /= n;
        float coreR = Math.Clamp(avgRadius * 0.52f, 34f, 118f);

        // 1. GPU-заливка внутренней площади многоугольника тёмно-багровой мглой заточения (TriangleList)
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        if (_stigmataZoneEffect == null || _stigmataZoneEffect.IsDisposed)
        {
            _stigmataZoneEffect = new BasicEffect(gd)
            {
                VertexColorEnabled = true,
                TextureEnabled = false,
                LightingEnabled = false,
                FogEnabled = false
            };
        }

        Vector2 cScreen = centroidWorld - Main.screenPosition;
        float veilAlpha = (isFull4 ? 0.34f : 0.22f) + 0.14f * beat + 0.24f * execTension;
        Color centerFill = new(18, 2, 10, (byte)Math.Clamp((int)(veilAlpha * 255f), 0, 210));
        Color edgeFill = new(122, 8, 28, (byte)Math.Clamp((int)((veilAlpha * 0.72f) * 255f), 0, 175));

        int triCount = Math.Min(n, 6);
        for (int i = 0; i < triCount; i++)
        {
            Vector2 aScreen = polyWorldPts[i] - Main.screenPosition;
            Vector2 bScreen = polyWorldPts[(i + 1) % n] - Main.screenPosition;
            int vIdx = i * 3;
            _stigmataZoneVerts[vIdx] = new VertexPositionColor(new Vector3(cScreen, 0f), centerFill);
            _stigmataZoneVerts[vIdx + 1] = new VertexPositionColor(new Vector3(aScreen, 0f), edgeFill);
            _stigmataZoneVerts[vIdx + 2] = new VertexPositionColor(new Vector3(bScreen, 0f), edgeFill);
        }

        sb.End();
        Viewport vp = gd.Viewport;
        _stigmataZoneEffect.World = Matrix.Identity;
        _stigmataZoneEffect.View = view;
        _stigmataZoneEffect.Projection = Matrix.CreateOrthographicOffCenter(0f, vp.Width, vp.Height, 0f, -1f, 1f);
        gd.BlendState = BlendState.NonPremultiplied;
        gd.RasterizerState = RasterizerState.CullNone;
        gd.DepthStencilState = DepthStencilState.None;
        foreach (EffectPass pass in _stigmataZoneEffect.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleList, _stigmataZoneVerts, 0, triCount);
        }
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            view
        );

        // 2. Внутренние сдерживающие лучи-жилы от каждого кола прямо к сердцу заточения (опасная клетка!)
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        for (int i = 0; i < n; i++)
        {
            Vector2 aScreen = polyWorldPts[i] - Main.screenPosition;
            Vector2 d = cScreen - aScreen;
            float len = d.Length();
            if (len < 12f) continue;

            float rot = d.ToRotation();
            float lineAlpha = (isFull4 ? 0.42f : 0.24f) + 0.25f * beat + 0.35f * execTension;
            sb.Draw(ribbon, aScreen, null, Emission(arterial, lineAlpha), rot, ribOrig, new Vector2(len / ribbon.Width, (3.6f + 2.8f * execTension) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, aScreen, null, Emission(isFull4 ? antiqueGold : boneIvory, lineAlpha * 0.72f), rot, ribOrig, new Vector2(len / ribbon.Width, 1.3f / ribbon.Height), SpriteEffects.None, 0f);
        }

        // 3. Кровавая тушь (SumiInkBleed) + затягивающий вихрь заточения (AccretionVortex) + разлом Бездны (AbyssWindow)!
        DrawBloodMiasmaZone(sb, centroidWorld, coreR * 1.18f, seed: 7.3f, spreadProgress: isFull4 ? 0.92f : 0.65f, fadeAlpha: (isFull4 ? 0.62f : 0.40f) + 0.25f * execTension);
        DrawAccretionVortex(
            worldCenter: centroidWorld,
            diameterPx: coreR * (isFull4 ? 1.85f : 1.35f) * (1f + 0.14f * beat),
            intensity: (isFull4 ? 1.05f : 0.65f) + 0.45f * execTension,
            suctionSpeed: isFull4 ? 2.8f : 1.7f,
            darkColor: inkBlack,
            primaryColor: arterial,
            coreColor: isFull4 ? antiqueGold : boneIvory,
            transformMatrix: view
        );

        DrawDimensionalTear(
            worldCenter: centroidWorld,
            rotation: MathHelper.PiOver2 + MathF.Sin(time * 1.8f) * 0.12f,
            lengthPx: coreR * (isFull4 ? 1.72f : 1.20f) * (1f + 0.12f * beat),
            widthPx: coreR * (isFull4 ? 0.54f : 0.36f) * (1f + 0.25f * execTension),
            openProgress: isFull4 ? 0.95f : 0.72f,
            seed: 13.7f,
            abyssColor: inkBlack,
            nebulaColor: arterial,
            rimColor: isFull4 ? antiqueGold : arterial,
            intensity: (isFull4 ? 1.35f : 0.85f) + 0.45f * execTension,
            transformMatrix: view
        );

        // 4. При 4/4 (Полное Распятие готово!) — два встречных наклонных 3D-гироскопа заточения + всходящие искры крови!
        if (isFull4)
        {
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, centroidWorld, coreR * 0.98f, time * 2.2f, 0.88f, 0.32f, 0.18f, arterial * (0.76f + 0.22f * beat), true, view, passes: 2);
            Draw3DGyroscopeQuad(sb, DemonicRuneRing, centroidWorld, coreR * 0.76f, -time * 3.1f, -0.72f, 0.48f, -0.26f, antiqueGold * (0.64f + 0.30f * execTension), true, view, passes: 1);
        }

        if (!Main.gamePaused && Main.GameUpdateCount % (isFull4 ? 4u : 7u) == 0)
        {
            Vector2 spawnPt = centroidWorld + Main.rand.NextVector2Circular(coreR * 0.95f, coreR * 0.95f);
            ParticleSystem.Spawn(
                Main.rand.NextBool(3) ? UmbralDarkWispParticle : StigmataBloodParticle,
                spawnPt,
                new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), Main.rand.NextFloat(-2.6f, -0.9f)),
                scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                lifetimeOverride: Main.rand.Next(14, 24)
            );
        }
    }

    private static void DrawEmbedRingVfx(SpriteBatch sb, in StigmataTransientVfx v, float p)
    {
        float fade = MathF.Pow(1f - p, 1.35f);
        if (fade <= 0.01f) return;
        float ease = 1f - MathF.Pow(1f - p, 2.3f);
        Vector2 pos = v.WorldPos - Main.screenPosition;
        Texture2D shock = SoftShockwaveRing;
        float diam = MathHelper.Lerp(18f, v.RadiusPx * 2f, ease);
        Vector2 s25 = new((diam * 0.36f) / shock.Width, diam / shock.Height);
        sb.Draw(shock, pos, null, Surface(new Color(7, 1, 4), 0.80f * fade), v.Angle, shock.Size() * 0.5f, s25 * 1.08f, SpriteEffects.None, 0f);
        sb.Draw(shock, pos, null, Emission(new Color(235, 20, 54), 0.92f * fade), v.Angle, shock.Size() * 0.5f, s25, SpriteEffects.None, 0f);
        DrawSharpCrossFlare(pos, v.Angle, p, 112f, 8.5f, new Color(7, 1, 4), new Color(235, 20, 54), new Color(255, 236, 220), fade, 0.58f);
    }

    private static void DrawChainCutSparkVfx(SpriteBatch sb, in StigmataTransientVfx v, float p)
    {
        float fade = MathF.Pow(1f - p, 1.3f);
        if (fade <= 0.01f) return;
        DrawSharpCrossFlare(v.WorldPos - Main.screenPosition, v.Angle, p, v.RadiusPx, 7.0f, new Color(7, 1, 4), new Color(235, 20, 54), new Color(255, 232, 214), fade, 0.65f);
    }

    private static void DrawNailCrossExecutionVfx(SpriteBatch sb, in StigmataTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.25f);
        if (fade <= 0.01f) return;

        float ease = 1f - MathF.Pow(1f - p, 2.4f);
        Vector2 centerScreen = v.WorldPos - Main.screenPosition;
        Color inkBlack = new(7, 1, 4);
        Color arterial = new(235, 20, 54);
        Color antiqueGold = new(230, 180, 90);
        Color boneIvory = new(255, 244, 232);

        // На 30% компактнее и острее!
        float slashLen = MathHelper.Lerp(100f, v.RadiusPx * 1.65f, ease);
        float slashThick = MathHelper.Lerp(64f, 12f, p);

        for (int axis = 0; axis < 2; axis++)
        {
            float a = v.Angle + MathHelper.PiOver4 + axis * MathHelper.PiOver2;
            Vector2 dir = a.ToRotationVector2();
            DrawSeraphicRiftSlash(centerScreen, a, p, slashLen, slashThick, inkBlack, arterial, antiqueGold, boneIvory, 1.18f * fade);
            DrawCrimsonLightning(v.WorldPos - dir * (slashLen * 0.45f), v.WorldPos + dir * (slashLen * 0.45f), p, v.Seed + axis * 13.7f, 0.50f * fade, blackMode: axis == 1, tint: axis == 0 ? arterial : antiqueGold, transformMatrix: view);
        }

        if (v.Age < MinaDashHitRayTicks)
            DrawMinaDashHitRays(sb, v.WorldPos, v.Angle, v.Age);

        DrawSharpCrossFlare(centerScreen, v.Angle + MathHelper.PiOver4, p, v.RadiusPx * 1.35f, 18f, inkBlack, arterial, boneIvory, fade, 0.96f);
    }

    private static void DrawFullCrucifixionFinaleVfx(SpriteBatch sb, in StigmataTransientVfx v, float p, Matrix view)
    {
        float fade = MathF.Pow(1f - p, 1.18f);
        if (fade <= 0.01f) return;

        float ease = 1f - MathF.Pow(1f - p, 2.3f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 centerScreen = v.WorldPos - Main.screenPosition;

        Color inkBlack = new(7, 1, 4);
        Color arterial = new(235, 20, 54);
        Color antiqueGold = new(230, 180, 90);
        Color boneIvory = new(255, 244, 232);

        DrawBloodMiasmaZone(sb, v.WorldPos, v.RadiusPx * 0.65f, v.Seed, spreadProgress: Math.Clamp(p * 2.2f, 0.1f, 1f), fadeAlpha: 0.90f * fade);

        BurningShockwaveProfile wave = StigmataCrucifixionWave with { MaxRadiusPx = v.RadiusPx * 1.20f, Seed = v.Seed };
        DrawBurningShockwave(sb, v.WorldPos, p, in wave, opacity: 1.28f, transformMatrix: view);

        DrawSapphireRays(sb, centerScreen, MathHelper.Lerp(130f, v.RadiusPx * 2.15f, ease), time * 1.9f + v.Seed, inkBlack, arterial, boneIvory, 1.40f * fade, 1.65f, 0.14f, view);
        DrawDemonicHexSeal(sb, centerScreen, MathHelper.Lerp(60f, v.RadiusPx * 0.78f, ease), -time * 1.6f + v.Seed, 0.92f * fade, arterial, antiqueGold, blackOuterRing: true, includePentagram: true, transformMatrix: view);
        Draw3DGyroscopeQuad(sb, DemonicRuneRing, v.WorldPos, MathHelper.Lerp(65f, v.RadiusPx * 0.88f, ease), time * 4.2f + v.Seed, 0.95f, 0.35f, 0.25f, antiqueGold * (0.88f * fade), true, view, passes: 2);

        DrawSharpCrossFlare(centerScreen, MathHelper.PiOver4, p, v.RadiusPx * 1.65f, 24f, inkBlack, arterial, boneIvory, fade, 0.95f);
    }

    private static void DrawSoulImpactVfx(SpriteBatch sb, in StigmataTransientVfx v, float p)
    {
        float fade = MathF.Pow(1f - p, 1.25f);
        if (fade <= 0.01f) return;

        float ease = 1f - MathF.Pow(1f - p, 2.3f);
        Vector2 pos = v.WorldPos - Main.screenPosition;
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;

        sb.Draw(bloom, pos, null, Emission(new Color(235, 20, 54), 0.72f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.2f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, pos, null, Emission(new Color(255, 244, 232), 0.92f * fade), 0f, shock.Size() * 0.5f, MathHelper.Lerp(24f, v.RadiusPx * 1.5f, ease) / shock.Width, SpriteEffects.None, 0f);
        DrawSharpCrossFlare(pos, v.Angle, p, v.RadiusPx * 1.35f, 15f, new Color(7, 1, 4), new Color(235, 20, 54), new Color(255, 246, 232), fade, 0.82f);
    }
}

public sealed class StigmataVfxSystem : ModSystem
{
    public override void Load()
    {
        On_Main.DrawProjectiles += DrawStigmataEffectsAfterProjectiles;
    }

    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawStigmataEffectsAfterProjectiles;
        EffectDrawing.UnloadStigmataResources();
    }

    public override void ClearWorld() => EffectDrawing.ClearStigmataVfx();

    public override void PostUpdateProjectiles() => EffectDrawing.UpdateStigmataVfx();

    private static void DrawStigmataEffectsAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllStigmataWorldVfx(Main.spriteBatch);
    }
}
