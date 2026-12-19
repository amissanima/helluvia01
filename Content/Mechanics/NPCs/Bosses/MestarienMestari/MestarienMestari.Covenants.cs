#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Mechanics.Perks;

namespace helluvia01.Content.NPCs.Bosses.MestarienMestari;

public sealed partial class MestarienMestari
{
    private bool _wasTargetInLastChance;
    private string? _detectedNoitaPerk;

    private GrandMasterCovenantState EvaluatePlayerCovenants(Player player)
    {
        var noitaPerks = player.GetModPlayer<PerkPlayer>().GetActiveNoitaOriginPerks();
        _detectedNoitaPerk = noitaPerks.Count > 0 ? noitaPerks[0] : null;

        return new GrandMasterCovenantState
        {
            HasXaephsMirror = HasAnyPerk(player, "Xaeph's Mirror", "XaephsMirror"),
            HasLucifashCarnage = HasAnyPerk(player, "Lucifash's Endless Carnage", "LucifashEndlessCarnage"),
            HasHereticOrFourfold = HasAnyPerk(player, "FourfoldHeresyPerk", "BlindingRaptureCovenant", "CrownOfBrittleGoldCovenant"),
            HasAngelicPerk = HasAnyPerk(player, "SavingGracePerk", "Saving Grace", "LitanyOfTheSeveredBellPerk", "ConcordatOfThePiercedHorizonPerk"),
            HasDiabolicalPerk = HasAnyPerk(player, "TunnelOfZealotryPerk", "TheMidasPact", "EdictOfZeroFrameMercyPerk", "GolgothasCadencePerk", "MarionetteOfThePaleHandPerk"),
            HasGlassCannon = HasAnyPerk(player, "GlassCannonPerk")
        };
    }

    internal static bool HasAnyPerk(Player player, params string[] names)
    {
        if (player.GetModPlayer<AxiomOrbPlayer>().IsHexNeutralized)
            return false;

        PerkPlayer perkPlayer = player.GetModPlayer<PerkPlayer>();
        for (int i = 0; i < names.Length; i++)
        {
            if (perkPlayer.GetEffectiveStacks(names[i]) > 0 || perkPlayer.HasHereticCovenant(names[i]))
                return true;
        }

        return false;
    }

    private bool DidTriggerSavingGrace(Player player)
    {
        if (player.GetModPlayer<AxiomOrbPlayer>().IsHexNeutralized)
        {
            _wasTargetInLastChance = false;
            return false;
        }

        // Срабатывает в тик завершения колеса, когда с игрока снимается заморозка и неуязвимость
        bool isActive = player.GetModPlayer<PerkPlayer>().LastChanceWheel.IsActive;
        bool justFinished = _wasTargetInLastChance && !isActive;
        _wasTargetInLastChance = isActive;
        return justFinished;
    }

    private string GetMysteriousSpawnLine(GrandMasterCovenantState covenants, int orbCount)
    {
        if (_detectedNoitaPerk != null)
        {
            string? originLine = _detectedNoitaPerk switch
            {
                "RiteOfUnfetteredCraftPerk" => "You reweave the lattice outside the quiet halls... Such arrogance cracked the stone below.",
                "LitanyOfTransmutedMatterPerk" => "The smell of altered salt and weeping brass clings to you. Did the ledger teach you that?",
                "VesselOfVolatileFormPerk" => "Your shape trembles on the edge of something small and helpless. Mind the violet spark.",
                "MantleOfAversionPerk" => "You bend the air to turn the world aside—yet geometry always collects its due.",
                "LukkiGraftPerk" => "Dark, pale limbs coiled beneath your shadow... You wandered too deep into the silent caverns.",
                "CovenantOfConcentratedIntentPerk" => "Every spark dragged inward, heavy and cruel. A familiar hunger.",
                "SanguineDraughtOfTheFlaskPerk" => "Still drinking crimson from stained glass, as if the stain ever washes out.",
                "GospelOfUniversalMalicePerk" => "Everything down here already despises you. You did not need a vow to earn it.",
                _ => null
            };

            if (originLine != null)
                return originLine;
        }

        if (covenants.HasXaephsMirror)
            return "A sliver of stolen silver... Let us see which reflection fractures first.";

        if (covenants.HasLucifashCarnage)
            return "That butcher's brand reeks of old slaughter. Come—drown the salt in crimson.";

        if (covenants.HasHereticOrFourfold)
            return "Stitching severed laws into one vessel... Your formula is an abomination.";

        if (covenants.HasGlassCannon)
            return "All edge, no vessel. Even the ancients knew how quickly thin glass shatters.";

        if (covenants.HasAngelicPerk)
            return "Borrowed light from an eye that shut millennia ago. I will unmake your cadence.";

        return orbCount switch
        {
            >= 11 => "All eleven pillars of the Sunken Work... You are no longer an intruder. You are the final variable.",
            >= 8 => "You walk the sunken spiral almost to its root. Have you forgotten why the sanctums were sealed in salt?",
            >= 4 => "So many stolen theorems humming in your veins. Let us see if your vessel can survive their weight.",
            >= 1 => "You have pried open the buried vaults... Those axioms were never meant to be carried in flesh.",
            _ => "The firmament closed its eyes epochs ago, seeker... yet the ledger of ash remains open."
        };
    }

    internal static void PulseCamera(Vector2 origin, Vector2 direction, float strength, float vibrationCps = 8f, int frames = 18)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = direction.SafeNormalize(Vector2.UnitY);
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(origin, dir, strength, vibrationCps, frames, 1600f, nameof(MestarienMestari)));
    }

    internal static void RequestScreenPostProcess(
        Vector2 focusWorldPos,
        float focusWarp,
        float fisheye,
        float edgeDepth,
        float desaturate,
        float volumetricFog,
        float blindspot,
        int nuclearBwTicks = 0,
        int pixelSortTicks = 0)
    {
        if (Main.dedServ)
            return;

        // Базовые каналы через штатный ScreenDistortionProfile
        var distortion = new ScreenDistortionProfile(
            Desaturate: desaturate,
            FocusWarp: focusWarp,
            Fisheye: fisheye,
            BlindspotIntensity: blindspot,
            EdgeDepth: edgeDepth
        );
        if (!distortion.IsEmpty)
            distortion.SubmitTo(focusWorldPos);

        // Объёмный туман идёт через NineLivesPostProcessParams
        if (volumetricFog > 0.004f)
        {
            float bw = Math.Clamp(desaturate, 0f, 1f);
            Color dark = Color.Lerp(new Color(6, 1, 8), new Color(3, 3, 3), bw);
            Color scatter = Color.Lerp(new Color(165, 16, 48), new Color(68, 68, 68), bw);

            var fogParams = new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = focusWorldPos,
                FogDensity = volumetricFog,
                FogTurbulence = 0.72f,
                FogClearRadius = 0.28f,
                FogDarkColor = dark,
                FogScatterColor = scatter
            };
            ScreenPostProcessSystem.RequestNineLivesPostProcess(in fogParams);
        }

        // TriggerNuclearBw и TriggerPixelSort работают через экспоненциальный decay, а не тики
        if (nuclearBwTicks > 0)
        {
            float decay = Math.Clamp(1.6f / nuclearBwTicks, 0.12f, 0.36f);
            ScreenPostProcessSystem.TriggerNuclearBw(focusWorldPos, strength: 1.0f, decay: decay);
        }

        if (pixelSortTicks > 0)
        {
            float decay = Math.Clamp(1.6f / pixelSortTicks, 0.10f, 0.32f);
            ScreenPostProcessSystem.TriggerPixelSort(focusWorldPos, strength: 0.95f, decay: decay);
        }
    }

    internal static void BroadcastLine(string englishText, Color color)
    {
        string formatted = $"[Mestarien Mestari]: {englishText}";
        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(formatted, color);
        else if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(formatted), color);
    }
}