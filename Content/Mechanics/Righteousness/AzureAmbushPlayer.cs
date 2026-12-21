#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Righteousness;

public sealed class AzureAmbushPlayer : ModPlayer
{
    private int _bumpSoundCooldown;

    public override void PostUpdate()
    {
        if (_bumpSoundCooldown > 0)
            _bumpSoundCooldown--;

        if (!AzureAmbushSystem.IsArenaLocked || !Player.active || Player.dead)
            return;

        Rectangle arena = AzureAmbushSystem.ArenaWorldRect;
        if (arena.IsEmpty)
            return;

        bool isParticipant = Player.whoAmI == AzureAmbushSystem.TargetPlayerIndex
                             || arena.Contains(Player.Center.ToPoint());
        if (!isParticipant)
            return;

        int pad = AzureAmbushConfig.ArenaPaddingPx;
        float minX = arena.Left + pad;
        float maxX = arena.Right - pad - Player.width;
        float minY = arena.Top + pad;
        float maxY = arena.Bottom - pad - Player.height;

        bool bumped = false;
        Vector2 pos = Player.position;

        if (pos.X < minX)
        {
            pos.X = minX;
            if (Player.velocity.X < 0f) Player.velocity.X = MathF.Min(3.2f, -Player.velocity.X * 0.35f);
            bumped = true;
        }
        else if (pos.X > maxX)
        {
            pos.X = maxX;
            if (Player.velocity.X > 0f) Player.velocity.X = MathF.Max(-3.2f, -Player.velocity.X * 0.35f);
            bumped = true;
        }

        if (pos.Y < minY)
        {
            pos.Y = minY;
            if (Player.velocity.Y < 0f) Player.velocity.Y = 1.5f;
            bumped = true;
        }
        else if (pos.Y > maxY)
        {
            pos.Y = maxY;
            if (Player.velocity.Y > 0f) Player.velocity.Y = 0f;
            Player.fallStart = (int)(pos.Y / 16f);
            bumped = true;
        }

        if (bumped)
        {
            Player.position = pos;
            Player.RemoveAllGrapplingHooks();

            if (!Main.dedServ && Main.myPlayer == Player.whoAmI)
            {
                AzureAmbushSystem.NotifyBoundaryBump();
                if (_bumpSoundCooldown <= 0)
                {
                    _bumpSoundCooldown = 14;
                    SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.45f, Volume = 0.45f }, Player.Center);
                }
            }
        }
    }
}
