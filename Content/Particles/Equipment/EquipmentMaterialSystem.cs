#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Equipment;
using helluvia01.Content.Items.Accessories.Wardrobe;
using helluvia01.Content.Items.Armor.CrimsonReliquary;
using helluvia01.Content.Particles.Accessories;

namespace helluvia01.Content.Particles.Equipment;

/// <summary>
/// Local atlas-sized passes, matching WitchLocalShaderSystem's approach.
/// Composites lit albedo reflections, with base alpha unchanged. No bloom/dissolve on cloth.
/// Never changes targets/batches inside player drawing; keeps the original equipment DrawData.
/// </summary>
public sealed class EquipmentMaterialSystem : ModSystem
{
    internal sealed class Surface
    {
        public readonly Texture2D Mask, Base;
        public readonly int Factor, NativeWidth, NativeHeight, WideColumns;
        public bool Wide => WideColumns > 0;
        public readonly EquipmentMaterialProfile? Profile;
        public bool Logged, MappingWarned, GpuLogged, GpuFailed, FallbackLogged;
        public bool IsMoonveil, IsHead, IsBody, ExpandCroppedHead;
        public bool ShoulderLogged;
        public string Name = string.Empty;
        public Texture2D? HaloMask, Halo, Seam;
        public bool CloakWarned;
        public Texture2D?[]? Bands;
        public RenderTarget2D? Work, Eroded, Result;
        public ulong LastSeen, LastUpdate;
        public bool Seen, Ready;
        public Surface(Texture2D texture, Texture2D mask, EquipmentMaterialProfile? profile, int factor,
            int nativeWidth, int nativeHeight, int wideColumns = 0)
        {
            Base = texture; Mask = mask; Profile = profile; Factor = factor;
            NativeWidth = nativeWidth; NativeHeight = nativeHeight; WideColumns = wideColumns;
        }
    }
    private static readonly Dictionary<Texture2D, Surface> Surfaces = new();
    private static readonly Dictionary<(EquipType, int), Surface> Slots = new();
    private SpriteBatch? _batch;
    private BlendState? _clip;
    private bool _initialized, _disabled, _logged, _blockedLogged;
    private static EquipmentMaterialSystem? _instance;

    public override void Load()
    {
        if (Main.dedServ || !EquipmentMaterialProfile.Enabled) return;
        _instance = this;
        Main.OnPreDraw += Prepare;
        Main.OnRenderTargetsReleased += Release;
    }
    public override void OnWorldUnload()
    {
        foreach (Surface s in Surfaces.Values.Distinct()) { s.Seen = false; s.Ready = false; }
    }
    public override void Unload()
    {
        if (Main.dedServ || !EquipmentMaterialProfile.Enabled) return;
        _instance = null;
        Main.OnPreDraw -= Prepare;
        Main.OnRenderTargetsReleased -= Release;
        Main.QueueMainThreadAction(() => { Release(); Surfaces.Clear(); Slots.Clear(); });
    }

    private static void Register(ModItem item, IHasEquipmentMaterial equipment)
    {
        string name = item.Texture + equipment.EquipTextureSuffix;
        var profile = equipment.Material;
        // Non-emissive cloth and plush accessories may opt in to expanded geometry with an empty mask.
        if (profile == null && !ModContent.HasAsset(name + "_Wide")) return;
        Texture2D original = ModContent.Request<Texture2D>(name, AssetRequestMode.ImmediateLoad).Value;
        Texture2D mask = ModContent.Request<Texture2D>(name + "_Mask", AssetRequestMode.ImmediateLoad).Value;
        if (original.Width != mask.Width || original.Height != mask.Height)
            throw new InvalidOperationException("Equipment mask has mismatched dimensions: " + name);
        Texture2D display = original;
        int factor = 1, wideColumns = 0;
        // Optional per-item HD atlas: same geometry, doubled sampling density. Native atlas stays registered.
        if (ModContent.HasAsset(name + "_HD") && ModContent.HasAsset(name + "_HD_Mask"))
        {
            var hd = ModContent.Request<Texture2D>(name + "_HD", AssetRequestMode.ImmediateLoad).Value;
            var hdMask = ModContent.Request<Texture2D>(name + "_HD_Mask", AssetRequestMode.ImmediateLoad).Value;
            if (hd.Width == original.Width * 2 && hd.Height == original.Height * 2 &&
                hdMask.Width == hd.Width && hdMask.Height == hd.Height)
            { display = hd; mask = hdMask; factor = 2; }
        }
        // Native equipment still supplies pose, rotation, origin, dye, and visibility. Only the garment pixels change.
        // Expanded cells include space for silhouette outside the 40x56 native frame.
        if (ModContent.HasAsset(name + "_Wide") && ModContent.HasAsset(name + "_Wide_Mask"))
        {
            var wide = ModContent.Request<Texture2D>(name + "_Wide", AssetRequestMode.ImmediateLoad).Value;
            var wideMask = ModContent.Request<Texture2D>(name + "_Wide_Mask", AssetRequestMode.ImmediateLoad).Value;
            int cols = equipment.EquipTextureSuffix == "_Body" ? 9 : 5;
            int rows = item is CrimsonReliquaryMantle ? CrimsonReliquaryMantle.RunningArmRow + 1 : 4;
            if (wide.Width == cols * GarmentVisualProfile.FrameWidth * GarmentVisualProfile.Density &&
                wide.Height == rows * GarmentVisualProfile.FrameHeight * GarmentVisualProfile.Density &&
                wideMask.Width == wide.Width && wideMask.Height == wide.Height)
            { display = wide; mask = wideMask; factor = GarmentVisualProfile.Density; wideColumns = cols; }
            else _instance?.Mod.Logger.Warn("Wardrobe V22: invalid padded garment atlas " + name);
        }
        var surface = new Surface(display, mask, profile, factor, original.Width, original.Height, wideColumns);
        surface.Name = item.Name;
        surface.IsMoonveil = item is MoonveilCloak;
        surface.IsHead = equipment.EquipTextureSuffix == "_Head";
        surface.ExpandCroppedHead = item is CrimsonReliquaryHood;
        surface.IsBody = equipment.EquipTextureSuffix == "_Body";
        if (equipment.EquipTextureSuffix == "_Legs" && ModContent.HasAsset(name + "_Seam"))
            surface.Seam = ModContent.Request<Texture2D>(name + "_Seam", AssetRequestMode.ImmediateLoad).Value;
        if (surface.Wide && ModContent.HasAsset(name + "_Wide_Glow"))
        {
            Texture2D halo = ModContent.Request<Texture2D>(name + "_Wide_Glow", AssetRequestMode.ImmediateLoad).Value;
            if (halo.Width == display.Width && halo.Height == display.Height) surface.HaloMask = halo;
        }
        Surfaces[original] = surface;
        _instance?.Mod.Logger.Info($"Wardrobe V22: registered {item.Name}; native={original.Width}x{original.Height}; display={display.Width}x{display.Height}; density={factor}; material={profile != null}");
        EquipType? type = equipment.EquipTextureSuffix switch
        {
            "_Head" => EquipType.Head,
            "_Body" => EquipType.Body,
            "_Legs" => EquipType.Legs,
            "_Back" => EquipType.Back,
            "_Shoes" => EquipType.Shoes,
            _ => null
        };
        if (type is { } kind)
        {
            int slot = EquipLoader.GetEquipSlot(item.Mod, item.Name, kind);
            if (slot >= 0) Slots[(kind, slot)] = surface;
        }
    }

    private static void BindLoadedSlots()
    {
        // A vanilla equip asset can load after the material registry. Match only its registered slot.
        foreach (var pair in Slots)
        {
            var assets = pair.Key.Item1 switch
            {
                EquipType.Head => TextureAssets.ArmorHead,
                EquipType.Body => TextureAssets.ArmorBodyComposite,
                EquipType.Legs => TextureAssets.ArmorLeg,
                EquipType.Back => TextureAssets.AccBack,
                EquipType.Shoes => TextureAssets.AccShoes,
                _ => null
            };
            int slot = pair.Key.Item2;
            if (assets == null || slot >= assets.Length || assets[slot]?.IsLoaded != true) continue;
            Texture2D native = assets[slot].Value;
            Surface surface = pair.Value;
            if (native.Width == surface.NativeWidth && native.Height == surface.NativeHeight)
                Surfaces[native] = surface;
        }
    }

    private void Init()
    {
        if (_initialized) return;
        // Item profiles, not a hardcoded family table, opt into this renderer.
        foreach (ModItem item in Mod.GetContent<ModItem>())
        {
            if (item is not IHasEquipmentMaterial equipment) continue;
            try { Register(item, equipment); }
            catch (Exception e) { Mod.Logger.Warn($"Equipment material registration failed for {item.Name}: {e.Message}"); }
        }
        BindLoadedSlots();
        _initialized = true;
    }
    internal static bool TryGet(Texture2D texture, out Surface surface)
    {
        if (Surfaces.TryGetValue(texture, out Surface? found))
        {
            surface = found;
            found.Seen = true; found.LastSeen = Main.GameUpdateCount;
            return true;
        }
        surface = null!; return false;
    }

    private void Release()
    {
        _batch?.Dispose(); _batch = null;
        _clip?.Dispose(); _clip = null;
        foreach (Surface s in Surfaces.Values.Distinct())
        {
            s.Work?.Dispose(); s.Work = null;
            s.Eroded?.Dispose(); s.Eroded = null;
            s.Result?.Dispose(); s.Result = null;
            if (s.Bands != null) foreach (Texture2D? t in s.Bands) t?.Dispose();
            s.Bands = null;
            s.Halo?.Dispose(); s.Halo = null;
            s.Ready = false;
        }
    }
    private static RenderTarget2D MakeTarget(GraphicsDevice gd, Surface s) =>
        new(gd, s.Mask.Width, s.Mask.Height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
    private static void EnsureTarget(GraphicsDevice gd, Surface s, ref RenderTarget2D? target)
    {
        if (target != null && !target.IsDisposed && target.GraphicsDevice == gd) return;
        target?.Dispose(); target = MakeTarget(gd, s);
    }
    private void EnsureGraphics(GraphicsDevice gd, Surface s)
    {
        _batch ??= new SpriteBatch(gd);
        // Reflection modifies RGB only. The original albedo owns the alpha channel.
        _clip ??= new BlendState {
            ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One
        };
        EnsureTarget(gd, s, ref s.Result);
        EnsureBands(gd, s);
    }
    private static void EnsureBands(GraphicsDevice gd, Surface s)
    {
        if (s.Bands != null) return;
        var profile = s.Profile;
        if (profile == null) return;
        int w = s.Base.Width, h = s.Base.Height;
        Color[] source = new Color[w * h];
        s.Base.GetData(source);
        s.Bands = new Texture2D?[3];
        // Same spatial phase for equivalent local coordinates in each animation cell.
        int fw = (s.Wide ? GarmentVisualProfile.FrameWidth : 40) * s.Factor;
        int fh = (s.Wide ? GarmentVisualProfile.FrameHeight : 56) * s.Factor;
        int period = 36 * s.Factor;
        Color[] palette = { profile.Low, profile.Mid, profile.High };
        for (int band = 0; band < 3; band++)
        {
            Color[] pixels = new Color[source.Length];
            Vector3 tint = palette[band].ToVector3();
            float[] weights = new float[period];
            for (int p = 0; p < period; p++)
                weights[p] = (1f + MathF.Cos(p * MathHelper.TwoPi / period - band * MathHelper.TwoPi / 3f)) * .5f;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int index = y * w + x;
                Color c = source[index];
                if (c.A == 0) continue;
                float alpha = c.A / 255f;
                // Work in straight albedo space, then premultiply exactly once.
                Vector3 rgb = Vector3.Clamp(c.ToVector3() / alpha, Vector3.Zero, Vector3.One);
                float luma = Vector3.Dot(rgb, new Vector3(.299f, .587f, .114f));
                Vector3 reflected = rgb * (new Vector3(.70f) + tint * .30f)
                    + tint * (profile.ReflectionLift * MathF.Sqrt(luma));
                reflected = Vector3.Clamp(reflected, Vector3.Zero, Vector3.One);
                Vector3 color = Vector3.Lerp(rgb, reflected, profile.PaletteStrength);
                // Blend weight is independent of silhouette opacity. RGB stays
                // premultiplied by the original silhouette; the blend keeps destination A.
                float weight = weights[((x % fw) + (y % fh)) % period];
                pixels[index] = new Color(new Vector4(color * (alpha * weight), weight));
            }
            Texture2D tex = new(gd, w, h); tex.SetData(pixels); s.Bands[band] = tex;
        }
    }
    private static void SetTarget(GraphicsDevice gd, RenderTarget2D target)
    {
        gd.Textures[0] = null;
        gd.SetRenderTarget(target); gd.Clear(Color.Transparent);
    }
    private void DrawTexture(Texture2D input, Color color, Effect? shader = null, BlendState? blend = null)
    {
        SpriteBatch sb = _batch!;
        sb.Begin(SpriteSortMode.Immediate, blend ?? BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, shader);
        try { sb.Draw(input, Vector2.Zero, color); }
        finally { sb.End(); }
    }
    private void Render(GraphicsDevice gd, Surface s, float time)
    {
        s.Ready = false;
        var profile = s.Profile;
        if (profile == null) return;
        EnsureGraphics(gd, s);
        SetTarget(gd, s.Result!);
        DrawTexture(s.Base, Color.White, null, BlendState.Opaque);
        // Single atlas material pass. No white-mask, dye, dissolve or additive layers
        // are drawn over individual limbs. Alpha is identical to the base atlas.
        for (int i = 0; i < 3; i++)
        {
            float phase = time * profile.Speed * 2.2f + i * MathHelper.TwoPi / 3f;
            float wave = .18f + .82f * (.5f + .5f * MathF.Sin(phase));
            float opacity = Math.Clamp(profile.Opacity, .12f, .85f) * wave;
            DrawTexture(s.Bands![i]!, Color.White * opacity, null, _clip);
        }
        s.Ready = true;
        s.LastUpdate = Main.GameUpdateCount;
        if (!s.GpuLogged)
        {
            s.GpuLogged = true;
            Mod.Logger.Info($"Wardrobe V22: alpha-preserving GPU albedo pass {s.Name}; {s.Base.Width}x{s.Base.Height}.");
        }
    }
    // The usual pre-draw event may occur with a world target already bound. The update
    // hook supplies a second safe opportunity before the next draw, never interrupting a target.
    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || _disabled) return;
        if (Main.instance.GraphicsDevice.GetRenderTargets().Length == 0) Prepare(new GameTime());
    }

    private void Prepare(GameTime gameTime)
    {
        if (Main.dedServ || Main.gameMenu) return;
        Init();
        if (_disabled) return;
        GraphicsDevice gd = Main.instance.GraphicsDevice;
        // Same safety guard as WitchLocalShaderSystem: don't interrupt a scene capture.
        if (gd.GetRenderTargets().Length != 0)
        {
            if (!_blockedLogged)
            {
                _blockedLogged = true;
                Mod.Logger.Info("Wardrobe V22: scene target already bound; using a single lighting-aware tint until the local GPU pass can run.");
            }
            return;
        }
        Viewport viewport = gd.Viewport;
        Rectangle scissor = gd.ScissorRectangle;
        BlendState blend = gd.BlendState;
        DepthStencilState depth = gd.DepthStencilState;
        RasterizerState raster = gd.RasterizerState;
        SamplerState sampler = gd.SamplerStates[0];
        Texture? texture = gd.Textures[0];
        bool used = false;
        try
        {
            Init();
            ulong tick = Main.GameUpdateCount;
            
            foreach (Surface s in Surfaces.Values.Distinct())
            {
                if (s.Profile == null || s.GpuFailed || !s.Seen) continue;
                if (tick - s.LastSeen > EquipmentMaterialProfile.RetainTicks)
                {
                    if (s.Bands != null) foreach (Texture2D? t in s.Bands) t?.Dispose();
                    s.Bands = null; s.Result?.Dispose(); s.Result = null; s.Ready = false; s.Seen = false; s.LastUpdate = 0;
                    continue;
                }
                if (s.LastUpdate > 0 && tick - s.LastUpdate < (ulong)Math.Max(8, EquipmentMaterialProfile.RefreshTicks)) continue;
                used = true;
                try { Render(gd, s, Main.GlobalTimeWrappedHourly); }
                catch (Exception ex) { s.Ready = false; s.GpuFailed = true; Mod.Logger.Warn("Wardrobe V22: material GPU failure for one atlas: " + ex); }
            }
        }
        catch (Exception e)
        {
            _disabled = true;
            foreach (Surface s in Surfaces.Values.Distinct()) s.Ready = false;
            Mod.Logger.Warn("Wardrobe V22: local GPU pass failed; using lit single-sprite tint: " + e);
        }
        finally
        {
            if (used)
            {
                gd.Textures[0] = null; gd.SetRenderTarget(null);
                gd.Viewport = viewport; gd.ScissorRectangle = scissor;
                gd.BlendState = blend; gd.DepthStencilState = depth; gd.RasterizerState = raster;
                gd.SamplerStates[0] = sampler; gd.Textures[0] = texture is { IsDisposed: false } ? texture : null;
            }
        }
    }

    private static bool TryMapGarment(ref DrawData draw, Surface surface, int? wholeCellOverride = null)
    {
        if (draw.useDestinationRectangle || draw.sourceRect is not Rectangle r) return false;
        const int nw = GarmentVisualProfile.NativeWidth, nh = GarmentVisualProfile.NativeHeight;
        if (r.X < 0 || r.Y < 0 || r.Width <= 0 || r.Height <= 0 ||
            r.Right > surface.NativeWidth || r.Bottom > surface.NativeHeight) return false;
        int nativeColumns = surface.NativeWidth / nw;
        if (nativeColumns <= 0) return false;
        int col = r.X / nw, row = r.Y / nh;
        int lx = r.X % nw, ly = r.Y % nh;
        // Sitting / special poses sometimes submit subrectangles of a native frame.
        if (lx + r.Width > nw || ly + r.Height > nh) return false;
        int frame = row * nativeColumns + col;
        if (frame < 0 || frame >= (nativeColumns == 9 ? 36 : 20)) return false;
        int f = surface.Factor;
        int w = GarmentVisualProfile.FrameWidth * f, h = GarmentVisualProfile.FrameHeight * f;
        // Expand only whole pose cells. The renderer submits split rectangles for sitting and special poses;
        // expanding each piece adds the same padded pixels twice and can detach the limbs.
        // Vanilla's enclosed head draw can crop the last four (empty) rows.
        // This hood opts in to retaining its overhanging silhouette in that draw.
        bool full = lx == 0 && ly == 0 && r.Width == nw && r.Height >= nh - (surface.ExpandCroppedHead ? 4 : 2);
        if (full && wholeCellOverride is int pose) frame = pose;
        // Never expand split pieces that happen to sit at a cell edge. Native crops retain their origin.
        int left = full ? GarmentVisualProfile.PaddingX : 0;
        int right = full ? GarmentVisualProfile.PaddingX : 0;
        int top = full ? GarmentVisualProfile.PaddingY : 0;
        int bottom = full ? GarmentVisualProfile.PaddingY + nh - r.Height : 0;
        Rectangle src = new(frame % surface.WideColumns * w + (GarmentVisualProfile.PaddingX + lx - left) * f,
            frame / surface.WideColumns * h + (GarmentVisualProfile.PaddingY + ly - top) * f,
            (r.Width + left + right) * f, (r.Height + top + bottom) * f);
        if (src.Right > surface.Base.Width || src.Bottom > surface.Base.Height) return false;
        float px = (draw.effect & SpriteEffects.FlipHorizontally) != 0 ? right : left;
        float py = (draw.effect & SpriteEffects.FlipVertically) != 0 ? bottom : top;
        draw.texture = surface.Base;
        draw.sourceRect = src;
        draw.origin = (draw.origin + new Vector2(px, py)) * f;
        draw.scale /= f;
        return true;
    }

    // In vanilla DrawFullHair draws the equipped head texture, THEN the front hair.
    // Move only our head entry past that immediately adjacent hair draw. Back hair,
    // face, eyes, weapon, other accessories and the original pose are untouched.
    private static void PutHeadgearOverFrontHair(ref PlayerDrawSet info)
    {
        int hairIndex = info.drawPlayer.hair;
        var hairs = TextureAssets.PlayerHair;
        if (hairIndex < 0 || hairIndex >= hairs.Length || hairs[hairIndex]?.IsLoaded != true) return;
        Texture2D hair = hairs[hairIndex].Value;
        var cache = info.DrawDataCache;
        for (int i = cache.Count - 2; i >= 0; --i)
        {
            DrawData d = cache[i];
            if (d.texture == null || !Surfaces.TryGetValue(d.texture, out var surface) || !surface.IsHead) continue;
            int after = i;
            while (after + 1 < cache.Count && cache[after + 1].texture == hair) after++;
            if (after == i) continue;
            cache.RemoveAt(i);
            cache.Insert(after, d);
        }
    }

    // A composite body has independent torso, arm and shoulder-only frames.
    // Our v22 art includes full-length sleeves. The extra shoulder tile must
    // never inherit the arm/shoulder offset that can lift it beside the ear.
    private static int BodyCell(DrawData data)
    {
        if (data.useDestinationRectangle || data.sourceRect is not Rectangle r ||
            r.X < 0 || r.Y < 0 || r.X % 40 != 0 || r.Y % 56 != 0 ||
            r.Width != 40 || r.Height < 54 || r.Height > 56 ||
            r.X >= 360 || r.Y >= 224) return -1;
        return r.Y / 56 * 9 + r.X / 40;
    }

    private static bool IsFullRestSleeve(int cell) => cell is 2 or 7 or 8 or 16 or 17 or 25 or 26 or 34 or 35;

    private static void AlignCompositeShoulders(ref PlayerDrawSet info, bool crimsonRunning)
    {
        if (info.headOnlyRender) return;
        var cache = info.DrawDataCache;
        var torsos = new Dictionary<Surface, DrawData>();
        var frontSleeves = new Dictionary<Surface, DrawData>();
        // Read native DrawData before mapping to the padded HD atlas.
        for (int i = 0; i < cache.Count; ++i)
        {
            DrawData d = cache[i];
            if (d.texture == null || !Surfaces.TryGetValue(d.texture, out var surface) || !surface.IsBody || !surface.Wide) continue;
            int cell = BodyCell(d);
            if (cell is 0 or 1 or 18 or 19)
            {
                torsos[surface] = d;
                if (surface.Name == nameof(CrimsonReliquaryMantle))
                    CrimsonReliquaryCapeLayer.AlignToMantle(cache, d);
            }
            if (d.sourceRect is Rectangle r && r == info.compFrontArmFrame && IsFullRestSleeve(cell))
                frontSleeves[surface] = d;
        }
        if (torsos.Count == 0) return;
        for (int i = 0; i < cache.Count; ++i)
        {
            DrawData shoulder = cache[i];
            if (shoulder.texture == null || !Surfaces.TryGetValue(shoulder.texture, out var surface) ||
                !surface.IsBody || !surface.Wide || !torsos.TryGetValue(surface, out DrawData torso)) continue;
            int cell = BodyCell(shoulder);
            bool runningMantle = crimsonRunning && surface.Name == nameof(CrimsonReliquaryMantle);
            if (cell is not (9 or 27) && !(runningMantle && cell is 10 or 28)) continue;
            // v23 cells 9/27 have their art positioned against the torso seam.
            // Keep the original frame, lighting and dye. Copy only the torso's
            // geometric transform, preserving player direction, gravity, mount,
            // sit/stand offsets, and body rotation. The true arm is unmodified.
            bool redundant = false;
            if (!runningMantle && info.drawPlayer.itemAnimation == 0 && frontSleeves.TryGetValue(surface, out DrawData sleeve) &&
                sleeve.color.A != 0 && MathF.Abs(sleeve.rotation - torso.rotation) <= .08f &&
                sleeve.effect == torso.effect)
            {
                // Full resting sleeves already cover the joint. Require the actual
                // native coordinate transforms to agree before hiding the duplicate.
                Vector2 sleeveTopLeft = sleeve.position - Vector2.Transform(sleeve.origin * sleeve.scale, Matrix.CreateRotationZ(sleeve.rotation));
                Vector2 torsoTopLeft = torso.position - Vector2.Transform(torso.origin * torso.scale, Matrix.CreateRotationZ(torso.rotation));
                redundant = Vector2.DistanceSquared(sleeveTopLeft, torsoTopLeft) <= 2.25f;
            }
            if (redundant)
            {
                // Preserve cache indices (projectile draw ordering depends on them).
                shoulder.color = Color.Transparent;
                shoulder.shader = 0;
            }
            else
            {
                shoulder.position = torso.position;
                shoulder.origin = torso.origin;
                shoulder.rotation = torso.rotation;
                shoulder.scale = torso.scale;
                shoulder.effect = torso.effect;
            }
            cache[i] = shoulder;
            if (!surface.ShoulderLogged && info.shadow == 0f)
            {
                surface.ShoulderLogged = true;
                _instance?.Mod.Logger.Info($"Wardrobe V23: shoulder cell {cell} fixed for {surface.Name}; duplicate={redundant}.");
            }
        }
    }

    private static Color LitFallback(Color original, EquipmentMaterialProfile profile, float time)
    {
        // Fallback is a single draw with a small lighting-aware tint, not another layer.
        Color tint = profile.At(time, 0);
        Vector3 reflect = Vector3.Lerp(Vector3.One, tint.ToVector3(), .22f * profile.PaletteStrength);
        Vector4 rgba = original.ToVector4();
        return new Color(new Vector4(rgba.X * reflect.X, rgba.Y * reflect.Y, rgba.Z * reflect.Z, rgba.W));
    }

    internal static void AppendOverlays(ref PlayerDrawSet drawInfo)
    {
        if (Main.dedServ || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis) return;
        _instance?.Init();
        BindLoadedSlots();
        PutHeadgearOverFrontHair(ref drawInfo);
        bool crimsonRunning = !drawInfo.headOnlyRender && CrimsonReliquaryMantle.UsesRunningArms(drawInfo.drawPlayer);
        AlignCompositeShoulders(ref drawInfo, crimsonRunning);
        var cache = drawInfo.DrawDataCache;
        for (int i = cache.Count - 1; i >= 0; i--)
        {
            DrawData original = cache[i];
            if (original.texture == null || !TryGet(original.texture, out var surface)) continue;
            if (surface.IsMoonveil)
            {
                try { if (MoonveilClothRenderer.TryReplace(ref drawInfo, original, i)) continue; }
                catch (Exception e)
                {
                    if (!surface.CloakWarned)
                    {
                        surface.CloakWarned = true;
                        _instance?.Mod.Logger.Warn("Wardrobe V22: cloth pass unavailable, using static cape: " + e.Message);
                    }
                }
            }
            DrawData draw = original;
            if (surface.Wide)
            {
                // Vanilla uses the same full leg frame for rising and falling.
                // Select the standing albedo only for these treads on descent;
                // leave legFrame, physics, draw transforms and split poses alone.
                const int legWidth = GarmentVisualProfile.NativeWidth, legHeight = GarmentVisualProfile.NativeHeight;
                if (surface.Name == nameof(CrimsonReliquaryTreads) &&
                    drawInfo.drawPlayer.velocity.Y * drawInfo.drawPlayer.gravDir > 0f &&
                    !draw.useDestinationRectangle && draw.sourceRect == new Rectangle(0, 5 * legHeight, legWidth, legHeight))
                    draw.sourceRect = new Rectangle(0, 0, legWidth, legHeight);
                // Keep the native near/far ordering and transforms. Replace only the
                // gait cells, not a held item's composite stretch or any other pose.
                int? runningArm = null;
                if (crimsonRunning && surface.Name == nameof(CrimsonReliquaryMantle))
                {
                    int cell = BodyCell(draw);
                    if (cell is >= 12 and <= 15 && draw.sourceRect == drawInfo.compFrontArmFrame)
                        runningArm = CrimsonReliquaryMantle.RunningFrontArmCell;
                    else if (cell is >= 30 and <= 33 && draw.sourceRect == drawInfo.compBackArmFrame)
                        runningArm = CrimsonReliquaryMantle.RunningBackArmCell;
                }
                if (!TryMapGarment(ref draw, surface, runningArm))
                {
                    // A special pose must never lose its original garment geometry. The native atlas is
                    // regenerated from the same corrected art, so this is a safe low-detail fallback.
                    if (!surface.MappingWarned)
                    {
                        surface.MappingWarned = true;
                        _instance?.Mod.Logger.Warn($"Wardrobe V22: fallback for unsupported native garment rectangle {original.sourceRect}.");
                    }
                    if (surface.Profile is { } nativeProfile && drawInfo.shadow == 0f)
                    {
                        original.color = LitFallback(original.color, nativeProfile, Main.GlobalTimeWrappedHourly);
                        cache[i] = original;
                    }
                    continue;
                }
                cache[i] = draw;
                if (surface.ExpandCroppedHead && surface.HaloMask is { } jewel && drawInfo.shadow == 0f && draw.color.A > 0)
                {
                    // Sample only the jewel pixels, in the identical padded pose and pivot.
                    // Keep the daylight albedo and recover the red seal in darkness.
                    DrawData light = draw;
                    light.texture = jewel;
                    light.color = Color.White * (MathHelper.Lerp(.86f, .07f, draw.color.R / 255f) * draw.color.A / 255f);
                    light.shader = 0;
                    cache.Insert(i + 1, light);
                    if (drawInfo.projectileDrawPosition > i) drawInfo.projectileDrawPosition++;
                }
            }
            else if (surface.Factor > 1)
            {
                if (original.useDestinationRectangle) continue;
                int f = surface.Factor;
                Rectangle r = original.sourceRect ?? new Rectangle(0, 0, original.texture.Width, original.texture.Height);
                Rectangle hdRect = new(r.X * f, r.Y * f, r.Width * f, r.Height * f);
                if (hdRect.X < 0 || hdRect.Y < 0 || hdRect.Right > surface.Base.Width || hdRect.Bottom > surface.Base.Height) continue;
                draw.texture = surface.Base;
                draw.sourceRect = hdRect;
                draw.origin *= f;
                draw.scale /= f;
                cache[i] = draw;
            }
            if (drawInfo.shadow != 0f || draw.color.A == 0 || surface.Profile is not { } profile) continue;
            if (surface.Ready && surface.Result is { IsDisposed: false })
            {
                // Same source rect, pivot, transform and alpha as the corrected garment.
                draw.texture = surface.Result;
                cache[i] = draw;
            }
            else
            {
                draw.color = LitFallback(draw.color, profile, Main.GlobalTimeWrappedHourly);
                cache[i] = draw;
                if (!surface.FallbackLogged)
                {
                    surface.FallbackLogged = true;
                    _instance?.Mod.Logger.Info($"Wardrobe V22: lit single-sprite fallback {surface.Name}; no white masks or additive light.");
                }
            }
        }
    }
}
