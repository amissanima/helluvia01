#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;

namespace helluvia01.Content.Items.Ammo;

/// <summary>
/// Базовый класс для особых боеприпасов мода helluvia01 (AmmoItemProfile + ICustomTooltipItem + свечение).
/// </summary>
public abstract class CustomAmmoItem : ModItem, ICustomTooltipItem
{
    public abstract AmmoItemProfile Profile { get; }
    TooltipProfile? ICustomTooltipItem.Tooltip => Profile.Tooltip;

    protected virtual int DefaultProjectileType => ProjectileID.WoodenArrowFriendly;
    public override string Texture => Profile.Texture ?? base.Texture;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 99;
    }

    public override void SetDefaults()
    {
        Item.width = Profile.ItemSize.X;
        Item.height = Profile.ItemSize.Y;
        Item.damage = Profile.Damage;
        Item.DamageType = Profile.DamageType ?? DamageClass.Ranged;
        Item.knockBack = Profile.Knockback;
        Item.shootSpeed = Profile.ShootSpeed;
        Item.maxStack = Profile.MaxStack;
        Item.consumable = true;
        Item.rare = Profile.Rarity;
        Item.value = Profile.Value;
        Item.shoot = DefaultProjectileType;
        Item.ammo = Profile.ExclusiveAmmoType ? Type : (Profile.SharedAmmoResolver?.Invoke() ?? Profile.SharedAmmoId);
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        ref float rotation,
        ref float scale,
        int whoAmI)
    {
        Texture2D tex = TextureAssets.Item[Type].Value;
        float worldScale = Profile.WorldScale;
        Vector2 pos = Item.Center - Main.screenPosition;
        Vector2 origin = tex.Size() * 0.5f;

        spriteBatch.Draw(tex, pos, null, Item.GetAlpha(lightColor), rotation, origin, worldScale, SpriteEffects.None, 0f);

        if (!string.IsNullOrEmpty(Profile.GlowTexture) && ModContent.HasAsset(Profile.GlowTexture))
        {
            Texture2D glow = ModContent.Request<Texture2D>(Profile.GlowTexture, AssetRequestMode.ImmediateLoad).Value;
            float pulse = 0.84f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5f);
            spriteBatch.Draw(glow, pos, null, Color.White * pulse, rotation, origin, worldScale, SpriteEffects.None, 0f);
        }

        return false;
    }

    public override void PostDrawInInventory(
        SpriteBatch spriteBatch,
        Vector2 position,
        Rectangle frame,
        Color drawColor,
        Color itemColor,
        Vector2 origin,
        float scale)
    {
        if (string.IsNullOrEmpty(Profile.GlowTexture) || !ModContent.HasAsset(Profile.GlowTexture))
            return;

        Texture2D glow = ModContent.Request<Texture2D>(Profile.GlowTexture, AssetRequestMode.ImmediateLoad).Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float pulse = 0.82f + 0.18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.8f);

        spriteBatch.Draw(
            bloom, position, null,
            EffectDrawing.Emission(Profile.GlowTint, 0.24f * pulse),
            0f, bloom.Size() * 0.5f,
            (32f * scale) / bloom.Width, SpriteEffects.None, 0f
        );
        spriteBatch.Draw(glow, position, frame, Color.White * pulse, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}
