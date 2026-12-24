using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics.Sanctuary;

public sealed partial class SanctuaryAmbientSystem
{
    // One small world-anchored patch behind the waterfall spray and the NPCs.
    private const float FogStrength = .14f;
    private const int FogWidth = 320, FogHeight = 84;
    private static Vector2 FogOrigin => At(368.1f, 237.7f) - new Vector2(0, 29);
    private RenderTarget2D? _mist;
    private Texture2D? _falloff;
    private BlendState? _multiply;
    private Effect? _fog;
    private bool _mistReady;

    private void LoadMist()
    {
        if (!Main.dedServ) Main.OnPreDraw += PrepareMist;
    }

    private void UnloadMist()
    {
        if (Main.dedServ) return;
        Main.OnPreDraw -= PrepareMist;
        var target = _mist;
        var mask = _falloff;
        var blend = _multiply;
        var fx = _fog;
        Main.QueueMainThreadAction(() =>
        {
            target?.Dispose();
            mask?.Dispose();
            blend?.Dispose();
            fx?.Dispose();
        });
    }

    private void PrepareMist(GameTime gameTime)
    {
        _mistReady = false;
        if (!Enabled || Main.gameMenu || !SanctuaryAccess.Active || !Visible(FogOrigin, 340)) return;
        // A private effect instance leaves the shared full-screen boss fog untouched.
        _fog ??= EffectDrawing.VolumetricBlackFogShader?.Clone();
        if (_fog == null) return;
        var gd = Main.instance.GraphicsDevice;
        if (_mist == null || _mist.IsDisposed)
            _mist = new RenderTarget2D(gd, FogWidth, FogHeight, false, SurfaceFormat.Color, DepthFormat.None);
        if (_falloff == null || _falloff.IsDisposed)
        {
            var pixels = new Color[FogWidth * FogHeight];
            for (int y = 0; y < FogHeight; y++)
            for (int x = 0; x < FogWidth; x++)
            {
                float u = (2f*x + 1)/FogWidth - 1f, v = (2f*y + 1)/FogHeight - 1f;
                float plume = 1f - MathHelper.SmoothStep(0f, 1f, 6f*u*u + v*v);
                float bank = 1f - MathHelper.SmoothStep(0f, 1f, u*u + 3.8f*(v-.25f)*(v-.25f));
                pixels[y*FogWidth+x] = Color.Black * (.52f*plume + .48f*bank);
            }
            _falloff = new Texture2D(gd, FogWidth, FogHeight);
            _falloff.SetData(pixels);
        }
        _multiply ??= new BlendState {
            ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceAlpha,
            AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.SourceAlpha
        };
        var p = _fog.Parameters;
        p["uResolution"]?.SetValue(new Vector2(FogWidth, FogHeight));
        p["uScreenPos"]?.SetValue(FogOrigin - new Vector2(FogWidth, FogHeight)*.5f);
        p["uCenterUV"]?.SetValue(new Vector2(.5f,.5f));
        p["uTime"]?.SetValue((float)gameTime.TotalGameTime.TotalSeconds * .33f);
        p["uDensity"]?.SetValue(.78f);
        p["uTurbulence"]?.SetValue(.65f);
        p["uClearRadius"]?.SetValue(0f);
        p["uHeartWaveRadius"]?.SetValue(0f);
        p["uHeartWaveWidth"]?.SetValue(.11f);
        p["uHeartWaveGlow"]?.SetValue(0f);
        p["uDarkColor"]?.SetValue(new Vector3(.35f,.59f,.83f));
        p["uScatterColor"]?.SetValue(new Vector3(.76f,.93f,1f));
        var targets = gd.GetRenderTargets();
        var viewport = gd.Viewport;
        var scissor = gd.ScissorRectangle;
        var sampler = gd.SamplerStates[0];
        var blend = gd.BlendState;
        var depth = gd.DepthStencilState;
        var raster = gd.RasterizerState;
        var sb = Main.spriteBatch;
        try
        {
            gd.SetRenderTarget(_mist);
            gd.Clear(Color.Transparent);
            sb.Begin(SpriteSortMode.Immediate, BlendState.Opaque, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone, _fog);
            sb.Draw(_falloff, Vector2.Zero, Color.White);
            sb.End();
            sb.Begin(SpriteSortMode.Deferred, _multiply, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            sb.Draw(_falloff, Vector2.Zero, Color.White);
            sb.End();
            _mistReady = true;
        }
        finally
        {
            gd.SetRenderTargets(targets);
            gd.Viewport = viewport;
            gd.ScissorRectangle = scissor;
            gd.SamplerStates[0] = sampler;
            gd.BlendState = blend;
            gd.DepthStencilState = depth;
            gd.RasterizerState = raster;
        }
    }

    private void DrawBasinFog(SpriteBatch sb)
    {
        if (!_mistReady || _mist == null || _mist.IsDisposed) return;
        sb.Draw(_mist, FogOrigin - Main.screenPosition, null,
            EffectDrawing.Emission(new Color(198, 229, 255), FogStrength),
            0f, _mist.Size()*.5f, 2f, SpriteEffects.None, 0f);
    }
}
