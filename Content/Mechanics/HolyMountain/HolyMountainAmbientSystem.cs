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
    private const int SanctuaryLightSpacing = 29;
    private const int TempleLightSpacing = 26;
    private const int SecretShaftCenter = 59;
    private const int SecretFloor = 236;
    private const float WarmIntensity = 0.85f;
    private const float CoolIntensity = 0.70f;
    private const float ShaftIntensity = 0.48f;
    private const float BeamOpacity = 0.085f;
    private const float HaloOpacity = 0.12f;
    private const float ViewMargin = 900f;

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
            AddLight(x, floor - 34, Warm, WarmIntensity * 0.28f);
        }

        AddLight(HolyMountainLayout.SanctuaryDaisCenter.X, floor - 9, Warm, 1.05f);
        HolyMountainSanctuaryArt.AddLighting();
        // Dim reflected illumination for reading the silhouette of the
        // extinguished archive fixtures. No candle flames are spawned.
        int gallery = HolyMountainLayout.GalleryY;
        foreach(int x in ArchiveLights)
        {
            AddLight(x,gallery-5,Warm,0.54f);
            AddLight(x,gallery-12,Warm,0.32f);
        }

        for (int x = passage.Left + 8; x < passage.Right; x += 14)
        {
            AddLight(x, floor - 5, Warm, 0.64f);
            AddLight(x, passage.Top + 5, Warm, 0.38f);
        }

        for (int x = temple.Left + 16; x < temple.Right - 8; x += TempleLightSpacing)
        {
            AddLight(x, floor - 9, Cool, CoolIntensity);
            AddLight(x, floor - 25, Cool, CoolIntensity * 0.53f);
            AddLight(x, floor - 44, Cool, CoolIntensity * 0.30f);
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