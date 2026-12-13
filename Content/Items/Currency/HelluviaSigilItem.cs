#nullable enable
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Currency;

public sealed class HelluviaSigilItem : ModItem
{
    public const int FrameCount = 8;
    public const int TicksPerFrame = 6;

    // Указываем путь к текстуре в папке Assets (без расширения .png)
    public override string Texture => "helluvia01/Content/Assets/Items/Currency/HelluviaSigilItem";

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 25;

        // Вертикальная покадровая анимация из 8 кадров (работает и в инвентаре, и в мире)
        Main.RegisterItemAnimation(Type, new DrawAnimationVertical(TicksPerFrame, FrameCount));
        ItemID.Sets.AnimatesAsSoul[Type] = true;
        ItemID.Sets.ItemNoGravity[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = 28;
        Item.height = 28;
        Item.maxStack = 9999;
        Item.value = Item.sellPrice(gold: 1);
        Item.rare = ItemRarityID.Red;
    }

    public override void PostUpdate()
    {
        int frame = GetCurrentFrame();
        float flare = frame is 3 or 4 ? 1.25f : 0.85f;
        Lighting.AddLight(Item.Center, new Vector3(0.88f, 0.16f, 0.24f) * flare);
    }

    public override void PostDrawInWorld(SpriteBatch spriteBatch, Color lightColor, Color alphaColor, float rotation, float scale, int whoAmI)
    {
        Texture2D tex = TextureAssets.Item[Type].Value;
        Rectangle frameRect = GetCurrentFrameRect(tex);
        Vector2 origin = frameRect.Size() * 0.5f;
        Vector2 drawPos = Item.Center - Main.screenPosition;

        int frame = GetCurrentFrame();
        float flareBoost = frame is 3 or 4 ? 1.0f : 0.45f;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        spriteBatch.Draw(
            bloom,
            drawPos,
            null,
            EffectDrawing.Emission(new Color(235, 32, 58), 0.42f * flareBoost),
            0f,
            bloom.Size() * 0.5f,
            (frameRect.Width * 1.55f * scale) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        spriteBatch.Draw(
            tex,
            drawPos,
            frameRect,
            EffectDrawing.Emission(new Color(255, 195, 110), 0.45f * flareBoost),
            rotation,
            origin,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        int currentFrame = GetCurrentFrame();
        if (currentFrame is not (2 or 3 or 4))
            return;

        Texture2D tex = TextureAssets.Item[Type].Value;
        float glow = currentFrame == 3 ? 0.55f : 0.30f;

        spriteBatch.Draw(
            tex,
            position,
            frame,
            EffectDrawing.Emission(new Color(255, 180, 95), glow),
            0f,
            origin,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    public static int GetCurrentFrame() =>
        (int)((Main.GameUpdateCount / (uint)TicksPerFrame) % (uint)FrameCount);

    public static Rectangle GetCurrentFrameRect(Texture2D tex)
    {
        int frameHeight = tex.Height / FrameCount;
        int frameIndex = GetCurrentFrame();
        return new Rectangle(0, frameIndex * frameHeight, tex.Width, frameHeight);
    }
}