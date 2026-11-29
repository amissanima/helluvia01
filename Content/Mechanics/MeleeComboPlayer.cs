using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class MeleeComboPlayer : ModPlayer
{
    private int nextStroke, activeSlot = -1, itemType;
    private int recovery, comboWindow;

    internal bool Ready => recovery == 0;

    internal int Begin(bool alternate, int duration, MeleeWeaponProfile profile)
    {
        if (Player.selectedItem != activeSlot || Player.HeldItem.type != itemType)
            nextStroke = 0;
        int stroke = alternate ? profile.ComboCount : nextStroke;
        nextStroke = alternate ? 0 : (stroke + 1) % profile.ComboCount;
        activeSlot = Player.selectedItem;
        itemType = Player.HeldItem.type;
        recovery = duration;
        comboWindow = duration + (profile.ComboWindowTicks ?? 24);
        return stroke;
    }

    public override void PostUpdate()
    {
        if (recovery > 0) recovery--;
        if (comboWindow > 0) comboWindow--;
        if (comboWindow == 0 || activeSlot != Player.selectedItem || itemType != Player.HeldItem.type)
            nextStroke = 0;
    }

    public override void UpdateDead() => recovery = comboWindow = nextStroke = 0;

    public override void OnEnterWorld() => UpdateDead();
}
