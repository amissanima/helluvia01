#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Systems;

namespace helluvia01.Content.Mechanics.TinkerWands.Items.Grimoires
{
    public abstract class NoitaGrimoireBase : ModItem
    {
        public abstract string TierLabel { get; }
        public abstract string LoreLine { get; }
        public abstract Color AccentColor { get; }
        public abstract int GrimoireRarity { get; }
        public abstract int GrimoireValue { get; }

        public abstract int SpellsPerOpen { get; }
        public abstract SpellId[] ProjectilePool { get; }
        public abstract SpellId[] ModifierPool { get; }
        public abstract SpellId[] MetaPool { get; }

        public override string Texture => "Terraria/Images/Item_" + ItemID.SpellTome;

        public override void SetDefaults()
        {
            Item.width = 30;
            Item.height = 32;
            Item.maxStack = 99;
            Item.rare = GrimoireRarity;
            Item.value = GrimoireValue;
        }

        public override bool CanRightClick() => true;

        public override void RightClick(Player player)
        {
            HashSet<SpellId> ownedInInventory = CollectOwnedSpells(player);
            var picked = new List<SpellId>(SpellsPerOpen);

            // 1. Гарантируем 1 Projectile (если пул не пуст)
            if (ProjectilePool.Length > 0 && picked.Count < SpellsPerOpen)
                TryPickSmart(ProjectilePool, ownedInInventory, picked);

            // 2. Гарантируем 1 Multicast / Meta (если пул не пуст)
            if (MetaPool.Length > 0 && picked.Count < SpellsPerOpen)
                TryPickSmart(MetaPool, ownedInInventory, picked);

            // 3. Добираем оставшиеся слоты из Modifiers, а затем из объединенного пула (без дублей в одном открытии)
            while (picked.Count < SpellsPerOpen && ModifierPool.Length > 0)
            {
                if (!TryPickSmart(ModifierPool, ownedInInventory, picked))
                    break;
            }

            if (picked.Count < SpellsPerOpen)
            {
                var combined = new List<SpellId>(ProjectilePool.Length + ModifierPool.Length + MetaPool.Length);
                combined.AddRange(ProjectilePool);
                combined.AddRange(ModifierPool);
                combined.AddRange(MetaPool);

                while (picked.Count < SpellsPerOpen)
                {
                    if (!TryPickSmart(combined, ownedInInventory, picked))
                        break;
                }
            }

            var source = player.GetSource_OpenItem(Type);
            foreach (SpellId spellId in picked)
            {
                int itemType = TinkerWandContentSystem.GetSpellItemType(spellId);
                if (itemType > 0)
                    player.QuickSpawnItem(source, itemType, 1);
            }

            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.15f }, player.Center);
        }

        private static bool TryPickSmart(IReadOnlyList<SpellId> pool, HashSet<SpellId> owned, List<SpellId> alreadyPicked)
        {
            var unownedCandidates = new List<SpellId>(pool.Count);
            var fallbackCandidates = new List<SpellId>(pool.Count);

            for (int i = 0; i < pool.Count; i++)
            {
                SpellId id = pool[i];
                if (alreadyPicked.Contains(id))
                    continue;

                fallbackCandidates.Add(id);
                if (!owned.Contains(id))
                    unownedCandidates.Add(id);
            }

            if (fallbackCandidates.Count == 0)
                return false;

            // 75% приоритет на еще не полученные игроком заклинания
            SpellId chosen = (unownedCandidates.Count > 0 && Main.rand.NextFloat() < 0.75f)
                ? unownedCandidates[Main.rand.Next(unownedCandidates.Count)]
                : fallbackCandidates[Main.rand.Next(fallbackCandidates.Count)];

            alreadyPicked.Add(chosen);
            return true;
        }

        private static HashSet<SpellId> CollectOwnedSpells(Player player)
        {
            var set = new HashSet<SpellId>();
            for (int i = 0; i < player.inventory.Length; i++)
            {
                Item invItem = player.inventory[i];
                if (invItem == null || invItem.IsAir)
                    continue;

                if (invItem.ModItem is NoitaSpellItem spellItem)
                {
                    set.Add(spellItem.SpellId);
                }
                else if (invItem.ModItem is NoitaWandBase wand)
                {
                    wand.EnsureInitialized();
                    for (int s = 0; s < wand.SpellSlots.Length; s++)
                    {
                        if (wand.SpellSlots[s]?.ModItem is NoitaSpellItem slotted)
                            set.Add(slotted.SpellId);
                    }
                }
            }
            return set;
        }

        public override bool PreDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame, Color drawColor, Color itemColor, Vector2 origin, float scale)
        {
            Texture2D tex = TextureAssets.Item[Type].Value;
            spriteBatch.Draw(tex, position, frame, AccentColor, 0f, origin, scale, SpriteEffects.None, 0f);
            return false;
        }

        public override Color? GetAlpha(Color lightColor) => AccentColor;

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            string hex = AccentColor.Hex3();
            tooltips.Add(new TooltipLine(Mod, "GrimoireTier", $"[c/{hex}:{TierLabel}]"));
            tooltips.Add(new TooltipLine(Mod, "GrimoireLore", $"[c/C8C8D8:{LoreLine}]"));
            tooltips.Add(new TooltipLine(Mod, "GrimoireOpen", $"[c/82FFC8:Right-Click to unseal {SpellsPerOpen} distinct Tinker Wand spells]"));
            tooltips.Add(new TooltipLine(Mod, "GrimoirePool",
                $"[c/9A9AB2:Pool: {ProjectilePool.Length} Projectiles · {ModifierPool.Length} Modifiers · {MetaPool.Length} Multicast/Meta]"));
        }
    }
}