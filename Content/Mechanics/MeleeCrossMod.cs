#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Единый мягкий кросс-мод слой для всех 50 melee-оружий helluvia01.
/// Автоматически подхватывает Calamity, Infernum, Ragnarok, Thorium и Fargo's Souls без жёстких зависимостей.
/// Если контент-мод не установлен — рецепты и лут бесшовно откатываются к ванильным эквивалентам.
/// </summary>
public sealed class MeleeCrossMod : ModSystem
{
    private static bool _initialized;

    public static Mod? CalamityMod { get; private set; }
    public static Mod? InfernumMod { get; private set; }
    public static Mod? RagnarokMod { get; private set; }
    public static Mod? ThoriumMod { get; private set; }
    public static Mod? FargoSoulsMod { get; private set; }

    public static bool HasCalamity => Ensure().Calamity;
    public static bool HasInfernum => Ensure().Infernum;
    public static bool HasRagnarok => Ensure().Ragnarok;
    public static bool HasThorium => Ensure().Thorium;
    public static bool HasFargoSouls => Ensure().Fargo;

    private static readonly Dictionary<string, int> _itemCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, int> _npcCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, int> _tileCache = new(StringComparer.OrdinalIgnoreCase);

    public override void PostSetupContent() => EnsureInitialized();

    public override void Unload()
    {
        _initialized = false;
        CalamityMod = null;
        InfernumMod = null;
        RagnarokMod = null;
        ThoriumMod = null;
        FargoSoulsMod = null;
        _itemCache.Clear();
        _npcCache.Clear();
        _tileCache.Clear();
    }

    private static (bool Calamity, bool Infernum, bool Ragnarok, bool Thorium, bool Fargo) Ensure()
    {
        EnsureInitialized();
        return (CalamityMod != null, InfernumMod != null, RagnarokMod != null, ThoriumMod != null, FargoSoulsMod != null);
    }

    public static void EnsureInitialized()
    {
        if (_initialized)
            return;

        _initialized = true;
        ModLoader.TryGetMod("CalamityMod", out Mod? cal);
        ModLoader.TryGetMod("InfernumMode", out Mod? inf);
        ModLoader.TryGetMod("RagnarokMod", out Mod? rag);
        ModLoader.TryGetMod("ThoriumMod", out Mod? thor);
        ModLoader.TryGetMod("FargowiltasSouls", out Mod? fargo);

        CalamityMod = cal;
        InfernumMod = inf;
        RagnarokMod = rag;
        ThoriumMod = thor;
        FargoSoulsMod = fargo;
    }

    public static bool IsInfernumActive()
    {
        EnsureInitialized();
        if (InfernumMod == null)
            return false;

        try
        {
            return InfernumMod.Call("GetInfernumActive") is true;
        }
        catch
        {
            return false;
        }
    }

    public static int FindItem(Mod? mod, params string[] internalNames)
    {
        EnsureInitialized();
        if (mod == null || internalNames.Length == 0)
            return 0;

        foreach (string name in internalNames)
        {
            string key = $"{mod.Name}:{name}";
            if (_itemCache.TryGetValue(key, out int cached))
            {
                if (cached > 0)
                    return cached;
                continue;
            }

            int resolved = mod.TryFind(name, out ModItem item) ? item.Type : 0;
            _itemCache[key] = resolved;
            if (resolved > 0)
                return resolved;
        }

        return 0;
    }

    public static int FindNpc(Mod? mod, params string[] internalNames)
    {
        EnsureInitialized();
        if (mod == null || internalNames.Length == 0)
            return 0;

        foreach (string name in internalNames)
        {
            string key = $"{mod.Name}:{name}";
            if (_npcCache.TryGetValue(key, out int cached))
            {
                if (cached > 0)
                    return cached;
                continue;
            }

            int resolved = mod.TryFind(name, out ModNPC npc) ? npc.Type : 0;
            _npcCache[key] = resolved;
            if (resolved > 0)
                return resolved;
        }

        return 0;
    }

    public static int FindTile(Mod? mod, params string[] internalNames)
    {
        EnsureInitialized();
        if (mod == null || internalNames.Length == 0)
            return 0;

        foreach (string name in internalNames)
        {
            string key = $"{mod.Name}:{name}";
            if (_tileCache.TryGetValue(key, out int cached))
            {
                if (cached > 0)
                    return cached;
                continue;
            }

            int resolved = mod.TryFind(name, out ModTile tile) ? tile.Type : 0;
            _tileCache[key] = resolved;
            if (resolved > 0)
                return resolved;
        }

        return 0;
    }

    public static int CalamityItem(params string[] names) => FindItem(CalamityMod, names);
    public static int ThoriumItem(params string[] names) => FindItem(ThoriumMod, names);
    public static int RagnarokItem(params string[] names) => FindItem(RagnarokMod, names);

    public static int CalamityNpc(params string[] names) => FindNpc(CalamityMod, names);
    public static int ThoriumNpc(params string[] names) => FindNpc(ThoriumMod, names);
    public static int RagnarokNpc(params string[] names) => FindNpc(RagnarokMod, names);

    public static int CalamityTile(params string[] names) => FindTile(CalamityMod, names);
    public static int ThoriumTile(params string[] names) => FindTile(ThoriumMod, names);

    /// <summary>
    /// Добавляет к рецепту ингредиент из Calamity/Thorium/Ragnarok, если мод установлен;
    /// иначе аккуратно подставляет ванильный фоллбек.
    /// </summary>
    public static Recipe AddCrossModIngredient(
        Recipe recipe,
        int moddedItemType,
        int moddedCount,
        int vanillaFallbackItemId,
        int vanillaFallbackCount)
    {
        if (moddedItemType > 0)
            recipe.AddIngredient(moddedItemType, moddedCount);
        else if (vanillaFallbackItemId > 0 && vanillaFallbackCount > 0)
            recipe.AddIngredient(vanillaFallbackItemId, vanillaFallbackCount);

        return recipe;
    }

    /// <summary>
    /// Добавляет модовую станцию крафта (например CosmicAnvil / DraedonsForge),
    /// либо откатывается к ванильной станции.
    /// </summary>
    public static Recipe AddCrossModTile(Recipe recipe, int moddedTileType, int vanillaFallbackTileId)
    {
        recipe.AddTile(moddedTileType > 0 ? moddedTileType : vanillaFallbackTileId);
        return recipe;
    }

    /// <summary>
    /// Упрощённый хелпер для добавления шансового дропа с босса (Classic) или из его Treasure Bag.
    /// </summary>
    public static void TryAddBossLoot(
        NPC npc,
        NPCLoot npcLoot,
        int targetNpcType,
        int itemType,
        int chanceDenominator = 3)
    {
        if (targetNpcType > 0 && npc.type == targetNpcType)
            npcLoot.Add(ItemDropRule.ByCondition(new Conditions.NotExpert(), itemType, chanceDenominator));
    }

    public static void TryAddBagLoot(
        Item bagItem,
        ItemLoot itemLoot,
        int targetBagType,
        int itemType,
        int chanceDenominator = 3)
    {
        if (targetBagType > 0 && bagItem.type == targetBagType)
            itemLoot.Add(ItemDropRule.Common(itemType, chanceDenominator));
    }
}
