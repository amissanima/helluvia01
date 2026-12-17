using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.HolyMountain;

public sealed class HolyMountainAmbientSystem : ModSystem
{
    public override void PostUpdateWorld()
    {
        if (!SubworldSystem.IsActive<HolyMountainSubworld>())
            return;

        AddWorldLight(HolyMountainLayout.SanctuaryDaisCenter, new Vector3(0.85f, 0.68f, 0.34f));
        AddWorldLight(HolyMountainLayout.AzothAnchor, new Vector3(0.42f, 0.48f, 0.70f));

        // Ритм света в коридоре
        for (int x = HolyMountainLayout.Passage.Left + 8; x < HolyMountainLayout.Passage.Right; x += 14)
        {
            AddWorldLight(new Point(x, HolyMountainLayout.Passage.Top + 5), new Vector3(0.42f, 0.34f, 0.18f));
        }
    }
  private static void AddWorldLight(Point tilePoint, Vector3 rgb)
{
    Lighting.AddLight(tilePoint.X, tilePoint.Y, rgb.X, rgb.Y, rgb.Z);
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