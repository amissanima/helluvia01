#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Ammo;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Items;

/// <summary>
/// Базовый класс для под-класса Арбалетов (Crossbows / Arbalests).
/// - CloneNewInstances => true: заряд ПКМ хранится ИНДИВИДУАЛЬНО в каждом экземпляре арбалета!
/// - Списывает болт строго в момент реального выстрела (AllowBoltConsumptionNow).
/// - Рисует чёткую золотую метку готовности заряда прямо на слоте в инвентаре!
/// </summary>
public abstract class CustomCrossbowWeapon : CustomBowWeapon
{
    protected override bool CloneNewInstances => true;

    /// <summary>Индивидуальный сохранённый заряд ПКМ этого конкретного экземпляра арбалета!</summary>
    public bool IsBurstPrecharged { get; set; }

    public override ModItem Clone(Item newEntity)
    {
        var copy = (CustomCrossbowWeapon)base.Clone(newEntity);
        copy.IsBurstPrecharged = IsBurstPrecharged;
        return copy;
    }

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.channel = true;
        Item.noUseGraphic = true;
        Item.UseSound = null;
        Item.useAmmo = Profile.ResolveAmmoType();
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<CrossbowHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2 && player.GetModPlayer<CrossbowPlayer>().RequireRmbReleaseBeforeVolley)
            return false;

        return base.CanUseItem(player);
    }

    public override bool CanConsumeAmmo(Item ammo, Player player)
    {
        if (!player.GetModPlayer<CrossbowPlayer>().AllowBoltConsumptionNow)
            return false;

        return Profile.AmmoSaveChance <= 0 || Main.rand.Next(100) >= Profile.AmmoSaveChance;
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        base.PostDrawInInventory(spriteBatch, position, frame, drawColor, itemColor, origin, scale);
        if (!IsBurstPrecharged)
            return;

        // Золотое свечение-маркер на слоте инвентаря — сразу видно, какие из 3 Arbalest заряжены!
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D star = EffectDrawing.PointedStarRay;
        float pulse = 0.80f + 0.20f * MathF.Sin(Main.GlobalTimeWrappedHourly * 8f);
        Vector2 badgePos = position + new Vector2(10f, -10f);

        spriteBatch.Draw(bloom, badgePos, null, EffectDrawing.Emission(new Color(255, 206, 86), 0.72f * pulse), 0f, bloom.Size() * 0.5f, 18f / bloom.Width, SpriteEffects.None, 0f);
        spriteBatch.Draw(star, badgePos, null, EffectDrawing.Emission(Color.White, 0.96f * pulse), 0f, star.Size() * 0.5f, new Vector2(14f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
        spriteBatch.Draw(star, badgePos, null, EffectDrawing.Emission(new Color(255, 224, 128), 0.92f * pulse), MathHelper.PiOver2, star.Size() * 0.5f, new Vector2(14f / star.Width, 2.4f / star.Height), SpriteEffects.None, 0f);
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
        {
            Vector2 anchor = GetPlayerVisualAnchor(player);
            Vector2 aimDir = (Main.MouseWorld - anchor).SafeNormalize(new Vector2(player.direction, 0f));

            float mode;
            if (player.altFunctionUse == 2)
            {
                // Берём индивидуальный заряд КОНКРЕТНОГО экземпляра (this.IsBurstPrecharged)!
                mode = IsBurstPrecharged ? 2f : 1f;
            }
            else
            {
                mode = 0f;
            }

            Projectile.NewProjectile(
                source,
                anchor,
                aimDir,
                ModContent.ProjectileType<CrossbowHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: mode,
                ai1: 0f,
                ai2: Type
            );
        }

        return false;
    }
}
