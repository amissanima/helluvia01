using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace helluvia01.Content.Pets.Familiar;

// A turntable of upright silhouettes, not a rotation of a single sprite in the screen plane.
internal static class FamiliarMeme
{
    internal const int FrameWidth = 96, FrameHeight = 72, FrameCount = 6;
    internal const int FrameTicks = 3, LeadInTicks = 12, LeadOutTicks = 24;
    internal const float Volume = .42f;
    private const string AudioAsset = "Content/Pets/Familiar/Assets/Sounds/OIIA";

    internal static int FrameIndex(int remaining)
    {
        int age = FamiliarSettings.MemeDuration - remaining;
        if (age < LeadInTicks || remaining <= LeadOutTicks) return 0;
        return ((age - LeadInTicks) / FrameTicks) % FrameCount;
    }

    internal static void Draw(FamiliarPet pet, Vector2 pivot, Color light)
    {
        var skin = pet.Skin;
        if(!ModContent.HasAsset(skin.Prop(pet.Mod.Name,"Spin")))skin=FamiliarSkins.Munchkin;
        var texture = ModContent.Request<Texture2D>(skin.Prop(pet.Mod.Name, "Spin"), AssetRequestMode.ImmediateLoad).Value;
        int index = FrameIndex(pet.MemeTicks);
        var frame = new Rectangle(0, index * FrameHeight, FrameWidth, FrameHeight);
        // The paws stay at the same pivot in each frame. No RGB offsets, pixelation or roll.
        Main.EntitySpriteDraw(texture, pivot, frame, light, 0f, new Vector2(48, 64),
            pet.Profile.Visual.Scale, SpriteEffects.None);
    }

    internal static void Play(FamiliarPet pet)
    {
        if (Main.dedServ || pet.Projectile.owner != Main.myPlayer ||
            Main.LocalPlayer.GetModPlayer<FamiliarPlayer>().Quiet) return;
        string path = pet.Mod.Name + "/" + AudioAsset;
        // Optional asset: the visual hotfix remains usable if the clip has not been installed.
        if (!ModContent.HasAsset(path)) return;
        var style = new SoundStyle(path) { Volume = Volume, Pitch = 0f, PitchVariance = 0f, MaxInstances = 1 };
        SoundEngine.PlaySound(style, pet.Projectile.Center, sound =>
        {
            if (!pet.Projectile.active || pet.Projectile.ModProjectile != pet || pet.MemeTicks <= 0 ||
                Main.LocalPlayer.GetModPlayer<FamiliarPlayer>().Quiet) return false;
            sound.Position = pet.Projectile.Center;
            return true;
        });
    }
}
