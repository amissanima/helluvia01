#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

public sealed class TowerGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    internal int Revision { get; set; }
    internal float? HomeY { get; set; }

    private bool IsCurrent => Revision != 0 && Revision == TowerRunSystem.Run.Floor.Revision &&
        TowerRunSystem.IsInTowerSubworld && TowerRunSystem.IsRunActive;

    public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
    {
        bool current = IsCurrent;
        bits.WriteBit(current);
        if (!current)
            return;

        writer.Write(Revision);
        writer.Write(HomeY ?? -1f);
        writer.Write(npc.lifeMax);
        writer.Write(npc.damage);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
    {
        if (!bits.ReadBit())
        {
            Revision = 0;
            HomeY = null;
            return;
        }
        Revision = reader.ReadInt32();
        float home = reader.ReadSingle();
        HomeY = home < 0f ? null : home;
        npc.lifeMax = reader.ReadInt32();
        npc.damage = reader.ReadInt32();
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsCurrent || !TowerRunSystem.IsTrackedTowerEnemy(npc.whoAmI))
            return;

        var floor = TowerRunSystem.Run.Floor;
        if (floor.Phase == TowerFloorPhase.Boss && !HomeY.HasValue)
            floor.BossDefeated = true;

        if ((uint)npc.lastInteraction >= Main.maxPlayers || !Main.player[npc.lastInteraction].active)
            return;

        foreach (string name in TowerRunSystem.ActiveSanctumModifiers)
        {
            if (SanctumRegistry.TryGet(name, out var modifier) && modifier != null)
                modifier.OnEnemyKilled(npc, Main.player[npc.lastInteraction]);
        }
    }

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (TowerRunSystem.IsInTowerSubworld)
            pool.Clear();
    }

    public override bool CheckActive(NPC npc)
    {
        if (IsCurrent)
            return false;

        return base.CheckActive(npc);
    }

    public override void PostAI(NPC npc)
    {
        if (!IsCurrent)
            return;

        TowerFloorLayoutData? layout = TowerRunSystem.ActiveFloorLayout;
        if (layout != null)
        {
            float floorBottomWorldY = (layout.WalkableFloorY + 1) * 16f;
            if (npc.Bottom.Y > floorBottomWorldY)
            {
                npc.Bottom = new Vector2(npc.Center.X, floorBottomWorldY);
                if (npc.velocity.Y > 0f)
                    npc.velocity.Y = -1.5f;
            }
        }

        if (HomeY.HasValue)
        {
            // Add only this tick's displacement, without compounding AI velocity.
            float speed = TowerRunSystem.Run.Floor.Profile.MobSpeedMultiplier;
            Vector2 extra = npc.velocity * (speed - 1f);
            if (!npc.noGravity)
                extra.Y = 0f;
            if (extra != Vector2.Zero)
                npc.position += npc.noTileCollide ? extra :
                    Collision.TileCollision(npc.position, extra, npc.width, npc.height);
        }

        if (!npc.HasValidTarget)
            return;

        Player target = Main.player[npc.target];
        float verticalDist = Math.Abs(target.Center.Y - npc.Center.Y);
        bool isInjured = npc.life < npc.lifeMax;
        bool isFinalCleanup = TowerRunSystem.AliveEnemiesCount <= 6;

        // Если игрок ещё далеко снизу/сверху (больше 880 px), враг патрулирует свой ярус и не сваливается в одну кучу
        if (!isInjured && !isFinalCleanup && verticalDist > 880f && HomeY is float homeY)
        {
            float dyHome = homeY - npc.Center.Y;
            if (npc.noGravity || npc.noTileCollide)
            {
                npc.velocity.Y = MathHelper.Clamp(dyHome * 0.03f, -2.5f, 2.5f);
                npc.velocity.X = MathF.Sin(Main.GlobalTimeWrappedHourly * 2f + npc.whoAmI) * 1.8f;
            }
            return;
        }

        // Когда игрок рядом — помогаем наземным мобам спускаться сквозь платформы за целью
        if (target.Bottom.Y > npc.Bottom.Y + 32f && npc.velocity.Y >= 0f)
        {
            Point bottomTile = npc.Bottom.ToTileCoordinates();
            if (WorldGen.InWorld(bottomTile.X, bottomTile.Y, 4) &&
                Main.tile[bottomTile.X, bottomTile.Y].HasTile &&
                Main.tileSolidTop[Main.tile[bottomTile.X, bottomTile.Y].TileType])
            {
                npc.position.Y += 4f;
            }
        }
    }
}
