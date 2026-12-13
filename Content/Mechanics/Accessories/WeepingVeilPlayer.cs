#nullable enable
using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Projectiles.Accessories;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class WeepingVeilPlayer : ModPlayer
{
    private int procCooldown;
    internal VeilCloth? Cloth { get; private set; }
    private WeepingVeilProfile? Equipped => Player.GetModPlayer<AccessoryPlayer>().Get<WeepingVeilProfile>();

    internal static bool IsHealingPotion(Item item) => !item.IsAir && item.potion && item.healLife > 0;

    // Pure calculation: the quick-heal item search and tooltips may call this repeatedly.
    // Add a percentage of the item's base heal, rather than multiplying other mods' bonuses.
    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        var cfg = Equipped?.Healing;
        if (cfg == null || !IsHealingPotion(item) || healValue <= 0) return;
        int bonus = WeepingVeilProfile.BonusHealing(item.healLife, cfg.PotionHealingBonusPercent);
        healValue = (int)Math.Min(int.MaxValue, (long)healValue + bonus);
    }

    internal void OnPotionHealed(int actualHealing)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || Player.dead || Player.ghost || procCooldown > 0) return;
        var cfg = Equipped?.Healing;
        if (cfg == null) return;
        int count = WeepingVeilProfile.TearCount(actualHealing, cfg);
        if (count == 0) return;
        // Fixed progression-oriented base damage, not held-weapon DPS. Generic scaling is applied once.
        int damage = Math.Clamp((int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(cfg.TearBaseDamage),
            1, Math.Max(1, cfg.TearDamageCap));
        procCooldown = cfg.ProcCooldownTicks;
        for (int i = 0; i < count; i++)
        {
            float angle = count == 1 ? 0f : MathHelper.Lerp(-1.06f, 1.06f, i / (float)(count - 1));
            Vector2 launch = new Vector2((float)Math.Sin(angle), -(float)Math.Cos(angle) * Player.gravDir);
            Projectile.NewProjectile(Player.GetSource_Misc("WeepingVeilPotion"), Player.MountedCenter,
                launch * 3.8f, ModContent.ProjectileType<WeepingVeilTear>(), damage, 0.8f, Player.whoAmI,
                0f, i, count);
        }
    }

    public override void PostUpdate()
    {
        if (procCooldown > 0) procCooldown--;
        if (Main.dedServ) return;
        var cfg = Player.GetModPlayer<AccessoryPlayer>().GetVisual<WeepingVeilProfile>();
        if (cfg == null || Player.dead || Player.invis || Player.ghost) { Cloth = null; return; }
        Cloth ??= new VeilCloth();
        Cloth.Update(Player, cfg.Visual);
    }

    public override void UpdateDead() { Cloth = null; if (procCooldown > 0) procCooldown--; }
}

/// <summary>Measure the HP change across the actual potion application, never across a whole game tick.</summary>
public sealed class WeepingVeilPotionSystem : ModSystem
{
    private delegate void ApplyOriginal(Player player, Item item);
    private delegate void ApplyHook(ApplyOriginal original, Player player, Item item);

    public override void Load()
    {
        // Shared by Quick Heal, Quick Mana (restoration potion) and ordinary item use in 1.4.4.
        // Reflection avoids a dependency on generated private-method HookGen names.
        MethodInfo? method = typeof(Player).GetMethod("ApplyLifeAndOrMana", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(Item) }, null);
        if (method == null)
        {
            Mod.Logger.Warn("[WeepingVeil] Potion application hook unavailable; healing bonus remains, tears disabled.");
            return;
        }
        // MonoModHooks tracks this hook for mod unload. Do not patch Player.statLife or heal a second time.
        try
        {
            MonoModHooks.Add(method, (ApplyHook)AroundPotion);
            Mod.Logger.Info("[WeepingVeil] Potion application hook registered.");
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn("[WeepingVeil] Potion hook failed; healing bonus remains, tears disabled. " + ex);
        }
    }

    private static void AroundPotion(ApplyOriginal original, Player player, Item item)
    {
        bool track = !Main.dedServ && player.whoAmI == Main.myPlayer && !player.dead &&
            WeepingVeilPlayer.IsHealingPotion(item) &&
            player.GetModPlayer<AccessoryPlayer>().Get<WeepingVeilProfile>() != null;
        int before = player.statLife;
        int maxBefore = player.statLifeMax2;
        original(player, item);
        if (!track || player.dead) return;
        // Clamp to the missing health before use: overheal and max-life changes cannot inflate the proc.
        int gained = Math.Min(Math.Max(0, maxBefore - before), Math.Max(0, player.statLife - before));
        player.GetModPlayer<WeepingVeilPlayer>().OnPotionHealed(gained);
    }
}
