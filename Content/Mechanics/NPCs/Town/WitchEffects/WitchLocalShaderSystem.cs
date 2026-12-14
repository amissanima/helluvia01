#nullable enable
using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

/// <summary>
/// Local sprite-sized render passes. Reuses the existing compiled EffectDrawing shaders,
/// but never requests world postprocessing, never touches the main SpriteBatch,
/// and never switches render targets inside a NPC draw hook.
/// </summary>
public sealed class WitchLocalShaderSystem : ModSystem
{
    private const int Size = WitchOccultProfile.LocalCanvas;
    private static readonly Vector2 CanvasCenter = new(Size * 0.5f);
    private static WitchLocalShaderSystem? _instance;
    private SpriteBatch? _batch;
    private RenderTarget2D? _workA, _workB;
    private Texture2D? _atlas;
    private Texture2D? _fogMask;
    private Texture2D?[]? _edgeMasks;
    private Texture2D?[]? _clipMasks;
    private BlendState? _clipBlend;
    private int _frameHeight, _frameWidth;
    private bool _disabled;
    private int _lastWarning;
    private bool _loggedShaders;

    private sealed class Slot
    {
        public int NpcIndex = -1;
        public RenderTarget2D? Edge;
        public RenderTarget2D? Fog;
        public bool EdgeReady, FogReady;
    }
    private readonly Slot[] _slots = new Slot[WitchOccultProfile.MaxVisibleWitches];

    public override void Load()
    {
        if (Main.dedServ) return;
        _instance = this;
        for (int i = 0; i < _slots.Length; i++) _slots[i] = new Slot();
        Main.OnPreDraw += Prepare;
        Main.OnRenderTargetsReleased += DisposeGraphics;
    }

    public override void OnWorldUnload()
    {
        foreach (Slot slot in _slots)
        {
            if (slot == null) continue;
            slot.NpcIndex = -1;
            slot.EdgeReady = slot.FogReady = false;
        }
    }

    public override void Unload()
    {
        if (Main.dedServ) return;
        Main.OnPreDraw -= Prepare;
        Main.OnRenderTargetsReleased -= DisposeGraphics;
        _instance = null;
        Main.QueueMainThreadAction(DisposeGraphics);
    }

    private void DisposeGraphics()
    {
        _batch?.Dispose(); _batch = null;
        _workA?.Dispose(); _workA = null;
        _workB?.Dispose(); _workB = null;
        _fogMask?.Dispose(); _fogMask = null;
        _clipBlend?.Dispose(); _clipBlend = null;
        DisposeMasks();
        foreach (Slot slot in _slots)
        {
            if (slot == null) continue;
            slot.Edge?.Dispose(); slot.Edge = null;
            slot.Fog?.Dispose(); slot.Fog = null;
            slot.EdgeReady = slot.FogReady = false;
        }
    }

    private void DisposeMasks()
    {
        if (_edgeMasks != null) foreach (Texture2D? t in _edgeMasks) t?.Dispose();
        if (_clipMasks != null) foreach (Texture2D? t in _clipMasks) t?.Dispose();
        _edgeMasks = _clipMasks = null;
        _atlas = null;
    }

    private static RenderTarget2D CreateTarget(GraphicsDevice gd) =>
        new(gd, Size, Size, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);

    private static void EnsureTarget(GraphicsDevice gd, ref RenderTarget2D? rt)
    {
        if (rt != null && !rt.IsDisposed && rt.GraphicsDevice == gd) return;
        rt?.Dispose();
        rt = CreateTarget(gd);
    }

    private void EnsureGraphics(GraphicsDevice gd, Texture2D atlas, int frames)
    {
        if (_batch != null && (_batch.IsDisposed || _batch.GraphicsDevice != gd)) DisposeGraphics();
        _batch ??= new SpriteBatch(gd);
        EnsureTarget(gd, ref _workA); EnsureTarget(gd, ref _workB);
        _clipBlend ??= new BlendState
        {
            // Multiply destination RGB and alpha by the source mask alpha.
            ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha,
            AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.SourceAlpha
        };
        if (_atlas != atlas || _edgeMasks == null || _edgeMasks.Length != frames || _frameHeight != atlas.Height / frames)
        {
            DisposeMasks();
            _atlas = atlas; _frameHeight = atlas.Height / frames; _frameWidth = atlas.Width;
            if (_frameHeight <= 0 || _frameWidth + 2 * WitchOccultProfile.EdgePixels >= Size ||
                _frameHeight + 2 * WitchOccultProfile.EdgePixels >= Size || atlas.Height % frames != 0)
                throw new InvalidOperationException("Witch atlas does not fit the local effect canvas.");
            _edgeMasks = new Texture2D?[frames];
            _clipMasks = new Texture2D?[frames];
            BuildEdgeMasks(gd, atlas, frames);
        }
        if (_fogMask == null || _fogMask.IsDisposed) _fogMask = BuildFogMask(gd);
    }

    private void BuildEdgeMasks(GraphicsDevice gd, Texture2D atlas, int frames)
    {
        Color[] original = new Color[atlas.Width * atlas.Height];
        atlas.GetData(original);
        int ox = (Size - _frameWidth) / 2, oy = (Size - _frameHeight) / 2;
        for (int f = 0; f < frames; f++)
        {
            int frame = f;
            byte Alpha(int x, int y) => (x >= 0 && x < _frameWidth && y >= 0 && y < _frameHeight)
                ? original[(frame * _frameHeight + y) * _frameWidth + x].A : (byte)0;
            Color[] edge = new Color[Size * Size];
            Color[] clip = new Color[Size * Size];
            int radius = WitchOccultProfile.EdgePixels;
            for (int y = -radius; y < _frameHeight + radius; y++)
            for (int x = -radius; x < _frameWidth + radius; x++)
            {
                float center = Alpha(x, y) / 255f;
                float max = 0f, min = 1f;
                for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    float distance = MathF.Sqrt(dx * dx + dy * dy);
                    if (distance > radius) continue;
                    float a = Alpha(x + dx, y + dy) / 255f;
                    max = Math.Max(max, a * (1f - distance / (radius + 1f)));
                    if (distance <= 1.1f) min = Math.Min(min, a);
                }
                // Exterior halo and a one-pixel interior rim; solid interiors have zero alpha.
                float outer = max * (1f - center);
                float inner = Math.Max(0f, center - min) * 0.27f;
                float rim = MathHelper.Clamp(outer + inner, 0f, 1f);
                int p = (oy + y) * Size + ox + x;
                if (rim <= 0f) continue;
                edge[p] = Color.White * rim;
                clip[p] = Color.White * MathHelper.Clamp(rim * 1.65f, 0f, 1f);
            }
            Texture2D e = new(gd, Size, Size); e.SetData(edge); _edgeMasks![f] = e;
            Texture2D c = new(gd, Size, Size); c.SetData(clip); _clipMasks![f] = c;
        }
    }

    private static Texture2D BuildFogMask(GraphicsDevice gd)
    {
        Color[] data = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float nx = (x + 0.5f - Size / 2f) / WitchOccultProfile.FogRadius;
            float ny = (y + 0.5f - Size / 2f) / WitchOccultProfile.FogHeight;
            float r = MathF.Sqrt(nx * nx + ny * ny);
            float a = (1f - MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((r - 0.48f) / 0.52f, 0f, 1f)));
            data[y * Size + x] = Color.White * a;
        }
        Texture2D tex = new(gd, Size, Size); tex.SetData(data); return tex;
    }

    private void SetTarget(GraphicsDevice gd, RenderTarget2D rt, Color clear)
    {
        gd.Textures[0] = null;
        gd.SetRenderTarget(rt); gd.Clear(clear);
    }

    private void DrawTexture(Texture2D tex, Color color, Effect? shader = null, BlendState? blend = null,
        SamplerState? sampler = null)
    {
        SpriteBatch sb = _batch!;
        sb.Begin(SpriteSortMode.Immediate, blend ?? BlendState.AlphaBlend,
            sampler ?? SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, shader);
        try { sb.Draw(tex, Vector2.Zero, color); }
        finally { sb.End(); }
    }

    private void ApplyClip(Texture2D mask) => DrawTexture(mask, Color.White, null, _clipBlend, SamplerState.PointClamp);

    private void Pass(GraphicsDevice gd, Texture2D src, RenderTarget2D dst, Effect? shader, Color tint,
        BlendState? blend = null, SamplerState? sampler = null)
    {
        SetTarget(gd, dst, Color.Transparent);
        DrawTexture(src, tint, shader, blend ?? BlendState.Opaque, sampler);
    }

    private void RenderEdge(GraphicsDevice gd, Slot slot, int f, NPC npc)
    {
        Texture2D mask = _edgeMasks![f]!;
        Texture2D clip = _clipMasks![f]!;
        float time = Main.GlobalTimeWrappedHourly;
        Effect? erosion = EffectDrawing.ErosionDissolveShader;
        if (erosion != null)
        {
            erosion.Parameters["uTime"]?.SetValue(time);
            erosion.Parameters["uDissolve"]?.SetValue(WitchOccultProfile.ErosionProgress + 0.035f * MathF.Sin(time * 2.1f));
            erosion.Parameters["uEdgeWidth"]?.SetValue(WitchOccultProfile.ErosionWidth);
            erosion.Parameters["uNoiseScale"]?.SetValue(WitchOccultProfile.ErosionNoise);
            erosion.Parameters["uSeed"]?.SetValue(npc.whoAmI * 0.17f + 1f);
            erosion.Parameters["uEdgeColor"]?.SetValue(WitchOccultProfile.Crimson.ToVector3());
            erosion.Parameters["uCoreColor"]?.SetValue(WitchOccultProfile.Rose.ToVector3());
        }
        Pass(gd, mask, _workA!, erosion, WitchOccultProfile.Crimson, BlendState.AlphaBlend, SamplerState.PointClamp);
        Texture2D input = _workA!;
        Effect? glow = EffectDrawing.GlowDarksShader;
        if (glow != null)
        {
            glow.Parameters["uResolution"]?.SetValue(new Vector2(Size));
            glow.Parameters["uIntensity"]?.SetValue(WitchOccultProfile.GlowDarksIntensity);
            glow.Parameters["uThreshold"]?.SetValue(WitchOccultProfile.GlowDarksThreshold);
            glow.Parameters["uRadius"]?.SetValue(WitchOccultProfile.GlowDarksRadius);
            glow.Parameters["uDarkTint"]?.SetValue(WitchOccultProfile.Ink.ToVector3());
            Pass(gd, input, _workB!, glow, Color.White);
            input = _workB!;
        }
        float pixel = WitchOccultVisuals.PixelAmount(npc);
        Effect? sort = pixel > 0.01f ? EffectDrawing.PixelSortShader : null;
        if (sort != null)
        {
            sort.Parameters["uCenterUV"]?.SetValue(new Vector2(0.5f));
            sort.Parameters["uAspect"]?.SetValue(Vector2.One);
            sort.Parameters["uTime"]?.SetValue(time);
            sort.Parameters["uIntensity"]?.SetValue(WitchOccultProfile.PixelIntensity * pixel);
            sort.Parameters["uThreshold"]?.SetValue(0.26f);
            sort.Parameters["uStreakLength"]?.SetValue(WitchOccultProfile.PixelStreak);
            sort.Parameters["uAngle"]?.SetValue(-0.42f);
        }
        EnsureTarget(gd, ref slot.Edge);
        Pass(gd, input, slot.Edge!, sort, Color.White);
        // Strong spatial clipping prevents black rectangles or a full-screen pixel sort.
        ApplyClip(clip);
        slot.EdgeReady = true;
    }

    private void RenderFog(GraphicsDevice gd, Slot slot, NPC npc, float mood)
    {
        EnsureTarget(gd, ref slot.Fog);
        Effect? fog = EffectDrawing.VolumetricBlackFogShader;
        if (fog == null) return;
        SetTarget(gd, _workA!, new Color(22, 7, 17));
        fog.Parameters["uResolution"]?.SetValue(new Vector2(Size));
        fog.Parameters["uScreenPos"]?.SetValue(npc.Center - CanvasCenter);
        fog.Parameters["uCenterUV"]?.SetValue(new Vector2(0.5f));
        fog.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fog.Parameters["uDensity"]?.SetValue(WitchOccultProfile.FogDensity * mood);
        fog.Parameters["uTurbulence"]?.SetValue(WitchOccultProfile.FogTurbulence);
        fog.Parameters["uClearRadius"]?.SetValue(0.11f);
        fog.Parameters["uHeartWaveRadius"]?.SetValue(0f);
        fog.Parameters["uHeartWaveWidth"]?.SetValue(0.11f);
        fog.Parameters["uHeartWaveGlow"]?.SetValue(0f);
        fog.Parameters["uDarkColor"]?.SetValue(WitchOccultProfile.Ink.ToVector3());
        fog.Parameters["uScatterColor"]?.SetValue(new Color(115, 12, 39).ToVector3());
        Pass(gd, _workA!, slot.Fog!, fog, Color.White);
        ApplyClip(_fogMask!);
        slot.FogReady = true;
    }

    private void Prepare(GameTime gameTime)
    {
        if (Main.dedServ || Main.gameMenu || _disabled) return;
        foreach (Slot slot in _slots) { slot.NpcIndex = -1; slot.EdgeReady = slot.FogReady = false; }
        int witchType = ModContent.NPCType<CovenantWitchNPC>();
        int used = 0;
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        // This hook precedes world drawing. Never touch an already-bound scene target.
        if (gd.GetRenderTargets().Length != 0) return;
        Viewport oldViewport = gd.Viewport;
        Rectangle oldScissor = gd.ScissorRectangle;
        BlendState oldBlend = gd.BlendState;
        DepthStencilState oldDepth = gd.DepthStencilState;
        RasterizerState oldRasterizer = gd.RasterizerState;
        SamplerState oldSampler = gd.SamplerStates[0];
        Texture? oldTexture = gd.Textures[0];
        bool usedGraphics = false;
        try
        {
            for (int i = 0; i < Main.maxNPCs && used < _slots.Length; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.type != witchType || npc.hide) continue;
                if (Vector2.DistanceSquared(npc.Center, Main.LocalPlayer.Center) >
                    WitchOccultProfile.VisualRange * WitchOccultProfile.VisualRange) continue;
                if (!TextureAssets.Npc[witchType].IsLoaded) continue;
                Texture2D atlas = TextureAssets.Npc[witchType].Value;
                int frames = Main.npcFrameCount[witchType];
                if (frames <= 0 || npc.frame.Height <= 0) continue;
                usedGraphics = true;
                EnsureGraphics(gd, atlas, frames);
                if (!_loggedShaders)
                {
                    _loggedShaders = true;
                    Mod.Logger.Info($"[WitchOccult] Atlas {_frameWidth}x{_frameHeight}, {frames} frames; " +
                        $"erosion={EffectDrawing.ErosionDissolveShader != null}, glow={EffectDrawing.GlowDarksShader != null}, " +
                        $"pixelSort={EffectDrawing.PixelSortShader != null}, fog={EffectDrawing.VolumetricBlackFogShader != null}, rays={EffectDrawing.VolumetricRaysShader != null}");
                }
                int frame = Math.Clamp(npc.frame.Y / _frameHeight, 0, frames - 1);
                Slot slot = _slots[used++]; slot.NpcIndex = i;
                RenderEdge(gd, slot, frame, npc);
                float mood = npc.GetGlobalNPC<WitchOccultVisuals>().FogAmount;
                if (mood > 0.01f) RenderFog(gd, slot, npc, mood);
            }
        }
        catch (Exception ex)
        {
            // Never break the game if a specific graphics backend rejects a local shader.
            _disabled = true;
            foreach (Slot slot in _slots) slot.EdgeReady = slot.FogReady = false;
            if (_lastWarning++ == 0) Mod.Logger.Warn("[WitchOccult] Local shader rendering disabled: " + ex);
        }
        finally
        {
            if (usedGraphics)
            {
                gd.Textures[0] = null;
                gd.SetRenderTarget(null);
                gd.Viewport = oldViewport; gd.ScissorRectangle = oldScissor;
                gd.BlendState = oldBlend; gd.DepthStencilState = oldDepth; gd.RasterizerState = oldRasterizer;
                gd.SamplerStates[0] = oldSampler; gd.Textures[0] = oldTexture != null && !oldTexture.IsDisposed ? oldTexture : null;
            }
        }
    }

    internal static void DrawBehind(NPC npc, SpriteBatch sb, Vector2 screenPos, float mood)
    {
        Slot? slot = null;
        if (_instance != null && !_instance._disabled)
            foreach (Slot entry in _instance._slots)
                if (entry.NpcIndex == npc.whoAmI) { slot = entry; break; }
        Vector2 pos = npc.Center - screenPos + new Vector2(0f, Main.NPCAddHeight(npc) + npc.gfxOffY);
        SpriteEffects flip = npc.spriteDirection == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (mood > 0.01f)
        {
            Vector2 fogPos = npc.Center - screenPos + new Vector2(0f, 8f);
            if (slot?.FogReady == true && slot.Fog != null)
                sb.Draw(slot.Fog, fogPos, null, Color.White * (mood * WitchOccultProfile.FogOpacity),
                    0f, CanvasCenter, 1f, SpriteEffects.None, 0f);
            else
            {
                Texture2D bloom = EffectDrawing.SoftBloomCircle;
                sb.Draw(bloom, fogPos, null, EffectDrawing.Surface(WitchOccultProfile.Ink, mood * 0.24f),
                    0f, bloom.Size() * 0.5f,
                    new Vector2(WitchOccultProfile.FogRadius * 2 / bloom.Width, WitchOccultProfile.FogHeight * 2 / bloom.Height),
                    SpriteEffects.None, 0f);
            }
        }
        if (slot?.EdgeReady == true && slot.Edge != null)
            sb.Draw(slot.Edge, pos, null, Color.White * WitchOccultProfile.EdgeOpacity,
                npc.rotation, CanvasCenter, npc.scale, flip, 0f);
        else if (_instance?._edgeMasks is { } masks && _instance._frameHeight > 0)
        {
            int frame = Math.Clamp(npc.frame.Y / _instance._frameHeight, 0, masks.Length - 1);
            if (masks[frame] is { IsDisposed: false } mask)
                sb.Draw(mask, pos, null, EffectDrawing.Surface(WitchOccultProfile.Crimson, 0.13f),
                    npc.rotation, CanvasCenter, npc.scale, flip, 0f);
        }
    }
}
