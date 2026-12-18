#nullable enable
using System;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.TinkerWands.Systems
{
    public class TinkerWandCrossMod : ModSystem
    {
        private static bool _initialized;

        public static Mod? CalamityMod { get; private set; }
        public static Mod? InfernumMod { get; private set; }
        public static Mod? RagnarokMod { get; private set; }
        public static Mod? FargoSoulsMod { get; private set; }

        public static bool HasCalamity => Ensure().Calamity;
        public static bool HasInfernum => Ensure().Infernum;
        public static bool HasRagnarok => Ensure().Ragnarok;
        public static bool HasFargoSouls => Ensure().Fargo;

        // Кэш ID слитков Calamity для адаптивного крафта TrueSampoWand
        public static int CosmiliteBarType { get; private set; }
        public static int AuricBarType { get; private set; }
        public static int UelibloomBarType { get; private set; }

        // Кэш ID эндгейм-боссов и их Treasure Bags из Calamity
        public static int ProvidenceNpcType { get; private set; }
        public static int PolterghastNpcType { get; private set; }
        public static int DevourerOfGodsHeadType { get; private set; }
        public static int YharonNpcType { get; private set; }
        public static int SupremeCalamitasNpcType { get; private set; }

        public static int ProvidenceBagType { get; private set; }
        public static int PolterghastBagType { get; private set; }
        public static int DevourerOfGodsBagType { get; private set; }
        public static int YharonBagType { get; private set; }
        public static int SupremeCalamitasBagType { get; private set; }

        public override void PostSetupContent() => EnsureInitialized();

        public override void Unload()
        {
            _initialized = false;
            CalamityMod = null;
            InfernumMod = null;
            RagnarokMod = null;
            FargoSoulsMod = null;

            CosmiliteBarType = 0;
            AuricBarType = 0;
            UelibloomBarType = 0;

            ProvidenceNpcType = 0;
            PolterghastNpcType = 0;
            DevourerOfGodsHeadType = 0;
            YharonNpcType = 0;
            SupremeCalamitasNpcType = 0;

            ProvidenceBagType = 0;
            PolterghastBagType = 0;
            DevourerOfGodsBagType = 0;
            YharonBagType = 0;
            SupremeCalamitasBagType = 0;
        }

        private static (bool Calamity, bool Infernum, bool Ragnarok, bool Fargo) Ensure()
        {
            EnsureInitialized();
            return (CalamityMod != null, InfernumMod != null, RagnarokMod != null, FargoSoulsMod != null);
        }

        public static void EnsureInitialized()
        {
            if (_initialized)
                return;

            _initialized = true;

            if (ModLoader.TryGetMod("CalamityMod", out Mod cal))
                CalamityMod = cal;
            if (ModLoader.TryGetMod("InfernumMode", out Mod inf))
                InfernumMod = inf;
            if (ModLoader.TryGetMod("RagnarokMod", out Mod rag))
                RagnarokMod = rag;
            if (ModLoader.TryGetMod("FargowiltasSouls", out Mod fargo))
                FargoSoulsMod = fargo;

            if (CalamityMod != null)
            {
                CosmiliteBarType = FindItemType(CalamityMod, "CosmiliteBar");
                AuricBarType = FindItemType(CalamityMod, "AuricBar");
                UelibloomBarType = FindItemType(CalamityMod, "UelibloomBar");

                ProvidenceNpcType = FindNpcType(CalamityMod, "Providence");
                PolterghastNpcType = FindNpcType(CalamityMod, "Polterghast");
                DevourerOfGodsHeadType = FindNpcType(CalamityMod, "DevourerofGodsHead");
                YharonNpcType = FindNpcType(CalamityMod, "Yharon");
                SupremeCalamitasNpcType = FindNpcType(CalamityMod, "SupremeCalamitas", "SupremeWitchCalamitas");

                ProvidenceBagType = FindItemType(CalamityMod, "ProvidenceBag");
                PolterghastBagType = FindItemType(CalamityMod, "PolterghastBag");
                DevourerOfGodsBagType = FindItemType(CalamityMod, "DevourerofGodsBag");
                YharonBagType = FindItemType(CalamityMod, "YharonBag");
                SupremeCalamitasBagType = FindItemType(CalamityMod, "CalamitasCoffer", "SupremeCalamitasBag");
            }
        }

        /// <summary>
        /// Проверяет, активирована ли сложность Infernum в текущем мире (безопасно через Mod.Call).
        /// </summary>
        public static bool IsInfernumDifficultyActive()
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

        /// <summary>
        /// Автоматический множитель урона Noita-заклинаний под установленные контент-моды.
        /// В соло-режиме = 1.0x; с Calamity = 1.12x; с Infernum / Ragnarok / Fargo = 1.25x.
        /// </summary>
        public static float GetSpellDamageMultiplier()
        {
            EnsureInitialized();

            if (IsInfernumDifficultyActive() || RagnarokMod != null || FargoSoulsMod != null)
                return 1.25f;

            if (CalamityMod != null)
                return 1.12f;

            return 1.0f;
        }

        private static int FindItemType(Mod mod, params string[] internalNames)
        {
            foreach (string name in internalNames)
            {
                if (mod.TryFind(name, out ModItem item))
                    return item.Type;
            }
            return 0;
        }

        private static int FindNpcType(Mod mod, params string[] internalNames)
        {
            foreach (string name in internalNames)
            {
                if (mod.TryFind(name, out ModNPC npc))
                    return npc.Type;
            }
            return 0;
        }
    }
}