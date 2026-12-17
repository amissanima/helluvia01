using System;
using System.Collections.Generic;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainAmbientSystem : ModSystem
{
    private const int SanctuaryFirstLightOffset = 20;
    private const int SanctuaryLightSpacing = 42;
    private const int TempleLightSpacing = 42;
    private const int SecretShaftCenter = 59;
    private const int SecretFloor = 236;
    private const float WarmIntensity = 0.66f;
    private const float CoolIntensity = 0.52f;
    private const float ShaftIntensity = 0.24f;
    private const float BridgeDeckIntensity = 0.76f;
    private const float BridgeArchIntensity = 0.34f;
    private const float BridgeDepthIntensity = 0.13f;
    private const float BeamOpacity = 0.085f;
    private const float HaloOpacity = 0.12f;
    private const float ViewMargin = 900f;
    private const int DustPerRoom = 100;
    private const float DustOpacity = 0.23f;
    private const float FogOpacity = 0.035f;
    internal static bool AirEffectsEnabled = true;

    private static readonly Vector3 Warm = new(1f, 0.77f, 0.47f);
    private static readonly Vector3 Cool = new(0.76f, 0.85f, 1f);
    private static readonly Color Gold = new(244, 204, 140);
    private static readonly Color Pearl = new(218, 232, 255);
    private static readonly int[] ArchiveLights = {77,94,136,151};

    public override void PostUpdateWorld()
    {
        if (Main.dedServ || !SubworldSystem.IsActive<HolyMountainSubworld>())
            return;

        int floor = HolyMountainLayout.FloorY;
        Rectangle sanctuary = HolyMountainLayout.Sanctuary;
        Rectangle temple = HolyMountainLayout.Work;
        Rectangle passage = HolyMountainLayout.Passage;

        for (int x = sanctuary.Left + SanctuaryFirstLightOffset; x < sanctuary.Right - 8; x += SanctuaryLightSpacing)
        {
            AddLight(x, floor - 7, Warm, WarmIntensity);
            AddLight(x, floor - 21, Warm, WarmIntensity * 0.48f);
            // Leave the ceiling and recesses dark.
        }

        AddLight(HolyMountainLayout.SanctuaryDaisCenter.X, floor - 9, Warm, 1.05f);
        HolyMountainSanctuaryArt.AddLighting();
        HolyMountainRitualArt.AddLighting();
        // Dim reflected illumination for reading the silhouette of the
        // extinguished archive fixtures. No candle flames are spawned.
        int gallery = HolyMountainLayout.GalleryY;
        foreach(int x in ArchiveLights)
        {
            AddLight(x,gallery-5,Warm,0.54f);
            AddLight(x,gallery-12,Warm,0.15f);
        }

        // Light pools on the deck and fades through the arch openings.
        foreach (int x in new[] { passage.Left+9, passage.Left+31, passage.Left+53 })
        {
            AddLight(x, floor - 3, Warm, BridgeDeckIntensity);
            AddLight(x, passage.Top + 5, Warm, 0.30f);
            AddLight(x, floor + 12, Warm, BridgeArchIntensity);
            AddLight(x, floor + 32, Warm, BridgeDepthIntensity);
        }

        for (int x = temple.Left + 16; x < temple.Right - 8; x += TempleLightSpacing)
        {
            AddLight(x, floor - 9, Cool, CoolIntensity);
            AddLight(x, floor - 25, Cool, CoolIntensity * 0.53f);
            // The high vault is lit only near the sacred axis.
        }

        Point anchor = HolyMountainLayout.AzothAnchor;
        AddLight(anchor.X, anchor.Y - 2, Cool, 1.20f);
        AddLight(anchor.X - 10, anchor.Y - 8, Warm, 0.75f);
        AddLight(anchor.X + 10, anchor.Y - 8, Warm, 0.75f);
        AddLight(anchor.X, floor - 51, Cool, 0.70f);

        // Light the descent from the air between the platforms.
        for (int y = floor - 2; y < SecretFloor - 4; y += 8)
            AddLight(SecretShaftCenter, y, Warm, ShaftIntensity);

        for (int x = 83; x <= 137; x += 27)
        {
            AddLight(x, SecretFloor - 7, Warm, 0.78f);
            AddLight(x, SecretFloor - 17, Warm, 0.36f);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || !SubworldSystem.IsActive<HolyMountainSubworld>())
            return;

        int floor = HolyMountainLayout.FloorY;
        Rectangle sanctuary = HolyMountainLayout.Sanctuary;
        Point anchor = HolyMountainLayout.AzothAnchor;
        float time = (float)Main.GlobalTimeWrappedHourly;
        SpriteBatch batch = Main.spriteBatch;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

        for (int x = sanctuary.Left + SanctuaryFirstLightOffset; x < sanctuary.Right - 8; x += SanctuaryLightSpacing)
        {
            Vector2 point = TileCenter(x, floor - 9);
            if (!Visible(point))
                continue;
            DrawBloom(batch, point, Gold, 170f, HaloOpacity);
            DrawShaft(batch, TileCenter(x, floor - 21), Gold, 330f, 52f,
                BeamOpacity * (0.88f + 0.12f * MathF.Sin(time * 0.9f + x)));
        }

        HolyMountainSanctuaryArt.Draw(batch, time);
        HolyMountainRitualArt.Draw(batch, time);
        if (AirEffectsEnabled)
        {
            DrawAir(batch, HolyMountainLayout.Sanctuary, Gold, time, 13);
            DrawAir(batch, HolyMountainLayout.Work, Pearl, time, 37);
            DrawAir(batch, new Rectangle(66, 211, 86, 25), Gold, time, 71);
        }

        Vector2 azoth = TileCenter(anchor.X, anchor.Y);
        if (Visible(azoth))
        {
            DrawBloom(batch, azoth, Pearl, 270f, HaloOpacity * 1.5f);
            DrawShaft(batch, azoth - new Vector2(0f, 230f), Pearl, 510f, 95f, BeamOpacity * 1.25f);
        }

        for (int x = 83; x <= 137; x += 27)
        {
            Vector2 point = TileCenter(x, SecretFloor - 7);
            if (Visible(point))
                DrawBloom(batch, point, Gold, 110f, HaloOpacity);
        }

        batch.End();
    }

    private static float Hash01(int i, int salt)
    {
        unchecked
        {
            uint h = (uint)i * 374761393u ^ (uint)salt * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }
    }

    private static bool AirAt(Vector2 p)
    {
        int x = (int)(p.X / 16f), y = (int)(p.Y / 16f);
        return WorldGen.InWorld(x,y,4) && !Main.tile[x,y].HasTile && Main.tile[x,y].WallType != 0;
    }

    private static void DrawAir(SpriteBatch batch, Rectangle room, Color tint, float time, int salt)
    {
        // World-anchored motes; bounded draw count and no Dust or RNG allocation.
        float left = room.Left * 16f, top = room.Top * 16f;
        float width = room.Width * 16f, height = room.Height * 16f;
        for(int i=0;i<DustPerRoom;i++)
        {
            float phase = Hash01(i,salt) * MathHelper.TwoPi;
            float u = Hash01(i,salt+1) + time * (0.0015f + Hash01(i,salt+2)*0.002f);
            u -= MathF.Floor(u);
            Vector2 p = new(left + u*width, top + Hash01(i,salt+3)*height + MathF.Sin(time*.24f+phase)*14f);
            if(!Visible(p) || !AirAt(p)) continue;
            Color light = Lighting.GetColor((int)(p.X/16f),(int)(p.Y/16f));
            float brightness = Math.Max(light.R,Math.Max(light.G,light.B))/255f;
            float fade = MathF.Sin(u*MathHelper.Pi) * (0.45f + 0.55f*MathF.Pow(MathF.Sin(time*.45f+phase),2f));
            DrawBloom(batch,p,tint,3f+Hash01(i,salt+4)*5f,DustOpacity*brightness*fade);
        }

        // Very faint localized haze inside open bays, rather than a screen-wide
        // layer. Require the entire sampled footprint to be in open space.
        for(int i=0;i<6;i++)
        {
            Vector2 p = new(left+width*(i+1)/7f+MathF.Sin(time*.12f+i+salt)*18f,
                room.Bottom*16f-94f-MathF.Sin(time*.20f+i)*11f);
            if(!Visible(p) || !AirAt(p) || !AirAt(p+new Vector2(-55,-40)) ||
               !AirAt(p+new Vector2(55,-40)) || !AirAt(p+new Vector2(-55,40)) ||
               !AirAt(p+new Vector2(55,40))) continue;
            DrawBloom(batch,p,tint,110f,FogOpacity);
        }
    }

    private static void AddLight(int x, int y, Vector3 rgb, float intensity)
    {
        if (!WorldGen.InWorld(x, y, 4) || Main.tile[x, y].HasTile || !Visible(TileCenter(x, y)))
            return;
        Lighting.AddLight(x, y, rgb.X * intensity, rgb.Y * intensity, rgb.Z * intensity);
    }

    private static Vector2 TileCenter(int x, int y) => new(x * 16f + 8f, y * 16f + 8f);

    private static bool Visible(Vector2 world)
    {
        Vector2 p = world - Main.screenPosition;
        return p.X >= -ViewMargin && p.Y >= -ViewMargin &&
            p.X <= Main.screenWidth + ViewMargin && p.Y <= Main.screenHeight + ViewMargin;
    }

    private static void DrawBloom(SpriteBatch batch, Vector2 world, Color color, float diameter, float opacity)
    {
        Texture2D tex = EffectDrawing.SoftBloomCircle;
        batch.Draw(tex, world - Main.screenPosition, null, EffectDrawing.Emission(color, opacity),
            0f, new Vector2(tex.Width, tex.Height) * 0.5f, diameter / tex.Width, SpriteEffects.None, 0f);
    }

    private static void DrawShaft(SpriteBatch batch, Vector2 world, Color color, float length, float width, float opacity)
    {
        Texture2D tex = EffectDrawing.SoftBeamRibbon;
        batch.Draw(tex, world - Main.screenPosition, null, EffectDrawing.Emission(color, opacity),
            MathHelper.PiOver2, new Vector2(tex.Width, tex.Height) * 0.5f,
            new Vector2(length / tex.Width, width / tex.Height), SpriteEffects.None, 0f);
    }
}

public sealed class HolyMountainSpawnBlocker : GlobalNPC
{
    public override void EditSpawnRate(
        Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (!SubworldSystem.IsActive<HolyMountainSubworld>())
            return;

        spawnRate = int.MaxValue / 4;
        maxSpawns = 0;
    }

    public override void EditSpawnPool(
        IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (!SubworldSystem.IsActive<HolyMountainSubworld>())
            return;

        pool.Clear();
    }
}