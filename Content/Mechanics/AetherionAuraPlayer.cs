#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет баффами области синего плазменного креста лука Aetherion (ПКМ, 10с, КД 60с):
/// Пока игрок находится в области креста:
/// - +20% скорости бега;
/// - +30% доп. максимальной маны;
/// - +25% скорости регенерации маны;
/// - +20% mana efficiency (manaCost *= 0.80f -> ЛКМ стоит 80 маны вместо 100!).
/// </summary>
public sealed class AetherionAuraPlayer : ModPlayer
{
    private int _auraTicks;

    public bool IsInsideAetherCross => _auraTicks > 0;

    public bool IsHoldingAetherion =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Aetherion>();

    public void NotifyInsideCrossAura() => _auraTicks = 3;

    private static AetherionProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Aetherion>())?.Aetherion ?? new AetherionProfile();

    public override void ResetEffects()
    {
        if (_auraTicks > 0)
            _auraTicks--;
    }

    public override void PostUpdateEquips()
    {
        if (_auraTicks <= 0)
            return;

        AetherionProfile cfg = GetConfig();

        // +30% дополнительной максимальной маны!
        Player.statManaMax2 = Math.Max(Player.statManaMax2, (int)MathF.Round(Player.statManaMax2 * (1f + cfg.CrossBonusManaRatio)));

        // +20% mana efficiency!
        Player.manaCost *= 1f - cfg.CrossManaEfficiency;

        // +25% скорости регенерации маны (ускоряем и manaRegen, и откат задержки регена!)
        Player.manaRegenBonus += 25;
        Player.manaRegen = (int)MathF.Round(Player.manaRegen * (1f + cfg.CrossManaRegenBonus));
        if (Player.manaRegenDelay > 1 && Main.GameUpdateCount % 4 == 0)
            Player.manaRegenDelay--;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_auraTicks <= 0)
            return;

        AetherionProfile cfg = GetConfig();
        float bonus = cfg.CrossMoveSpeedBonus; // +20% скорости бега!
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void UpdateDead() => _auraTicks = 0;
    public override void OnEnterWorld() => _auraTicks = 0;
}

/// <summary>
/// В покое лук Aetherion не лежит статичным спрайтом — возле руки игрока парит и дрожит
/// нестабильная сфера чистой энергии, готовая развернуться в процедурный лук при нажатии ЛКМ!
/// </summary>
public sealed class AetherionIdleEnergyLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (drawInfo.shadow != 0f || !p.active || p.dead || p.invis)
            return false;
        if (!p.TryGetModPlayer(out AetherionAuraPlayer aap) || !aap.IsHoldingAetherion)
            return false;
        // Когда лук призван (активен AetherionHoldout) — сам холдаут рисует процедурный лук!
        return p.ownedProjectileCounts[ModContent.ProjectileType<AetherionHoldout>()] <= 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 handWorld = p.MountedCenter + new Vector2(p.direction * 14f, MathF.Sin(time * 7.5f) * 3.5f);
        Vector2 sc = handWorld - Main.screenPosition + Main.rand.NextVector2Circular(1.4f, 1.4f);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D star = EffectDrawing.PointedStarRay;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 16f);

        Color azure = new(42, 168, 255);
        Color cyan = new(118, 244, 255);

        drawInfo.DrawDataCache.Add(new DrawData(bloom, sc, null, EffectDrawing.Emission(azure, 0.56f * pulse), 0f, bloom.Size() * 0.5f, (36f * pulse) / bloom.Width, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(shock, sc, null, EffectDrawing.Emission(cyan, 0.72f * pulse), time * 3.2f, shock.Size() * 0.5f, (22f * pulse) / shock.Width, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(star, sc, null, EffectDrawing.Emission(cyan, 0.94f), time * 1.4f, star.Size() * 0.5f, new Vector2(26f / star.Width, 3.0f / star.Height), SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(star, sc, null, EffectDrawing.Emission(Color.White, 0.96f), time * 1.4f + MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(22f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0));
    }
}
