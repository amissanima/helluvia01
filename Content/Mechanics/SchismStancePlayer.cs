#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Microsoft.Xna.Framework.Graphics;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;

namespace helluvia01.Content.Mechanics;

public enum SchismStance : byte
{
    Black = 0, // Obsidian Vigil: мобильность, защита, хил, полёт, взрыв 125px при убийстве
    Red = 1    // Crimson Zeal: стеклянная пушка, +35% урона, +25% крита, 25% пробитие брони!
}

/// <summary>
/// Управляет двумя стойками оккультного арбалета Schism:
/// - Моментальное переключение ПКМ БЕЗ КД;
/// - ДВА НЕЗАВИСИМЫХ КД ЛКМ (0.8с для Чёрной и 0.8с для Красной стойки);
/// - Связка Чёрная -> Красная: выстрел Чёрным заряжает следующий Красный выстрел на 150% взрыв при попадании!
/// </summary>
public sealed class SchismStancePlayer : ModPlayer
{
    private SchismStance _stance = SchismStance.Black;
    private int _blackLmbCdTicks;
    private int _redLmbCdTicks;
    private int _blackLmbMaxCd = 48;
    private int _redLmbMaxCd = 48;
    private int _swapPulseTicks;
    private int _blackToRedPrimeTicks;
    private bool _wasRmbDown;
    private bool _inKillExplosion;

    public SchismStance Stance => _stance;
    public bool IsRedStance => _stance == SchismStance.Red;
    public bool IsBlackStance => _stance == SchismStance.Black;
    public bool IsBlackToRedPrimed => _blackToRedPrimeTicks > 0;

    public int BlackLmbCooldownTicks => _blackLmbCdTicks;
    public int RedLmbCooldownTicks => _redLmbCdTicks;
    public float BlackReady01 => _blackLmbMaxCd > 0 ? Math.Clamp(1f - _blackLmbCdTicks / (float)_blackLmbMaxCd, 0f, 1f) : 1f;
    public float RedReady01 => _redLmbMaxCd > 0 ? Math.Clamp(1f - _redLmbCdTicks / (float)_redLmbMaxCd, 0f, 1f) : 1f;
    public float SwapPulse01 => Math.Clamp(_swapPulseTicks / 16f, 0f, 1f);

    public bool IsHoldingSchism =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Schism>();

    public bool IsActiveStanceReady() => IsRedStance ? _redLmbCdTicks <= 0 : _blackLmbCdTicks <= 0;

    public int GetActiveStanceRemainingCd() => IsRedStance ? _redLmbCdTicks : _blackLmbCdTicks;

    public void StartStanceLmbCooldown(bool redStance, int ticks)
    {
        int cd = Math.Max(1, ticks);
        if (redStance)
        {
            _redLmbCdTicks = cd;
            _redLmbMaxCd = cd;
        }
        else
        {
            _blackLmbCdTicks = cd;
            _blackLmbMaxCd = cd;
        }
    }

    /// <summary>
    /// Фиксирует выстрел: выстрел Чёрным праймит следующий Красный выстрел на 150% взрыв;
    /// выстрел Красным потребляет этот прайм и возвращает true!
    /// </summary>
    public bool OnCrossShotAndConsumeCombo(bool isRedShot, int primeDurationTicks)
    {
        if (!isRedShot)
        {
            _blackToRedPrimeTicks = Math.Max(60, primeDurationTicks);
            return false;
        }

        if (_blackToRedPrimeTicks > 0)
        {
            _blackToRedPrimeTicks = 0;
            return true;
        }

        return false;
    }

    public void ToggleStanceInstant()
    {
        _stance = IsRedStance ? SchismStance.Black : SchismStance.Red;
        _swapPulseTicks = 16;

        if (!Main.dedServ)
        {
            Vector2 center = Player.MountedCenter;
            SoundEngine.PlaySound(
                IsRedStance
                    ? SoundID.Item74 with { Pitch = 0.25f, Volume = 0.78f }
                    : SoundID.Item103 with { Pitch = 0.35f, Volume = 0.78f },
                center
            );
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = IsRedStance ? -0.10f : 0.45f, Volume = 0.65f }, center);

            EffectDrawing.SpawnSchismStanceSwap(center, IsRedStance);

            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(
                    Player.Hitbox,
                    IsRedStance ? new Color(255, 76, 98) : new Color(216, 224, 244),
                    IsRedStance ? "CRIMSON ZEAL" : "OBSIDIAN VIGIL",
                    dramatic: false
                );
            }
        }
    }

    private SchismProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Schism>())?.Schism ?? new SchismProfile();

    public override void ResetEffects()
    {
        if (_blackLmbCdTicks > 0) _blackLmbCdTicks--;
        if (_redLmbCdTicks > 0) _redLmbCdTicks--;
        if (_swapPulseTicks > 0) _swapPulseTicks--;
        if (_blackToRedPrimeTicks > 0) _blackToRedPrimeTicks--;
    }

    public override void PostUpdate()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        bool rmbDown = Main.mouseRight && !Player.mouseInterface && !Main.mapFullscreen;
        bool rmbJustPressed = rmbDown && !_wasRmbDown;
        _wasRmbDown = rmbDown;

        if (rmbJustPressed && IsHoldingSchism && !Player.CCed && !Player.noItems)
            ToggleStanceInstant();
    }

    public override void PostUpdateEquips()
    {
        if (!IsHoldingSchism)
            return;

        SchismProfile cfg = GetConfig();

        if (IsBlackStance)
        {
            Player.endurance += cfg.BlackDamageReduction;
            if (Player.wingTimeMax > 0)
                Player.wingTimeMax = (int)MathF.Round(Player.wingTimeMax * (1f + cfg.BlackFlightTimeBonus));
        }
        else
        {
            Player.GetDamage<OccultDamageClass>() *= cfg.RedDamageMultiplier;
            Player.GetCritChance<OccultDamageClass>() += cfg.RedCritChanceBonus;
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!IsHoldingSchism)
            return;

        SchismProfile cfg = GetConfig();

        if (IsBlackStance)
        {
            Player.moveSpeed += cfg.BlackMoveSpeedBonus;
            Player.maxRunSpeed *= 1f + cfg.BlackMoveSpeedBonus;
            Player.runAcceleration *= 1f + cfg.BlackMoveSpeedBonus;
        }
        else
        {
            Player.moveSpeed -= cfg.RedMoveSpeedPenalty;
            Player.maxRunSpeed *= 1f - cfg.RedMoveSpeedPenalty;
            Player.runAcceleration *= 1f - cfg.RedMoveSpeedPenalty;
        }
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!IsHoldingSchism || !IsRedStance)
            return;

        SchismProfile cfg = GetConfig();
        modifiers.FinalDamage *= 1f + cfg.RedIncomingDamagePenalty;
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (!IsHoldingSchism || healValue <= 0)
            return;

        SchismProfile cfg = GetConfig();
        if (IsBlackStance)
            healValue = Math.Max(1, (int)MathF.Round(healValue * (1f + cfg.BlackHealPotionBonus)));
        else
            healValue = Math.Max(1, (int)MathF.Round(healValue * (1f - cfg.RedHealPotionPenalty)));
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsHoldingSchism && IsRedStance)
        {
            SchismProfile cfg = GetConfig();
            modifiers.ScalingArmorPenetration += cfg.RedArmorPenRatio;
        }
    }

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsHoldingSchism && IsRedStance)
        {
            SchismProfile cfg = GetConfig();
            modifiers.ScalingArmorPenetration += cfg.RedArmorPenRatio;
        }
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        TryTriggerBlackStanceKillExplosion(target, Math.Max(damageDone, proj.damage));
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        TryTriggerBlackStanceKillExplosion(target, Math.Max(damageDone, item.damage));
    }

    private void TryTriggerBlackStanceKillExplosion(NPC killedTarget, int sourceDamage)
    {
        if (_inKillExplosion || !IsHoldingSchism || !IsBlackStance)
            return;
        if (killedTarget.life > 0 || killedTarget.friendly || NPCID.Sets.CountsAsCritter[killedTarget.type])
            return;

        SchismProfile cfg = GetConfig();
        Vector2 epic = killedTarget.Center;
        float radius = cfg.BlackKillExplosionRadiusPx;
        float radiusSq = radius * radius;

        if (Player.whoAmI == Main.myPlayer)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Math.Max(sourceDamage, Player.GetWeaponDamage(Player.HeldItem)) * cfg.BlackKillExplosionDamageMult));
            int critChance = (int)Player.GetTotalCritChance<OccultDamageClass>();

            _inKillExplosion = true;
            try
            {
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    if (i == killedTarget.whoAmI) continue;
                    NPC npc = Main.npc[i];
                    if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                        continue;

                    Vector2 closest = Vector2.Clamp(epic, npc.Hitbox.TopLeft(), npc.Hitbox.BottomRight());
                    if (Vector2.DistanceSquared(epic, closest) > radiusSq)
                        continue;

                    bool crit = Main.rand.Next(100) < critChance;
                    int hitDir = npc.Center.X >= epic.X ? 1 : -1;
                    Player.ApplyDamageToNPC(npc, blastDmg, 5.2f, hitDir, crit, ModContent.GetInstance<OccultDamageClass>());
                }
            }
            finally
            {
                _inKillExplosion = false;
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.20f, Volume = 0.78f }, epic);
            EffectDrawing.SpawnSchismBlackKillExplosion(epic, radius);
        }
    }

    public override void UpdateDead()
    {
        _blackLmbCdTicks = 0;
        _redLmbCdTicks = 0;
        _swapPulseTicks = 0;
        _blackToRedPrimeTicks = 0;
        _wasRmbDown = false;
        _inKillExplosion = false;
    }

    public override void OnEnterWorld()
    {
        _stance = SchismStance.Black;
        _blackLmbCdTicks = 0;
        _redLmbCdTicks = 0;
        _swapPulseTicks = 0;
        _blackToRedPrimeTicks = 0;
        _wasRmbDown = false;
        _inKillExplosion = false;
    }
}

public sealed class SchismStanceAuraLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.BackAcc);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.shadow == 0f
        && drawInfo.drawPlayer.active
        && !drawInfo.drawPlayer.dead
        && !drawInfo.drawPlayer.invis
        && drawInfo.drawPlayer.TryGetModPlayer(out SchismStancePlayer ssp)
        && ssp.IsHoldingSchism;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        if (!p.TryGetModPlayer(out SchismStancePlayer ssp))
            return;

        float time = Main.GlobalTimeWrappedHourly;
        bool isRed = ssp.IsRedStance;
        float beat = EffectDrawing.EvaluateHeartbeatPulse(time, isRed ? 2.15f : 1.35f);
        float haloR = 38f + 7f * beat + 14f * ssp.SwapPulse01;
        Vector2 sc = drawInfo.Position - Main.screenPosition + p.Size * 0.5f + p.bodyPosition;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D shock = EffectDrawing.SoftShockwaveRing;
        Texture2D hex = EffectDrawing.CursedHexSeal;

        Color pitchBlack = new(6, 4, 10);
        Color mainCol = isRed ? new Color(242, 22, 52) : new Color(196, 208, 236);

        drawInfo.DrawDataCache.Add(new DrawData(
            bloom, sc, null,
            EffectDrawing.Surface(isRed ? new Color(18, 2, 5) : pitchBlack, isRed ? 0.55f : 0.72f),
            0f, bloom.Size() * 0.5f, (haloR * 2.55f) / bloom.Width, SpriteEffects.None, 0
        ));
        drawInfo.DrawDataCache.Add(new DrawData(
            bloom, sc, null,
            EffectDrawing.Emission(mainCol, (isRed ? 0.34f : 0.22f) + 0.20f * beat),
            0f, bloom.Size() * 0.5f, (haloR * 2.35f) / bloom.Width, SpriteEffects.None, 0
        ));

        if (isRed)
        {
            drawInfo.DrawDataCache.Add(new DrawData(
                hex, sc, null,
                EffectDrawing.Emission(mainCol, 0.52f + 0.28f * beat),
                time * 1.8f, hex.Size() * 0.5f, (haloR * 2.15f) / hex.Width, SpriteEffects.None, 0
            ));
        }
        else
        {
            drawInfo.DrawDataCache.Add(new DrawData(
                shock, sc, null,
                EffectDrawing.Surface(pitchBlack, 0.85f),
                -time * 1.4f, shock.Size() * 0.5f, (haloR * 2.18f) / shock.Width, SpriteEffects.None, 0
            ));
            drawInfo.DrawDataCache.Add(new DrawData(
                shock, sc, null,
                EffectDrawing.Emission(mainCol, 0.55f + 0.22f * beat),
                -time * 1.4f, shock.Size() * 0.5f, (haloR * 2.08f) / shock.Width, SpriteEffects.None, 0
            ));
        }
    }
}
