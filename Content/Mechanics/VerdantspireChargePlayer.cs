#nullable enable
using Terraria;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Даёт игроку +25% скорости передвижения во время зарядки/натяжения Powershot на луке Verdantspire!
/// </summary>
public sealed class VerdantspireChargePlayer : ModPlayer
{
    private int _chargingTicks;

    public bool IsChargingPowershot => _chargingTicks > 0;

    public void NotifyChargingPowershot() => _chargingTicks = 2;

    public override void ResetEffects()
    {
        if (_chargingTicks > 0)
            _chargingTicks--;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_chargingTicks <= 0)
            return;

        VerdantspireProfile cfg = BowWeaponProfile.For(ModContent.ItemType<Verdantspire>())?.Verdantspire ?? new VerdantspireProfile();
        float bonus = cfg.ChargeMoveSpeedBonus; // +25%!
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void UpdateDead() => _chargingTicks = 0;
    public override void OnEnterWorld() => _chargingTicks = 0;
}
