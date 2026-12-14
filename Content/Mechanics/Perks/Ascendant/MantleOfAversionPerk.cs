#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record MantleOfAversionProfile(
    float SpeedThresholdRatio = 0.75f,       // Порог скорости (75% от maxRunSpeed)
    float DebuffPurgeRatePerRank = 2.5f,     // 2.5x скорость сброса дебаффов за ранг (5x на 2-м ранге)
    float StillDebuffSlowRatio = 0.50f,      // Дебаффы длятся на 50% дольше при стоянии
    int PulseCooldownTicks = 45,             // Минимальный интервал кинетического импульса (0.75 сек)
    float DeflectRadiusPx = 155f,            // Радиус отклонения слабых снарядов
    int MaxDeflectProjDamage = 150,          // Максимальный урон отклоняемого снаряда
    int BuffDurationTicks = 150,             // 2.5 сек бонуса урона после сброса дебаффа
    float DamageBonusRank1 = 0.12f,          // +12% урона на 1-м ранге
    float DamageBonusRank2 = 0.20f           // +20% урона на 2-м ранге
);

public sealed class MantleOfAversionPerk : PerkDefinition
{
    public static readonly MantleOfAversionProfile DefaultProfile = new();

    public override string DisplayName => "Mantle of Aversion";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => 2;

    public override string FlavorQuote =>
        "\"Move like mercury; neither mire, venom, nor tainted drop can cling to a cloak woven from repulsion.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Moving above 75% of your max speed sheds negative debuffs 2.5x faster per rank (5x at Rank II).",
        "Shedding a debuff emits a kinetic pulse that deflects weak projectiles and grants +12% damage (+20% at Rank II) for 2.5s."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Standing still or moving slowly causes debuffs to linger 50% longer; shed stains trail behind you as dense ash clouds that obscure pursuing projectiles."
    ];

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out MantleOfAversionPlayer mp) || mp.AshTrailIntensity <= 0.02f)
            return ScreenDistortionProfile.None;

        float a = mp.AshTrailIntensity;
        return new ScreenDistortionProfile(
            Desaturate: 0.12f * a,
            BlindspotIntensity: 0.24f * a,
            EdgeDepth: 0.18f * a
        );
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.TriggerEdgeDepth(player.MountedCenter, strength: 0.26f, radius: 1.20f, decay: 0.14f);
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out MantleOfAversionPlayer mp) || mp.RepulsionBuffTicks <= 0)
            return;

        float bonus = stacks >= 2 ? DefaultProfile.DamageBonusRank2 : DefaultProfile.DamageBonusRank1;
        player.GetDamage(DamageClass.Generic) += bonus;
    }
}

public sealed class MantleOfAversionPlayer : ModPlayer
{
    private int _pulseCooldown;
    private int _stillAccumulator;

    public int RepulsionBuffTicks { get; private set; }
    public int PulseVisualTicks { get; private set; }
    public float AshTrailIntensity { get; private set; }

    public int Stacks =>
        Player.TryGetModPlayer(out PerkPlayer pp) ? pp.GetStacks(nameof(MantleOfAversionPerk)) : 0;

    public override void OnEnterWorld()
    {
        _pulseCooldown = 0;
        _stillAccumulator = 0;
        RepulsionBuffTicks = 0;
        PulseVisualTicks = 0;
        AshTrailIntensity = 0f;
    }

    public override void PostUpdate()
    {
        int stacks = Stacks;
        if (stacks <= 0 || Player.dead || !Player.active)
        {
            RepulsionBuffTicks = 0;
            PulseVisualTicks = 0;
            AshTrailIntensity = 0f;
            return;
        }

        if (_pulseCooldown > 0) _pulseCooldown--;
        if (RepulsionBuffTicks > 0) RepulsionBuffTicks--;
        if (PulseVisualTicks > 0) PulseVisualTicks--;

        MantleOfAversionProfile cfg = MantleOfAversionPerk.DefaultProfile;
        float threshold = Math.Max(4.5f, Player.maxRunSpeed * cfg.SpeedThresholdRatio);
        float speed = Player.velocity.Length();
        bool fastMoving = speed >= threshold;

        int extraDrain = Math.Max(1, (int)MathF.Round(cfg.DebuffPurgeRatePerRank * stacks) - 1);
        bool shedAny = false;

        _stillAccumulator = (_stillAccumulator + 1) % 2;

        for (int i = 0; i < Player.MaxBuffs; i++)
        {
            int type = Player.buffType[i];
            int time = Player.buffTime[i];
            if (type <= 0 || time <= 0 || !Main.debuff[type] || BuffID.Sets.NurseCannotRemoveDebuff[type])
                continue;

            if (fastMoving)
            {
                int nextTime = time - extraDrain;
                if (nextTime <= 0)
                {
                    Player.DelBuff(i);
                    i--;
                    shedAny = true;
                }
                else
                {
                    Player.buffTime[i] = nextTime;
                    if (_pulseCooldown <= 0)
                        shedAny = true;
                }
            }
            else if (_stillAccumulator == 0)
            {
                // Стоя на месте или двигаясь медленно, дебаффы задерживаются на 50% дольше
                Player.buffTime[i] = time + 1;
            }
        }

        if (shedAny)
        {
            AshTrailIntensity = Math.Min(1f, AshTrailIntensity + 0.16f);

            if (!Main.dedServ && Main.rand.NextBool(2))
            {
                ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, Player.MountedCenter, 4, 2f, 5f);
            }

            if (_pulseCooldown <= 0)
                EmitRepulsionPulse(cfg);
        }
        else
        {
            AshTrailIntensity = Math.Max(0f, AshTrailIntensity - 0.015f);
        }
    }

    private void EmitRepulsionPulse(MantleOfAversionProfile cfg)
    {
        _pulseCooldown = cfg.PulseCooldownTicks;
        RepulsionBuffTicks = cfg.BuffDurationTicks;
        PulseVisualTicks = 20;

        float radiusSq = cfg.DeflectRadiusPx * cfg.DeflectRadiusPx;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.friendly)
                continue;

            if (p.damage > cfg.MaxDeflectProjDamage || p.width >= 38 || p.height >= 38)
                continue;

            if (Vector2.DistanceSquared(Player.MountedCenter, p.Center) <= radiusSq)
            {
                Vector2 away = (p.Center - Player.MountedCenter).SafeNormalize(Vector2.UnitX);
                p.velocity = away * Math.Max(6f, p.velocity.Length() * 0.85f);
                p.netUpdate = true;
            }
        }

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item32 with { Pitch = 0.45f, Volume = 0.65f }, Player.MountedCenter);
            ParticleSystem.SpawnBurst(ParticlePresets.AbyssAsh, Player.MountedCenter, 12, 4f, 9f);
        }
    }
}

public sealed class MantleOfAversionVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 23;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out MantleOfAversionPlayer mp) &&
        mp.Stacks > 0 && mp.PulseVisualTicks > 0;

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.UnregisterScenePass(this);
    }

    public override void PostDrawTiles()
    {
        if (!IsActive || ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        DrawRepulsionWave(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawRepulsionWave(sb, targetTransform);
    }

    private static void DrawRepulsionWave(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        MantleOfAversionPlayer mp = lp.GetModPlayer<MantleOfAversionPlayer>();
        float t = 1f - (mp.PulseVisualTicks / 20f);
        float alpha = MathF.Sin(t * MathHelper.Pi);
        float diam = MathHelper.Lerp(48f, MantleOfAversionPerk.DefaultProfile.DeflectRadiusPx * 2f, t);

        Vector2 screenPos = lp.MountedCenter - Main.screenPosition;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        sb.Draw(ring, screenPos, null, EffectDrawing.Surface(new Color(14, 4, 8), 0.72f * alpha),
            0f, ring.Size() * 0.5f, (diam * 1.04f) / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, screenPos, null, EffectDrawing.Emission(new Color(255, 205, 85), 0.85f * alpha),
            0f, ring.Size() * 0.5f, diam / ring.Width, SpriteEffects.None, 0f);

        sb.End();
    }
}