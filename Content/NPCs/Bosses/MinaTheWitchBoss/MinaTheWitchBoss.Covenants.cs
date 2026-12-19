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

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    private MinaCovenantState EvaluatePlayerCovenants(Player player)
    {
        PerkPlayer perkPlayer = player.GetModPlayer<PerkPlayer>();
        var noitaPerks = perkPlayer.GetActiveNoitaOriginPerks();
        string? detectedNoita = noitaPerks.Count > 0 ? noitaPerks[0] : null;

        bool HasAny(params string[] names)
        {
            if (player.GetModPlayer<AxiomOrbPlayer>().IsHexNeutralized)
                return false;
            for (int i = 0; i < names.Length; i++)
            {
                if (perkPlayer.GetEffectiveStacks(names[i]) > 0 || perkPlayer.HasHereticCovenant(names[i]))
                    return true;
            }
            return false;
        }

        return new MinaCovenantState
        {
            HasXaephsMirror = HasAny("Xaeph's Mirror", "XaephsMirror"),
            HasLucifashCarnage = HasAny("Lucifash's Endless Carnage", "LucifashEndlessCarnage"),
            HasHereticOrFourfold = HasAny("FourfoldHeresyPerk", "BlindingRaptureCovenant", "CrownOfBrittleGoldCovenant"),
            HasAngelicPerk = HasAny("SavingGracePerk", "Saving Grace"),
            HasGlassCannon = HasAny("GlassCannonPerk"),
            DetectedNoitaPerk = detectedNoita
        };
    }

    private string GetMinaSpawnLine(MinaCovenantState cov, int orbCount)
    {
        if (cov.DetectedNoitaPerk != null)
        {
            string? line = cov.DetectedNoitaPerk switch
            {
                "RiteOfUnfetteredCraftPerk" => "Wait... you tinker with wands outside the Holy Mountain? Okay, now I'm jealous.",
                "VesselOfVolatileFormPerk" => "Careful with that pink flask. I spent three loops as a sheep before figuring it out.",
                "SanguineDraughtOfTheFlaskPerk" => "Hey! Hands off my crimson potions—wait, you actually drink that stuff?",
                _ => null
            };
            if (line != null)
                return line;
        }

        if (cov.HasXaephsMirror)
            return "A stolen reflection? Let's see how fast my palm cracks it.";

        return orbCount switch
        {
            >= 11 => "Eleven Axiom Orbs humming behind your ribs... That amulet wasn't meant for a souvenir.",
            >= 8 => "Eight hidden truths already? Fine—let's turn this sky into gold and glass.",
            >= 4 => "Ooh, you've been cracking the buried axioms! My turn to test what they taught you.",
            >= 1 => "One axiom awakened... You noticed the geometry behind the red stone, didn't you?",
            _ => "No axioms yet? Cute. Don't blink—I'm faster without a wand."
        };
    }

    internal static void PulseCamera(Vector2 origin, Vector2 direction, float strength, float vibrationCps = 10f, int frames = 16)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = direction.SafeNormalize(Vector2.UnitY);
        Main.instance.CameraModifiers.Add(new PunchCameraModifier(origin, dir, strength, vibrationCps, frames, 1800f, nameof(MinaTheWitchBoss)));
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
        int pixelSortTicks = 0,
        int invertTicks = 0)
    {
        if (Main.dedServ)
            return;

        var distortion = new ScreenDistortionProfile(
            Desaturate: desaturate,
            FocusWarp: focusWarp,
            Fisheye: fisheye,
            BlindspotIntensity: blindspot,
            EdgeDepth: edgeDepth
        );
        if (!distortion.IsEmpty)
            distortion.SubmitTo(focusWorldPos);

        if (volumetricFog > 0.004f)
        {
            float bw = Math.Clamp(desaturate, 0f, 1f);
            Color dark = Color.Lerp(new Color(12, 3, 22), new Color(4, 2, 6), bw);
            Color scatter = Color.Lerp(new Color(168, 38, 225), new Color(210, 22, 58), bw);

            ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
            {
                Active = true,
                PlayerWorldCenter = focusWorldPos,
                FogDensity = volumetricFog,
                FogTurbulence = 0.85f,
                FogClearRadius = 0.28f,
                FogDarkColor = dark,
                FogScatterColor = scatter
            });
        }

        if (nuclearBwTicks > 0)
            ScreenPostProcessSystem.TriggerNuclearBw(focusWorldPos, strength: 1.0f, contrast: 5.8f, flashBoost: 0.30f, decay: Math.Clamp(1.6f / nuclearBwTicks, 0.12f, 0.36f));

        if (pixelSortTicks > 0)
            ScreenPostProcessSystem.TriggerPixelSort(focusWorldPos, strength: 0.96f, angle: -0.35f, threshold: 0.15f, streakLength: 0.22f, decay: Math.Clamp(1.6f / pixelSortTicks, 0.10f, 0.32f));

        if (invertTicks > 0)
            ScreenPostProcessSystem.TriggerPureInvert(invertTicks);
    }

    internal static void BroadcastLine(string englishText, Color color)
    {
        string formatted = $"[Mina]: {englishText}";
        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(formatted, color);
        else if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(formatted), color);
    }
}
