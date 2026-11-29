using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ModLoader;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics;

[Autoload(Side = ModSide.Client)]
public sealed class AbsoluteAtmosphere : ModSystem
{
    private const string FilterKey = "helluvia01:AbsoluteRefraction";
    private float darkness, duck;

    internal static int AgeFor(Player p)
    {
        if (p.ownedProjectileCounts[ModContent.ProjectileType<AbsoluteThrone>()] == 0) return -1;
        foreach (var proj in Main.ActiveProjectiles)
            if (proj.owner == p.whoAmI && proj.ModProjectile is AbsoluteThrone throne) return throne.Age;
        return -1;
    }

    public override void Load()
    {
        Filters.Scene[FilterKey] = new Filter(new ScreenShaderData("FilterCrystalDestructionVortex")
            .UseImage("Images/Misc/noise", 0), EffectPriority.Medium);
        On_Main.UpdateAudio += MixMusic;
    }

    private void MixMusic(On_Main.orig_UpdateAudio orig, Main self)
    {
        float volume = Main.musicVolume;
        try
        {
            Main.musicVolume = volume * (1f - duck);
            orig(self);
        }
        finally { Main.musicVolume = volume; }
    }

    public override void PostUpdateEverything()
    {
        darkness = duck = 0;
        float distortion = 0;
        Vector2 focus = default;
        foreach (var proj in Main.ActiveProjectiles)
        {
            if (proj.ModProjectile is not AbsoluteThrone throne) continue;
            float weight = 1 - AbsoluteArt.Ramp(Vector2.Distance(Main.LocalPlayer.Center, proj.Center), 530, 900);
            float t = throne.Age;
            float envelope = weight * AbsoluteArt.Ramp(t,0,12);
            darkness = Math.Max(darkness, .69f * envelope * (1-AbsoluteArt.Ramp(t,126,216)));
            duck = Math.Max(duck,.94f * envelope * (1-AbsoluteArt.Ramp(t,103,228)));
            float shock = weight * AbsoluteArt.Ramp(t,108,113) * (1-AbsoluteArt.Ramp(t,117,141));
            if (shock > distortion) { distortion = shock; focus = proj.Center - new Vector2(0,74); }
        }
        Filter filter = Filters.Scene[FilterKey];
        if (distortion > .001f)
        {
            if (!filter.IsActive()) Filters.Scene.Activate(FilterKey,focus);
            filter.GetShader().UseTargetPosition(focus).UseIntensity(.15f*distortion).UseProgress(distortion*.28f)
                .UseOpacity(.24f*distortion);
        }
        else if (filter.IsActive()) Filters.Scene.Deactivate(FilterKey);
    }

    public override void PostDrawTiles()
    {
        if (darkness <= 0) return;
        var batch = Main.spriteBatch;
        using var saved = new WorldDrawBindings(Main.instance.GraphicsDevice,true);
        batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend);
        var viewport = Main.instance.GraphicsDevice.Viewport;
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, viewport.Width, viewport.Height),
            new Rectangle(0, 0, 1, 1), new Color(12,9,22)*darkness);
        batch.End();
    }
    public override void OnWorldUnload()
    {
        darkness = duck = 0;
        if (Filters.Scene[FilterKey].IsActive()) Filters.Scene.Deactivate(FilterKey);
    }
    public override void Unload() => On_Main.UpdateAudio -= MixMusic;
}
