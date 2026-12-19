#nullable enable
using System;
using System.IO;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record TransmutedMatterProfile(
    int ShiftIntervalTicks = 1920,           // 32 сек боя между сдвигами реальности
    int ShiftDurationTicks = 720,            // 12 сек длительности сдвига
    float ShiftDamageMultiplier = 1.28f,     // 1.28x урона во время сдвига
    float ShiftMoveSpeedBonus = 0.18f,       // +18% скорости движения
    float LiquidInfusedBonusRatio = 0.24f,   // +24% доп. урона при пролёте сквозь жидкости/испарения
    float LiquidArmorIgnore = 0.25f,         // Игнорирует 25% защиты цели
    float HostileWaveChance = 0.25f,         // 25% вражеских снарядов получают волновую траекторию
    int LiquidScanRadiusTiles = 42           // Радиус сканирования жидкостей вокруг экрана
);

public sealed class LitanyOfTransmutedMatterPerk : PerkDefinition
{
    public static readonly TransmutedMatterProfile DefaultProfile = new();

    public override string DisplayName => "Litany of Transmuted Matter";
    public override PerkRarity Rarity => PerkRarity.Diabolical;
    public override int MaxStacks => 1;

    public override string FlavorQuote =>
        "\"Eat of the subterranean spore until water forgets its name and the world's blood shifts to gold and acid.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Every 32s in combat (or upon using a potion), Reality Shifts for 12s: liquids and ambient droplets around the arena transmute into Alchemical Ichor.",
        "During a Shift, you gain 1.28x damage and +18% movement speed; projectiles passing through liquids or Ichor vapors ignite for +24% damage ignoring 25% enemy defense."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "During a Reality Shift, 25% of hostile projectiles mutate into erratic wave trajectories and violent chromatic hallucinations warp your screen."
    ];

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out TransmutedMatterPlayer tp) || !tp.IsShiftActive)
            return ScreenDistortionProfile.None;

        float env = PerkStatPipeline.ResolveDownside(player, nameof(LitanyOfTransmutedMatterPerk), "Vision", tp.ShiftEnvelope);
        return new ScreenDistortionProfile(
            Desaturate: 0.14f * env,
            WorldWarp: 0.34f * env,
            FocusWarp: 0.18f * env,
            BlindspotIntensity: 0.22f * env
        );
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.RequestWorldSpaceWarp(
            player.MountedCenter,
            strength: 0.72f,
            powerScale: 0.24f,
            maxRadius: 0.45f,
            chroma: 0.40f
        );
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out TransmutedMatterPlayer tp) || !tp.IsShiftActive)
            return;

        player.moveSpeed += DefaultProfile.ShiftMoveSpeedBonus;
    }

    public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
    {
        if (stacks > 0 && player.TryGetModPlayer(out TransmutedMatterPlayer tp) && tp.IsShiftActive)
            damage *= DefaultProfile.ShiftDamageMultiplier;
    }

    public override void ModifyHealLife(Player player, Item item, bool quickHeal, ref int healValue, int stacks)
    {
        if (stacks > 0 && player.TryGetModPlayer(out TransmutedMatterPlayer tp))
            tp.TriggerRealityShift();
    }
}

public sealed class TransmutedMatterPlayer : ModPlayer
{
    private readonly List<Vector2> _cachedLiquidAnchors = new(64);
    private int _combatTicks;
    private int _shiftChargeTicks;

    public int ShiftRemainingTicks { get; private set; }
    public IReadOnlyList<Vector2> LiquidAnchors => _cachedLiquidAnchors;

    public bool HasPerk =>
        Player.TryGetModPlayer(out PerkPlayer pp) && pp.GetStacks(nameof(LitanyOfTransmutedMatterPerk)) > 0;

    public bool IsShiftActive => HasPerk && ShiftRemainingTicks > 0;

    public float ShiftEnvelope
    {
        get
        {
            if (!IsShiftActive)
                return 0f;

            float dur = Math.Max(1f, LitanyOfTransmutedMatterPerk.DefaultProfile.ShiftDurationTicks);
            float t = 1f - (ShiftRemainingTicks / dur);
            float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(t / 0.10f, 0f, 1f));
            float fadeOut = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp((t - 0.85f) / 0.15f, 0f, 1f));
            return fadeIn * fadeOut;
        }
    }

    public override void OnEnterWorld()
    {
        _combatTicks = 0;
        _shiftChargeTicks = 0;
        ShiftRemainingTicks = 0;
        _cachedLiquidAnchors.Clear();
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HasPerk && !target.friendly && target.lifeMax > 5)
            _combatTicks = 240;
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HasPerk && !target.friendly && target.lifeMax > 5)
            _combatTicks = 240;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (HasPerk)
            _combatTicks = 240;
    }

    public override void PostUpdate()
    {
        if (!HasPerk || Player.dead || !Player.active)
        {
            ShiftRemainingTicks = 0;
            _cachedLiquidAnchors.Clear();
            return;
        }

        if (_combatTicks > 0)
            _combatTicks--;

        TransmutedMatterProfile cfg = LitanyOfTransmutedMatterPerk.DefaultProfile;

        if (ShiftRemainingTicks > 0)
        {
            ShiftRemainingTicks--;
            if (Main.GameUpdateCount % 14 == 0)
                ScanSurroundingLiquids(cfg.LiquidScanRadiusTiles);

            if (!Main.dedServ && Player.whoAmI == Main.myPlayer && Main.GameUpdateCount % 48 == 0)
            {
                ScreenPostProcessSystem.TriggerPixelSort(
                    Player.MountedCenter,
                    strength: 0.42f,
                    angle: Main.rand.NextFloat(-0.5f, 0.5f),
                    threshold: 0.06f,
                    streakLength: 0.16f,
                    decay: 0.22f
                );
            }
            return;
        }

        _cachedLiquidAnchors.Clear();
        if (_combatTicks > 0)
        {
            _shiftChargeTicks++;
            if (_shiftChargeTicks >= cfg.ShiftIntervalTicks)
                TriggerRealityShift();
        }
    }

    public void TriggerRealityShift()
    {
        if (!HasPerk)
            return;

        _shiftChargeTicks = 0;
        ShiftRemainingTicks = LitanyOfTransmutedMatterPerk.DefaultProfile.ShiftDurationTicks;
        ScanSurroundingLiquids(LitanyOfTransmutedMatterPerk.DefaultProfile.LiquidScanRadiusTiles);

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.25f, Volume = 0.85f }, Player.MountedCenter);
            ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: 0.48f, radius: 0.95f, decay: 0.12f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(255, 200, 48),
                peakAlpha: 0.24f,
                fadeInTicks: 3,
                fadeOutTicks: 20,
                worldCenter: Player.MountedCenter
            );
        }
    }

    public bool IsNearTransmutedLiquid(Vector2 worldPos)
    {
        if (!IsShiftActive)
            return false;

        Point tilePt = worldPos.ToTileCoordinates();
        if (WorldGen.InWorld(tilePt.X, tilePt.Y, 4) && Main.tile[tilePt.X, tilePt.Y].LiquidAmount > 16)
            return true;

        for (int i = 0; i < _cachedLiquidAnchors.Count; i++)
        {
            if (Vector2.DistanceSquared(worldPos, _cachedLiquidAnchors[i]) <= 110f * 110f)
                return true;
        }

        return false;
    }

    private void ScanSurroundingLiquids(int radiusTiles)
    {
        _cachedLiquidAnchors.Clear();
        Point center = Player.MountedCenter.ToTileCoordinates();
        int minX = Math.Max(6, center.X - radiusTiles);
        int maxX = Math.Min(Main.maxTilesX - 7, center.X + radiusTiles);
        int minY = Math.Max(6, center.Y - radiusTiles);
        int maxY = Math.Min(Main.maxTilesY - 7, center.Y + radiusTiles);

        for (int x = minX; x <= maxX; x += 3)
        {
            for (int y = minY; y <= maxY; y += 3)
            {
                if (Main.tile[x, y].LiquidAmount > 32)
                {
                    _cachedLiquidAnchors.Add(new Vector2(x * 16f + 8f, y * 16f + 8f));
                    if (_cachedLiquidAnchors.Count >= 48)
                        return;
                }
            }
        }
    }
}

public sealed class TransmutedMatterGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private bool _ichorInfused;
    private float _hostileWaveAmplitude;
    private float _wavePhase;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !projectile.hostile || projectile.friendly)
            return;

        if (projectile.width >= 38 || projectile.height >= 38 || projectile.velocity.LengthSquared() < 2.25f)
            return;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || !p.TryGetModPlayer(out TransmutedMatterPlayer tp) || !tp.IsShiftActive)
                continue;

            if (Vector2.DistanceSquared(p.Center, projectile.Center) <= 1800f * 1800f &&
                Main.rand.NextFloat() < LitanyOfTransmutedMatterPerk.DefaultProfile.HostileWaveChance)
            {
                _hostileWaveAmplitude = PerkStatPipeline.ResolveDownside(p, nameof(LitanyOfTransmutedMatterPerk), "HostileWaveAmplitude", 2.4f);
                _wavePhase = Main.rand.NextFloat(MathHelper.TwoPi);
                projectile.netUpdate = Main.netMode == NetmodeID.Server;
                break;
            }
        }
    }

    public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bitWriter.WriteBit(_hostileWaveAmplitude > 0f);
        if (_hostileWaveAmplitude > 0f)
        {
            binaryWriter.Write(_hostileWaveAmplitude);
            binaryWriter.Write(_wavePhase);
        }
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader)
    {
        _hostileWaveAmplitude = bitReader.ReadBit() ? binaryReader.ReadSingle() : 0f;
        _wavePhase = _hostileWaveAmplitude > 0f ? binaryReader.ReadSingle() : 0f;
    }

    public override void AI(Projectile projectile)
    {
        if (_hostileWaveAmplitude > 0f && projectile.hostile)
        {
            _wavePhase += 0.22f;
            Vector2 perp = new Vector2(-projectile.velocity.Y, projectile.velocity.X).SafeNormalize(Vector2.Zero);
            projectile.position += perp * (MathF.Sin(_wavePhase) * _hostileWaveAmplitude);
            return;
        }

        if (!projectile.friendly || projectile.hostile || _ichorInfused)
            return;

        if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
            return;

        Player owner = Main.player[projectile.owner];
        if (!owner.active || !owner.TryGetModPlayer(out TransmutedMatterPlayer tp) || !tp.IsShiftActive)
            return;

        if (tp.IsNearTransmutedLiquid(projectile.Center))
            _ichorInfused = true;
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!_ichorInfused || projectile.owner != Main.myPlayer || target.friendly || target.lifeMax <= 5)
            return;

        Player owner = Main.player[projectile.owner];
        TransmutedMatterProfile cfg = LitanyOfTransmutedMatterPerk.DefaultProfile;
        target.AddBuff(BuffID.Ichor, 240);

        int ignoredDefenseBonus = (int)MathF.Round(target.defense * 0.5f * cfg.LiquidArmorIgnore);
        int bonusDamage = Math.Max(1, (int)MathF.Round(hit.SourceDamage * cfg.LiquidInfusedBonusRatio) + ignoredDefenseBonus);
        owner.ApplyDamageToNPC(target, bonusDamage, 0f, projectile.direction, crit: false);
    }
}

public sealed class TransmutedMatterVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 25;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out TransmutedMatterPlayer tp) &&
        tp.IsShiftActive;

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

        DrawAlchemyVapors(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawAlchemyVapors(sb, targetTransform);
    }

    private static void DrawAlchemyVapors(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        TransmutedMatterPlayer tp = lp.GetModPlayer<TransmutedMatterPlayer>();
        float env = tp.ShiftEnvelope;
        if (env <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D needle = EffectDrawing.ElongatedNeedleRay;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 needleOrigin = new(0f, needle.Height * 0.5f);

        Color goldIchor = new(255, 208, 42);
        Color acidPink = new(245, 58, 165);

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        IReadOnlyList<Vector2> anchors = tp.LiquidAnchors;
        for (int i = 0; i < anchors.Count; i++)
        {
            Vector2 screenPos = anchors[i] - Main.screenPosition;
            float pulse = 0.78f + 0.22f * MathF.Sin(time * 4.5f + i * 1.3f);

            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(goldIchor, 0.36f * env * pulse),
                0f, bloomOrigin, 88f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenPos + new Vector2(0f, -14f), null, EffectDrawing.Emission(acidPink, 0.24f * env * pulse),
                0f, bloomOrigin, 62f / bloom.Width, SpriteEffects.None, 0f);

            float rise = ((time * 28f + i * 11f) % 34f);
            sb.Draw(needle, screenPos - new Vector2(0f, rise), null, EffectDrawing.Emission(goldIchor, 0.65f * env),
                -MathHelper.PiOver2, needleOrigin, new Vector2(24f / needle.Width, 3.2f / needle.Height), SpriteEffects.None, 0f);
        }

        sb.End();
    }
}