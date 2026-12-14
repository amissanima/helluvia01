#nullable enable
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerWaveController
{
    internal static void SpawnFirstWave(TowerRunState run, TowerFloorLayoutData layout, Player player)
    {
        if (!TowerEnemySpawner.SpawnWave(run, layout, player))
            return;

        run.Floor.Phase = TowerFloorPhase.Combat;
        TowerNetHandler.SyncTowerState();
    }

    internal static void Update(TowerRunState run, TowerFloorLayoutData layout, Player player)
    {
        TowerFloorState floor = run.Floor;
        if (floor.Phase == TowerFloorPhase.Preparing)
            return;
        floor.Enemies.Refresh();
        if (floor.Enemies.Count > 0)
            return;

        var profile = floor.Profile;
        if (floor.Wave < profile.WaveCount)
        {
            floor.Wave++;
            floor.Phase = TowerFloorPhase.Preparing;
            SpawnFirstWave(run, layout, player);
            return;
        }
        if (!floor.BossDefeated && profile.FloorBossNpcType is int bossType)
        {
            if (!TowerEnemySpawner.SpawnBoss(run, layout, bossType, player))
                return;
            floor.Wave = profile.WaveCount + 1;
            floor.Phase = TowerFloorPhase.Boss;
        }
        else
        {
            Clear(floor);
            if (!Main.dedServ)
            {
                Vector2 gateWorld = layout.ExitGateTile.ToWorldCoordinates();
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f }, gateWorld);
                EffectDrawing.SpawnParallaxNeedleWave(gateWorld, 32, 10f, 22f, new Color(115, 235, 255), Color.White);
            }
        }

        TowerNetHandler.SyncTowerState();
    }

    internal static void Clear(TowerFloorState floor)
    {
        floor.Phase = TowerFloorPhase.Cleared;
        TowerRunSystem.UpdateGate();
        TowerHazardEngine.Reset();
    }
}
