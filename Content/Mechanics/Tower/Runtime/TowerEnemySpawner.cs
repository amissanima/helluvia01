#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

internal static class TowerEnemySpawner
{
    internal static bool SpawnWave(TowerRunState run, TowerFloorLayoutData layout, Player focusPlayer)
    {
        TowerFloorState floor = run.Floor;
        TowerFloorProfile profile = floor.Profile;
        int wave = floor.Wave;
        if (profile.EnemyPool.Count == 0)
            return true;
        if (floor.ElapsedTicks < floor.NextSpawnAttempt)
            return false;

        TowerDifficultyProfile diff = run.Difficulty;
        float worldScale = TowerWorldDifficultyScaler.GetWorldMobCountMultiplier();
        float totalMult = profile.MobDensityMultiplier * diff.MobDensityMultiplier * worldScale;

        int rawCount = (int)MathF.Round(profile.BaseMobsPerWave * totalMult);
        if (rawCount <= 0 || profile.MaxConcurrentMobs <= 0)
            return true;
        int effectiveCap = (int)MathF.Ceiling(profile.MaxConcurrentMobs * Math.Max(1f, worldScale));
        int totalToSpawn = Math.Clamp(rawCount, 1, Math.Clamp(effectiveCap, 1, 120));

        // Собираем все допустимые якоря по всей высоте этажа в пределах разрешённой области
        var validAnchors = new List<Point>(layout.SpawnAnchors.Count);
        for (int i = 0; i < layout.SpawnAnchors.Count; i++)
        {
            Point a = layout.SpawnAnchors[i];
            if (a.Y >= layout.MinSpawnTileY && a.Y <= layout.MaxSpawnTileY)
                validAnchors.Add(a);
        }

        // Сортируем якоря по высоте (сверху вниз), чтобы равномерно размазать мобов по всем ярусам башни
        validAnchors.Sort((a, b) => a.Y.CompareTo(b.Y));

        const int strataCount = 12;
        int minY = layout.MinSpawnTileY;
        int maxY = Math.Max(minY + 12, layout.MaxSpawnTileY);
        float stratumHeightTiles = (maxY - minY) / (float)strataCount;
        bool isHorizontalGallery = (maxY - minY) < 42 && validAnchors.Count > 0;

        if (isHorizontalGallery)
            validAnchors.Sort((a, b) => a.X.CompareTo(b.X));

        for (int i = 0; i < totalToSpawn; i++)
        {
            Vector2 spawnWorld;
            if (isHorizontalGallery)
            {
                // Равномерное распределение врагов вдоль всей горизонтальной галереи (в обход стартовой зоны игрока)
                int anchorIdx = (int)((i / (float)Math.Max(1, totalToSpawn)) * validAnchors.Count);
                anchorIdx = Math.Clamp(anchorIdx, 0, validAnchors.Count - 1);
                Point anchor = validAnchors[anchorIdx];
                float jitterX = Main.rand.NextFloat(-48f, 48f);
                spawnWorld = new Vector2(anchor.X * 16f + 8f + jitterX, anchor.Y * 16f);
            }
            else
            {
                int stratumIdx = i % strataCount;
                int bandTopTileY = minY + (int)(stratumIdx * stratumHeightTiles);
                int bandBottomTileY = Math.Min(maxY, minY + (int)((stratumIdx + 1) * stratumHeightTiles));
                spawnWorld = PickStratumSpawnPosition(validAnchors, bandTopTileY, bandBottomTileY, layout);
            }

            TowerEnemyEntry? entry = PickEnemyFromPool(profile.EnemyPool, wave);
            if (entry == null)
                return true;

            var source = new TowerEnemySource(entry, profile, diff);
            int idx = NPC.NewNPC(source, (int)spawnWorld.X, (int)spawnWorld.Y, entry.NpcType);
            if (idx < 0 || idx >= Main.maxNPCs)
                continue;

            NPC npc = Main.npc[idx];

            // Ставим наземных врагов ровно на ближайшую платформу или пол в пределах своей страты
            if (!npc.noGravity && !npc.noTileCollide)
            {
                Point startTile = npc.Bottom.ToTileCoordinates();
                for (int dy = 0; dy <= 10; dy++)
                {
                    int checkY = startTile.Y + dy;
                    if (checkY > layout.WalkableFloorY + 1 || !WorldGen.InWorld(startTile.X, checkY, 4))
                        break;

                    Tile t = Main.tile[startTile.X, checkY];
                    if (t.HasUnactuatedTile && (Main.tileSolid[t.TileType] || Main.tileSolidTop[t.TileType]))
                    {
                        npc.Bottom = new Vector2(npc.Center.X, checkY * 16f);
                        break;
                    }
                }
            }

            npc.velocity = Vector2.Zero;
            npc.lifeMax = (int)(npc.lifeMax * profile.MobHealthMultiplier * diff.MobHealthMultiplier);
            npc.life = npc.lifeMax;
            npc.damage = (int)(npc.damage * profile.MobDamageMultiplier * diff.MobDamageMultiplier);
            npc.timeLeft = 36000;
            npc.target = focusPlayer.whoAmI;
            npc.FaceTarget();

            for (int m = 0; m < run.Modifiers.Count; m++)
            {
                if (SanctumRegistry.TryGet(run.Modifiers[m], out var mod) && mod != null)
                    mod.ModifySpawnedEnemy(npc);
            }

            npc.netUpdate = true;
            floor.Enemies.Track(idx, npc.Center.Y);
        }

        if (floor.Enemies.Count > 0)
            return true;

        floor.NextSpawnAttempt = floor.ElapsedTicks + 30;
        return false;
    }

    private static Vector2 PickStratumSpawnPosition(
        IReadOnlyList<Point> sortedAnchors,
        int bandTopTileY,
        int bandBottomTileY,
        TowerFloorLayoutData layout)
    {
        int firstIdx = -1;
        int countInBand = 0;
        for (int i = 0; i < sortedAnchors.Count; i++)
        {
            int ay = sortedAnchors[i].Y;
            if (ay >= bandTopTileY && ay <= bandBottomTileY)
            {
                if (firstIdx < 0)
                    firstIdx = i;
                countInBand++;
            }
        }

        if (firstIdx >= 0 && countInBand > 0)
        {
            Point chosen = sortedAnchors[firstIdx + Main.rand.Next(countInBand)];
            float jitterX = Main.rand.NextFloat(-64f, 64f);
            Vector2 candidate = new(chosen.X * 16f + 8f + jitterX, chosen.Y * 16f);
            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        int centerTileX = layout.TileBounds.Center.X;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            int tx = centerTileX + Main.rand.Next(-42, 43);
            int ty = Main.rand.Next(bandTopTileY, Math.Max(bandTopTileY + 1, bandBottomTileY + 1));
            Vector2 candidate = new(tx * 16f + 8f, ty * 16f);
            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        return new Vector2(centerTileX * 16f + 8f, ((bandTopTileY + bandBottomTileY) / 2) * 16f);
    }

    private static Vector2 FindElevatedWaveSpawnPos(IReadOnlyList<Point> anchors, Vector2 playerCenter, TowerFloorLayoutData layout)
    {
        float maxAllowedWorldY = layout.MaxSpawnTileY * 16f;
        float minAllowedWorldY = layout.MinSpawnTileY * 16f;

        if (anchors.Count > 0)
        {
            Point a = anchors[Main.rand.Next(anchors.Count)];
            Vector2 candidate = new(a.X * 16f + 8f, Math.Clamp(a.Y * 16f, minAllowedWorldY, maxAllowedWorldY));
            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        for (int attempt = 0; attempt < 28; attempt++)
        {
            float offsetX = Main.rand.NextFloat(-520f, 520f);
            float offsetY = Main.rand.NextFloat(-680f, -190f);
            Vector2 candidate = new(
                playerCenter.X + offsetX,
                Math.Clamp(playerCenter.Y + offsetY, minAllowedWorldY, maxAllowedWorldY)
            );

            Point tile = candidate.ToTileCoordinates();
            if (!layout.TileBounds.Contains(tile))
                continue;

            if (!Collision.SolidCollision(candidate - new Vector2(20f, 44f), 40, 44))
                return candidate;
        }

        return new Vector2(playerCenter.X, Math.Clamp(playerCenter.Y - 240f, minAllowedWorldY, maxAllowedWorldY));
    }

    internal static bool SpawnBoss(TowerRunState run, TowerFloorLayoutData layout, int bossType, Player focusPlayer)
    {
        if (run.Floor.ElapsedTicks < run.Floor.NextSpawnAttempt)
            return false;
        TowerFloorProfile profile = run.Floor.Profile;
        Vector2 spawnWorld = FindElevatedWaveSpawnPos(layout.SpawnAnchors, focusPlayer.Center, layout);
        int idx = NPC.NewNPC(new EntitySource_WorldEvent(), (int)spawnWorld.X, (int)spawnWorld.Y, bossType);
        if (idx < 0 || idx >= Main.maxNPCs)
        {
            run.Floor.NextSpawnAttempt = run.Floor.ElapsedTicks + 30;
            return false;
        }

        NPC boss = Main.npc[idx];
        TowerDifficultyProfile diff = run.Difficulty;
        boss.lifeMax = (int)(boss.lifeMax * profile.BossHealthMultiplier * diff.MobHealthMultiplier);
        boss.life = boss.lifeMax;
        boss.damage = (int)(boss.damage * profile.BossDamageMultiplier * diff.MobDamageMultiplier);
        boss.timeLeft = 36000;
        boss.target = focusPlayer.whoAmI;
        boss.netUpdate = true;
        run.Floor.Enemies.Track(idx);
        run.Floor.BossDefeated = false;
        return true;
    }

    private static TowerEnemyEntry? PickEnemyFromPool(IReadOnlyList<TowerEnemyEntry> pool, int wave)
    {
        float total = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].MinWave <= wave)
                total += Math.Max(0.01f, pool[i].Weight);
        }

        if (total <= 0f)
            return null;

        float roll = Main.rand.NextFloat(0f, total);
        float acc = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].MinWave > wave)
                continue;

            acc += Math.Max(0.01f, pool[i].Weight);
            if (roll <= acc)
                return pool[i];
        }

        return null;
    }
}
