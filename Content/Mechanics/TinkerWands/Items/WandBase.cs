using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Players;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
using helluvia01.Content.Mechanics.TinkerWands.UI;
using helluvia01.Content.Mechanics.TinkerWands.Systems;
using helluvia01.Content.Mechanics.Perks.WandSynergy;
using System;
using System.Collections.ObjectModel;
using helluvia01.Content.UI;

namespace helluvia01.Content.Mechanics.TinkerWands.Items
{
    public abstract class NoitaWandBase : ModItem, ITinkerWandHost, ICustomTooltipItem
    {
        public abstract WandStats BaseStats { get; }
        public virtual int WandRarity => ItemRarityID.Purple;
        public virtual int WandValue => Item.sellPrice(gold: 10);
        public virtual Color WandAccentColor => new(200, 155, 255);
        public virtual string LoreLine => string.Empty;
        public virtual bool AllowShuffleToggle => false;

        public Item[] SpellSlots { get; private set; }
        public bool ShuffleOverride { get; set; }
        public WandCastEngine Engine { get; private set; }

        public CastResult LastCast { get; private set; }
        private bool _initialized;
        private TooltipProfile? _tooltipProfile;

        public TooltipProfile? Tooltip
        {
            get
            {
                EnsureInitialized();
                return _tooltipProfile ??= BuildTooltipProfile();
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized)
                return;

            _initialized = true;
            ShuffleOverride = BaseStats.Shuffle;
            SpellSlots = new Item[BaseStats.Capacity];
            for (int i = 0; i < SpellSlots.Length; i++)
            {
                SpellSlots[i] = new Item();
                SpellSlots[i].TurnToAir();
            }

            RefreshEngine();
        }

        internal void CommitEdit()
        {
            RefreshEngine();
            Item.NetStateChanged();
        }

        public void RebuildEngine() => CommitEdit();

        private void RefreshEngine()
        {
            var effectiveStats = BaseStats with { Shuffle = ShuffleOverride };
            var activeSpells = new List<SpellId>(SpellSlots.Length);

            // Строго соблюдаем очередность слотов 0 -> N-1, пропуская пустые ячейки
            for (int i = 0; i < SpellSlots.Length; i++)
            {
                if (SpellSlots[i] != null && !SpellSlots[i].IsAir && SpellSlots[i].ModItem is NoitaSpellItem spellItem)
                {
                    activeSpells.Add(spellItem.SpellId);
                }
            }

            if (Engine == null)
                Engine = new WandCastEngine(effectiveStats, activeSpells);
            else
                Engine.ReconfigurePreservingResources(effectiveStats, activeSpells);
        }

        public virtual int ChassisType => 0;

        public bool IsOwnedBy(Player player)
        {
            if (player == null || !player.active || player.dead || player.ghost)
                return false;
            for (int i = 0; i < 58; i++)
                if (ReferenceEquals(player.inventory[i], Item) && !Item.IsAir && ReferenceEquals(Item.ModItem, this))
                    return true;
            return false;
        }

        public bool TrySealChassis(Player player)
        {
            if (ChassisType == 0 || !IsOwnedBy(player) || Item.favorited)
                return false;
            EnsureInitialized();
            foreach (Item card in SpellSlots)
                if (!card.IsAir)
                    return false;
            Item.SetDefaults(ChassisType);
            Item.NetStateChanged();
            return true;
        }

        public bool TryConsumeChannelMana(float amount)
        {
            EnsureInitialized();
            return Engine.TryConsumeMana(amount);
        }

        public override void SetDefaults()
        {
            Item.width = 44;
            Item.height = 18;
            Item.useTime = 2;
            Item.useAnimation = 2;
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.autoReuse = true;
            Item.DamageType = ModContent.GetInstance<WandDamage>();
            Item.rare = WandRarity;
            Item.value = WandValue;
            Item.shoot = ModContent.ProjectileType<BasicNoitaProjectile>();
            Item.shootSpeed = 12f;
            EnsureInitialized();
        }

        public override ModItem Clone(Item newEntity)
        {
            EnsureInitialized();
            var clone = (NoitaWandBase)base.Clone(newEntity);
            clone._initialized = true;
            clone.ShuffleOverride = ShuffleOverride;
            clone.SpellSlots = new Item[SpellSlots.Length];
            for (int i = 0; i < SpellSlots.Length; i++)
                clone.SpellSlots[i] = SpellSlots[i].Clone();

            clone.Engine = Engine.CopyForItem();
            clone._tooltipProfile = null;
            return clone;
        }

        public override void SaveData(TagCompound tag)
        {
            EnsureInitialized();
            tag["Shuffle"] = ShuffleOverride;
            tag["WandMana"] = Engine.CurrentMana;
            tag["WandCooldown"] = Engine.CooldownTicks;
            tag["WandCycle"] = Engine.LastAppliedCooldownTicks;

            var savedSlots = new List<TagCompound>(SpellSlots.Length);
            for (int i = 0; i < SpellSlots.Length; i++)
                savedSlots.Add(ItemIO.Save(SpellSlots[i]));

            tag["SpellSlots"] = savedSlots;
        }

        public override void LoadData(TagCompound tag)
        {
            EnsureInitialized();
            if (tag.ContainsKey("Shuffle"))
                ShuffleOverride = tag.GetBool("Shuffle");

            if (tag.ContainsKey("SpellSlots"))
            {
                var savedSlots = tag.GetList<TagCompound>("SpellSlots");
                for (int i = 0; i < SpellSlots.Length && i < savedSlots.Count; i++)
                    SpellSlots[i] = ItemIO.Load(savedSlots[i]);
            }

            RefreshEngine();
            // Old items only saved their cards; initialize those fully charged, as before.
            Engine.RestoreResources(tag.ContainsKey("WandMana") ? tag.GetFloat("WandMana") : BaseStats.ManaMax,
                tag.ContainsKey("WandCooldown") ? tag.GetInt("WandCooldown") : 0, tag.GetInt("WandCycle"));
        }

        public override void NetSend(BinaryWriter writer)
        {
            EnsureInitialized();
            writer.Write(Engine.CurrentMana);
            writer.Write(Engine.CooldownTicks);
            writer.Write(Engine.LastAppliedCooldownTicks);
            writer.Write(ShuffleOverride);
            writer.Write(SpellSlots.Length);
            for (int i = 0; i < SpellSlots.Length; i++)
                ItemIO.Send(SpellSlots[i], writer, writeStack: true);
        }

        public override void NetReceive(BinaryReader reader)
        {
            EnsureInitialized();
            float mana = reader.ReadSingle();
            int cooldown = reader.ReadInt32();
            int cycle = reader.ReadInt32();
            ShuffleOverride = reader.ReadBoolean();
            int len = reader.ReadInt32();
            if (len != SpellSlots.Length)
                throw new InvalidDataException("Wand slot count does not match its chassis.");
            for (int i = 0; i < len; i++)
            {
                Item received = ItemIO.Receive(reader, readStack: true);
                SpellSlots[i] = received;
            }
            RefreshEngine();
            Engine.RestoreResources(mana, cooldown, cycle);
        }

        public override void UpdateInventory(Player player)
        {
            EnsureInitialized();
            if (player.whoAmI == Main.myPlayer)
            {
                bool isChanneling = player.GetModPlayer<TinkerWandPlayer>().HasActiveChanneledSawblade(Item);
                Engine.TickUpdate(pauseManaRegen: isChanneling);
            }
        }

        public override bool AltFunctionUse(Player player) => true;
        public override bool CanRightClick() => true;
        public override void RightClick(Player player)
        {
            EnsureInitialized();
            if (player.whoAmI == Main.myPlayer)
            {
                Main.mouseRightRelease = false;
                WandTinkerUISystem.ToggleForWand(this);
            }
        }
        public override bool ConsumeItem(Player player) => false;
        public override bool CanUseItem(Player player)
        {
            EnsureInitialized();

            if (player.altFunctionUse == 2)
            {
                Item.useTime = 16;
                Item.useAnimation = 16;
                return true;
            }

            if (player.GetModPlayer<TinkerWandPlayer>().HasActiveChanneledSawblade())
                return false;

            Item.useTime = 2;
            Item.useAnimation = 2;
            return Engine.CanCast;
        }

        public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity, int type, int damage, float knockback)
        {
            if (player.altFunctionUse == 2)
            {
                if (player.whoAmI == Main.myPlayer)
                    WandTinkerUISystem.ToggleForWand(this);
                return false;
            }

            if (player.whoAmI != Main.myPlayer || !Engine.TryCast(out CastResult result, WandPacts.Resolve(player), Players.WandGearPlayer.Resolve(player)))
                return false;
            
            LastCast = result;
            Item.NetStateChanged();
            if (result.Shots.Count == 0)
                return false;

            // Blood to Power: списываем долю HP за каст, но никогда не убиваем ниже 1 HP напрямую
            if (result.BloodSacrificePercent > 0f && player.statLife > 2)
            {
                int hpCost = Math.Max(10, (int)(player.statLifeMax2 * result.BloodSacrificePercent));
                hpCost = Math.Min(hpCost, player.statLife - 1);
                player.statLife -= hpCost;
                CombatText.NewText(player.Hitbox, new Color(225, 25, 55), $"-{hpCost} Blood");
                TinkerWandVisualSystem.OnBloodToPowerCast(player.Center, result.BloodSacrificePercent);
            }

            Vector2 aimDir = Vector2.Normalize(Main.MouseWorld - player.Center);
            if (aimDir.HasNaNs())
                aimDir = Vector2.UnitX * player.direction;

            Vector2 muzzlePos = player.Center + aimDir * 24f;
            float portalSize = BaseStats.Capacity >= 10 ? 44f : (BaseStats.Capacity >= 8 ? 36f : 26f);
            TinkerWandVisualSystem.SpawnCastPortal(muzzlePos, aimDir.ToRotation(), WandAccentColor, portalSize);
            Players.WandGearPlayer.PayConversion(player, result.TerrariaManaCost);
            NoitaSpellProjectileBase.SpawnCompiledShots(source, player, muzzlePos, aimDir, result.Shots);
            TinkerWandAudio.PlayCast(player.Center, result);
            return false;
        }

    protected virtual TooltipProfile BuildTooltipProfile()
        {
            Color primary = WandAccentColor;
            Color dark = Color.Lerp(Color.Black, primary, 0.28f);
            Color highlight = Color.Lerp(primary, Color.White, 0.55f);
            bool isDiabolical = BaseStats.Capacity >= 20;
            bool isEndgame = BaseStats.Capacity >= 10 || BaseStats.AlwaysCast != SpellId.None;

            var entries = new List<TooltipEntry>
            {
                TooltipEntry.Ability("Wand Telemetry"),
                TooltipEntry.Bullet("Right-Click (in hand or inventory) to open Wand Tinkerer UI", new Color(130, 255, 200)),
                TooltipEntry.Text(_ =>
                {
                    var stats = Engine.Stats;
                    string shufColor = stats.Shuffle ? "FF6B7A" : "78FFA0";
                    return $"Shuffle: [c/{shufColor}:{(stats.Shuffle ? "Yes" : "No")}]  |  Spells/Cast: {stats.SpellsPerCast}  |  Cast: {stats.BaseCastDelayTicks / 60f:0.00}s  |  Rech: {stats.BaseRechargeTicks / 60f:0.00}s";
                }),
                TooltipEntry.Text(_ =>
                {
                    var stats = Engine.Stats;
                    return $"Wand Mana: [c/78C8FF:{(int)Engine.CurrentMana} / {(int)stats.ManaMax}] (+{(int)stats.ManaChargePerSecond}/s)  |  Capacity: {stats.Capacity}";
                })
            };

            if (ChassisType != 0)
                entries.Add(TooltipEntry.Text("Empty and unfavorite this wand, then Shift+click Seal in the editor to use it for crafting."));

            if (BaseStats.AlwaysCast != SpellId.None)
            {
                string acName = SpellRegistry.Get(BaseStats.AlwaysCast)?.DisplayName ?? BaseStats.AlwaysCast.ToString();
                entries.Add(TooltipEntry.Text($"Always Cast: [c/78FFA0:{acName}]"));
            }

            entries.Add(TooltipEntry.Ability("Spell Matrix"));
            entries.Add(TooltipEntry.WandGrid());

            if (!string.IsNullOrEmpty(LoreLine))
                entries.Add(TooltipEntry.Quote(LoreLine));

            float expectedGridWidth = (BaseStats.AlwaysCast != SpellId.None ? 44f : 0f)
                + Math.Min(BaseStats.Capacity, 13) * 36f;

            return new TooltipProfile(
                PrimaryColor: isDiabolical ? new Color(235, 28, 56) : primary,
                DarkColor: isDiabolical ? new Color(95, 8, 22) : dark,
                HighlightColor: isDiabolical ? new Color(255, 120, 135) : highlight,
                EmberCount: isEndgame ? 16 : 8,
                ShowDivider: true,
                DividerWidth: Math.Max(340f, expectedGridWidth),
                UseCustomCard: true,
                ShowRuneWatermark: true,
                ShowCornerFlares: true,
                ShowTitleLightning: isEndgame,
                Entries: entries,
                IsDiabolicalCard: isDiabolical
            );
        }
        
    }
}