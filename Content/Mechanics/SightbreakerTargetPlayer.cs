#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет тактическими боевыми мишенями лука Sightbreaker (до 4 штук одновременно на экране):
/// - Появляются во время боя рядом с врагами, СТРОГО с отступом от краёв экрана (150px по X, 120px по Y);
/// - Каждая мишень работает ровно 1 выстрел и мгновенно срабатывает/исчезает при пролёте стрелы;
/// - Предоставляет список всех активных мишеней на экране для ПКМ-залпа и приоритетный поиск боссов для рикошета!
/// </summary>
public sealed class SightbreakerTargetPlayer : ModPlayer
{
    public struct ActiveCombatTarget
    {
        public bool Active;
        public int Id;
        public Vector2 WorldPos;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    public const int MaxTargetSlots = 4;

    private readonly ActiveCombatTarget[] _targets = new ActiveCombatTarget[MaxTargetSlots];
    private int _nextId = 1;
    private int _spawnCooldown;

    private static readonly List<NPC> _combatEnemiesScratch = new(24);

    public ReadOnlySpan<ActiveCombatTarget> Targets => _targets;

    public int ActiveCount
    {
        get
        {
            int c = 0;
            for (int i = 0; i < MaxTargetSlots; i++)
                if (_targets[i].Active) c++;
            return c;
        }
    }

    public int CountTargetsOnScreen()
    {
        if (Main.dedServ)
            return ActiveCount;

        Rectangle screen = new((int)Main.screenPosition.X, (int)Main.screenPosition.Y, Main.screenWidth, Main.screenHeight);
        int c = 0;
        for (int i = 0; i < MaxTargetSlots; i++)
        {
            if (_targets[i].Active && screen.Contains((int)_targets[i].WorldPos.X, (int)_targets[i].WorldPos.Y))
                c++;
        }
        return c;
    }

    public void CollectTargetsOnScreen(List<(int id, Vector2 worldPos)> output)
    {
        output.Clear();
        Rectangle screen = Main.dedServ
            ? new Rectangle((int)Player.Center.X - 960, (int)Player.Center.Y - 540, 1920, 1080)
            : new Rectangle((int)Main.screenPosition.X, (int)Main.screenPosition.Y, Main.screenWidth, Main.screenHeight);

        for (int i = 0; i < MaxTargetSlots; i++)
        {
            if (_targets[i].Active && screen.Contains((int)_targets[i].WorldPos.X, (int)_targets[i].WorldPos.Y))
                output.Add((_targets[i].Id, _targets[i].WorldPos));
        }
    }

    public bool TryGetTargetPositionById(int targetId, out Vector2 worldPos)
    {
        for (int i = 0; i < MaxTargetSlots; i++)
        {
            if (_targets[i].Active && _targets[i].Id == targetId)
            {
                worldPos = _targets[i].WorldPos;
                return true;
            }
        }
        worldPos = Vector2.Zero;
        return false;
    }

    public bool TryConsumeTargetAt(Vector2 arrowWorld, float hitRadiusPx, int preferredTargetId, out Vector2 consumedPos)
    {
        float rSq = hitRadiusPx * hitRadiusPx;
        int matchIdx = -1;

        if (preferredTargetId > 0)
        {
            for (int i = 0; i < MaxTargetSlots; i++)
            {
                if (_targets[i].Active && _targets[i].Id == preferredTargetId
                    && Vector2.DistanceSquared(arrowWorld, _targets[i].WorldPos) <= rSq * 1.45f)
                {
                    matchIdx = i;
                    break;
                }
            }
        }

        if (matchIdx < 0)
        {
            float bestSq = rSq;
            for (int i = 0; i < MaxTargetSlots; i++)
            {
                if (!_targets[i].Active) continue;
                float dSq = Vector2.DistanceSquared(arrowWorld, _targets[i].WorldPos);
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    matchIdx = i;
                }
            }
        }

        if (matchIdx < 0)
        {
            consumedPos = Vector2.Zero;
            return false;
        }

        consumedPos = _targets[matchIdx].WorldPos;
        _targets[matchIdx].Active = false; // Ровно 1 выстрел — мишень мгновенно пропадает!
        return true;
    }

    /// <summary>
    /// Находит ближайшую цель для рикошета со СТРОГИМ ПРИОРИТЕТОМ НА БОССОВ!
    /// </summary>
    public static NPC? FindBossPriorityRicochetTarget(Vector2 originWorld, float maxRangePx, int excludeNpc = -1)
    {
        float maxSq = maxRangePx * maxRangePx;
        NPC? bestBoss = null;
        float bestBossSq = maxSq;
        NPC? bestNormal = null;
        float bestNormalSq = maxSq;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == excludeNpc) continue;
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (NPCID.Sets.CountsAsCritter[npc.type])
                continue;

            float dSq = Vector2.DistanceSquared(originWorld, npc.Center);
            if (dSq > maxSq)
                continue;

            bool isBoss = npc.boss
                || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]
                || (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].boss)
                || npc.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail;

            if (isBoss)
            {
                if (dSq < bestBossSq)
                {
                    bestBossSq = dSq;
                    bestBoss = npc;
                }
            }
            else if (dSq < bestNormalSq)
            {
                bestNormalSq = dSq;
                bestNormal = npc;
            }
        }

        return bestBoss ?? bestNormal;
    }

    public override void UpdateDead() => ClearAll();
    public override void OnEnterWorld() => ClearAll();

    private void ClearAll()
    {
        Array.Clear(_targets, 0, _targets.Length);
        _spawnCooldown = 0;
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        int sbType = ModContent.ItemType<Sightbreaker>();
        if (Player.HeldItem.type != sbType || Player.dead || !Player.active)
        {
            ClearAll();
            return;
        }

        BowWeaponProfile? prof = BowWeaponProfile.For(sbType);
        SightbreakerProfile cfg = prof?.Sightbreaker ?? new SightbreakerProfile();

        Rectangle screenRect = Main.dedServ
            ? new Rectangle((int)Player.Center.X - 960, (int)Player.Center.Y - 540, 1920, 1080)
            : new Rectangle((int)Main.screenPosition.X, (int)Main.screenPosition.Y, Main.screenWidth, Main.screenHeight);

        Rectangle safeInner = new(
            screenRect.X + (int)Math.Min(cfg.ScreenEdgeMarginX, screenRect.Width * 0.30f),
            screenRect.Y + (int)Math.Min(cfg.ScreenEdgeMarginY, screenRect.Height * 0.28f),
            Math.Max(120, screenRect.Width - (int)(Math.Min(cfg.ScreenEdgeMarginX, screenRect.Width * 0.30f) * 2f)),
            Math.Max(100, screenRect.Height - (int)(Math.Min(cfg.ScreenEdgeMarginY, screenRect.Height * 0.28f) * 2f))
        );

        // Обновляем живые мишени; как только мишень вышла за видимые границы экрана (или попала в блок) — сразу убираем и освобождаем слот!
        int aliveCount = 0;
        bool freedOffscreen = false;
        for (int i = 0; i < MaxTargetSlots; i++)
        {
            if (!_targets[i].Active) continue;
            _targets[i].Age++;
            bool outOfScreen = !screenRect.Contains((int)_targets[i].WorldPos.X, (int)_targets[i].WorldPos.Y);
            if (_targets[i].Age >= _targets[i].MaxAge || outOfScreen || !IsClearOfSolidTiles(_targets[i].WorldPos))
            {
                _targets[i].Active = false;
                if (outOfScreen)
                    freedOffscreen = true;
                continue;
            }
            aliveCount++;
        }
        if (freedOffscreen && _spawnCooldown > 14)
            _spawnCooldown = 14;

        // Проверяем, идёт ли бой (есть ли живые враги вблизи/на экране)
        _combatEnemiesScratch.Clear();
        Rectangle combatSearch = screenRect;
        combatSearch.Inflate(160, 140);
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (NPCID.Sets.CountsAsCritter[npc.type])
                continue;
            if (!combatSearch.Intersects(npc.Hitbox))
                continue;
            _combatEnemiesScratch.Add(npc);
        }

        if (_combatEnemiesScratch.Count == 0)
        {
            _spawnCooldown = 18;
            return;
        }

        if (aliveCount >= Math.Min(MaxTargetSlots, cfg.MaxTargetsOnScreen))
            return;

        if (_spawnCooldown > 0)
        {
            _spawnCooldown--;
            return;
        }

        if (TrySpawnOneTargetNearCombat(safeInner, cfg))
            _spawnCooldown = Math.Max(22, cfg.TargetSpawnIntervalTicks);
        else
            _spawnCooldown = 16;
    }

    private bool TrySpawnOneTargetNearCombat(Rectangle safeInner, SightbreakerProfile cfg)
    {
        int freeSlot = -1;
        for (int i = 0; i < MaxTargetSlots; i++)
        {
            if (!_targets[i].Active) { freeSlot = i; break; }
        }
        if (freeSlot < 0 || _combatEnemiesScratch.Count == 0)
            return false;

        // Выбираем врага (приоритет боссам, если есть)
        NPC anchorEnemy = _combatEnemiesScratch[Main.rand.Next(_combatEnemiesScratch.Count)];
        for (int i = 0; i < _combatEnemiesScratch.Count; i++)
        {
            if (_combatEnemiesScratch[i].boss && Main.rand.NextBool(3))
            {
                anchorEnemy = _combatEnemiesScratch[i];
                break;
            }
        }

        const float minSepSq = 115f * 115f;
        for (int attempt = 0; attempt < 26; attempt++)
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            float dist = Main.rand.NextFloat(95f, 255f);
            Vector2 cand = anchorEnemy.Center + ang.ToRotationVector2() * dist;

            // СТРОГИЙ отступ от краёв экрана — никогда не спавнятся с самого края!
            cand.X = Math.Clamp(cand.X, safeInner.Left, safeInner.Right);
            cand.Y = Math.Clamp(cand.Y, safeInner.Top, safeInner.Bottom);

            // Если точка попала в землю/тайл — пробуем поднять чуть выше; если всё равно в тайлах — пропускаем!
            if (!IsClearOfSolidTiles(cand))
            {
                bool cleared = false;
                for (int lift = 1; lift <= 5; lift++)
                {
                    Vector2 lifted = new(cand.X, Math.Clamp(cand.Y - lift * 36f, safeInner.Top, safeInner.Bottom));
                    if (IsClearOfSolidTiles(lifted))
                    {
                        cand = lifted;
                        cleared = true;
                        break;
                    }
                }
                if (!cleared)
                    continue;
            }

            bool tooClose = false;
            for (int j = 0; j < MaxTargetSlots; j++)
            {
                if (_targets[j].Active && Vector2.DistanceSquared(cand, _targets[j].WorldPos) < minSepSq)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose) continue;

            _targets[freeSlot] = new ActiveCombatTarget
            {
                Active = true,
                Id = _nextId++,
                WorldPos = cand,
                Age = 0,
                MaxAge = Math.Max(180, cfg.TargetLifetimeTicks),
                Seed = Main.rand.NextFloat(1f, 999f)
            };

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.45f, Volume = 0.42f }, cand);

            return true;
        }

        return false;
    }

    private static bool IsClearOfSolidTiles(Vector2 worldPos)
    {
        int tx = (int)(worldPos.X / 16f);
        int ty = (int)(worldPos.Y / 16f);
        if (tx < 2 || ty < 2 || tx >= Main.maxTilesX - 2 || ty >= Main.maxTilesY - 2)
            return false;

        // Проверяем 3x3 тайловый карман вокруг точки + точную коллизию 28x28, чтобы метка НИКОГДА не спавнилась в тайлах!
        for (int ox = -1; ox <= 1; ox++)
        {
            for (int oy = -1; oy <= 1; oy++)
            {
                Tile tile = Framing.GetTileSafely(tx + ox, ty + oy);
                if (tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType])
                    return false;
            }
        }

        return !Collision.SolidCollision(worldPos - new Vector2(14f, 14f), 28, 28);
    }
}
