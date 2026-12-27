#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// ПКМ-аура God of Lightning — 3D штормовое кольцо цепной молнии вокруг игрока:
/// - Длится 12 секунд (720 тиков), каждое попадание по игроку снимает 5 секунд (300 тиков);
/// - Снижает получаемый урон на 30%;
/// - Увеличивает скорость бега на +25%;
/// - Полностью восстанавливает время полёта при активации и увеличивает максимальный flightTime на +50%;
/// - Каждые 40 тиков бьёт цепной молнией всех врагов ближе 300px!
/// </summary>
public sealed class GodOfLightningStormPlayer : ModPlayer
{
    public struct ActiveZapVisual
    {
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private readonly List<ActiveZapVisual> _activeZaps = new(16);

    private int _remainingTicks;
    private int _maxDurationTicks = 720;
    private int _zapTimer;
    private int _baseWeaponDamage;
    private float _baseKnockback;
    private float _screenEffectScale = 1f;
    private bool _refillFlightPending;
    private StormRingAuraProfile _profile = new();

    public bool IsActive => _remainingTicks > 0;
    public int RemainingTicks => _remainingTicks;
    public float RemainingRatio => _maxDurationTicks > 0 ? Math.Clamp(_remainingTicks / (float)_maxDurationTicks, 0f, 1f) : 0f;
    public IReadOnlyList<ActiveZapVisual> ActiveZaps => _activeZaps;

    public void Activate(StormRingAuraProfile profile, int baseWeaponDamage, float baseKnockback, float weaponScreenScale)
    {
        _profile = profile;
        _maxDurationTicks = Math.Max(60, profile.BaseDurationTicks);
        _remainingTicks = _maxDurationTicks;
        _zapTimer = 8; // Первый удар быстро после активации, затем каждые 40 тиков
        _baseWeaponDamage = Math.Max(1, baseWeaponDamage);
        _baseKnockback = baseKnockback;
        _screenEffectScale = weaponScreenScale;
        _refillFlightPending = true;

        // Полностью восстанавливаем время полёта сразу
        if (Player.wingTimeMax > 0)
            Player.wingTime = Player.wingTimeMax * (1f + profile.WingFlightBonus);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.20f, Volume = 0.95f }, Player.Center);
            SoundEngine.PlaySound(SoundID.Thunder with { Pitch = 0.25f, Volume = 0.70f }, Player.Center);

            EffectDrawing.SpawnParallaxNeedleWave(
                Player.Center,
                count: 34,
                minSpeed: 12f,
                maxSpeed: 36f,
                glowColor: new Color(64, 186, 255),
                coreColor: Color.White,
                drag: 0.90f,
                minLife: 11,
                maxLife: 22,
                lengthScale: 1.45f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, Player.Center, 12, 3f, 11f, 1.15f, 1.95f);
            WeaponScreenEffectSystem.TriggerFisheye(Player, Player.Center, strength: -0.28f, radius: 0.65f, decay: 0.16f, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
            WeaponScreenEffectSystem.RequestSoftScreenFlash(Player, new Color(115, 220, 255), peakAlpha: 0.16f, fadeInTicks: 1, fadeOutTicks: 9, worldCenter: Player.Center, item: Player.HeldItem, weaponBaseScale: _screenEffectScale);
        }
    }

    public override void UpdateDead()
    {
        _remainingTicks = 0;
        _activeZaps.Clear();
    }

    public override void OnEnterWorld()
    {
        _remainingTicks = 0;
        _activeZaps.Clear();
    }

    public override void PostUpdateEquips()
    {
        if (!IsActive)
            return;

        // +50% максимального времени полёта крыльев
        if (Player.wingTimeMax > 0)
        {
            Player.wingTimeMax = (int)MathF.Round(Player.wingTimeMax * (1f + _profile.WingFlightBonus));
            if (_refillFlightPending)
            {
                Player.wingTime = Player.wingTimeMax;
                _refillFlightPending = false;
            }
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!IsActive)
            return;

        // +25% скорости бега
        float mult = 1f + _profile.RunSpeedBonus;
        Player.moveSpeed += _profile.RunSpeedBonus;
        Player.maxRunSpeed *= mult;
        Player.accRunSpeed *= mult;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IsActive)
            modifiers.FinalDamage *= (1f - _profile.DamageReductionRatio);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!IsActive)
            return;

        // -5 секунд за каждое попадание по игроку
        _remainingTicks = Math.Max(0, _remainingTicks - _profile.HitDurationPenaltyTicks);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = -0.35f, Volume = 0.72f }, Player.Center);
            ParticleSystem.SpawnBurst(EffectDrawing.StormNeedleParticle, Player.Center, 12, 4f, 13f, 0.9f, 1.5f);
            if (_remainingTicks == 0)
                CombatText.NewText(Player.Hitbox, new Color(145, 215, 255), "Storm Ring Shattered", dramatic: false);
        }
    }

    public override void PostUpdate()
    {
        // Обновляем визуальные дуги цепной молнии
        for (int i = _activeZaps.Count - 1; i >= 0; i--)
        {
            ActiveZapVisual z = _activeZaps[i];
            z.Age++;
            if (z.Age >= z.MaxAge)
                _activeZaps.RemoveAt(i);
            else
                _activeZaps[i] = z;
        }

        if (!IsActive)
            return;

        _remainingTicks--;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Player.Center, new Vector3(0.42f, 0.95f, 1.55f));
            if (_remainingTicks % 4 == 0)
            {
                float a = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 ringPos = Player.Center + new Vector2(MathF.Cos(a) * 62f, MathF.Sin(a) * 28f);
                ParticleSystem.Spawn(
                    EffectDrawing.StormNeedleParticle,
                    ringPos,
                    new Vector2(-MathF.Sin(a), MathF.Cos(a) * 0.45f) * Main.rand.NextFloat(3f, 7f),
                    scaleMult: Main.rand.NextFloat(0.6f, 1.05f),
                    lifetimeOverride: 10
                );
            }
        }

        _zapTimer--;
        if (_zapTimer <= 0)
        {
            _zapTimer = Math.Max(10, _profile.ZapIntervalTicks);
            PerformStormRingChainZap();
        }
    }

    private void PerformStormRingChainZap()
    {
        float radius = _profile.ZapRadiusPx;
        float radiusSq = radius * radius;
        Vector2 center = Player.Center;

        // Ищем всех врагов ближе 300px, сортируем по дистанции, чтобы цепная молния красиво прыгала от ближайшего к следующим!
        var targets = new List<(NPC Npc, float DistSq)>(8);
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0 || !npc.CanBeChasedBy())
                continue;

            Vector2 closest = Vector2.Clamp(center, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
            float dSq = Vector2.DistanceSquared(center, closest);
            if (dSq <= radiusSq)
                targets.Add((npc, dSq));
        }

        if (targets.Count == 0)
            return;

        targets.Sort((a, b) => a.DistSq.CompareTo(b.DistSq));

        int zapDamage = Math.Max(1, (int)MathF.Round(_baseWeaponDamage * _profile.ZapDamageMultiplier));
        int critChance = (int)Player.GetTotalCritChance(DamageClass.Ranged);
        Vector2 prevPoint = center;

        for (int i = 0; i < targets.Count; i++)
        {
            NPC npc = targets[i].Npc;
            if (Player.whoAmI == Main.myPlayer)
            {
                bool crit = Main.rand.Next(100) < critChance;
                int hitDir = npc.Center.X >= center.X ? 1 : -1;
                Player.ApplyDamageToNPC(npc, zapDamage, _baseKnockback * 0.35f, hitDir, crit, DamageClass.Ranged);
            }

            if (!Main.dedServ)
            {
                _activeZaps.Add(new ActiveZapVisual
                {
                    StartWorld = prevPoint,
                    EndWorld = npc.Center,
                    Age = 0,
                    MaxAge = 14,
                    Seed = Main.rand.NextFloat(1f, 999f)
                });

                ParticleSystem.SpawnBurst(EffectDrawing.StormNeedleParticle, npc.Center, 8, 4f, 12f, 0.85f, 1.35f);
                ParticleSystem.SpawnBurst(EffectDrawing.StormStarParticle, npc.Center, 3, 2f, 7f, 0.9f, 1.5f);
            }

            prevPoint = npc.Center;
        }

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.38f, Volume = 0.62f }, center);
    }
}

/// <summary>
/// Задняя полусфера 3D-кольца цепной молнии (за спиной персонажа).
/// </summary>
public sealed class GodOfLightningStormBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.active
        && !drawInfo.drawPlayer.dead
        && drawInfo.drawPlayer.TryGetModPlayer(out GodOfLightningStormPlayer sp)
        && sp.IsActive;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out GodOfLightningStormPlayer sp) || !sp.IsActive)
            return;

        EffectDrawing.DrawGodOfLightningStormRing(
            Main.spriteBatch,
            drawInfo.drawPlayer.Center,
            sp.RemainingRatio,
            frontHalf: false,
            activeZaps: null,
            Main.GameViewMatrix.TransformationMatrix
        );
    }
}

/// <summary>
/// Передняя полусфера 3D-кольца цепной молнии + разряды по врагам (поверх персонажа).
/// </summary>
public sealed class GodOfLightningStormFrontLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.active
        && !drawInfo.drawPlayer.dead
        && drawInfo.drawPlayer.TryGetModPlayer(out GodOfLightningStormPlayer sp)
        && (sp.IsActive || sp.ActiveZaps.Count > 0);

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out GodOfLightningStormPlayer sp))
            return;

        EffectDrawing.DrawGodOfLightningStormRing(
            Main.spriteBatch,
            drawInfo.drawPlayer.Center,
            sp.IsActive ? sp.RemainingRatio : 0f,
            frontHalf: true,
            activeZaps: sp.ActiveZaps,
            Main.GameViewMatrix.TransformationMatrix
        );
    }
}
