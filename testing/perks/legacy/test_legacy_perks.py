"""Source integration checks where Terraria hook execution needs a loaded mod/world."""
from pathlib import Path
import re
import unittest

PERKS = Path(__file__).resolve().parents[3] / "Content" / "Mechanics" / "Perks"


def source(path):
    return (PERKS / path).read_text(encoding="utf-8-sig")


class LegacyPerkIntegration(unittest.TestCase):
    def test_static_profane_penalties_resolve_neutral_deltas_in_current_hooks(self):
        cases = {
            'BloodiedVanguardPerk.cs': ('MaxLifeMultiplier',),
            'CrossMod/ApostateVirtuosoPerk.cs': ('MaxLifeMultiplier', 'DefenseMultiplier'),
            'FrenziedChoirPerk.cs': ('DamageMultiplier',),
            'GildedBallistaPerk.cs': ('MaxLifeMultiplier', 'MoveSpeedMultiplier'),
            'GossamerShroudPerk.cs': ('DefenseMultiplier', 'EndurancePenalty'),
            'HollowVesselPerk.cs': ('MaxLifeMultiplier', 'MaxManaMultiplier', 'MoveSpeedMultiplier'),
            'IroncladReliquaryPerkю.cs': ('MoveSpeedPenalty', 'WingTimeMultiplier'),
            'LeadenCenserPerk.cs': ('AttackSpeedMultiplier',),
            'SeveredConduitPerk.cs': ('MaxManaMultiplier',),
            'TemperedGalePerk.cs': ('DamageReductionPenaltyPerStack', 'DefensePenaltyPerStack'),
        }
        for file, stats in cases.items():
            perk = Path(file).stem.removesuffix('ю')
            for stat in stats:
                with self.subTest(perk=perk, stat=stat):
                    amount = f'1f - {stat}' if stat.endswith('Multiplier') else rf'(?:profile\.)?{stat}'
                    self.assertRegex(source(f'Profane/{file}'),
                                     rf'PerkStatPipeline\.ResolveDownside\(player, nameof\({perk}\), "\w+", {amount}')
            self.assertNotIn('PerkStatPipeline.Resolve(', source(f'Profane/{file}'))

    def test_cataclysmic_intrinsic_tolls_are_hooked(self):
        cases = {
            'GlassCanon.cs': ('MaxLife', 'Defense', 'IncomingDamage', 'Vision'),
            'BloodShepherdPlayer.cs': ('CloudDamage', 'CloudSlow'),
            'FourfoldHeresyPlayer.cs': ('ClassStatLoss',),
            'LukkiGraftPerk.cs': ('UntetheredWingTime', 'Vision'),
            'TollingOfIronBasilicaPerk.cs': ('UseTime', 'Vision'),
            'VesperOfShatteredHorizonPerk.cs': ('DeadzoneDamage', 'DeadzoneIncomingDamage', 'Vision'),
            'ZenithMeridianPlayer.cs': ('BeamBurn',),
            'ZenithMeridianPerk.cs': ('Vision',),
        }
        for file, stats in cases.items():
            for stat in stats:
                with self.subTest(file=file, stat=stat):
                    self.assertRegex(source(f'Cataclysmic/{file}'), rf'ResolveDownside\([^,]+, nameof\(\w+\), "{stat}", ')

    def test_diabolical_numeric_tolls_are_hooked(self):
        cases = {
            'CataractOfGracePerk.cs': ('Vision',),
            'CovenantOfNineLivesPlayer.cs': ('DamageDecay', 'CritDecay', 'SpeedDecay'),
            'CovenantOfNineLivesVisualSystem.cs': ('Vision',),
            'EdictOfZeroFrameMercyPlayer.cs': ('ImmunityLost',),
            'ZeroFrameMercyGlobalProjectile.cs': ('ExtraProjectileDamage',),
            'FalseProphetsGospelPlayer.cs': ('WardConsumption', 'Vision'),
            'GolhothasCandecePlayer.cs': ('CrescendoDamageTaken', 'DisarmDuration'),
            'GospelOfUniversalMalicePerk.cs': ('HostileProjectileSpeed',),
            'LitanyOfTransmutedMatterPerk.cs': ('HostileWaveAmplitude', 'Vision'),
            'MarionetteOfThePaleHandPlayer.cs': ('WingDrain', 'StretchDrain', 'CrushDrain'),
            'JudasTwinPlayer.cs': ('TwinDamageTransfer',),
            'StalkerPlayer.cs': ('UnmarkedVulnerability',),
            'TheMidasPact.cs': ('WealthDamageLoss', 'WealthMoveSpeedLoss', 'IncomingDamage', 'DeathBurn'),
            'TriadOfPerditionPlayer.cs': ('RingBloodPrice', 'CooldownVulnerability'),
            'TunnelOfZealotryPerk.cs': ('TurnBloodPrice', 'TurnChargeLoss', 'Vision'),
            "Xaeph'sMirrorPerk.cs": ('HostileReflectionDamage', 'Vision'),
            'VesselOfVolatileFormPerk.cs': ('PolymorphTime', 'PolymorphDefenseLoss', 'Vision'),
        }
        for file, stats in cases.items():
            for stat in stats:
                with self.subTest(file=file, stat=stat):
                    self.assertRegex(source(f'Diabolical/{file}'), rf'ResolveDownside\([^,]+, nameof\(\w+\), "{stat}", ')

    def test_mercy_retains_fraction_of_the_hit_specific_immunity_slot(self):
        mercy = source('Diabolical/EdictOfZeroFrameMercyPlayer.cs').split('public override void PostHurt(')[-1]
        self.assertIn('info.CooldownCounter', mercy)
        self.assertRegex(mercy, r'Player\.hurtCooldowns\[slot\] = \(int\)MathF\.Round\(Player\.hurtCooldowns\[slot\] \* remaining\)')

    def test_hostile_projectile_state_is_reconstructed_on_receivers(self):
        for file, state in (('FalseProphetsGospelPlayer.cs', 'IsPhantom'),
                            ('LitanyOfTransmutedMatterPerk.cs', '_hostileWaveAmplitude')):
            with self.subTest(file=file):
                text = source(f'Diabolical/{file}')
                self.assertRegex(text, r'SendExtraAI\([^\n]*\)[\s\S]*?\.Write(?:Bit)?\(' + state + r'\)')
                self.assertRegex(text, r'ReceiveExtraAI\([^\n]*\)[\s\S]*?' + state + r' = \w+\.Read')

    def test_seraph_ages_before_the_client_only_particle_branch(self):
        post_ai = source('Cataclysmic/BloodShepherdPlayer.cs').split('public override void PostAI(')[1]
        self.assertLess(post_ai.index('--_seraphRemainingTicks'), post_ai.index('if (!Main.dedServ)'))

    def test_basilica_damage_is_owner_only_and_sends_strikes(self):
        toll = source('Cataclysmic/TollingOfIronBasilicaPerk.cs').split('public void TryTriggerBasilicaToll')[1].split('internal void DrawRings')[0]
        self.assertIn('Player.whoAmI != Main.myPlayer', toll)
        self.assertIn('NetMessage.SendStrikeNPC(npc, waveHit)', toll)

    def test_impact_shader_presets_are_triggered_at_gameplay_centers(self):
        glass = source('Cataclysmic/GlassCanon.cs')
        volatile = source('Diabolical/VesselOfVolatileFormPerk.cs')
        self.assertIn('LegacyPerkImpactVisuals.EmitGlassShatter(player.MountedCenter, info.HitDirection)', glass)
        self.assertIn('LegacyPerkImpactVisuals.EmitUnbindingNova(Player.MountedCenter, cfg.UnbindingNovaRadiusPx)', volatile)
        visual = source('Cataclysmic/LegacyPerkImpactVisuals.cs')
        self.assertIn('EffectDrawing.DrawLegacyPerkImpact', visual)
        self.assertNotIn('ScreenPostProcessSystem', visual)

    def test_stateful_profane_tolls_are_hooked(self):
        veil = source('Profane/CinderVeilPlayer.cs')
        self.assertIn('"Defense"', veil)
        self.assertRegex(veil, r'ResolveDownside\(Player, nameof\(CinderVeilStepPerk\), "AshSmoke", 1f\)')
        tempo = source('Profane/HemorrhagicTempoPlayer.cs')
        self.assertRegex(tempo, r'ResolveDownside\(Player, nameof\(HemorrhagicTempoPerk\), "LifeDrain", ')


if __name__ == '__main__':
    unittest.main()
