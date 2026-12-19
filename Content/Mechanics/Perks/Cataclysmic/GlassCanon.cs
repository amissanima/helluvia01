#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class GlassCannonPerk : PerkDefinition
    {
        public const float DamageMultiplier = 1.28f;         // +28% мультипликативного урона (сбалансировано под Fargo/Ragnarok)
        public const float CritChanceBonus = 12f;            // +12% шанса крита
        public const float AttackSpeedBonus = 0.10f;         // +10% скорости атаки

        public const float MaxLifeMultiplier = 0.65f;        // -35% макс. HP
        public const float DefenseMultiplier = 0.65f;        // -35% защиты
        public const float IncomingDamageMultiplier = 1.20f; // +20% входящего урона

        public override string DisplayName => "Glass Cannon";
        public override PerkRarity Rarity => PerkRarity.Cataclysmic;
        public override int MaxStacks => 1;

        public override string FlavorQuote =>
            "\"Perfection requires no armor—only that you strike before the vessel shatters.\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "1.28x total weapon damage, +12% critical strike chance, and +10% attack speed"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces maximum life (-35%) and defense (-35%)",
            "Increases incoming damage taken by +20%"
        };

        public override ScreenDistortionProfile PassiveDistortion => new(
            Desaturate: 0.12f,
            BlindspotIntensity: 0.14f
        );

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0)
                return ScreenDistortionProfile.None;

            float hpRatio = player.statLifeMax2 > 0
                ? Math.Clamp(player.statLife / (float)player.statLifeMax2, 0f, 1f)
                : 1f;
            float danger = 1f - hpRatio;
            float toll = PerkStatPipeline.ResolveDownside(player, nameof(GlassCannonPerk), "Vision", 1f);

            return new ScreenDistortionProfile(
                Desaturate: MathHelper.Lerp(0.10f, 0.34f, danger) * toll,
                FocusWarp: MathHelper.Lerp(0.04f, 0.22f, danger) * toll,
                BlindspotIntensity: MathHelper.Lerp(0.12f, 0.32f, danger) * toll
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 38 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.38f, radius: 0.85f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(255, 195, 155),
                peakAlpha: 0.14f,
                fadeInTicks: 2,
                fadeOutTicks: 14,
                worldCenter: player.MountedCenter
            );
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            player.GetCritChance(DamageClass.Generic) += CritChanceBonus;
            player.GetAttackSpeed(DamageClass.Generic) += AttackSpeedBonus;

            float lifeLoss = PerkStatPipeline.ResolveDownside(player, nameof(GlassCannonPerk), "MaxLife", 1f - MaxLifeMultiplier);
            if (lifeLoss > 0f)
                player.statLifeMax2 = Math.Clamp((int)MathF.Round(player.statLifeMax2 * (1f - lifeLoss)), Math.Min(20, player.statLifeMax2), player.statLifeMax2);
            player.statDefense *= Math.Max(0f, 1f - PerkStatPipeline.ResolveDownside(player, nameof(GlassCannonPerk), "Defense", 1f - DefenseMultiplier));
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (stacks > 0)
                damage *= DamageMultiplier;
        }

        public override void ModifyIncomingDamage(Player player, ref Player.HurtModifiers modifiers, int stacks)
        {
            if (stacks > 0)
                modifiers.FinalDamage *= 1f + PerkStatPipeline.ResolveDownside(player, nameof(GlassCannonPerk), "IncomingDamage", IncomingDamageMultiplier - 1f);
        }

        public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
        {
            if (stacks <= 0 || Main.dedServ)
                return;

            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.25f, Volume = 0.72f }, player.Center);

            for (int i = 0; i < 14; i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(5.2f, 5.2f);
                int dustType = i % 3 == 0 ? DustID.CrimsonTorch : DustID.Glass;
                Dust d = Dust.NewDustPerfect(player.Center, dustType, vel, Alpha: 40, Scale: Main.rand.NextFloat(1.0f, 1.45f));
                d.noGravity = i % 3 == 0;
            }

            LegacyPerkImpactVisuals.EmitGlassShatter(player.MountedCenter, info.HitDirection);
        }
    }
}