using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics;

public sealed class MeleeVisualPlayer : ModPlayer
{
    internal int HotbarBlade;
    internal MeleeWeaponProfile Profile => MeleeWeaponProfile.For(HotbarBlade);
    private readonly Dictionary<int, ulong> criticalReadyAt = new();

    internal bool TryShowCritical(int bladeType, MeleeWeaponProfile profile)
    {
        if (profile.CriticalInterval is not > 0)
            return true;
        ulong tick = Main.GameUpdateCount;
        if (criticalReadyAt.TryGetValue(bladeType, out ulong readyAt) && tick < readyAt)
            return false;
        criticalReadyAt[bladeType] = tick + (uint)profile.CriticalInterval.Value;
        return true;
    }

    private int FindBlade()
    {
        if (Player.HeldItem.ModItem is CustomMeleeWeapon held && (held.Profile.Hip != null || held.Profile.Aura != null))
            return held.Type;
        for (int i = 0; i < 10; i++)
            if (Player.inventory[i].ModItem is CustomMeleeWeapon weapon &&
                (weapon.Profile.Hip != null || weapon.Profile.Aura != null))
                return weapon.Type;
        return 0;
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI == Main.myPlayer)
            HotbarBlade = FindBlade();
        if (!Main.dedServ && Profile?.Aura != null && !Player.dead && !Player.ghost && !Player.invis)
        {
            using var style = BladeParticles.Use(Profile.Particles);
            Profile.Aura(Player);
        }
    }

    public override void UpdateDead()
    {
        criticalReadyAt.Clear();
        if (Player.whoAmI == Main.myPlayer)
            HotbarBlade = FindBlade();
    }

    public override void OnEnterWorld()
    {
        UpdateDead();
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            SyncPlayer(-1, -1, false);
    }

    public override void CopyClientState(ModPlayer targetCopy) =>
        ((MeleeVisualPlayer)targetCopy).HotbarBlade = HotbarBlade;

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        if (HotbarBlade != ((MeleeVisualPlayer)clientPlayer).HotbarBlade)
            SyncPlayer(-1, -1, false);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer) =>
        MeleeHitEffects.SendHotbar(Player.whoAmI, HotbarBlade, toWho, fromWho);
}

public sealed class BladeHipLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        return drawInfo.shadow == 0f && !player.dead && !player.ghost && !player.invis &&
            player.GetModPlayer<MeleeVisualPlayer>().Profile?.Hip != null &&
            player.ownedProjectileCounts[ModContent.ProjectileType<BladeSwing>()] == 0;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player player = drawInfo.drawPlayer;
        var state = player.GetModPlayer<MeleeVisualPlayer>();
        var profile = state.Profile;
        var hipStyle = profile.Hip;
        int side = player.direction;
        float gravity = player.gravDir;
        float stride = Math.Min(1f, Math.Abs(player.velocity.X) * .15f);
        float sway = MathF.Sin(player.legFrame.Y / (float)player.legFrame.Height * .5f) * .065f * stride;
        float pitch = (hipStyle.Angle ?? .62f) + sway + MathHelper.Clamp(player.velocity.Y * gravity * .012f, -.09f, .09f);
        if (player.sitting.isSitting) pitch *= .65f;
        Vector2 direction = new(-side * MathF.Cos(pitch), gravity * MathF.Sin(pitch));
        bool flip = side * gravity > 0f;
        Main.instance.LoadItem(state.HotbarBlade);
        Texture2D blade = TextureAssets.Item[state.HotbarBlade].Value;
        Vector2 grip = profile.Grip ?? new Vector2(0, blade.Height);
        if (flip) grip.Y = blade.Height - grip.Y;
        float angle = direction.ToRotation() - ((flip ? -1 : 1) * (profile.TipAngle ?? -MathHelper.PiOver4));
        Vector2 offset = hipStyle.Offset ?? Vector2.Zero;
        Vector2 hip = drawInfo.Position - Main.screenPosition + player.Size * .5f + player.bodyPosition
            + new Vector2(offset.X * side, offset.Y * gravity + drawInfo.seatYOffset);
        DrawData data = new(blade, hip, null, drawInfo.colorArmorBody, angle + player.bodyRotation,
            grip, hipStyle.Scale ?? 1f, flip ? SpriteEffects.FlipVertically : SpriteEffects.None, 0f);
        data.shader = drawInfo.cWaist;
        drawInfo.DrawDataCache.Add(data);
        if (profile.SheenColor is Color sheen && profile.ChargeTexture is string path)
        {
            float cycle = ((Main.GameUpdateCount + (uint)(player.whoAmI * 17)) % 150) / 150f;
            if (cycle < .45f)
            {
                float t = cycle / .45f;
                float glimmer = MathF.Sin(MathHelper.Pi * t);
                var spark = EffectDrawing.Texture(path).Value;
                Vector2 point = hip + direction.RotatedBy(player.bodyRotation) *
                    ((profile.Length ?? 40f) * (hipStyle.Scale ?? 1f) * (.22f + .72f * t));
                drawInfo.DrawDataCache.Add(new DrawData(spark, point, null,
                    EffectDrawing.Emission(sheen, .52f * glimmer), angle, spark.Size() * .5f,
                    (4f + 5f * glimmer) / spark.Width, SpriteEffects.None, 0f));
            }
        }
    }
}
