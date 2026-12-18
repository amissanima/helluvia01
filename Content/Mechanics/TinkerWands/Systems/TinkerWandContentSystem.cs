using System.Collections.Generic;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Items;

namespace helluvia01.Content.Mechanics.TinkerWands.Systems
{
    public class TinkerWandContentSystem : ModSystem
    {
        private static readonly Dictionary<SpellId, int> _spellToItemType = new();
        private static readonly List<NoitaSpellItem> _registeredItems = new();

        public override void Load()
        {
            _spellToItemType.Clear();
            _registeredItems.Clear();

            foreach (SpellDefinition def in SpellRegistry.AllDefinitions)
            {
                var spellItem = new NoitaSpellItem(def.Id);
                Mod.AddContent(spellItem);
                _registeredItems.Add(spellItem);
            }
        }

        public override void PostSetupContent()
        {
            _spellToItemType.Clear();
            foreach (var item in _registeredItems)
            {
                _spellToItemType[item.SpellId] = item.Type;
            }
        }

        public override void Unload()
        {
            _spellToItemType.Clear();
            _registeredItems.Clear();
        }

        public static int GetSpellItemType(SpellId id) =>
            _spellToItemType.TryGetValue(id, out int type) ? type : 0;
    }
}