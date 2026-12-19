using System;
using System.Collections.Generic;
using System.IO;
using Terraria.ModLoader.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Players;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
using helluvia01.Content.Mechanics.Perks.WandSynergy;

namespace helluvia01.Content.Mechanics.TinkerWands.Items
{
    public class TestNoitaWand : ModItem, ITinkerWandHost
    {
        public override string Texture => $"helluvia01/Content/Mechanics/TinkerWands/Assets/Wands/{Name}";

        private const bool PrintDebugTrace = true;

        private static readonly (WandStats Stats, SpellId[] Spells)[] TestPresets =
{
    // 1. Travel + Heal (Always Cast CoV + Nolla Tele — теперь CoV вспыхивает в точке приземления)
    (
        new WandStats("Build 1: Nolla Tele + Circle of Vigour", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 6, BaseRechargeTicks: 10, ManaMax: 300f, ManaChargePerSecond: 240f, Capacity: 6, BaseSpreadDegrees: 0f,
            AlwaysCast: SpellId.CircleOfVigour),
        new[] { SpellId.AddMana, SpellId.Chainsaw, SpellId.DoubleSpell, SpellId.Nolla, SpellId.SmallTeleportBolt }
    ),

    // 2. Omega Sawblade (строго 1 контролируемая пила -> рывок -> возврат)
    (
        new WandStats("Build 2: Omega Sawblade Caster", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 12, BaseRechargeTicks: 24, ManaMax: 320f, ManaChargePerSecond: 120f, Capacity: 6, BaseSpreadDegrees: 0f),
        new[] { SpellId.AddMana, SpellId.HeavyShot, SpellId.Gamma, SpellId.OmegaSawblade }
    ),

    // 3. Accelerating Black Hole (~300 тайлов)
    (
        new WandStats("Build 3: Accelerating Black Hole (300t)", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 16, BaseRechargeTicks: 30, ManaMax: 450f, ManaChargePerSecond: 180f, Capacity: 6, BaseSpreadDegrees: 0f),
        new[] { SpellId.Alpha, SpellId.LightShot, SpellId.AcceleratingShot, SpellId.BlackHole }
    ),

    // 4. Bouncing Burst Velocity-Scaling (Accelerating + Light + SpeedUp + Orbit Larpa)
    (
        new WandStats("Build 4: Bouncing Burst Speed-Nuke", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 8, BaseRechargeTicks: 18, ManaMax: 350f, ManaChargePerSecond: 190f, Capacity: 8, BaseSpreadDegrees: 2f),
        new[] { SpellId.AddMana, SpellId.ReduceRechargeTime, SpellId.AcceleratingShot, SpellId.SpeedUp, SpellId.LightShot, SpellId.OrbitLarpa, SpellId.BouncingBurst }
    ),

    // 5. Piercing Homing Trigger + Triplicate Shotgun (классический босс-киллер Noita!)
    (
        new WandStats("Build 5: Piercing Homing Trigger", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 12, BaseRechargeTicks: 26, ManaMax: 400f, ManaChargePerSecond: 210f, Capacity: 8, BaseSpreadDegrees: 3f),
        new[] { SpellId.AddTrigger, SpellId.Homing, SpellId.PiercingShot, SpellId.SparkBolt, SpellId.HeavyShot, SpellId.DamagePlus, SpellId.TriplicateBolt }
    ),

    // 6. Luminous Drill Rapid Cutter (ближний лазерный бур + срез КД)
    (
        new WandStats("Build 6: Luminous Drill Rapid-Beam", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 10, BaseRechargeTicks: 24, ManaMax: 240f, ManaChargePerSecond: 180f, Capacity: 6, BaseSpreadDegrees: 0f),
        new[] { SpellId.AddMana, SpellId.AddMana, SpellId.DamagePlus, SpellId.LuminousDrill }
    ),

    // 7. Tau Dual-Cast (бесплатное копирование двух следующих спеллов: Tele + Black Hole)
    (
        new WandStats("Build 7: Tau Double Copy (BHole + CoV)", Shuffle: false, SpellsPerCast: 1,
            BaseCastDelayTicks: 14, BaseRechargeTicks: 28, ManaMax: 400f, ManaChargePerSecond: 200f, Capacity: 6, BaseSpreadDegrees: 0f),
        new[] { SpellId.AcceleratingShot, SpellId.Tau, SpellId.BlackHole, SpellId.CircleOfVigour }
    )
};

        private int _presetIndex;
        private WandCastEngine _engine;

        private WandCastEngine Engine => _engine ??= new WandCastEngine(
            TestPresets[_presetIndex].Stats,
            TestPresets[_presetIndex].Spells
        );

        public bool TryConsumeChannelMana(float amount) => Engine.TryConsumeMana(amount);

        public override void SetDefaults()
        {
            Item.width = 36;
            Item.height = 18;
            Item.useTime = 2;
            Item.useAnimation = 2;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.autoReuse = true;
            Item.DamageType = ModContent.GetInstance<WandDamage>();
            Item.rare = ItemRarityID.Purple;
            Item.shoot = ModContent.ProjectileType<BasicNoitaProjectile>();
            Item.shootSpeed = 12f;
        }

        public override ModItem Clone(Item newEntity)
        {
            var clone = (TestNoitaWand)base.Clone(newEntity);
            clone._presetIndex = _presetIndex;
            clone._engine = Engine.CopyForItem();
            return clone;
        }

        public override void SaveData(TagCompound tag)
        {
            tag["Preset"] = _presetIndex;
            tag["WandMana"] = Engine.CurrentMana;
            tag["WandCooldown"] = Engine.CooldownTicks;
            tag["WandCycle"] = Engine.LastAppliedCooldownTicks;
        }

        public override void LoadData(TagCompound tag)
        {
            int preset = Math.Clamp(tag.GetInt("Preset"), 0, TestPresets.Length - 1);
            RestorePreset(preset, tag.ContainsKey("WandMana") ? tag.GetFloat("WandMana") : TestPresets[preset].Stats.ManaMax,
                tag.GetInt("WandCooldown"), tag.GetInt("WandCycle"));
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write((byte)_presetIndex);
            writer.Write(Engine.CurrentMana);
            writer.Write(Engine.CooldownTicks);
            writer.Write(Engine.LastAppliedCooldownTicks);
        }

        public override void NetReceive(BinaryReader reader) =>
            RestorePreset(reader.ReadByte(), reader.ReadSingle(), reader.ReadInt32(), reader.ReadInt32());

        private void RestorePreset(int preset, float mana, int cooldown, int cycle)
        {
            _presetIndex = Math.Clamp(preset, 0, TestPresets.Length - 1);
            var (stats, spells) = TestPresets[_presetIndex];
            Engine.ReconfigurePreservingResources(stats, spells);
            Engine.RestoreResources(mana, cooldown, cycle);
        }

        public override void UpdateInventory(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                bool isChanneling = player.GetModPlayer<TinkerWandPlayer>().HasActiveChanneledSawblade(Item);
                Engine.TickUpdate(pauseManaRegen: isChanneling);
            }
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanUseItem(Player player)
        {
            if (player.altFunctionUse == 2)
            {
                Item.useTime = 18;
                Item.useAnimation = 18;

                if (player.whoAmI == Main.myPlayer)
                {
                    _presetIndex = (_presetIndex + 1) % TestPresets.Length;
                    var (stats, spells) = TestPresets[_presetIndex];
                    Engine.ReconfigurePreservingResources(stats, spells);
                    Item.NetStateChanged();

                    Main.NewText($"[Noita Wand] {stats.Name}", new Color(130, 255, 200));
                    if (stats.AlwaysCast != SpellId.None)
                        Main.NewText($"  Always Cast: {stats.AlwaysCast}", new Color(120, 255, 160));
                    Main.NewText($"  Deck: {string.Join(" | ", spells)}", Color.LightGray);
                    SoundEngine.PlaySound(SoundID.MenuTick);
                }

                return true;
            }

            // Пока игрок удерживает Omega Sawblade — не перекастовываем палочку поверх
            if (player.GetModPlayer<TinkerWandPlayer>().HasActiveChanneledSawblade())
                return false;

            Item.useTime = 2;
            Item.useAnimation = 2;
            return Engine.CanCast;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse == 2)
                return false;

            if (player.whoAmI != Main.myPlayer || !Engine.TryCast(out CastResult result, WandPacts.Resolve(player), Players.WandGearPlayer.Resolve(player)))
                return false;

            Vector2 aimDir = Vector2.Normalize(Main.MouseWorld - player.Center);
            if (aimDir.HasNaNs())
                aimDir = Vector2.UnitX * player.direction;

            Vector2 muzzlePos = player.Center + aimDir * 24f;
            Players.WandGearPlayer.PayConversion(player, result.TerrariaManaCost);
            NoitaSpellProjectileBase.SpawnCompiledShots(source, player, muzzlePos, aimDir, result.Shots);

            if (PrintDebugTrace && player.whoAmI == Main.myPlayer)
            {
                string flags = (result.Wrapped ? " [WRAP]" : "") + (result.Reloaded ? " [RELOAD]" : "");
                Main.NewText($"Cast: {result.Trace}{flags} | CD: {result.AppliedCooldownTicks}t | Mana: {(int)Engine.CurrentMana}/{(int)Engine.Stats.ManaMax}", Color.Silver);
            }

            return false;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            var stats = Engine.Stats;
            tooltips.Add(new TooltipLine(Mod, "NoitaWandPreset", $"[c/82FFC8:{stats.Name}] (Right-Click to cycle builds)"));
            if (stats.AlwaysCast != SpellId.None)
                tooltips.Add(new TooltipLine(Mod, "NoitaAlwaysCast", $"[c/78FFA0:Always Cast: {stats.AlwaysCast}]"));
            tooltips.Add(new TooltipLine(Mod, "NoitaWandStats",
                $"Shuffle: {(stats.Shuffle ? "Yes" : "No")} | Cast Delay: {stats.BaseCastDelayTicks / 60f:0.00}s | Recharge: {stats.BaseRechargeTicks / 60f:0.00}s"));
            tooltips.Add(new TooltipLine(Mod, "NoitaWandMana",
                $"Wand Mana: {(int)Engine.CurrentMana} / {(int)stats.ManaMax} (+{(int)stats.ManaChargePerSecond}/s)"));
            tooltips.Add(new TooltipLine(Mod, "NoitaWandSpells",
                $"Spells: {string.Join(" → ", Engine.Slots)}"));
        }
    }
}