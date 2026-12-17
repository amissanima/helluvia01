#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Sanctum;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Tower.Runtime;

public sealed class TowerPlayer : ModPlayer
{
    public bool IsInTower => TowerRunSystem.IsInTowerSubworld;

    public override void OnEnterWorld()
    {
        if (IsInTower)
            TowerTransitionController.MarkEntered();
        else
            TowerTransitionController.HandleReturnToMainWorld(Player);
    }

    public override void PostUpdateEquips()
    {
        if (!IsInTower)
            return;

        Player.chaosState = true;

        if (!Player.TryGetModPlayer(out PerkPlayer perkPlayer))
            return;

        IReadOnlyList<string> mods = TowerRunSystem.ActiveSanctumModifiers;
        for (int i = 0; i < mods.Count; i++)
        {
            if (SanctumRegistry.TryGet(mods[i], out var def) && def != null)
                def.ModifyPlayerStats(Player, perkPlayer);
        }
    }

    public override void PostUpdate()
    {
        if (!IsInTower && Main.myPlayer == Player.whoAmI && TowerRunSystem.OutsideEntranceTile != Point.Zero)
        {
            Vector2 portalCenter = TowerRunSystem.OutsideEntranceTile.ToWorldCoordinates() + new Vector2(8f, -12f);
            if (Vector2.DistanceSquared(portalCenter, Player.Center) <= 68f * 68f && Player.controlUp && Player.releaseUp)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.2f }, portalCenter);
                TowerNetHandler.RequestEnterTower(Player.whoAmI);
            }
            return;
        }
        // Внутри хаба после зачистки этажа — вход в порталы эвакуации или перехода на следующий этаж по клавише UP
        if (IsInTower && Main.myPlayer == Player.whoAmI && TowerRunSystem.IsFloorCleared &&
            TowerRunSystem.ActiveFloorLayout is { } activeLayout && Player.controlUp && Player.releaseUp)
        {
            if (activeLayout.HubEvacuatePortalTile != Point.Zero)
            {
                Vector2 exitCenter = activeLayout.HubEvacuatePortalTile.ToWorldCoordinates() + new Vector2(8f, -28f);
                if (Vector2.DistanceSquared(exitCenter, Player.Center) <= 78f * 78f)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f }, exitCenter);
                    TowerNetHandler.RequestEvacuateTower(Player.whoAmI);
                    return;
                }
            }

            if (activeLayout.HubAscendPortalTile != Point.Zero)
            {
                Vector2 ascendCenter = activeLayout.HubAscendPortalTile.ToWorldCoordinates() + new Vector2(8f, -28f);
                if (Vector2.DistanceSquared(ascendCenter, Player.Center) <= 78f * 78f)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.2f }, ascendCenter);
                    TowerNetHandler.RequestAdvanceNextFloor(Player.whoAmI);
                    return;
                }
            }
        }

        if (!IsInTower || Main.dedServ || Main.myPlayer != Player.whoAmI || !TowerRunSystem.IsRunActive)
            return;

        ScreenDistortionProfile distortion = TowerFloorRegistry.TryGet(TowerRunSystem.CurrentFloorIndex, out var profile) && profile != null
            ? profile.AmbientDistortion
            : ScreenDistortionProfile.None;

        IReadOnlyList<string> mods = TowerRunSystem.ActiveSanctumModifiers;
        for (int i = 0; i < mods.Count; i++)
        {
            if (SanctumRegistry.TryGet(mods[i], out var def) && def != null)
                def.ApplyDistortion(ref distortion);
        }

        if (!distortion.IsEmpty)
            distortion.SubmitTo(Player.MountedCenter);
    }

}
