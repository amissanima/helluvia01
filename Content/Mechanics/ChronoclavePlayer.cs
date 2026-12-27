#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет режимом Стазиса арбалета Chronoclave:
/// - ПКМ (мгновенно) переключает Обычный режим <-> Режим Стазиса;
/// - В режиме Стазиса выпущенные ЛКМ-болты зависают в воздухе (до 10 штук),
///   набирая до 7 сек силы времени (+15% урона и +10% крита за каждую секунду!);
/// - Каждый болт в стазисе даёт владельцу пассивно +3% скорости бега (до +30%!);
/// - При снятии режима Стазиса на ПКМ все болты мгновенно размораживаются и летят по своей траектории!
/// </summary>
public sealed class ChronoclavePlayer : ModPlayer
{
    private bool _stasisMode;
    private bool _wasRmbDown;
    private int _activeStasisBolts;

    public bool IsStasisMode => _stasisMode;
    public int ActiveStasisBoltCount => _activeStasisBolts;

    public bool IsHoldingChronoclave =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Chronoclave>();

    public void ToggleStasisMode()
    {
        _stasisMode = !_stasisMode;

        if (!_stasisMode)
        {
            int released = UnfreezeAllStasisBolts();
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.30f, Volume = 0.88f }, Player.Center);
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.15f, Volume = 0.80f }, Player.Center);
                EffectDrawing.SpawnChronoclaveStasisToggle(Player.MountedCenter, enteringStasis: false, releasedCount: released);

                if (Player.whoAmI == Main.myPlayer)
                {
                    string txt = released > 0 ? $"TIME RESUME! (x{released})" : "NORMAL MODE";
                    CombatText.NewText(Player.Hitbox, new Color(255, 224, 118), txt, dramatic: released > 0);
                    if (released > 0)
                    {
                        float sScale = BowWeaponProfile.For(Player.HeldItem.type)?.ScreenEffectScale ?? 0.94f;
                        WeaponScreenEffectSystem.TriggerFisheye(Player, Player.Center, -0.22f, 0.70f, 0.18f, Player.HeldItem, sScale);
                        WeaponScreenEffectSystem.AddCameraPunch(Player, Player.Center, Vector2.Zero, 4.5f + MathF.Min(4f, released * 0.5f), 10f, 7, 1200f, "ChronoRelease", Player.HeldItem, sScale);
                    }
                }
            }
        }
        else if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.22f, Volume = 0.78f }, Player.Center);
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = 0.45f, Volume = 0.65f }, Player.Center);
            EffectDrawing.SpawnChronoclaveStasisToggle(Player.MountedCenter, enteringStasis: true, releasedCount: 0);

            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(98, 246, 198), "STASIS MODE", dramatic: false);
        }
    }

    public int UnfreezeAllStasisBolts()
    {
        int type = ModContent.ProjectileType<ChronoclaveBoltProjectile>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != type)
                continue;
            if (p.ModProjectile is ChronoclaveBoltProjectile bolt && bolt.IsFrozenInStasis)
            {
                bolt.ReleaseFromStasis();
                count++;
            }
        }
        return count;
    }

    private int CountFrozenBolts()
    {
        int type = ModContent.ProjectileType<ChronoclaveBoltProjectile>();
        int count = 0;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == type
                && p.ModProjectile is ChronoclaveBoltProjectile bolt && bolt.IsFrozenInStasis)
            {
                count++;
            }
        }
        return count;
    }

    public override void PostUpdate()
    {
        _activeStasisBolts = CountFrozenBolts();

        if (Player.whoAmI != Main.myPlayer)
            return;

        bool rmbDown = Main.mouseRight && !Player.mouseInterface && !Main.mapFullscreen;
        bool rmbJustPressed = rmbDown && !_wasRmbDown;
        _wasRmbDown = rmbDown;

        if (rmbJustPressed && IsHoldingChronoclave && !Player.CCed && !Player.noItems)
            ToggleStasisMode();
    }

    public override void PostUpdateRunSpeeds()
    {
        if (_activeStasisBolts <= 0)
            return;

        ChronoclaveProfile cfg = BowWeaponProfile.For(ModContent.ItemType<Chronoclave>())?.Chronoclave ?? new ChronoclaveProfile();
        float bonus = _activeStasisBolts * cfg.MoveSpeedPerStasisBolt; // +3% за каждый болт в стазисе (до +30%)!
        Player.moveSpeed += bonus;
        Player.maxRunSpeed *= 1f + bonus;
        Player.runAcceleration *= 1f + bonus;
    }

    public override void UpdateDead()
    {
        _stasisMode = false;
        _wasRmbDown = false;
        _activeStasisBolts = 0;
    }

    public override void OnEnterWorld()
    {
        _stasisMode = false;
        _wasRmbDown = false;
        _activeStasisBolts = 0;
    }
}
