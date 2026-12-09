using System;
using MonoMod.Cil;
using System.Collections.Generic;
using System.ComponentModel;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using helluvia01.Content.Items;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics;

public sealed class WitnessVisualSettings : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(100), Range(0, 100)] public int Intensity = 100;
    [DefaultValue(true)] public bool Deform = true;
}

[Autoload(Side = ModSide.Client)]
public sealed class WitnessNightmare : ModSystem
{
    private RenderTarget2D scene, environment, heldFrame;
    private bool holdingFrame, localInk;
    private Texture2D edgeProfile;
    private Color[] edgeSamples, forkSamples;
    private RenderTargetBinding[] destination;
    private Effect composite;
    private BlendState eyeCutout;
    internal static bool PreviewMask, PreviewScene;
    private bool defer;
    private On_Main.orig_DrawCachedNPCs cached;
    private On_Main.orig_DrawWoF wallOfFlesh;
    private On_Main.orig_DoDraw_DrawNPCsBehindTiles behind;
    private float strength, gazeShade, domainOpening, domainClosing;
    private Vector2 riftAnchor;
    private bool IsVisible => strength >= .004f || gazeShade >= .004f;
    private Vector2 scar;
    private float slope, spread, localWidth;
    private readonly Vector4[] segments = new Vector4[4];
    private readonly float[] openings = new float[4];
    private int width, height;
    private static WitnessPlayer State => Main.LocalPlayer.GetModPlayer<WitnessPlayer>();

    public override void Load()
    {
        Main.OnPreDraw += Prepare;
        On_FilterManager.EndCapture += InkWorld;
        IL_Main.DoDraw += CaptureEnvironment;
        On_Main.DoDraw += FinishCapture;
        On_Main.DoDraw_WallsTilesNPCs += World;
        On_Main.DrawCachedNPCs += CachedNPCs;
        On_Main.DrawWoF += Wall;
        On_Main.DoDraw_DrawNPCsBehindTiles += BehindTiles;
        On_Main.DoDraw_Tiles_Solid += SolidTiles;
    }
    // Перехватываем только окружение после выбора цели Filters.Scene и до начала SpriteBatch.
    private void CaptureEnvironment(ILContext il)
    {
        var cursor = new ILCursor(il);
        cursor.GotoNext(MoveType.After, i => i.MatchCallvirt<Terraria.Graphics.Effects.FilterManager>("BeginCapture"));
        cursor.MoveAfterLabels();
        cursor.EmitDelegate<Action>(() =>
        {
            if (!IsVisible || Main.gameMenu || Main.mapFullscreen || environment == null) return;
            var device = Main.graphics.GraphicsDevice;
            destination = device.GetRenderTargets();
            device.SetRenderTarget(environment);
            device.Clear(Color.Black);
        });
    }

    private void FinishCapture(On_Main.orig_DoDraw orig, Main main, GameTime time)
    {
        try { orig(main,time); }
        finally { RestoreDestination(); }
    }
    private void RestoreDestination()
    {
        if (destination == null) return;
        Main.graphics.GraphicsDevice.SetRenderTargets(destination);
        destination = null;
    }

    public override void OnWorldUnload() => PreviewMask = PreviewScene = false;

    public override void Unload()
    {
        Main.OnPreDraw -= Prepare;
        On_FilterManager.EndCapture -= InkWorld;
        var profile = edgeProfile;
        if (profile != null) Main.QueueMainThreadAction(profile.Dispose);
        var old = scene;
        var world = environment;
        var held = heldFrame;
        var fx = composite;
        var cutout = eyeCutout;
        Main.QueueMainThreadAction(() => { old?.Dispose(); world?.Dispose(); held?.Dispose(); fx?.Dispose(); cutout?.Dispose(); });
        PreviewMask = PreviewScene = false;
    }

    private int sceneId = int.MinValue;
    private readonly string[] trees = new string[2];
    private string door, detail, oppositeDetail, number, glyph, inscription, eye, arrow, corridor;
    private static readonly string[] Inscriptions = { "text/again", "text/dont_count_them", "text/it_remembers",
        "text/not_your_hands", "text/something_is_missing", "text/there_is_no_exit" };
    private float mirror, doorX, treeOffset;

    private void ChooseScene(int id)
    {
        if (sceneId == id) return;
        sceneId = id;
        var random = new Random(id);
        string Pick(string folder)
        {
            var gallery = WitnessArt.Gallery(folder);
            return gallery[random.Next(gallery.Length)];
        }
        var forest = WitnessArt.Gallery("environment/trees");
        int first = random.Next(forest.Length);
        trees[0] = forest[first];
        trees[1] = forest[(first+random.Next(1,forest.Length))%forest.Length];
        var branches = WitnessArt.Gallery("environment/tree_details");
        int branch = random.Next(branches.Length);
        detail = branches[branch];
        oppositeDetail = branches[(branch+1)%branches.Length];
        door = Pick("wrong_door/doors");
        number = Pick("wrong_door/numbers");
        glyph = Pick("symbols/marks");
        inscription = Inscriptions[random.Next(Inscriptions.Length)];
        eye = random.Next(2)==0 ? "wrong_door/eyes/eye_10" : "eyes/variants/eye_3_05";
        arrow = Pick("wrong_door/arrows");
        corridor = random.Next(2)==0 ? "wrong_door/corridors/corridor_06" : "environment/corridors_alt/corridor_03";
        mirror = random.Next(2)==0 ? -1 : 1;
        doorX = random.Next(-74,75);
        treeOffset = random.Next(-55,56);

    }

    private void Prepare(GameTime time)
    {
        localInk = false;
        float intensity = Main.gameMenu || Main.mapFullscreen ? 0 : ModContent.GetInstance<WitnessVisualSettings>().Intensity / 100f;
        strength = domainOpening = domainClosing = 0;
        int? riftSeed = null;
        if (intensity > 0)
        {
            riftAnchor = State.Scar;
            if (PreviewScene)
                strength = State.Visual * intensity;
            else if (State.ShowPaintedWorld) strength = intensity;
            else
            {
                // The gameplay index may already point to the next charging rift.
                // Keep rendering the old open/closing one until its last tick.
                WitnessRift visualRift = State.Rift;
                if (visualRift is not { Open: true })
                {
                    visualRift = null;
                    foreach (Projectile p in Main.ActiveProjectiles)
                    {
                        if (p.owner != Main.myPlayer || p.ModProjectile is not WitnessRift candidate || !candidate.Open) continue;
                        if (visualRift == null || candidate.CloseProgress < visualRift.CloseProgress)
                            visualRift = candidate;
                    }
                }
                var cfg = TheLastWitness.Settings;
                if (visualRift != null)
                {
                    riftAnchor = visualRift.Projectile.Center;
                    riftSeed = (int)visualRift.Projectile.ai[2];
                    domainOpening = MathHelper.Clamp((visualRift.Age-cfg.ChargeTicks)/(float)cfg.EdgeFadeInTicks,0,1);
                    domainClosing = visualRift.CloseProgress;
                }
                else if (State.ExitRiftTicks > 0)
                {
                    // Visual-only seam for a rift that expired while the ultimate hid it.
                    riftAnchor = State.ExitRiftAnchor;
                    riftSeed = State.ExitRiftSeed;
                    domainOpening = 1f;
                    domainClosing = MathHelper.Clamp(1f-State.ExitRiftTicks/(float)cfg.EdgeFadeOutTicks,0,1);
                }
                float inkFade = 1-MathHelper.SmoothStep(0,1,MathHelper.Clamp((domainClosing-.90f)/.10f,0,1));
                strength = intensity * MathHelper.SmoothStep(0,1,domainOpening) * inkFade;
            }
        }
        gazeShade = 0;
        if (intensity > 0 && Main.LocalPlayer.ownedProjectileCounts[ModContent.ProjectileType<WitnessGaze>()] > 0)
            foreach (Projectile projectile in Main.ActiveProjectiles)
                if (projectile.owner == Main.myPlayer && projectile.ModProjectile is WitnessGaze swarm)
                    gazeShade = Math.Max(gazeShade,swarm.SceneFocus * intensity);
        if (strength == 0 || !State.ShowPaintedWorld) holdingFrame = false;
        if (!IsVisible) return;
        riftSeed ??= State.Rift is { } activeRift ? (int)activeRift.Projectile.ai[2] : null;
        ChooseScene(State.ShowPaintedWorld && !PreviewScene ? State.PaintedSceneSeed : riftSeed ?? 0);
        var device = Main.graphics.GraphicsDevice;
        width = Main.screenWidth;
        height = Main.screenHeight;
        if (scene == null || scene.IsDisposed || scene.Width != width || scene.Height != height || scene.GraphicsDevice != device)
        {
            scene?.Dispose();
            environment?.Dispose();
            scene = new RenderTarget2D(device,width,height);
            environment = new RenderTarget2D(device,width,height);
            composite ??= new Effect(device,Mod.GetFileBytes("Content/Mechanics/WitnessComposite.fxc"));
        }
        bool painted = State.ShowPaintedWorld && !PreviewScene;
        var previous = device.GetRenderTargets();
        var viewport = device.Viewport;
        var scissor = device.ScissorRectangle;
        device.SetRenderTarget(scene);
        try
        {
            device.Clear(Color.Black);
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
                painted ? SamplerState.PointClamp : SamplerState.LinearClamp,DepthStencilState.None,RasterizerState.CullNone);
            Vector2 screenCenter = new(width * .5f, height * .5f);
            Vector2 anchor = Vector2.Transform(riftAnchor - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            Vector2 parallax = anchor - screenCenter;
            if (painted)
            {
                Vector2 focus = State.EntryRiftCenter ?? State.Rift?.Projectile.Center ?? Main.LocalPlayer.Center;
                parallax = Vector2.Clamp(Vector2.Transform(focus-Main.screenPosition, Main.GameViewMatrix.TransformationMatrix)
                    - screenCenter, new Vector2(-110,-65), new Vector2(110,65));
            }
            float layout = Math.Min(1f, Math.Min(width / 1100f, height / 620f));

            void Art(string key, float x, float y, float scale, float depth, float opacity, SpriteEffects flip = SpriteEffects.None)
            {
                Texture2D texture = WitnessArt.Get(key);
                Vector2 point = screenCenter + parallax * depth + new Vector2(mirror*x, y) * layout;
                point = new Vector2(MathF.Round(point.X), MathF.Round(point.Y));
                Main.spriteBatch.Draw(texture, point, null, Color.White * opacity, 0, texture.Size() * .5f,
                    scale * layout, flip, 0);
            }

            float backdrop = painted ? 1 : 1-gazeShade;
            float drift = MathF.Sin(Main.GlobalTimeWrappedHourly*.72f + sceneId%17);
            string figure = "environment/silhouettes/silhouette_01";

            // Keep each inscription attached to its door as the camera moves.
            void Sign(string key, float x, float y, float widthPx, float depth, float opacity)
            {
                Art(key,x,y,widthPx/WitnessArt.Get(key).Width,depth,opacity*backdrop);
            }

            if (painted)
            {
                // Three hand-composed tableaux, with restrained native-resolution scaling.
                float clock = State.PaintedTicks/60f;
                var random = new Random(sceneId ^ 0x4C57544E);
                float Range(float a,float b) => a+(b-a)*(float)random.NextDouble();
                string Pick(string folder)
                {
                    var gallery = WitnessArt.Gallery(folder);
                    return gallery[random.Next(gallery.Length)];
                }
                float lean = Range(-.025f,.025f);
                float lift = Range(-.020f,.020f);
                float driftX = .009f*MathF.Sin(clock*.65f+sceneId%13);
                float pulse = 1+.02f*MathF.Sin(clock*1.1f+sceneId%17);
                string otherDoor = Pick("wrong_door/doors");
                string otherEye = Pick("eyes/gaze");
                string extraText = Pick("text");
                string fragment = Pick("wrong_door/fragments");
                string extraBranch = Pick("environment/tree_details");
                var blink = WitnessArt.Gallery("eyes/blink");
                int blinkTick = (State.PaintedTicks+random.Next(30,210))%230;
                string watching = blinkTick<blink.Length*2 ? blink[blinkTick/2] : eye;

                // Cap enlargement at 1.5x of the real texture dimensions. This is
                // measured in screen pixels, independent of resolution and zoom.
                void Stage(string key,float x,float y,float w,float h,float depth,float opacity)
                {
                    var tex = WitnessArt.Get(key);
                    float scale = Math.Min(1.5f,Math.Min(w*width/tex.Width,h*height/tex.Height));
                    Art(key,(x+lean)*width/layout,(y+lift)*height/layout,scale/layout,depth,opacity);
                }

                switch (sceneId%3)
                {
                    case 0: // A clearing of isolated doors, not a corridor.
                        Stage(trees[1],-.32f,-.04f,.28f,.76f,.11f,.36f);
                        Stage(extraBranch,.31f,-.13f,.30f,.65f,.14f,.38f);
                        Stage(otherDoor,-.24f,.025f,.24f,.60f,.25f,.63f);
                        Stage(door,.24f,.09f,.29f,.68f,.43f,.90f);
                        Stage(otherEye,-.16f,-.27f,.26f,.22f,.28f,.64f);
                        Stage(watching,.23f,-.26f+driftX,.29f*pulse,.23f,.40f,.87f);
                        Stage(figure,-.32f,.21f,.18f,.42f,.51f,.82f);
                        Stage(inscription,.23f,.36f,.31f,.13f,.43f,.81f);
                        Stage(arrow,-.15f,.30f,.15f,.18f,.38f,.62f);
                        Stage(detail,-.43f,-.04f,.30f,.77f,.74f,.79f);
                        Stage(oppositeDetail,.43f,.05f,.30f,.79f,.85f,.85f);
                        break;
                    case 1: // Interleaved trees, eyes and a lone witness.
                        Stage(trees[0],-.15f,-.04f,.29f,.77f,.08f,.36f);
                        Stage(trees[1],.22f,-.025f,.29f,.79f,.13f,.43f);
                        Stage(extraBranch,.04f,-.28f,.30f,.44f,.20f,.38f);
                        Stage(door,.29f,.14f,.21f,.52f,.33f,.60f);
                        Stage(otherEye,-.28f,-.24f,.23f,.23f,.30f,.64f);
                        Stage(watching,.15f,-.29f+driftX,.30f*pulse,.24f,.38f,.85f);
                        Stage(figure,-.21f,.20f,.18f,.44f,.47f,.84f);
                        Stage(fragment,.32f,.26f,.20f,.28f,.55f,.52f);
                        Stage(inscription,-.07f,.33f,.31f,.13f,.42f,.76f);
                        Stage(detail,-.42f,.04f,.32f,.84f,.78f,.91f);
                        Stage(oppositeDetail,.42f,-.035f,.32f,.82f,.88f,.90f);
                        break;
                    default: // Watching void; grouped objects with dark gaps between them.
                        Stage(trees[1],.11f,-.02f,.30f,.68f,.08f,.30f);
                        Stage(otherDoor,-.28f,.08f,.24f,.57f,.25f,.60f);
                        Stage(door,.28f,.14f,.25f,.62f,.34f,.74f);
                        Stage(watching,-.03f,-.26f+driftX,.35f*pulse,.27f,.20f,.90f);
                        Stage(otherEye,.29f,-.19f,.22f,.20f,.42f,.71f);
                        Stage(fragment,-.28f,-.22f,.22f,.30f,.48f,.57f);
                        Stage(figure,.16f,.21f,.19f,.43f,.54f,.80f);
                        Stage(inscription,-.18f,.33f,.31f,.13f,.40f,.81f);
                        Stage(extraText,.28f,.34f,.25f,.12f,.52f,.61f);
                        Stage(detail,-.42f,.06f,.31f,.78f,.78f,.79f);
                        Stage(oppositeDetail,.42f,-.045f,.31f,.79f,.84f,.87f);
                        break;
                }
                DrawContours(Main.GameViewMatrix.TransformationMatrix, 0);
            }
            else switch (sceneId % 3)
            {
                case 0:
                    Art(corridor,doorX,10,1.15f,.4f,backdrop);
                    Art(door,doorX,12,.20f,.4f,.96f*backdrop);
                    Sign(number,doorX+44,-20,22,.4f,.8f);
                    Sign(inscription,doorX+94,8,66,.4f,.76f);
                    Art(figure,doorX-146,43,.46f,.68f,.78f*backdrop);
                    Sign("text/you_were_here_before",doorX-146,86,115,.68f,.60f);
                    break;
                case 1: // A clearing: a small figure between distant trunks and close branches.
                    for (int i=0;i<5;i++)
                        Art(trees[i%2],(i-2)*130,treeOffset*.4f+15*(i%2),
                            .55f+.12f*(i%2),.16f,.48f*backdrop);
                    Art(figure,doorX,22,.58f,.52f,.96f*backdrop);
                    Art(trees[1],-235,45,1.58f,.69f,.88f*backdrop);
                    Art(detail,-166+drift*5,85,1.45f,.88f,.95f*backdrop);
                    Art(oppositeDetail,226-drift*4,-65,1.62f,.94f,.87f*backdrop);
                    Sign(glyph,doorX+96,61,24,.52f,.78f);
                    Sign(inscription,doorX+52,95,84,.52f,.70f);
                    break;
                default:
                    // Three thresholds share a sill; the inscription belongs to the middle one.
                    var doors = WitnessArt.Gallery("wrong_door/doors");
                    int middle = Array.IndexOf(doors,door);
                    for (int i=-1;i<=1;i++)
                    {
                        string key = doors[(middle+i+doors.Length)%doors.Length];
                        float x = doorX+i*145;
                        var tex = WitnessArt.Get(key);
                        float scale = (i==0 ? 108f : 78f)/tex.Height;
                        float opacity = i==0 ? 1f : .65f;
                        Art(key,x,55-tex.Height*scale*.5f,scale,.5f,opacity*backdrop);
                        Sign(number,x, i==0 ? -68 : -37,18,.5f,opacity*.76f);
                    }
                    Sign(inscription,doorX,78,94,.5f,.88f);
                    for (int side=-1;side<=1;side+=2)
                        Art(arrow,doorX+side*78,17,34f/WitnessArt.Get(arrow).Width,.5f,.66f*backdrop,
                            side*mirror>0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
                    break;
            }
            if (!painted && !PreviewScene && strength >= .004f && domainOpening > 0)
                DrawContours(Main.GameViewMatrix.TransformationMatrix,0,true);
            Main.spriteBatch.End();

            if (!painted && gazeShade > 0)
            {
                // ?????? ??? ????????? ????? ????? ???????. ?????? ??????? ???
                // ??? ?? ??????????? ???, ??????? ????? ?? ????????? ???????.
                eyeCutout ??= new BlendState {
                    ColorWriteChannels = ColorWriteChannels.Alpha,
                    AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.InverseSourceAlpha
                };
                Main.spriteBatch.Begin(SpriteSortMode.Deferred,eyeCutout,SamplerState.LinearClamp,
                    DepthStencilState.None,Main.Rasterizer,null,Main.GameViewMatrix.TransformationMatrix);
                foreach (Projectile projectile in Main.ActiveProjectiles)
                    if (projectile.owner == Main.myPlayer && projectile.ModProjectile is WitnessGaze swarm)
                        swarm.DrawEyeOpenings();
                Main.spriteBatch.End();
            }
        }
        finally
        {
            device.SetRenderTargets(previous);
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
        }
    }

    private void World(On_Main.orig_DoDraw_WallsTilesNPCs orig,Main main)
    {
        // Ранние проходы сущностей выполняются после объединения окружения с рисунком.
        defer = destination != null;
        try { orig(main); }
        finally { defer = false; cached = null; behind = null; wallOfFlesh = null; }
    }
    private void CachedNPCs(On_Main.orig_DrawCachedNPCs orig, Main main, List<int> cache, bool behindTiles)
    {
        if (defer && (cache == main.DrawCacheNPCsMoonMoon || cache == main.DrawCacheNPCsBehindNonSolidTiles))
            cached = orig;
        else orig(main,cache,behindTiles);
    }
    private void Wall(On_Main.orig_DrawWoF orig, Main main)
    {
        if (defer) wallOfFlesh = orig;
        else orig(main);
    }
    private void BehindTiles(On_Main.orig_DoDraw_DrawNPCsBehindTiles orig, Main main)
    {
        if (defer) behind = orig;
        else orig(main);
    }
    private void SolidTiles(On_Main.orig_DoDraw_Tiles_Solid orig, Main main)
    {
        orig(main);
        if (!defer) return;
        defer = false;
        Composite();
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None,Main.Rasterizer,null,Main.GameViewMatrix.TransformationMatrix);
        cached?.Invoke(main,main.DrawCacheNPCsMoonMoon,true);
        wallOfFlesh?.Invoke(main);
        cached?.Invoke(main,main.DrawCacheNPCsBehindNonSolidTiles,true);
        Main.spriteBatch.End();
        behind?.Invoke(main);
    }

    private void Bounds(float x,out float top,out float bottom)
    {
        float dx = x - scar.X;
        float u = dx / width;
        float center = scar.Y + dx*slope;
        float half = spread + localWidth*Math.Max(0,1 - Math.Abs(u)*2);
        top = center - half*(1 + .31f*Fold(u*5.3f+.19f) + .14f*Fold(u*12.1f));
        bottom = center + half*(1 + .33f*Fold(u*4.1f+.41f) + .16f*Fold(u*9.7f+.17f));
    }

    private bool InsideLocalTear(Vector2 point)
    {
        for (int i = 0; i < segments.Length; i++)
        {
            if (openings[i] <= 0) continue;
            var s = segments[i];
            Vector2 relative = point - new Vector2(s.X, s.Y);
            Vector2 direction = new(s.Z, s.W);
            float t = Vector2.Dot(relative, direction) / Math.Max(1, direction.LengthSquared());
            if (t <= 0 || t >= 1) continue;
            float radius = openings[i] * (1 - Math.Abs(2*t-1)) * (1 + .3f * Fold(t*3.7f));
            if ((relative - t*direction).LengthSquared() <= radius*radius) return true;
        }
        return false;
    }

    private static float Fold(float t) => 4 * Math.Abs(t - MathF.Floor(t) - .5f) - 1;

    // One column per screen pixel. Both passes sample the exact same upper and lower pencil paths.
    private void UpdateEdgeProfile(float reach)
    {
        if (edgeProfile == null || edgeProfile.Width != width)
        {
            edgeProfile?.Dispose();
            edgeProfile = new Texture2D(Main.graphics.GraphicsDevice,width,1);
            edgeSamples = new Color[width];
            forkSamples = new Color[width];
        }
        var cfg = TheLastWitness.Settings;
        float scale=Math.Clamp(height/820f,.85f,1.5f);
        // First the branches retract, then the lips meet, then the seam shortens.
        float widthFactor = 1-MathHelper.SmoothStep(0,1,MathHelper.Clamp(domainClosing/Math.Max(.001f,cfg.PencilCloseWidthEnd),0,1));
        float forkFactor = 1-MathHelper.SmoothStep(0,1,MathHelper.Clamp(domainClosing/Math.Max(.001f,cfg.PencilCloseForkEnd),0,1));
        float lengthFactor = MathHelper.Lerp(1f,cfg.PencilCloseMinLengthScale,MathHelper.SmoothStep(0,1,
            MathHelper.Clamp((domainClosing-cfg.PencilCloseLengthStart)/Math.Max(.001f,1-cfg.PencilCloseLengthStart),0,1)));
        reach = Math.Max(1f,reach*lengthFactor);
        for (int x=0;x<width;x++)
        {
            float dx=x+.5f-scar.X;
            float t=Math.Abs(dx)/reach;
            if (t>=1) { edgeSamples[x]=forkSamples[x]=default; continue; }
            float taper=1-t;
            float aperture=Math.Min(spread+localWidth,reach*TheLastWitness.Settings.RiftOpeningRatio)*widthFactor;
            float bend=Fold(dx/(reach*.72f)+.17f)*.16f+Fold(dx/(reach*.31f))*.055f;
            float center=scar.Y+slope*dx+aperture*taper*bend;
            // The mask is static: only the drawings on top switch frames.
            float grain=(Fold(dx/(47*scale))*2+Fold(dx/(19*scale)))*cfg.PencilContourGrainScale;
            float thickness=aperture*taper*(1+.18f*Fold(dx/(reach*.59f)+.23f));
            grain *= Math.Min(1f,thickness/4f);
            float top=center-thickness*(.91f+.10f*Fold(dx/(reach*.33f)))+grain*taper;
            float bottom=center+thickness*(.89f+.13f*Fold(dx/(reach*.46f)))-grain*taper;
            // A real one-pixel seam survives after the aperture has closed.
            if (domainClosing>0 && bottom-top<cfg.PencilMaskSeamWidthPx)
            {
                top=center-cfg.PencilMaskSeamWidthPx*.5f;
                bottom=center+cfg.PencilMaskSeamWidthPx*.5f;
            }
            edgeSamples[x]=PackSpan(top,bottom);

            float side=dx>0 ? -1 : 1;
            float start=dx>0 ? .19f : .31f;
            float u=(t-start)/(dx>0 ? .55f : .57f);
            if (u<=0 || u>=1 || forkFactor<=0) { forkSamples[x]=default; continue; }
            float lip=side<0 ? top : bottom;
            float gap=aperture*u*(.48f+.18f*Fold(1.7f*u))*forkFactor;
            float inner=lip+side*gap;
            float outer=inner+side*aperture*.17f*Math.Min(1,u*7)*(1-u)*forkFactor;
            forkSamples[x]=PackSpan(Math.Min(inner,outer),Math.Max(inner,outer));
        }
        edgeProfile.SetData(edgeSamples);
    }

    private static Color PackSpan(float top,float bottom)
    {
        int hi=Math.Clamp((int)MathF.Round(top+32768),0,65535);
        int lo=Math.Clamp((int)MathF.Round(bottom+32768),0,65535);
        return new Color((byte)(hi>>8),(byte)hi,(byte)(lo>>8),(byte)lo);
    }

    private void Composite()
    {
        var state = State;
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        scar = Vector2.Transform(riftAnchor - Main.screenPosition,matrix);
        Vector2 tangent = Vector2.TransformNormal(new Vector2(1, -.32f), matrix);
        slope = tangent.Y / tangent.X;
        spread = strength * strength * height * .11f * (PreviewScene ? 1f : domainOpening);
        localWidth = strength * height * (.026f + .19f * domainOpening);
        for (int i = 0; i < segments.Length; i++)
        {
            var tear = state.Tears[i];
            Vector2 from = Vector2.Transform(tear.Start - Main.screenPosition, matrix);
            Vector2 to = Vector2.Transform(tear.End - Main.screenPosition, matrix);
            segments[i] = new Vector4(from, to.X - from.X, to.Y - from.Y);
            openings[i] = tear.Age >= tear.Life ? 0 : strength * (tear.Life > 60 ? 33f : 18f)
                * MathHelper.SmoothStep(0, 1, Math.Min(1, (tear.Age + 1) / 7f))
                * MathHelper.SmoothStep(0, 1, Math.Min(1, (tear.Life - tear.Age) / 20f));
        }
        RestoreDestination();
        // Шейдер выбирает между изображением мира и рисунком по общей маске разрывов.
        var parameters = composite.Parameters;
        bool painted = state.ShowPaintedWorld && !PreviewScene;
        if (painted)
        {
            // The late world layers now form an isolated coverage mask for FinalPainted.
            Main.graphics.GraphicsDevice.Clear(Color.Transparent);
            return;
        }
        composite.CurrentTechnique = composite.Techniques["Witness"];
        float localRadius = !PreviewScene && !painted ? TheLastWitness.Settings.RiftVisualReach*matrix.M11 : 0;
        if (localRadius>0)
        {
            UpdateEdgeProfile(localRadius);
            parameters["PencilPath"].SetValue(edgeProfile);
        }
        parameters["LocalRadius"].SetValue(localRadius);
        parameters["Clock"].SetValue((float)(Main.GameUpdateCount % 216000) / 60f);
        parameters["Deformation"].SetValue(ModContent.GetInstance<WitnessVisualSettings>().Deform ? 1f : 0f);
        parameters["ScreenSize"].SetValue(new Vector2(width,height));
        parameters["Strength"].SetValue(painted ? state.HallucinationProgress : strength);
        if (!painted)
        {
        parameters["PencilMargin"].SetValue(WitnessArt.Get("combat/pencil_margin"));
        parameters["Nightmare"].SetValue(scene);

        parameters["GazeShade"].SetValue(gazeShade);

        parameters["Segments"].SetValue(segments);
        parameters["Openings"].SetValue(new Vector4(openings[0], openings[1], openings[2], openings[3]));
        parameters["Scar"].SetValue(scar);
        parameters["Slope"].SetValue(slope);
        parameters["Spread"].SetValue(spread);
        parameters["LocalWidth"].SetValue(localWidth);


        parameters["DebugMask"].SetValue(PreviewMask ? 1f : 0f);
        }
        if (localRadius>0 && !PreviewScene && strength >= .004f && domainOpening > 0)
        {
            // Like the ultimate, isolate all late entities on a transparent target.
            // The untouched environment stays in its own render target. In EndCapture
            // restore the colored world outside the rift, then mask FinalPainted.
            localInk = true;
            Main.graphics.GraphicsDevice.Clear(Color.Transparent);
            return;
        }
        if (localRadius>0)
        {
            // The original world has already been captured. Restore it and reveal the drawing
            // only between the two curves. Use exactly these spans again for late-drawn entities.
            Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp,
                DepthStencilState.None,RasterizerState.CullNone);
            Main.spriteBatch.Draw(environment,Vector2.Zero,Color.White);
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
                DepthStencilState.None,RasterizerState.CullNone);
            DrawInkSpans(scene,0,0,edgeSamples);
            DrawInkSpans(scene,0,0,forkSamples);
            DrawContours(matrix,localRadius);
            DrawLead(edgeSamples);
            DrawLead(forkSamples);
            Main.spriteBatch.End();
            return;
        }
        Main.spriteBatch.Begin(SpriteSortMode.Immediate,BlendState.Opaque,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone,composite);
        Main.spriteBatch.Draw(environment,new Rectangle(0,0,width,height),Color.White);
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,DepthStencilState.None,RasterizerState.CullNone);
        DrawContours(matrix,localRadius);
        Main.spriteBatch.End();
    }

    private void DrawInkSpans(Texture2D source,int padX,int padY,Color[] path)
    {
        for(int x=0;x<width;x++)
        {
            var c=path[x];
            int top=Math.Max(0,(c.R<<8)+c.G-32768);
            int bottom=Math.Min(height,(c.B<<8)+c.A-32768);
            if(bottom<=top) continue;
            var span=new Rectangle(x+padX,top+padY,1,bottom-top);
            Main.spriteBatch.Draw(source,span,span,Color.White);
        }
    }

    private void DrawLead(Color[] path)
    {
        var cfg = TheLastWitness.Settings;
        int frame = (int)((Main.GameUpdateCount / (uint)Math.Max(1,cfg.PencilFrameTicks))
            % (uint)Math.Max(1,cfg.PencilFrameCount));
        int anchor = (int)MathF.Round(scar.X);
        int step = Math.Max(1,cfg.PencilContourStepPx);
        int spacing = Math.Max(1,cfg.PencilClusterSpacingPx);
        float close = 1-MathHelper.SmoothStep(0,1,MathHelper.Clamp(
            domainClosing/Math.Max(.001f,cfg.PencilHatchCloseEnd),0,1));

        float Ink(int column,int salt)
        {
            uint n = unchecked((uint)((column-anchor)*374761393+frame*668265263
                +salt*1274126177+sceneId*1442695041));
            n = unchecked((n^(n>>13))*1274126177u);
            return (n^(n>>16))/4294967295f;
        }
        float Top(int x) => (path[x].R<<8)+path[x].G-32768;
        float Bottom(int x) => (path[x].B<<8)+path[x].A-32768;
        bool OnEdge(int x) => Bottom(x)>Top(x);
        bool Seam(int x) => domainClosing>0 && Bottom(x)-Top(x)<=cfg.PencilSeamThresholdPx;
        float Y(int x,int side) => Seam(x) ? (Top(x)+Bottom(x))*.5f : side<0 ? Top(x) : Bottom(x);
        void Line(Vector2 from,Vector2 to,float widthPx,float opacity,bool dark=false) =>
            global::helluvia01.Content.Particles.EffectDrawing.DrawWitnessPencilLine(
                from,to,widthPx,opacity*strength,dark);

        // The pencil drawing IS the border. Every stroke follows the sampled lip;
        // there are no detached hatch marks and no static white outline underneath.
        int run=0;
        while (run<width)
        {
            while (run<width && !OnEdge(run)) run++;
            if (run>=width) break;
            int last=run;
            while (last+1<width && OnEdge(last+1)) last++;

            // Dark backing preserves contrast; the visible white line is redrawn.
            for (int x=run;x<last;)
            {
                int end=Math.Min(last,x+step);
                for (int side=-1;side<=1;side+=2)
                {
                    if (side>0 && Seam(x) && Seam(end)) continue;
                    Vector2 a=new(x,Y(x,side)), b=new(end,Y(end,side));
                    Line(a,b,cfg.PencilUnderlayThicknessPx,cfg.PencilUnderlayOpacity,true);
                    if (!cfg.EnablePencilHatching || (Seam(x) && Seam(end)))
                        Line(a,b,Seam(x) && Seam(end) ? cfg.PencilSeamWidthPx : cfg.PencilContourWidthPx,
                            cfg.PencilContourOpacity);
                }
                x=end;
            }
            if (cfg.EnablePencilHatching)
            {
                int first=run+((anchor-run)%spacing+spacing)%spacing-spacing;
                int passes=Math.Max(1,cfg.PencilStrokesPerCluster);
                for (int side=-1;side<=1;side+=2)
                for (int pass=0;pass<passes;pass++)
                for (int x=first;x<last;x+=spacing)
                {
                    int salt=pass*31+(side<0 ? 17 : 503)+(ReferenceEquals(path,forkSamples) ? 1021 : 0);
                    bool main=pass==0;
                    if (!main && (close<=0 || Ink(x,salt)<cfg.PencilStrokeSkipChance)) continue;
                    int jitter=Math.Clamp((int)MathF.Round(cfg.PencilStartJitterPx),0,(spacing-1)/2);
                    int StartAt(int column) => column+(int)MathF.Round((Ink(column,salt+1)*2-1)*jitter);
                    int start=StartAt(x);
                    int len=Math.Max(1,(int)MathF.Round(MathHelper.Lerp(
                        cfg.PencilStrokeLengthMinPx,cfg.PencilStrokeLengthMaxPx,Ink(x,salt+2))));
                    if (main)
                    {
                        // Join neighbouring strokes, but avoid long stacked white cores.
                        int distance=Math.Max(1,StartAt(x+spacing)-start);
                        len=Math.Clamp(len,distance,distance+Math.Max(0,cfg.PencilMainOverlapPx));
                        if (x+spacing>=last) len=Math.Max(len,last-start);
                    }
                    int finish=Math.Min(last,start+len);
                    int begin=Math.Max(run,start);
                    if (finish<=begin) continue;
                    float thickness=MathHelper.Lerp(cfg.PencilStrokeThicknessMinPx,
                        cfg.PencilStrokeThicknessMaxPx,Ink(x,salt+3));
                    float opacity=MathHelper.Lerp(cfg.PencilStrokeOpacityMin,
                        cfg.PencilStrokeOpacityMax,Ink(x,salt+4));
                    if (main) opacity*=cfg.PencilMainOpacityScale;
                    else opacity*=cfg.PencilRetraceOpacityScale*close;
                    // Alternate the retracing lanes inside/outside the same lip.
                    // Never let all the graphite lines collapse onto the central one.
                    float lane = (pass%2==1 ? side : -side);
                    float offset=main ? 0f : lane*cfg.PencilRetraceOffsetPx*close*MathHelper.Lerp(
                        MathHelper.Clamp(cfg.PencilRetraceMinOffsetScale,0,1),1,Ink(x,salt+5));
                    float taper=Math.Clamp(cfg.PencilTaperFraction,.001f,.49f);
                    for (int at=begin;at<finish;)
                    {
                        int end=Math.Min(finish,at+step);
                        if (!(Seam(at) && Seam(end)))
                        {
                            // Follow the actual lip at every sample, not the chord between
                            // the endpoints of the complete stroke. Retracing stays parallel to the lip.
                            Vector2 a=new(at,Y(at,side)), b=new(end,Y(end,side));
                            Vector2 delta=b-a;
                            Vector2 normal=new Vector2(-delta.Y,delta.X).SafeNormalize(Vector2.UnitY);
                            float t=((at+end)*.5f-start)/len;
                            float pressure=MathHelper.SmoothStep(0,1,MathHelper.Clamp(
                                Math.Min(t,1-t)/taper,0,1));
                            float gap=Math.Min(Bottom(at)-Top(at),Bottom(end)-Top(end));
                            float retrace=MathHelper.Clamp((gap-cfg.PencilSeamThresholdPx)
                                /Math.Max(.001f,cfg.PencilHatchFadeWidthPx),0,1);
                            if (main || retrace>0)
                            {
                                Vector2 shift=normal*offset*retrace;
                                float w=thickness*MathHelper.Lerp(cfg.PencilTipThicknessScale,1,pressure);
                                float alpha=opacity*MathHelper.Lerp(cfg.PencilTipOpacityScale,1,pressure);
                                Line(a+shift,b+shift,w,alpha*(main ? 1f : retrace));
                            }
                        }
                        at=end;
                    }
                }
            }
            run=last+1;
        }
    }

    private static void CopyFrame(RenderTarget2D from, RenderTarget2D destinationTarget)
    {
        Main.graphics.GraphicsDevice.SetRenderTarget(destinationTarget);
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone);
        Main.spriteBatch.Draw(from,Vector2.Zero,Color.White);
        Main.spriteBatch.End();
    }

    private void DrawLocalInk(RenderTarget2D source,RenderTarget2D scratch)
    {
        var device=Main.graphics.GraphicsDevice;
        int padX=(source.Width-width)/2, padY=(source.Height-height)/2;
        device.SetRenderTarget(scratch);
        device.Clear(Color.Black);
        // Restore the ordinary world, including normal entities and additive particles.
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone);
        Main.spriteBatch.Draw(environment,new Vector2(padX,padY),Color.White);
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone);
        Main.spriteBatch.Draw(source,Vector2.Zero,Color.White);
        Main.spriteBatch.End();

        // Reuse the already compiled outline shader. The source now contains only
        // the late world layers, just as it does in the full-screen painted world.
        composite.CurrentTechnique=composite.Techniques["FinalPainted"];
        var p=composite.Parameters;
        p["ScreenSize"].SetValue(new Vector2(source.Width,source.Height));
        p["SceneSize"].SetValue(new Vector2(width,height));
        p["Nightmare"].SetValue(scene);
        p["Clock"].SetValue((Main.GameUpdateCount%216000)/60f);
        // The local rift must remain attached to its pencil mask, not glitch the screen.
        p["Deformation"].SetValue(0f);
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone,composite);
        DrawInkSpans(source,padX,padY,edgeSamples);
        DrawInkSpans(source,padX,padY,forkSamples);
        Main.spriteBatch.End();
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
            DepthStencilState.None,RasterizerState.CullNone,null,Matrix.CreateTranslation(padX,padY,0));
        DrawLead(edgeSamples);
        DrawLead(forkSamples);
        Main.spriteBatch.End();
    }

    // Run after entities and particles have drawn. Both passes use the same signed edge distance.
    private void InkWorld(On_FilterManager.orig_EndCapture orig, FilterManager manager,
        RenderTarget2D final, RenderTarget2D source, RenderTarget2D scratch, Color clear)
    {
        if (localInk && !PreviewScene && !Main.gameMenu && source != null && scratch != null && composite != null)
        {
            DrawLocalInk(source,scratch);
            DrawPaintedOverlay(source.Width,source.Height);
            orig(manager,final,scratch,source,clear);
            return;
        }
        if (strength > 0 && !PreviewScene && !Main.gameMenu && source != null && scratch != null && composite != null)
        {
            composite.CurrentTechnique = composite.Techniques[State.ShowPaintedWorld ? "FinalPainted" : "FinalInk"];
            var p = composite.Parameters;
            p["ScreenSize"].SetValue(new Vector2(source.Width,source.Height));
            p["Scar"].SetValue(scar + new Vector2(source.Width-width,source.Height-height)*.5f);
            p["Slope"].SetValue(slope);
            p["Spread"].SetValue(spread);
            p["LocalWidth"].SetValue(localWidth);
            p["LocalRadius"].SetValue(State.ShowPaintedWorld ? -1f :
                TheLastWitness.Settings.RiftVisualReach*Main.GameViewMatrix.TransformationMatrix.M11);
            if (State.ShowPaintedWorld)
            {
                p["Nightmare"].SetValue(scene);
                p["SceneSize"].SetValue(new Vector2(width,height));
                p["Clock"].SetValue((Main.GameUpdateCount%216000)/60f);
                p["Deformation"].SetValue(ModContent.GetInstance<WitnessVisualSettings>().Deform ? 1f : 0f);
            }
            var device=Main.graphics.GraphicsDevice;
            var cfg=TheLastWitness.Settings;
            bool freeze=State.ShowPaintedWorld && State.EntryRiftCenter == null && ModContent.GetInstance<WitnessVisualSettings>().Deform &&
                Main.GameUpdateCount%(uint)cfg.GlitchPeriodTicks < (uint)cfg.GlitchHoldTicks;
            if (freeze && (heldFrame==null || heldFrame.IsDisposed || heldFrame.Width!=source.Width ||
                heldFrame.Height!=source.Height || heldFrame.GraphicsDevice!=device))
            {
                heldFrame?.Dispose();
                heldFrame=new RenderTarget2D(device,source.Width,source.Height);
                holdingFrame=false;
            }
            if (freeze && holdingFrame)
            {
                CopyFrame(heldFrame,scratch);
                orig(manager,final,scratch,source,clear);
                return;
            }
            holdingFrame=freeze;
            device.SetRenderTarget(freeze ? heldFrame : scratch);
            if (!State.ShowPaintedWorld)
            {
                Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp,
                    DepthStencilState.None,RasterizerState.CullNone);
                Main.spriteBatch.Draw(source,Vector2.Zero,Color.White);
                Main.spriteBatch.End();
            }
            // Geometry provides the mask. The pixel shader only converts sampled world color to gray.
            p["LocalRadius"].SetValue(-1f);
            Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.Opaque,SamplerState.PointClamp,
                DepthStencilState.None,RasterizerState.CullNone,composite);
            if (State.ShowPaintedWorld) Main.spriteBatch.Draw(source,Vector2.Zero,Color.White);
            else
            {
                int padX=(source.Width-width)/2, padY=(source.Height-height)/2;
                DrawInkSpans(source,padX,padY,edgeSamples);
                DrawInkSpans(source,padX,padY,forkSamples);
            }
            Main.spriteBatch.End();
            DrawPaintedOverlay(source.Width,source.Height);
            if (freeze)
            {
                CopyFrame(heldFrame,scratch);
            }
            orig(manager,final,scratch,source,clear);
            return;
        }
        // The defensive rift may already have expired when the player leaves the drawing.
        if (!Main.gameMenu && !Main.mapFullscreen && !State.IsInPaintedWorld && State.Transition > 0 &&
            source != null && scratch != null && ModContent.GetInstance<WitnessVisualSettings>().Intensity > 0)
        {
            CopyFrame(source,scratch);
            DrawPaintedOverlay(source.Width,source.Height);
            orig(manager,final,scratch,source,clear);
            return;
        }
        orig(manager,final,source,scratch,clear);
    }

    private void DrawPaintedOverlay(int targetWidth,int targetHeight)
    {
        if (Main.gameMenu || Main.mapFullscreen || (!State.IsInPaintedWorld && State.Transition == 0)) return;
        float intensity = ModContent.GetInstance<WitnessVisualSettings>().Intensity/100f;
        if (intensity <= 0) return;
        Main.spriteBatch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.LinearClamp,
            DepthStencilState.None,RasterizerState.CullNone);
        try
        {
            var cfg = TheLastWitness.Settings;
            if (!State.IsInPaintedWorld)
            {
                var matrix = Main.GameViewMatrix.TransformationMatrix;
                var center = Vector2.Transform(Main.LocalPlayer.Center-Main.screenPosition,matrix)
                    + new Vector2(targetWidth-Main.screenWidth,targetHeight-Main.screenHeight)*.5f;
                global::helluvia01.Content.Particles.EffectDrawing.DrawWitnessExitFlash(center,matrix.M11,
                    State.Transition/(float)cfg.RiftExitFlashTicks,intensity,cfg);
                return;
            }
            if (State.EntryRiftCenter is Vector2 origin)
            {
                var matrix = Main.GameViewMatrix.TransformationMatrix;
                var center = Vector2.Transform(origin-Main.screenPosition, matrix);
                center = Vector2.Clamp(center, new Vector2(width,height)*.08f, new Vector2(width,height)*.92f)
                    + new Vector2(targetWidth-width,targetHeight-height)*.5f;
                global::helluvia01.Content.Particles.EffectDrawing.DrawWitnessEntryBurst(center, matrix.M11,
                    State.PaintedTicks, intensity, cfg);
            }
            if (!State.ShowPaintedWorld && State.EntryRiftCenter.HasValue) return;
            global::helluvia01.Content.Particles.EffectDrawing.DrawWitnessEdges(targetWidth,targetHeight,
                State.PaintedTicks,State.Transition,State.HallucinationProgress,intensity,cfg);
        }
        finally { Main.spriteBatch.End(); }
    }
    private static bool Solid(int x,int y)
    {
        Tile t = Main.tile[x,y];
        return t.HasUnactuatedTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }
    private void DrawContours(Matrix matrix,float localRadius,bool fullCanvas=false)
    {
        // Обратная матрица камеры переводит края экрана в координаты видимых тайлов.
        Matrix inverse = Matrix.Invert(matrix);
        Vector2 a = Vector2.Transform(Vector2.Zero,inverse)+Main.screenPosition;
        Vector2 b = Vector2.Transform(new Vector2(width,height),inverse)+Main.screenPosition;
        for (int x=Math.Max(1,(int)Math.Min(a.X,b.X)/16-1);x<=Math.Min(Main.maxTilesX-2,(int)Math.Max(a.X,b.X)/16+1);x++)
        for (int y=Math.Max(1,(int)Math.Min(a.Y,b.Y)/16-1);y<=Math.Min(Main.maxTilesY-2,(int)Math.Max(a.Y,b.Y)/16+1);y++)
        {
            Tile t = Main.tile[x,y];
            if (!t.HasUnactuatedTile || (!Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])) continue;
            bool platform = Main.tileSolidTop[t.TileType];
            if (platform && t.TileFrameY != 0) continue;
            Vector2 p = new Vector2(x*16,y*16)-Main.screenPosition;
            void Edge(int x1,int y1,int x2,int y2)
            {
                Vector2 from = Vector2.Transform(p+new Vector2(x1,y1),matrix);
                Vector2 to = Vector2.Transform(p+new Vector2(x2,y2),matrix);
                Vector2 mid = (from+to)/2;
                if (localRadius>0)
                {
                    Color sample = edgeSamples[Math.Clamp((int)mid.X,0,width-1)];
                    float upper = (sample.R<<8)+sample.G-32768;
                    float lower = (sample.B<<8)+sample.A-32768;
                    float margin = Vector2.Distance(from,to)*.5f+2;
                    if (mid.Y-margin<upper || mid.Y+margin>lower) return;
                }
                else if (!fullCanvas && !State.ShowPaintedWorld)
                {
                    Bounds(mid.X,out float low,out float high);
                    if ((mid.Y<low || mid.Y>high) && !InsideLocalTear(mid)) return;
                }
                Vector2 delta = to-from;
                Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,from,new Rectangle(0,0,1,1),Color.White,
                    delta.ToRotation(),Vector2.Zero,new Vector2(delta.Length(),1.2f),SpriteEffects.None,0);
            }
            int top = t.IsHalfBlock ? 8 : 0;
            if (t.TopSlope && t.LeftSlope || t.BottomSlope && t.RightSlope) Edge(0,16,16,0);
            else if (t.TopSlope || t.BottomSlope) Edge(0,0,16,16);
            if (platform || !t.TopSlope && (top>0 || !Solid(x,y-1))) Edge(0,top,16,top);
            if (platform) continue;
            if (!t.BottomSlope && !Solid(x,y+1)) Edge(0,16,16,16);
            if (!Solid(x-1,y) && !t.LeftSlope) Edge(0,top,0,16);
            if (!Solid(x+1,y) && !t.RightSlope) Edge(16,top,16,16);
        }
    }
}


