#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;
using helluvia01.Content.Items;

namespace helluvia01.Content.Mechanics;

public sealed class CustomFireGunHoldPlayer : ModPlayer
{
    public bool IsIdleHolding(out CustomFireGun gun)
    {
        gun = null!;
        if (Player.dead || !Player.active || Player.frozen || Player.stoned || Player.webbed || Player.mount.Active)
            return false;

        if (Player.HeldItem?.ModItem is not CustomFireGun { FireProfile.AlwaysDrawInHand: true } cfg)
            return false;

        // Уступаем место только когда реально работает боевой слой или ванильная анимация предмета
        if (Player.ItemAnimationActive || Player.GetModPlayer<RecoilPlayer>().HasCustomDraw)
            return false;

        gun = cfg;
        return true;
    }

    public override void ModifyDrawInfo(ref PlayerDrawSet drawInfo)
    {
        if (DeadeyePlayer.IsDrawingShadow || drawInfo.shadow != 0f)
            return;

        if (!IsIdleHolding(out CustomFireGun gun))
            return;

        WeaponFireProfile fp = gun.FireProfile;
        int dir = drawInfo.drawPlayer.direction;
        float walkSwing = Math.Abs(drawInfo.drawPlayer.velocity.X) > 0.25f
            ? MathF.Sin(Main.GlobalTimeWrappedHourly * 11f) * 0.08f
            : MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f) * 0.03f;

        float frontArmAngle = (fp.IdleHoldAngle - 0.12f + walkSwing) * dir;
        drawInfo.drawPlayer.SetCompositeArmFront(
            true,
            Player.CompositeArmStretchAmount.ThreeQuarters,
            frontArmAngle - MathHelper.PiOver2 * dir
        );

        if (fp.DualWieldInHand)
        {
            float backArmAngle = (fp.IdleHoldAngle + 0.14f - walkSwing) * dir;
            drawInfo.drawPlayer.SetCompositeArmBack(
                true,
                Player.CompositeArmStretchAmount.ThreeQuarters,
                backArmAngle - MathHelper.PiOver2 * dir
            );
        }
    }
}

/// <summary>
/// Второй ствол в дальней руке (рисуется позади тела персонажа).
/// </summary>
public sealed class CustomFireGunBackIdleLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        !DeadeyePlayer.IsDrawingShadow
        && drawInfo.shadow == 0f
        && drawInfo.drawPlayer.TryGetModPlayer(out CustomFireGunHoldPlayer hp)
        && hp.IsIdleHolding(out CustomFireGun gun)
        && gun.FireProfile.DualWieldInHand;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out CustomFireGunHoldPlayer hp) || !hp.IsIdleHolding(out CustomFireGun gun))
            return;

        Player p = drawInfo.drawPlayer;
        WeaponFireProfile fp = gun.FireProfile;
        int dir = p.direction;
        float walkSwing = Math.Abs(p.velocity.X) > 0.25f
            ? MathF.Sin(Main.GlobalTimeWrappedHourly * 11f) * 0.08f
            : MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f) * 0.03f;

        float localAngle = fp.IdleHoldAngle + 0.14f - walkSwing;
        float worldAngle = dir >= 0 ? localAngle : MathHelper.Pi - localAngle;

        CustomFireGunIdleDrawHelper.AppendGunDrawData(ref drawInfo, gun, worldAngle, dir, isBackHand: true);
    }
}

public sealed class CustomFireGunFrontIdleLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        !DeadeyePlayer.IsDrawingShadow
        && drawInfo.shadow == 0f
        && drawInfo.drawPlayer.TryGetModPlayer(out CustomFireGunHoldPlayer hp)
        && hp.IsIdleHolding(out _);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out CustomFireGunHoldPlayer hp) || !hp.IsIdleHolding(out CustomFireGun gun))
            return;

        Player p = drawInfo.drawPlayer;
        WeaponFireProfile fp = gun.FireProfile;
        int dir = p.direction;
        float walkSwing = Math.Abs(p.velocity.X) > 0.25f
            ? MathF.Sin(Main.GlobalTimeWrappedHourly * 11f) * 0.08f
            : MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f) * 0.03f;

        float localAngle = fp.IdleHoldAngle - 0.12f + walkSwing;
        float worldAngle = dir >= 0 ? localAngle : MathHelper.Pi - localAngle;

        CustomFireGunIdleDrawHelper.AppendGunDrawData(ref drawInfo, gun, worldAngle, dir, isBackHand: false);
    }
}

internal static class CustomFireGunIdleDrawHelper
{
    public static void AppendGunDrawData(ref PlayerDrawSet drawInfo, CustomFireGun gun,
        float worldAngle, int dir, bool isBackHand)
    {
        Player p = drawInfo.drawPlayer;
        WeaponFireProfile fp = gun.FireProfile;

        Texture2D tex = fp.HandTexture is { IsLoaded: true }
            ? fp.HandTexture.Value
            : TextureAssets.Item[gun.Type].Value;

        Vector2 gripOffset = fp.HandGripOffset ?? fp.GripOffset ?? new Vector2(tex.Width * 0.5f, tex.Height * 0.5f);
        bool flip = dir < 0;

        // Точно такая же логика origin и угла, как в CustomWeaponDrawHelper.DrawCombatGun
        Vector2 origin = gripOffset;
        if (flip)
            origin.Y = tex.Height - origin.Y;

        Vector2 baseCenter = p.RotatedRelativePoint(p.MountedCenter);
        if (isBackHand)
            baseCenter += new Vector2(4f * dir, -2f * p.gravDir);

        Vector2 handShift = new(fp.IdleHandOffset.X * dir, fp.IdleHandOffset.Y * p.gravDir);
        Vector2 drawPos = baseCenter + handShift + drawInfo.Position - p.position - Main.screenPosition;

        Color lightCol = Lighting.GetColor(baseCenter.ToTileCoordinates());
        if (isBackHand)
            lightCol = Color.Lerp(lightCol, Color.Black, 0.24f);

        float finalScale = p.GetAdjustedItemScale(p.HeldItem);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        drawInfo.DrawDataCache.Add(new DrawData(
            tex,
            drawPos,
            null,
            p.HeldItem.GetAlpha(lightCol),
            worldAngle,
            origin,
            finalScale,
            fx,
            0
        ));

        // Glowmask
        Texture2D? glowTex = null;
        string autoGlowPath = fp.HandTexture != null
            ? gun.Texture + "_Single_Glow"
            : gun.Texture + "_Glow";

        if (fp.GlowTexture is { IsLoaded: true })
            glowTex = fp.GlowTexture.Value;
        else if (ModContent.RequestIfExists<Texture2D>(autoGlowPath, out Asset<Texture2D> autoGlow, AssetRequestMode.ImmediateLoad))
            glowTex = autoGlow.Value;

        if (glowTex != null)
        {
            float glowIntensity = 0.45f;
            if (p.TryGetModPlayer(out DeadeyePlayer dp))
            {
                if (dp.IsDeadeyeLockedOut)
                    glowIntensity = 0f;
                else if (dp.IsDeadeyeReady)
                    glowIntensity = 0.85f + 0.15f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
                else
                    glowIntensity = MathHelper.Lerp(0.30f, 0.80f, dp.DeadeyeCharge / 100f);
            }

            if (glowIntensity > 0.01f)
            {
                drawInfo.DrawDataCache.Add(new DrawData(
                    glowTex,
                    drawPos,
                    null,
                    Color.White * glowIntensity,
                    worldAngle,
                    origin,
                    finalScale,
                    fx,
                    0
                ));
            }
        }
    }
}