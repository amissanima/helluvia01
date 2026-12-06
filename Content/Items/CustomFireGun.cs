using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.UI;
using Terraria.GameContent;

namespace helluvia01.Content.Items
{
    public abstract class CustomFireGun : ModItem, ICustomTooltipItem
    {
        public abstract WeaponFireProfile FireProfile { get; }
        public virtual DeadeyeProfile? Deadeye => null;

        TooltipProfile? ICustomTooltipItem.Tooltip => FireProfile?.Tooltip;

        public override Vector2? HoldoutOffset()
        {
            if (FireProfile?.GripOffset is not Vector2 grip)
                return Vector2.Zero;

            float halfHeight = TextureAssets.Item[Type].IsLoaded
                ? TextureAssets.Item[Type].Value.Height * 0.5f
                : Item.height * 0.5f;

            return new Vector2(
                -grip.X * FireProfile.Scale,
                (halfHeight - grip.Y) * FireProfile.Scale
            );
        }

        public override bool AltFunctionUse(Player player) => Deadeye != null;

        public override bool CanUseItem(Player player)
        {
            if (Deadeye != null && player.GetModPlayer<DeadeyePlayer>().IsBusy)
                return false;

            if (player.altFunctionUse == 2)
                return false;

            if (!FireProfile.AutoReuse && player.whoAmI == Main.myPlayer && !PlayerInput.Triggers.JustPressed.MouseLeft)
                return false;

            if (!FireProfile.CooldownTicks.HasValue)
                return true;

            if (Main.netMode == NetmodeID.MultiplayerClient)
                return player.whoAmI != Main.myPlayer || !player.GetModPlayer<ShotPlayer>().Waiting;

            return ShotSession.Remaining(player) == 0;
        }

        public override bool CanConsumeAmmo(Item ammo, Player player) =>
            Main.rand.Next(100) >= FireProfile.AmmoSaveChance;

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
            Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.whoAmI != Main.myPlayer || !ShotSession.TryNormalize(velocity, out Vector2 direction))
                return false;

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                ShotSession.TryFire(player, direction, damage, knockback);
            }
            else
            {
                ShotPlayer state = player.GetModPlayer<ShotPlayer>();
                if (FireProfile.CooldownTicks.HasValue && state.Waiting)
                    return false;

                if (FireProfile.CooldownTicks.HasValue)
                    state.Waiting = true;

                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
                ShotPackets.Request(++state.RequestNumber, direction);
            }

            return false;
        }
    }
}