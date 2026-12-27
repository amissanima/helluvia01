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
    public static readonly ParticleSystemStyle BenedictionGoldMoteParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(78, 52, 12),
        MainColor = new Color(255, 226, 122),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.14f,
        BloomHalo = true,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle BenedictionAzureMoteParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(16, 48, 92),
        MainColor = new Color(118, 214, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        BloomHalo = true,
        Lifetime = 22,
        Drag = 0.94f
    };

    private static readonly BurningShockwaveProfile BenedictionJudgmentWave = BurningShockwaveProfile.SeraphicGold with
    {
        CoreColor = Color.White,
        MidColor = new Color(255, 236, 148),
        TrailColor = new Color(118, 214, 255),
        StartRadiusPx = 22f,
        MaxRadiusPx = 460f,
        EdgeThicknessPx = 30f,
        TrailLengthPx = 165f,
        EdgeJaggednessPx = 18f,
        NoiseFrequency = 8.0f,
        TrailTurbulence = 0.54f,
        FlowSpeed = 4.6f,
        ExpandEasePower = 2.25f
    };

    private struct BenedictionVfx
    {
        public bool Active;
        public byte Kind; // 1 = BellChimeRay, 2 = ClickMiss, 3 = JudgmentChorusAoE, 4 = HymnBlessing, 5 = TimeFreeze
        public byte SubKind; // Color (0=White,1=Azure,2=Gold) or Hymn (2=Def,3=Agile,4=Faith)
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float RadiusPx;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private const int MaxBeneVfx = 64;
    private static readonly BenedictionVfx[] _beneVfx = new BenedictionVfx[MaxBeneVfx];
    private static int _beneVfxCursor;

    public static (Color primary, Color accent) ResolveBellPalette(BenedictionBellColor c) => c switch
    {
        BenedictionBellColor.White => (new Color(244, 248, 255), new Color(210, 226, 255)),
        BenedictionBellColor.Azure => (new Color(86, 206, 255), new Color(168, 238, 255)),
        _ => (new Color(255, 218, 98), new Color(255, 244, 186))
    };

    public static void SpawnBenedictionBellChime(Vector2 bowMuzzleWorld, Vector2 bellWorld, BenedictionBellColor note)
    {
        if (Main.dedServ) return;
        _beneVfx[_beneVfxCursor] = new BenedictionVfx
        {
            Active = true, Kind = 1, SubKind = (byte)note, StartWorld = bowMuzzleWorld, EndWorld = bellWorld,
            RadiusPx = 98f, Age = 0, MaxAge = 18, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _beneVfxCursor = (_beneVfxCursor + 1) % MaxBeneVfx;

        (Color col, _) = ResolveBellPalette(note);
        SpawnParallaxNeedleWave(bellWorld, 16, 10f, 34f, col, Color.White, 0.89f, 7, 15, 1.22f);
        SpawnParallaxNeedleWave(bowMuzzleWorld, 10, 8f, 24f, col, Color.White, 0.89f, 6, 13, 1.0f, coneAngle: (bellWorld - bowMuzzleWorld).ToRotation(), coneSpread: 0.72f);
        ParticleSystem.SpawnBurst(note == BenedictionBellColor.Azure ? BenedictionAzureMoteParticle : BenedictionGoldMoteParticle, bellWorld, 12, 3f, 13f, 0.70f, 1.40f);
    }

    public static void SpawnBenedictionClickMiss(Vector2 bowMuzzleWorld, Vector2 cursorWorld)
    {
        if (Main.dedServ) return;
        _beneVfx[_beneVfxCursor] = new BenedictionVfx
        {
            Active = true, Kind = 2, SubKind = 0, StartWorld = bowMuzzleWorld, EndWorld = cursorWorld,
            RadiusPx = 56f, Age = 0, MaxAge = 12, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _beneVfxCursor = (_beneVfxCursor + 1) % MaxBeneVfx;
    }

    public static void SpawnBenedictionJudgmentChorus(Vector2 targetWorld, float radiusPx = 440f)
    {
        if (Main.dedServ) return;
        _beneVfx[_beneVfxCursor] = new BenedictionVfx
        {
            Active = true, Kind = 3, SubKind = 0, StartWorld = targetWorld, EndWorld = targetWorld,
            RadiusPx = radiusPx, Age = 0, MaxAge = 40, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _beneVfxCursor = (_beneVfxCursor + 1) % MaxBeneVfx;

        SpawnParallaxNeedleWave(targetWorld, 42, 14f, 56f, new Color(255, 232, 134), Color.White, 0.90f, 12, 24, 1.65f);
        SpawnParallaxNeedleWave(targetWorld, 26, 12f, 46f, new Color(102, 212, 255), Color.White, 0.90f, 10, 22, 1.45f);
        ParticleSystem.SpawnBurst(BenedictionGoldMoteParticle, targetWorld, 28, 4.5f, 18f, 0.95f, 1.95f);
        ParticleSystem.SpawnBurst(BenedictionAzureMoteParticle, targetWorld, 20, 4.0f, 16f, 0.85f, 1.75f);
    }

    public static void SpawnBenedictionHymnBlessing(Vector2 playerWorld, byte hymnKind)
    {
        if (Main.dedServ) return;
        _beneVfx[_beneVfxCursor] = new BenedictionVfx
        {
            Active = true, Kind = 4, SubKind = hymnKind, StartWorld = playerWorld, EndWorld = playerWorld,
            RadiusPx = 195f, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _beneVfxCursor = (_beneVfxCursor + 1) % MaxBeneVfx;

        Color c = hymnKind == 2 ? new Color(102, 212, 255) : (hymnKind == 3 ? Color.White : new Color(255, 226, 122));
        SpawnParallaxNeedleWave(playerWorld, 22, 10f, 38f, c, Color.White, 0.90f, 9, 18, 1.32f);
        ParticleSystem.SpawnBurst(hymnKind == 2 ? BenedictionAzureMoteParticle : BenedictionGoldMoteParticle, playerWorld, 18, 3.5f, 14f, 0.80f, 1.60f);
    }

    public static void SpawnBenedictionTimeFreeze(Vector2 targetWorld, Vector2 playerWorld)
    {
        if (Main.dedServ) return;
        _beneVfx[_beneVfxCursor] = new BenedictionVfx
        {
            Active = true, Kind = 5, SubKind = 0, StartWorld = targetWorld, EndWorld = playerWorld,
            RadiusPx = 240f, Age = 0, MaxAge = 28, Seed = Main.rand.NextFloat(1f, 999f)
        };
        _beneVfxCursor = (_beneVfxCursor + 1) % MaxBeneVfx;
        SpawnParallaxNeedleWave(targetWorld, 26, 12f, 44f, new Color(138, 228, 255), Color.White, 0.90f, 9, 20, 1.40f);
        ParticleSystem.SpawnBurst(BenedictionAzureMoteParticle, targetWorld, 16, 3.5f, 14f, 0.80f, 1.55f);
    }

    internal static void ClearBenedictionVfx() => Array.Clear(_beneVfx, 0, _beneVfx.Length);

    internal static void UpdateBenedictionVfx()
    {
        if (Main.dedServ) return;
        for (int i = 0; i < MaxBeneVfx; i++)
        {
            if (!_beneVfx[i].Active) continue;
            _beneVfx[i].Age++;
            if (_beneVfx[i].Age >= _beneVfx[i].MaxAge)
                _beneVfx[i].Active = false;
        }
    }

    private static void DrawBenedictionOrbitingSpheresAndHud(SpriteBatch sb, Player local, BenedictionPlayer bp, float time, Matrix view)
    {
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D star = PointedStarRay;
        Texture2D tapered = TaperedRay;
        Vector2 tapOrig = new(0f, tapered.Height * 0.5f);

        // 1. 3 вращающиеся ангельские сферы-колокола (Белая, Лазурная, Золотая) вокруг жертвы!
        if (bp.HasActiveTarget && bp.TryGetTargetNpc(out NPC? host) && host != null)
        {
            bool frozen = bp.IsFreezeActive;
            ReadOnlySpan<Vector2> pos = bp.BellWorldPositions;
            ReadOnlySpan<float> flash = bp.BellFlashIntensities;

            // Если активна остановка ПКМ (8с) — показываем красивый замороженный 3D-нимб вокруг цели!
            if (frozen)
            {
                float fAlpha = Math.Clamp(bp.FreezeRemaining01 * 5f, 0.35f, 1f);
                float ringR = Math.Clamp(MathF.Max(host.width, host.height) * 0.65f + 42f, 74f, 190f);
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, host.Center, ringR, time * 0.45f, 0.35f, 0.22f, 0f, new Color(156, 232, 255) * (0.72f * fAlpha), true, view, passes: 2);
            }

            for (int b = 0; b < 3; b++)
            {
                BenedictionBellColor colEnum = (BenedictionBellColor)b;
                (Color primary, Color accent) = ResolveBellPalette(colEnum);
                Vector2 wPos = pos[b];
                Vector2 sc = wPos - Main.screenPosition;
                bool hovered = bp.HoveredBellIndex == b;
                float fl = flash[b];

                float pulse = 0.88f + 0.12f * MathF.Sin(time * 9f + b * 2.1f);
                float r = (hovered ? 29f : 23f) * pulse + 10f * fl;

                Lighting.AddLight(wPos, primary.ToVector3() * (0.85f + 0.45f * fl));

                // Внешнее свечение + тонкие s_rays на каждой сфере
                DrawSapphireRays(sb, sc, r * 3.1f, time * (frozen ? 0.15f : 1.1f) + b * 2.1f, accent, primary, Color.White, (hovered ? 0.88f : 0.56f) + 0.40f * fl, 1.40f, 0.16f, view);
                sb.Draw(bloom, sc, null, Emission(primary, (hovered ? 0.78f : 0.58f) + 0.32f * fl), 0f, bloom.Size() * 0.5f, (r * 2.6f) / bloom.Width, SpriteEffects.None, 0f);

                // 3D ангельская сфера-колокол (перекрещённые 3D-кольца SeraphicRuneRing + светящаяся сердцевина + крестообразный силуэт!)
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, wPos, r * 1.18f, time * (frozen ? 0.35f : 4.2f) + b * 2f, 0.85f, 0.36f, b * 0.5f, primary * 0.94f, true, view, passes: 1);
                sb.Draw(shock, sc, null, Emission(hovered ? Color.White : accent, hovered ? 0.98f : 0.78f), time * (frozen ? 0f : 2.5f), shock.Size() * 0.5f, (r * 2.1f) / shock.Width, SpriteEffects.None, 0f);
                sb.Draw(bloom, sc, null, Emission(Color.White, 0.96f), 0f, bloom.Size() * 0.5f, (r * 0.96f) / bloom.Width, SpriteEffects.None, 0f);

                // Силуэт колокола-креста внутри сферы
                sb.Draw(diamond, sc, null, Emission(primary, 0.96f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((r * 1.45f) / diamond.Width, (r * 0.62f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, sc + new Vector2(0f, -r * 0.15f), null, Emission(accent, 0.94f), 0f, diamond.Size() * 0.5f, new Vector2((r * 1.05f) / diamond.Width, (r * 0.36f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(star, sc, null, Emission(Color.White, 0.98f), 0f, star.Size() * 0.5f, new Vector2((r * 1.35f) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
                sb.Draw(star, sc, null, Emission(Color.White, 0.98f), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2((r * 1.45f) / star.Width, 3.0f / star.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Текущая набранная последовательность нот-жемчужин над головой игрока (чтобы комбо читалось с полувзгляда!)
        ReadOnlySpan<BenedictionBellColor> seq = bp.CurrentSequence;
        if (seq.Length > 0)
        {
            Vector2 hudBase = local.Top - Main.screenPosition + new Vector2(0f, -26f);
            float spacing = 18f;
            float startX = -((seq.Length - 1) * spacing * 0.5f);
            for (int i = 0; i < seq.Length; i++)
            {
                (Color pCol, _) = ResolveBellPalette(seq[i]);
                Vector2 pt = hudBase + new Vector2(startX + i * spacing, 0f);
                sb.Draw(bloom, pt, null, Emission(pCol, 0.72f), 0f, bloom.Size() * 0.5f, 24f / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(pCol, 0.98f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(14f / diamond.Width, 9f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f), MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(8f / diamond.Width, 5f / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        // 3. БЕЛОСНЕЖНЫЙ ПРИЦЕЛ-КРЕСТ НА КУРСОРЕ (при ношении Benediction!)
        if (!Main.mapFullscreen && !local.mouseInterface)
        {
            Vector2 mSc = Main.MouseWorld - Main.screenPosition;
            bool locked = bp.HoveredBellIndex >= 0;
            Color retAccent = locked ? ResolveBellPalette((BenedictionBellColor)bp.HoveredBellIndex).primary : new Color(224, 236, 255);
            float armLen = locked ? 26f : 20f;
            float armW = locked ? 4.4f : 3.2f;

            sb.Draw(bloom, mSc, null, Emission(retAccent, locked ? 0.65f : 0.36f), 0f, bloom.Size() * 0.5f, (locked ? 54f : 38f) / bloom.Width, SpriteEffects.None, 0f);
            if (locked)
                sb.Draw(shock, mSc, null, Emission(retAccent, 0.90f), time * 3.5f, shock.Size() * 0.5f, 36f / shock.Width, SpriteEffects.None, 0f);

            // Чёткий сияющий белоснежный крест (4 острых луча TaperedRay от центра курсора!)
            for (int k = 0; k < 4; k++)
            {
                float a = k * MathHelper.PiOver2;
                float len = k == 1 ? armLen * 1.25f : armLen; // Нижний луч чуть длиннее -> силуэт соборного креста!
                sb.Draw(tapered, mSc, null, Emission(retAccent, 0.82f), a, tapOrig, new Vector2((len * 1.15f) / tapered.Width, (armW * 1.8f) / tapered.Height), SpriteEffects.None, 0f);
                sb.Draw(tapered, mSc, null, Emission(Color.White, 1.0f), a, tapOrig, new Vector2(len / tapered.Width, armW / tapered.Height), SpriteEffects.None, 0f);
            }
            sb.Draw(diamond, mSc, null, Emission(Color.White, 1.0f), 0f, diamond.Size() * 0.5f, new Vector2(8f / diamond.Width, 8f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    internal static void DrawAllBenedictionWorldVfx(SpriteBatch sb)
    {
        if (Main.dedServ) return;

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

        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        // 1. Деликатные сияющие 3D-ауры активных гимнов на всех игроках и союзниках!
        for (int pi = 0; pi < Main.maxPlayers; pi++)
        {
            Player pl = Main.player[pi];
            if (!pl.active || pl.dead || pl.invis) continue;
            if (!pl.TryGetModPlayer(out BenedictionPlayer bp)) continue;

            if (bp.HasDefenseHymn)
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, pl.MountedCenter, 46f, time * 2.2f, 1.12f, 0.14f, 0f, new Color(118, 214, 255) * 0.58f, true, view, passes: 1);
            if (bp.HasAgileHymn)
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, pl.Bottom + new Vector2(0f, -6f), 42f, -time * 3.8f, 1.24f, 0f, 0f, Color.White * 0.52f, true, view, passes: 1);
            if (bp.HasFaithHymn)
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, pl.Top + new Vector2(0f, -4f), 32f, time * 2.6f, 1.24f, 0f, 0f, new Color(255, 226, 122) * 0.65f, true, view, passes: 1);
        }

        // 2. 3 ангельские сферы-колокола, полоска комбо и белоснежный прицел-крест локального игрока!
        Player local = Main.LocalPlayer;
        if (local != null && local.active && !local.dead
            && local.TryGetModPlayer(out BenedictionPlayer localBp) && localBp.IsHoldingBenediction)
        {
            DrawBenedictionOrbitingSpheresAndHud(sb, local, localBp, time, view);
        }

        Color goldDark = new(74, 48, 10);
        Color warmAmber = new(242, 182, 58);
        Color holyGold = new(255, 228, 128);
        Color stainedAzure = new(118, 214, 255);
        Color pureIvory = Color.White;

        // 3. Все мировые вспышки Benediction (луч активации колокола, колоссальный 3D-столб Judgment Chorus, благословения, заморозка ПКМ!)
        for (int i = 0; i < MaxBeneVfx; i++)
        {
            ref readonly BenedictionVfx v = ref _beneVfx[i];
            if (!v.Active) continue;

            float p = Math.Clamp(v.Age / (float)Math.Max(1, v.MaxAge), 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.24f);
            if (fade <= 0.01f) continue;

            float ease = 1f - MathF.Pow(1f - p, 2.35f);
            Vector2 sA = v.StartWorld - Main.screenPosition;
            Vector2 sB = v.EndWorld - Main.screenPosition;

            if (v.Kind == 1)
            {
                // Звон-активация ангельской сферы: сияющий луч света от лука к сфере + кольцевая вспышка цвета ноты!
                (Color col, Color acc) = ResolveBellPalette((BenedictionBellColor)v.SubKind);
                Vector2 d = sB - sA;
                float len = d.Length();
                float rot = d.ToRotation();

                Lighting.AddLight(v.EndWorld, col.ToVector3() * (1.25f * fade));
                if (len > 6f)
                {
                    sb.Draw(ribbon, sA, null, Emission(col, 0.72f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (14f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, sA, null, Emission(pureIvory, 0.96f * fade), rot, ribOrig, new Vector2(len / ribbon.Width, (4.2f * fade) / ribbon.Height), SpriteEffects.None, 0f);
                }

                float ringD = MathHelper.Lerp(26f, v.RadiusPx * 1.9f, ease);
                sb.Draw(bloom, sB, null, Emission(col, 0.85f * fade), 0f, bloom.Size() * 0.5f, (ringD * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(shock, sB, null, Emission(col, 0.95f * fade), p * 2f, shock.Size() * 0.5f, ringD / shock.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sB, MathHelper.Lerp(54f, 175f, ease), p * 1.8f + v.Seed, acc, col, pureIvory, 1.15f * fade, 1.55f, 0.16f, view);
                DrawSharpCrossFlare(sB, 0f, p, 175f, 14f, goldDark, col, pureIvory, fade, 0.88f);
            }
            else if (v.Kind == 2)
            {
                // Небольшая чистая вспышка креста на промахе
                DrawSharpCrossFlare(sB, 0f, p, 86f, 7.5f, goldDark, stainedAzure, pureIvory, fade * 0.82f, 0.82f);
            }
            else if (v.Kind == 3)
            {
                // КОМБИНАЦИЯ 1 (W-W-A-G-W): КОЛОССАЛЬНЫЙ 3D ОРГАННЫЙ СТОЛБ С НЕБА + 440PX ВЗРЫВ!
                Vector2 topWorld = v.StartWorld + new Vector2(0f, -1080f);
                Vector2 botWorld = v.StartWorld + new Vector2(0f, 180f);
                Vector2 sTop = topWorld - Main.screenPosition;
                float colH = botWorld.Y - topWorld.Y;
                float colW = MathHelper.Lerp(196f, 24f, p);

                for (int li = 0; li <= 10; li++)
                    Lighting.AddLight(Vector2.Lerp(topWorld, botWorld, li / 10f), new Vector3(1.48f, 1.28f, 0.78f) * fade);

                sb.Draw(ribbon, sTop, null, Emission(warmAmber, 0.42f * fade), MathHelper.PiOver2, ribOrig, new Vector2(colH / ribbon.Width, (colW * 2.5f) / ribbon.Height), SpriteEffects.None, 0f);
                const int cPts = 12;
                Span<Vector2> colSpine = stackalloc Vector2[cPts];
                for (int k = 0; k < cPts; k++)
                    colSpine[k] = Vector2.Lerp(topWorld, botWorld, k / (float)(cPts - 1));

                DrawCurvedRibbonMesh(colSpine, colW * 1.28f, warmAmber, holyGold, pureIvory, scrollSpeed: 8.2f, turbulence: 0.46f, opacity: 0.98f * fade, taperStart: true, taperEnd: true, transformMatrix: view);
                DrawCurvedRibbonMesh(colSpine, colW * 0.60f, stainedAzure, holyGold, pureIvory, scrollSpeed: 11.4f, turbulence: 0.34f, opacity: 0.96f * fade, taperStart: true, taperEnd: true, transformMatrix: view);

                for (int r = 0; r < 5; r++)
                {
                    float frac = 0.22f + r * 0.16f;
                    Vector2 rWorld = Vector2.Lerp(topWorld, v.StartWorld, frac);
                    float rRad = MathHelper.Lerp(64f, v.RadiusPx * 0.80f, ease) * (0.72f + 0.10f * r);
                    Draw3DGyroscopeQuad(sb, SeraphicRuneRing, rWorld, rRad, (r % 2 == 0 ? 1f : -1f) * time * 5.2f + v.Seed, 1.22f, 0.10f, 0.04f, (r % 2 == 0 ? holyGold : stainedAzure) * (0.92f * fade), true, view, passes: 2);
                }

                BurningShockwaveProfile w = BenedictionJudgmentWave with { MaxRadiusPx = v.RadiusPx * 1.15f, Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in w, opacity: 1.38f, transformMatrix: view);
                sb.Draw(bloom, sA, null, Emission(holyGold, 0.88f * fade), 0f, bloom.Size() * 0.5f, (v.RadiusPx * 1.65f * (0.4f + 0.6f * ease)) / bloom.Width, SpriteEffects.None, 0f);
                DrawSapphireRays(sb, sA, MathHelper.Lerp(160f, v.RadiusPx * 2.55f, ease), time * 2.2f + v.Seed, stainedAzure, holyGold, pureIvory, 1.65f * fade, 1.85f, 0.18f, view);
                DrawSharpCrossFlare(sA, 0f, p, v.RadiusPx * 2.15f, 28f, goldDark, holyGold, pureIvory, fade, 0.94f);
            }
            else if (v.Kind == 4 || v.Kind == 5)
            {
                // Благословение гимнов (2, 3, 4) или Заморозка сфер на ПКМ (5)!
                Color mainC = v.Kind == 5 ? stainedAzure : (v.SubKind == 2 ? stainedAzure : (v.SubKind == 3 ? pureIvory : holyGold));
                BurningShockwaveProfile w = BenedictionJudgmentWave with { MaxRadiusPx = v.RadiusPx * 1.12f, MidColor = mainC, Seed = v.Seed };
                DrawBurningShockwave(sb, v.StartWorld, p, in w, opacity: 1.24f, transformMatrix: view);
                Draw3DGyroscopeQuad(sb, SeraphicRuneRing, v.StartWorld, MathHelper.Lerp(45f, v.RadiusPx * 0.95f, ease), time * 4.5f + v.Seed, 1.10f, 0.22f, 0.08f, mainC * (0.92f * fade), true, view, passes: 2);
                DrawSapphireRays(sb, sA, MathHelper.Lerp(85f, v.RadiusPx * 2.15f, ease), time * 1.8f + v.Seed, mainC, holyGold, pureIvory, 1.25f * fade, 1.60f, 0.16f, view);
                DrawSharpCrossFlare(sA, 0f, p, v.RadiusPx * 1.85f, 18f, goldDark, mainC, pureIvory, fade, 0.88f);
            }
        }

        sb.End();
    }
}

public sealed class BenedictionVfxSystem : ModSystem
{
    public override void Load() => On_Main.DrawProjectiles += DrawBeneAfterProjectiles;
    public override void Unload()
    {
        On_Main.DrawProjectiles -= DrawBeneAfterProjectiles;
        EffectDrawing.ClearBenedictionVfx();
    }
    public override void ClearWorld() => EffectDrawing.ClearBenedictionVfx();
    public override void PostUpdateProjectiles() => EffectDrawing.UpdateBenedictionVfx();

    private static void DrawBeneAfterProjectiles(On_Main.orig_DrawProjectiles orig, Main self)
    {
        orig(self);
        if (!Main.dedServ)
            EffectDrawing.DrawAllBenedictionWorldVfx(Main.spriteBatch);
    }
}
