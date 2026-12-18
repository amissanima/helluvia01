using System;
using Microsoft.Xna.Framework;
using helluvia01.Content.Mechanics.TinkerWands.Engine;

namespace helluvia01.Content.Mechanics.TinkerWands.Data
{
    public enum SpellId
    {
        None = 0,

        // Projectiles
        SparkBolt,
        SparkBoltTrigger,
        TriplicateBolt,
        BouncingBurst,
        LuminousDrill,
        Chainsaw,
        SmallTeleportBolt,
        CircleOfVigour,
        OmegaSawblade,
        BlackHole,
        LuminousDrillTimer,

        // Modifiers
        AddMana,
        Nolla,
        AcceleratingShot,
        HeavyShot,
        LightShot,
        DamagePlus,
        SpeedUp,
        Homing,
        PiercingShot,
        OrbitLarpa,
        ReduceRechargeTime,
        PingPongPath,
        SpiralArc,
        PhasingArc,
        Boomerang,
        ChaosLarpa,
        ExplosiveShot,
        Bloodlust,
        CriticalPlus,
        MatterEater,
        Water,
        CritOnWet,
        BloodToPower,
        DamageField,

        // Multicast & Meta
        DoubleSpell,
        QuadrupleSpell,
        Alpha,
        Gamma,
        Tau,
        AddTrigger,
        DivideBy4,
        TripleSpell,
        DivideBy10

       
    }

    public enum SpellCategory
    {
        Projectile,
        Modifier,
        Multicast,
        Meta
    }

    public sealed record WandStats(
        string Name,
        bool Shuffle,
        int SpellsPerCast,
        int BaseCastDelayTicks,
        int BaseRechargeTicks,
        float ManaMax,
        float ManaChargePerSecond,
        int Capacity,
        float BaseSpreadDegrees,
        SpellId AlwaysCast = SpellId.None
    );

    public sealed record SpellDefinition(
        SpellId Id,
        string DisplayName,
        string ShortCode,
        SpellCategory Category,
        float ManaCost,
        int CastDelayDeltaTicks,
        int RechargeDeltaTicks,
        float SpreadDeltaDegrees,
        int BaseDamage = 0,
        float BaseSpeed = 0f,
        int BaseLifetimeTicks = 60,
        int DrawCount = 0,
        int BurstCount = 1,
        bool HasTrigger = false,
        bool ResetsCastDelay = false,
        bool SpawnAtCursor = false,
        bool ScalesDamageWithSpeed = false,
        Color AccentColor = default,
        Func<int> GetProjectileType = null,
        Action<SpellCastContext> ApplyModifier = null
    );
}