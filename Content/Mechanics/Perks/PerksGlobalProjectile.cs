#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class DiabolicalChaosGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private float _appliedScale = 1f;
    private float _lastKnownScale = 1f;
    private int _baseWidth;
    private int _baseHeight;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        Player? owner = GetProfileOwner(projectile);
        if (owner?.GetModPlayer<PerkPlayer>().ActiveDiabolicalProfile is not { } cfg)
            return;

        if (projectile.friendly && !projectile.hostile)
        {
            if (!IsHeldWeaponProjectile(projectile))
                SetScale(projectile, ResolveFriendlyScale(owner, cfg));
            return;
        }

        if (!projectile.hostile)
            return;

        bool isArea = projectile.width >= 36 || projectile.height >= 36 || projectile.velocity.LengthSquared() < 1.5f;
        float baseScale = isArea ? cfg.HostileAreaScaleMultiplier : cfg.HostileRegularProjectileScaleMultiplier;
        SetScale(projectile, 1f + PerkStatPipeline.ResolveDownside(owner, nameof(LucifashsEndlessCarnagePerk),
            isArea ? "HostileAreaSizeDelta" : "HostileProjectileSizeDelta", baseScale - 1f));

        bool isClone = source is EntitySource_Misc { Context: "DiabolicalExtraProj" };
        if (Main.netMode != NetmodeID.MultiplayerClient && cfg.ExtraHostileProjectile && !isClone &&
            projectile.velocity.LengthSquared() >= 2.25f)
        {
            float chance = PerkStatPipeline.ResolveDownside(owner, nameof(LucifashsEndlessCarnagePerk), "ExtraHostileProjectileChance", 1f);
            if (chance <= 0f || (chance < 1f && Main.rand.NextFloat() >= chance))
                return;

            float sign = Main.rand.NextBool() ? 1f : -1f;
            Vector2 velocity = projectile.velocity.RotatedBy(cfg.ExtraProjectileSpreadRadians * sign);
            // NewProjectile dispatches OnSpawn for the clone; the context prevents recursion, not normal scaling.
            Projectile.NewProjectile(new EntitySource_Misc("DiabolicalExtraProj"), projectile.Center, velocity,
                projectile.type, projectile.damage, projectile.knockBack, projectile.owner,
                projectile.ai[0], projectile.ai[1], projectile.ai[2]);
        }
    }

    public override void PostAI(Projectile projectile)
    {
        if (_appliedScale <= 1.01f || !projectile.friendly || projectile.hostile)
            return;

        if (Math.Abs(projectile.scale - 1f) < 0.01f && _lastKnownScale > 1.2f)
            projectile.scale *= _appliedScale;
        _lastKnownScale = projectile.scale;
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter writer)
    {
        bool scaled = _appliedScale != 1f;
        bitWriter.WriteBit(scaled);
        if (scaled)
            writer.Write(_appliedScale);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader reader)
    {
        float scale = bitReader.ReadBit() ? reader.ReadSingle() : 1f;
        if (float.IsFinite(scale) && scale is >= 0.1f and <= 8f)
        {
            // SyncProjectile has already assigned the sender's resized top-left position.
            Vector2 networkPosition = projectile.position;
            SetScale(projectile, scale);
            projectile.position = networkPosition;
        }
    }

    private static bool IsHeldWeaponProjectile(Projectile proj)
    {
        if (proj.owner >= 0 && proj.owner < Main.maxPlayers && Main.player[proj.owner].active)
        {
            if (Main.player[proj.owner].heldProj == proj.whoAmI)
                return true;
        }

        if (proj.aiStyle is ProjAIStyleID.HeldProjectile
            or ProjAIStyleID.Spear
            or ProjAIStyleID.ShortSword
            or ProjAIStyleID.Whip
            or ProjAIStyleID.Yoyo)
        {
            return true;
        }

        // Защита для кастомных прожектайлов взмаха/оружия в руках (которые не ставят player.heldProj)
        if (proj.ModProjectile != null)
        {
            string typeName = proj.ModProjectile.GetType().Name;
            if (typeName.Contains("Swing", StringComparison.OrdinalIgnoreCase)
                || typeName.Contains("Held", StringComparison.OrdinalIgnoreCase)
                || typeName.Contains("Spear", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void SetScale(Projectile projectile, float multiplier)
    {
        multiplier = Math.Clamp(multiplier, 0.1f, 8f);
        if (_appliedScale == multiplier)
            return;

        if (_baseWidth == 0)
        {
            _baseWidth = projectile.width;
            _baseHeight = projectile.height;
        }

        Vector2 center = projectile.Center;
        projectile.scale *= multiplier / _appliedScale;
        int width = multiplier == 1f ? _baseWidth : Math.Max(4, (int)MathF.Round(_baseWidth * multiplier));
        int height = multiplier == 1f ? _baseHeight : Math.Max(4, (int)MathF.Round(_baseHeight * multiplier));
        // The default hit rectangle already uses the resized entity dimensions. Do not scale it again.
        projectile.Resize(width, height);
        projectile.Center = center;
        _appliedScale = multiplier;
        _lastKnownScale = projectile.scale;
    }

    private static Player? GetProfileOwner(Projectile projectile)
    {
        if (projectile.friendly && !projectile.hostile)
            return (uint)projectile.owner < Main.maxPlayers && Main.player[projectile.owner].active ? Main.player[projectile.owner] : null;

        Player? closest = null;
        float bestDistance = float.MaxValue;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.GetModPlayer<PerkPlayer>().ActiveDiabolicalProfile == null)
                continue;

            float distance = Vector2.DistanceSquared(player.Center, projectile.Center);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                closest = player;
            }
        }
        return closest;
    }

    private static float ResolveFriendlyScale(Player owner, DiabolicalChaosProfile cfg) =>
        Math.Clamp(1f + PerkStatPipeline.Resolve(owner, nameof(LucifashsEndlessCarnagePerk), "FriendlyProjectileSizeDelta", cfg.PlayerProjectileScaleMultiplier - 1f), 0.1f, 8f);

    /// <summary>
    /// Возвращает множитель размера дружественного снаряда от активного Diabolical-пакта игрока (1f если не активен).
    /// </summary>
    public static float GetFriendlyScaleMultiplier(Projectile proj)
    {
        if (!proj.friendly || proj.hostile || IsHeldWeaponProjectile(proj))
            return 1f;

        if (proj.owner >= 0 && proj.owner < Main.maxPlayers && Main.player[proj.owner].active
            && Main.player[proj.owner].TryGetModPlayer(out PerkPlayer ownerPp)
            && ownerPp.ActiveDiabolicalProfile is { } cfg)
        {
            return ResolveFriendlyScale(Main.player[proj.owner], cfg);
        }

        return 1f;
    }
}