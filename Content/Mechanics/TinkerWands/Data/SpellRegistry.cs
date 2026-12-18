using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;

namespace helluvia01.Content.Mechanics.TinkerWands.Data
{
    public static class SpellRegistry
    {
        private static readonly Dictionary<SpellId, SpellDefinition> _definitions = new()
        {
            // --- PROJECTILES ---
            [SpellId.SparkBolt] = new SpellDefinition(
                Id: SpellId.SparkBolt,
                DisplayName: "Spark Bolt",
                ShortCode: "Spark",
                Category: SpellCategory.Projectile,
                ManaCost: 5f,
                CastDelayDeltaTicks: 3,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: -1f,
                BaseDamage: 65,
                BaseSpeed: 18f,
                BaseLifetimeTicks: 48,
                AccentColor: new Color(185, 110, 255),
                GetProjectileType: ModContent.ProjectileType<BasicNoitaProjectile>
            ),

            [SpellId.SparkBoltTrigger] = new SpellDefinition(
                Id: SpellId.SparkBoltTrigger,
                DisplayName: "Spark Bolt with Trigger",
                ShortCode: "SparkTrig",
                Category: SpellCategory.Projectile,
                ManaCost: 10f,
                CastDelayDeltaTicks: 3,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: -1f,
                BaseDamage: 55,
                BaseSpeed: 18f,
                BaseLifetimeTicks: 48,
                HasTrigger: true,
                AccentColor: new Color(215, 130, 255),
                GetProjectileType: ModContent.ProjectileType<BasicNoitaProjectile>
            ),

            [SpellId.TriplicateBolt] = new SpellDefinition(
                Id: SpellId.TriplicateBolt,
                DisplayName: "Triplicate Bolt",
                ShortCode: "Trip3",
                Category: SpellCategory.Projectile,
                ManaCost: 20f,
                CastDelayDeltaTicks: 8,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 8f,
                BaseDamage: 48,
                BaseSpeed: 16f,
                BaseLifetimeTicks: 36,
                BurstCount: 3,
                AccentColor: new Color(255, 145, 70),
                GetProjectileType: ModContent.ProjectileType<BasicNoitaProjectile>
            ),

            [SpellId.BouncingBurst] = new SpellDefinition(
                Id: SpellId.BouncingBurst,
                DisplayName: "Bouncing Burst",
                ShortCode: "Bounce",
                Category: SpellCategory.Projectile,
                ManaCost: 5f,
                CastDelayDeltaTicks: -2,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 2f,
                BaseDamage: 45,
                BaseSpeed: 13f,
                BaseLifetimeTicks: 180,
                ScalesDamageWithSpeed: true,
                AccentColor: new Color(110, 255, 140),
                GetProjectileType: ModContent.ProjectileType<BouncingBurstProjectile>
            ),

            [SpellId.LuminousDrill] = new SpellDefinition(
                Id: SpellId.LuminousDrill,
                DisplayName: "Luminous Drill",
                ShortCode: "Lumi",
                Category: SpellCategory.Projectile,
                ManaCost: 10f,
                CastDelayDeltaTicks: -12,
                RechargeDeltaTicks: -10,
                SpreadDeltaDegrees: 0f,
                BaseDamage: 145,
                BaseSpeed: 1f,
                BaseLifetimeTicks: 8,
                ResetsCastDelay: true,
                AccentColor: new Color(90, 245, 255),
                GetProjectileType: ModContent.ProjectileType<LuminousDrillProjectile>
            ),

            [SpellId.Chainsaw] = new SpellDefinition(
                Id: SpellId.Chainsaw,
                DisplayName: "Chainsaw",
                ShortCode: "Saw",
                Category: SpellCategory.Projectile,
                ManaCost: 1f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: -10,
                SpreadDeltaDegrees: 6f,
                BaseDamage: 90,
                BaseSpeed: 4f,
                BaseLifetimeTicks: 4,
                ResetsCastDelay: true,
                AccentColor: new Color(255, 175, 70),
                GetProjectileType: ModContent.ProjectileType<BasicNoitaProjectile>
            ),

            [SpellId.SmallTeleportBolt] = new SpellDefinition(
                Id: SpellId.SmallTeleportBolt,
                DisplayName: "Small Teleport Bolt",
                ShortCode: "Tele",
                Category: SpellCategory.Projectile,
                ManaCost: 40f,
                CastDelayDeltaTicks: 3,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                BaseDamage: 0,
                BaseSpeed: 22f,
                BaseLifetimeTicks: 18,
                AccentColor: new Color(110, 255, 195),
                GetProjectileType: ModContent.ProjectileType<BasicNoitaProjectile>
            ),

            [SpellId.CircleOfVigour] = new SpellDefinition(
                Id: SpellId.CircleOfVigour,
                DisplayName: "Circle of Vigour",
                ShortCode: "CoV",
                Category: SpellCategory.Projectile,
                ManaCost: 80f,
                CastDelayDeltaTicks: 6,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                BaseDamage: 0,
                BaseSpeed: 0f,
                BaseLifetimeTicks: 120,
                AccentColor: new Color(90, 255, 150),
                GetProjectileType: ModContent.ProjectileType<CircleOfVigourProjectile>
            ),

            [SpellId.OmegaSawblade] = new SpellDefinition(
                Id: SpellId.OmegaSawblade,
                DisplayName: "Omega Sawblade",
                ShortCode: "ΩSaw",
                Category: SpellCategory.Projectile,
                ManaCost: 60f,
                CastDelayDeltaTicks: 14,
                RechargeDeltaTicks: 12,
                SpreadDeltaDegrees: 0f,
                BaseDamage: 320,
                BaseSpeed: 12f,
                BaseLifetimeTicks: 600,
                SpawnAtCursor: true,
                AccentColor: new Color(235, 40, 60),
                GetProjectileType: ModContent.ProjectileType<OmegaSawbladeProjectile>
            ),

            [SpellId.BlackHole] = new SpellDefinition(
                Id: SpellId.BlackHole,
                DisplayName: "Black Hole",
                ShortCode: "BHole",
                Category: SpellCategory.Projectile,
                ManaCost: 140f,
                CastDelayDeltaTicks: 18,
                RechargeDeltaTicks: 20,
                SpreadDeltaDegrees: 0f,
                BaseDamage: 0,
                BaseSpeed: 3.2f,
                BaseLifetimeTicks: 380,
                AccentColor: new Color(165, 85, 255),
                GetProjectileType: ModContent.ProjectileType<BlackHoleProjectile>
            ),

            // --- MODIFIERS ---
            [SpellId.AddMana] = new SpellDefinition(
                Id: SpellId.AddMana,
                DisplayName: "Add Mana",
                ShortCode: "+Mana",
                Category: SpellCategory.Modifier,
                ManaCost: -30f,
                CastDelayDeltaTicks: 10,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(75, 170, 255)
            ),

            [SpellId.Nolla] = new SpellDefinition(
                Id: SpellId.Nolla,
                DisplayName: "Nolla",
                ShortCode: "Nolla",
                Category: SpellCategory.Modifier,
                ManaCost: 0f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(240, 240, 255),
                ApplyModifier: ctx => ctx.IsNolla = true
            ),

            [SpellId.AcceleratingShot] = new SpellDefinition(
                Id: SpellId.AcceleratingShot,
                DisplayName: "Accelerating Shot",
                ShortCode: "Accel",
                Category: SpellCategory.Modifier,
                ManaCost: 20f,
                CastDelayDeltaTicks: 4,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(100, 235, 255),
                ApplyModifier: ctx =>
                {
                    ctx.IsAccelerating = true;
                    ctx.SpeedMultiplier *= 0.45f;
                }
            ),

            [SpellId.HeavyShot] = new SpellDefinition(
                Id: SpellId.HeavyShot,
                DisplayName: "Heavy Shot",
                ShortCode: "Heavy",
                Category: SpellCategory.Modifier,
                ManaCost: 7f,
                CastDelayDeltaTicks: 6,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 4f,
                AccentColor: new Color(235, 65, 80),
                ApplyModifier: ctx =>
                {
                    ctx.DamageFlatBonus += 120;
                    ctx.DamageMultiplier *= 1.45f;
                    ctx.SpeedMultiplier *= 0.45f;
                    ctx.IsHeavyVisual = true;
                }
            ),

            [SpellId.LightShot] = new SpellDefinition(
                Id: SpellId.LightShot,
                DisplayName: "Light Shot",
                ShortCode: "Light",
                Category: SpellCategory.Modifier,
                ManaCost: 5f,
                CastDelayDeltaTicks: -2,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: -2f,
                AccentColor: new Color(190, 255, 240),
                ApplyModifier: ctx =>
                {
                    ctx.SpeedMultiplier *= 1.65f;
                    ctx.DamageMultiplier *= 0.85f;
                }
            ),

            [SpellId.DamagePlus] = new SpellDefinition(
                Id: SpellId.DamagePlus,
                DisplayName: "Damage Plus",
                ShortCode: "+Dmg",
                Category: SpellCategory.Modifier,
                ManaCost: 5f,
                CastDelayDeltaTicks: 3,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 95, 95),
                ApplyModifier: ctx => ctx.DamageFlatBonus += 85
            ),

            [SpellId.SpeedUp] = new SpellDefinition(
                Id: SpellId.SpeedUp,
                DisplayName: "Speed Up",
                ShortCode: "Spd+",
                Category: SpellCategory.Modifier,
                ManaCost: 3f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: -3f,
                AccentColor: new Color(130, 225, 255),
                ApplyModifier: ctx => ctx.SpeedMultiplier *= 1.55f
            ),

            [SpellId.Homing] = new SpellDefinition(
                Id: SpellId.Homing,
                DisplayName: "Homing",
                ShortCode: "Home",
                Category: SpellCategory.Modifier,
                ManaCost: 45f,
                CastDelayDeltaTicks: 2,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 120, 220),
                ApplyModifier: ctx => ctx.IsHoming = true
            ),

            [SpellId.PiercingShot] = new SpellDefinition(
                Id: SpellId.PiercingShot,
                DisplayName: "Piercing Shot",
                ShortCode: "Pierce",
                Category: SpellCategory.Modifier,
                ManaCost: 85f,
                CastDelayDeltaTicks: 4,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 65, 115),
                ApplyModifier: ctx =>
                {
                    ctx.IsPiercing = true;
                    ctx.DamageMultiplier *= 0.8f;
                }
            ),

            [SpellId.OrbitLarpa] = new SpellDefinition(
                Id: SpellId.OrbitLarpa,
                DisplayName: "Orbit Larpa",
                ShortCode: "Larpa",
                Category: SpellCategory.Modifier,
                ManaCost: 65f,
                CastDelayDeltaTicks: 10,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 195, 75),
                ApplyModifier: ctx => ctx.HasOrbitLarpa = true
            ),

            [SpellId.ReduceRechargeTime] = new SpellDefinition(
                Id: SpellId.ReduceRechargeTime,
                DisplayName: "Reduce Recharge Time",
                ShortCode: "-Rech",
                Category: SpellCategory.Modifier,
                ManaCost: 12f,
                CastDelayDeltaTicks: -10,
                RechargeDeltaTicks: -20,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(120, 200, 255)
            ),

            // --- MULTICAST & META ---
            [SpellId.DoubleSpell] = new SpellDefinition(
                Id: SpellId.DoubleSpell,
                DisplayName: "Double Spell",
                ShortCode: "x2",
                Category: SpellCategory.Multicast,
                ManaCost: 2f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 2f,
                DrawCount: 2,
                AccentColor: new Color(255, 225, 110)
            ),

            [SpellId.QuadrupleSpell] = new SpellDefinition(
                Id: SpellId.QuadrupleSpell,
                DisplayName: "Quadruple Spell",
                ShortCode: "x4",
                Category: SpellCategory.Multicast,
                ManaCost: 5f,
                CastDelayDeltaTicks: 2,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 4f,
                DrawCount: 4,
                AccentColor: new Color(255, 200, 90)
            ),

            [SpellId.Alpha] = new SpellDefinition(
                Id: SpellId.Alpha,
                DisplayName: "Alpha",
                ShortCode: "Α",
                Category: SpellCategory.Meta,
                ManaCost: 40f,
                CastDelayDeltaTicks: 6,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 210, 120)
            ),

            [SpellId.Gamma] = new SpellDefinition(
                Id: SpellId.Gamma,
                DisplayName: "Gamma",
                ShortCode: "Γ",
                Category: SpellCategory.Meta,
                ManaCost: 40f,
                CastDelayDeltaTicks: 6,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 210, 120)
            ),

            [SpellId.Tau] = new SpellDefinition(
                Id: SpellId.Tau,
                DisplayName: "Tau",
                ShortCode: "Τ",
                Category: SpellCategory.Meta,
                ManaCost: 90f,
                CastDelayDeltaTicks: 10,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 185, 95)
            ),

            [SpellId.AddTrigger] = new SpellDefinition(
                Id: SpellId.AddTrigger,
                DisplayName: "Add Trigger",
                ShortCode: "+Trig",
                Category: SpellCategory.Meta,
                ManaCost: 10f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 115, 215)
            ),
            [SpellId.PingPongPath] = new SpellDefinition(
            Id: SpellId.PingPongPath,
            DisplayName: "Ping-Pong Path",
            ShortCode: "PingP",
            Category: SpellCategory.Modifier,
            ManaCost: 0f,
            CastDelayDeltaTicks: 0,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(130, 255, 220),
            ApplyModifier: ctx =>
            {
                ctx.IsPingPong = true;
                ctx.LifetimeBonusTicks += 25;
            }
        ),

        [SpellId.SpiralArc] = new SpellDefinition(
            Id: SpellId.SpiralArc,
            DisplayName: "Spiral Arc",
            ShortCode: "Spiral",
            Category: SpellCategory.Modifier,
            ManaCost: 5f,
            CastDelayDeltaTicks: 0,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(180, 140, 255),
            ApplyModifier: ctx =>
            {
                ctx.IsSpiralArc = true;
                ctx.DamageFlatBonus += 25;
                ctx.LifetimeBonusTicks += 45;
            }
        ),

        [SpellId.PhasingArc] = new SpellDefinition(
            Id: SpellId.PhasingArc,
            DisplayName: "Phasing Arc",
            ShortCode: "Phase",
            Category: SpellCategory.Modifier,
            ManaCost: 15f,
            CastDelayDeltaTicks: 2,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(120, 190, 255),
            ApplyModifier: ctx =>
            {
                ctx.IsPhasing = true;
                ctx.LifetimeBonusTicks += 35;
            }
        ),

        [SpellId.Boomerang] = new SpellDefinition(
            Id: SpellId.Boomerang,
            DisplayName: "Boomerang",
            ShortCode: "Boom",
            Category: SpellCategory.Modifier,
            ManaCost: 10f,
            CastDelayDeltaTicks: 0,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(255, 200, 120),
            ApplyModifier: ctx =>
            {
                ctx.IsBoomerang = true;
                ctx.DamageFlatBonus += 95;
                ctx.SpeedMultiplier *= 1.25f;
                ctx.LifetimeBonusTicks += 35;
            }
        ),

        [SpellId.ChaosLarpa] = new SpellDefinition(
            Id: SpellId.ChaosLarpa,
            DisplayName: "Chaos Larpa",
            ShortCode: "CLarpa",
            Category: SpellCategory.Modifier,
            ManaCost: 90f,
            CastDelayDeltaTicks: 14,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(255, 110, 200),
            ApplyModifier: ctx => ctx.HasChaosLarpa = true
        ),

        [SpellId.ExplosiveShot] = new SpellDefinition(
            Id: SpellId.ExplosiveShot,
            DisplayName: "Explosive Projectile",
            ShortCode: "Expl",
            Category: SpellCategory.Modifier,
            ManaCost: 35f,
            CastDelayDeltaTicks: 6,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 2f,
            AccentColor: new Color(255, 130, 50),
            ApplyModifier: ctx =>
            {
                ctx.IsExplosive = true;
                ctx.DamageFlatBonus += 60;
            }
        ),

        [SpellId.Bloodlust] = new SpellDefinition(
            Id: SpellId.Bloodlust,
            DisplayName: "Bloodlust",
            ShortCode: "Blood",
            Category: SpellCategory.Modifier,
            ManaCost: 10f,
            CastDelayDeltaTicks: 0,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 5f,
            AccentColor: new Color(210, 20, 40),
            ApplyModifier: ctx =>
            {
                ctx.DamageFlatBonus += 220;
                ctx.DamageMultiplier *= 1.5f;
                ctx.FriendlyFire = true;
                ctx.IsHeavyVisual = true;
            }
        ),

        [SpellId.CriticalPlus] = new SpellDefinition(
            Id: SpellId.CriticalPlus,
            DisplayName: "Critical Plus",
            ShortCode: "Crit+",
            Category: SpellCategory.Modifier,
            ManaCost: 15f,
            CastDelayDeltaTicks: 0,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(255, 70, 70),
            ApplyModifier: ctx => ctx.CritChanceBonus += 45
        ),

        [SpellId.MatterEater] = new SpellDefinition(
            Id: SpellId.MatterEater,
            DisplayName: "Matter Eater",
            ShortCode: "Eat",
            Category: SpellCategory.Modifier,
            ManaCost: 40f,
            CastDelayDeltaTicks: 4,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(170, 255, 120),
            ApplyModifier: ctx => ctx.IsMatterEater = true
        ),

        [SpellId.DivideBy4] = new SpellDefinition(
            Id: SpellId.DivideBy4,
            DisplayName: "Divide By 4",
            ShortCode: "÷4",
            Category: SpellCategory.Meta,
            ManaCost: 70f,
            CastDelayDeltaTicks: 10,
            RechargeDeltaTicks: 0,
            SpreadDeltaDegrees: 0f,
            AccentColor: new Color(255, 235, 130)
        ),
        [SpellId.LuminousDrillTimer] = new SpellDefinition(
                Id: SpellId.LuminousDrillTimer,
                DisplayName: "Luminous Drill with Timer",
                ShortCode: "LumiT",
                Category: SpellCategory.Projectile,
                ManaCost: 30f,
                CastDelayDeltaTicks: -12,
                RechargeDeltaTicks: -10,
                SpreadDeltaDegrees: 0f,
                BaseDamage: 145,
                BaseSpeed: 1f,
                BaseLifetimeTicks: 8,
                HasTrigger: true,
                ResetsCastDelay: true,
                AccentColor: new Color(115, 255, 240),
                GetProjectileType: ModContent.ProjectileType<LuminousDrillProjectile>
            ),

            [SpellId.Water] = new SpellDefinition(
                Id: SpellId.Water,
                DisplayName: "Water",
                ShortCode: "Water",
                Category: SpellCategory.Modifier,
                ManaCost: 0f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(65, 165, 255),
                ApplyModifier: ctx => ctx.AppliesWet = true
            ),

            [SpellId.CritOnWet] = new SpellDefinition(
                Id: SpellId.CritOnWet,
                DisplayName: "Critical on Wet",
                ShortCode: "WetCr",
                Category: SpellCategory.Modifier,
                ManaCost: 15f,
                CastDelayDeltaTicks: 0,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(70, 210, 255),
                ApplyModifier: ctx => ctx.CritOnWetBonus += 100
            ),

            [SpellId.BloodToPower] = new SpellDefinition(
                Id: SpellId.BloodToPower,
                DisplayName: "Blood to Power",
                ShortCode: "BldPwr",
                Category: SpellCategory.Modifier,
                ManaCost: 20f,
                CastDelayDeltaTicks: 4,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(220, 18, 46),
                ApplyModifier: ctx =>
                {
                    ctx.DamageFlatBonus += 260;
                    ctx.BloodSacrificePercent += 0.05f;
                    ctx.IsHeavyVisual = true;
                }
            ),

            [SpellId.DamageField] = new SpellDefinition(
                Id: SpellId.DamageField,
                DisplayName: "Damage Field",
                ShortCode: "DmgFld",
                Category: SpellCategory.Modifier,
                ManaCost: 35f,
                CastDelayDeltaTicks: 4,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 90, 175),
                ApplyModifier: ctx => ctx.DamageFieldStacks++
            ),

            [SpellId.TripleSpell] = new SpellDefinition(
                Id: SpellId.TripleSpell,
                DisplayName: "Triple Spell",
                ShortCode: "x3",
                Category: SpellCategory.Multicast,
                ManaCost: 3f,
                CastDelayDeltaTicks: 1,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 3f,
                DrawCount: 3,
                AccentColor: new Color(255, 215, 100)
            ),

            [SpellId.DivideBy10] = new SpellDefinition(
                Id: SpellId.DivideBy10,
                DisplayName: "Divide By 10",
                ShortCode: "÷10",
                Category: SpellCategory.Meta,
                ManaCost: 180f,
                CastDelayDeltaTicks: 24,
                RechargeDeltaTicks: 0,
                SpreadDeltaDegrees: 0f,
                AccentColor: new Color(255, 240, 150)
            ),
            
        };
        

        public static SpellDefinition Get(SpellId id) =>
            _definitions.TryGetValue(id, out var def) ? def : null;
        public static IEnumerable<SpellDefinition> AllDefinitions => _definitions.Values;
    }
}