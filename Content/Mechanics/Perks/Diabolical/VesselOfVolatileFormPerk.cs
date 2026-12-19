#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record VolatileFormProfile(
    float DamageMultiplier = 1.34f,          // 1.34x мультипликативного урона
    float CritBonus = 18f,                   // +18% шанса крита
    float WingSpeedBonus = 0.20f,            // +20% скорости полёта крыльев
    float TriggerHpLossRatio = 0.18f,        // Порог урона (18% Max HP) для полиморфа
    int PolymorphDurationTicks = 150,        // 2.5 сек в форме овцы
    int PolymorphCooldownTicks = 1320,       // 22 сек КД между превращениями
    float SheepMoveSpeedBonus = 0.35f,       // +35% манёвренности овцы в воздухе
    float UnbindingNovaRadiusPx = 420f,      // Радиус взрыва при выживании
    float UnbindingNovaDpsMult = 3.80f,      // 380% DPS оружия при возвращении формы
    float SurviveHealRatio = 0.12f           // 12% Max HP исцеления при выживании
);

public sealed class VesselOfVolatileFormPerk : PerkDefinition
{
    public static readonly VolatileFormProfile DefaultProfile = new();

    public override string DisplayName => "Vessel of Volatile Form";
    public override PerkRarity Rarity => PerkRarity.Diabolical;
    public override int MaxStacks => 1;

    public override string FlavorQuote =>
        "\"A single drop of chaotic pink alters the vessel: one heartbeat a god-slayer, the next a trembling lamb.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Rejecting a fixed mortal shell grants 1.34x multiplicative damage, +18% critical strike chance, and +20% wing flight speed.",
        "Surviving a Polymorph transformation unleashes an Unbinding Nova for 380% weapon DPS (420 px) and restores 12% max life."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Taking a hit exceeding 18% of your max life Polymorphs you for 2.5s (22s cooldown): your weapons are sealed, defense drops to 0, and your hitbox shrinks while you flee."
    ];

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out VolatileFormPlayer vp) || !vp.IsPolymorphed)
            return ScreenDistortionProfile.None;

        float vision = PerkStatPipeline.ResolveDownside(player, nameof(VesselOfVolatileFormPerk), "Vision", 1f);
        return new ScreenDistortionProfile(
            Desaturate: 0.24f * vision,
            FocusWarp: 0.28f * vision,
            Fisheye: 0.22f * vision,
            BlindspotIntensity: 0.26f * vision
        );
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.45f, radius: 0.85f, decay: 0.14f);
        ScreenPostProcessSystem.RequestSoftScreenFlash(
            new Color(255, 115, 205),
            peakAlpha: 0.22f,
            fadeInTicks: 2,
            fadeOutTicks: 16,
            worldCenter: player.MountedCenter
        );
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out VolatileFormPlayer vp))
            return;

        VolatileFormProfile cfg = DefaultProfile;
        if (vp.IsPolymorphed)
        {
            player.statDefense *= Math.Max(0f, 1f - PerkStatPipeline.ResolveDownside(player, nameof(VesselOfVolatileFormPerk), "PolymorphDefenseLoss", 1f));
            player.moveSpeed += cfg.SheepMoveSpeedBonus;
            player.maxRunSpeed *= 1.25f;
            player.runAcceleration *= 1.45f;
            player.jumpSpeedBoost += 2.2f;
            player.noFallDmg = true;
            return;
        }

        player.GetCritChance(DamageClass.Generic) += cfg.CritBonus;
        player.moveSpeed += cfg.WingSpeedBonus * 0.5f;
    }

    public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
    {
        if (stacks > 0 && player.TryGetModPlayer(out VolatileFormPlayer vp) && !vp.IsPolymorphed)
            damage *= DefaultProfile.DamageMultiplier;
    }

    public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out VolatileFormPlayer vp))
            return;

        int threshold = Math.Max(1, (int)MathF.Round(player.statLifeMax2 * DefaultProfile.TriggerHpLossRatio));
        if (info.Damage >= threshold)
            vp.TryTriggerPolymorph();
    }
}

public sealed class VolatileFormPlayer : ModPlayer
{
    private readonly struct DamageSample
    {
        public readonly uint Tick;
        public readonly int Damage;
        public DamageSample(uint tick, int damage) { Tick = tick; Damage = damage; }
    }

    private readonly List<DamageSample> _recentHits = new(128);
    private int _defaultHeight = 42;
    private bool _heightModified;

    public int PolymorphTicks { get; private set; }
    public int CooldownTicks { get; private set; }

    public bool HasPerk =>
        Player.TryGetModPlayer(out PerkPlayer pp) && pp.GetStacks(nameof(VesselOfVolatileFormPerk)) > 0;

    public bool IsPolymorphed => HasPerk && PolymorphTicks > 0;

    public override void OnEnterWorld()
    {
        PolymorphTicks = 0;
        CooldownTicks = 0;
        _recentHits.Clear();
        RestoreHitboxHeight();
    }

    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
    {
        PolymorphTicks = 0;
        CooldownTicks = 0;
        RestoreHitboxHeight();
    }

    public override bool CanUseItem(Item item)
    {
        if (IsPolymorphed)
            return false;

        return base.CanUseItem(item);
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HasPerk && !target.friendly && target.lifeMax > 5 && damageDone > 0)
            RecordDamage(damageDone);
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (HasPerk && !target.friendly && target.lifeMax > 5 && damageDone > 0)
            RecordDamage(damageDone);
    }

    public override void PostUpdate()
    {
        PruneOldSamples();

        if (CooldownTicks > 0)
            CooldownTicks--;

        if (!HasPerk || Player.dead || !Player.active)
        {
            PolymorphTicks = 0;
            RestoreHitboxHeight();
            return;
        }

        if (PolymorphTicks > 0)
        {
            if (!_heightModified)
            {
                _defaultHeight = Player.height;
                _heightModified = true;
            }

            if (Player.height != 24)
            {
                float bottom = Player.Bottom.Y;
                Player.height = 24;
                Player.position.Y = bottom - Player.height;
            }

            PolymorphTicks--;
            if (PolymorphTicks == 0)
            {
                RestoreHitboxHeight();
                UnleashUnbindingNova();
            }
        }
        else
        {
            RestoreHitboxHeight();
        }
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (IsPolymorphed)
            drawInfo.hideEntirePlayer = true;
    }

    public void TryTriggerPolymorph()
    {
        if (!HasPerk || IsPolymorphed || CooldownTicks > 0)
            return;

        VolatileFormProfile cfg = VesselOfVolatileFormPerk.DefaultProfile;
        PolymorphTicks = Math.Max(1, (int)MathF.Round(PerkStatPipeline.ResolveDownside(Player, nameof(VesselOfVolatileFormPerk), "PolymorphTime", cfg.PolymorphDurationTicks)));
        CooldownTicks = cfg.PolymorphCooldownTicks;

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.55f, Volume = 0.9f }, Player.MountedCenter);
            ScreenPostProcessSystem.TriggerFisheye(Player.MountedCenter, strength: 0.55f, radius: 0.90f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(255, 110, 200),
                peakAlpha: 0.30f,
                fadeInTicks: 2,
                fadeOutTicks: 18,
                worldCenter: Player.MountedCenter
            );
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, Player.MountedCenter, 14, 3f, 8f);
        }
    }

    private void UnleashUnbindingNova()
    {
        VolatileFormProfile cfg = VesselOfVolatileFormPerk.DefaultProfile;
        int healAmount = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * cfg.SurviveHealRatio));
        Player.Heal(healAmount);

        if (Player.whoAmI == Main.myPlayer)
        {
            int novaDamage = ComputeRecentDpsDamage(cfg.UnbindingNovaDpsMult);
            float radiusSq = cfg.UnbindingNovaRadiusPx * cfg.UnbindingNovaRadiusPx;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal || npc.lifeMax <= 5)
                    continue;

                if (Vector2.DistanceSquared(Player.MountedCenter, npc.Center) <= radiusSq)
                {
                    int dir = Math.Sign(npc.Center.X - Player.MountedCenter.X);
                    if (dir == 0) dir = Player.direction;

                    NPC.HitInfo hit = new()
                    {
                        Damage = novaDamage,
                        Knockback = 8f,
                        HitDirection = dir,
                        Crit = true,
                        DamageType = DamageClass.Generic
                    };
                    npc.StrikeNPC(hit);
                    if (Main.netMode != NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hit);
                }
            }
        }

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.15f, Volume = 0.9f }, Player.MountedCenter);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                Player.MountedCenter, Vector2.UnitY, strength: 8.5f, vibrationCyclesPerSecond: 16f, frames: 16
            ));
            LegacyPerkImpactVisuals.EmitUnbindingNova(Player.MountedCenter, cfg.UnbindingNovaRadiusPx);
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Player.MountedCenter,
                count: 24,
                minSpeed: 12f,
                maxSpeed: 24f,
                glowColor: new Color(245, 32, 72),
                coreColor: new Color(255, 240, 245),
                drag: 0.86f,
                minLife: 18,
                maxLife: 28,
                lengthScale: 1.0f
            );
        }
    }

    private int ComputeRecentDpsDamage(float multiplier)
    {
        long total = 0;
        for (int i = 0; i < _recentHits.Count; i++)
            total += _recentHits[i].Damage;

        float dps = total / 2.0f;
        int weaponBase = Math.Max(25, Player.GetWeaponDamage(Player.HeldItem));
        return Math.Max((int)MathF.Round(weaponBase * 2.5f), (int)MathF.Round(dps * multiplier));
    }

    private void RecordDamage(int dmg)
    {
        _recentHits.Add(new DamageSample(Main.GameUpdateCount, dmg));
        if (_recentHits.Count > 256)
            _recentHits.RemoveAt(0);
    }

    private void PruneOldSamples()
    {
        uint now = Main.GameUpdateCount;
        int remove = 0;
        while (remove < _recentHits.Count && now - _recentHits[remove].Tick > 120u)
            remove++;
        if (remove > 0)
            _recentHits.RemoveRange(0, remove);
    }

    private void RestoreHitboxHeight()
    {
        if (!_heightModified)
            return;

        float bottom = Player.Bottom.Y;
        Player.height = _defaultHeight;
        Player.position.Y = bottom - Player.height;
        _heightModified = false;
    }
}

public sealed class VolatileFormVisualSystem : ModSystem, ICinematicScenePass
{
    private const string SheepSpritePath = "helluvia01/Content/Assets/PerkEffects/PolymorphSheep";
    private static Texture2D? _fallbackSheepTex;

    public int Priority => 34;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out VolatileFormPlayer vp) &&
        vp.IsPolymorphed;

    public override void Load()
    {
        if (!Main.dedServ)
            ScreenPostProcessSystem.RegisterScenePass(this);
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.UnregisterScenePass(this);
            if (_fallbackSheepTex != null)
            {
                Texture2D toDispose = _fallbackSheepTex;
                _fallbackSheepTex = null;
                Main.QueueMainThreadAction(() =>
                {
                    if (!toDispose.IsDisposed)
                        toDispose.Dispose();
                });
            }
        }
    }

    public override void PostDrawTiles()
    {
        if (!IsActive || ScreenPostProcessSystem.IsPostProcessingActive)
            return;

        DrawPolymorphSheep(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawPolymorphSheep(sb, targetTransform);
    }

    private static void DrawPolymorphSheep(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        Texture2D sheet = ModContent.HasAsset(SheepSpritePath)
            ? ModContent.Request<Texture2D>(SheepSpritePath, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value
            : GetOrCreateFallbackSheepTexture();

        const int totalFrames = 4;
        int frameHeight = sheet.Height / totalFrames;

        int frameIndex;
        if (MathF.Abs(lp.velocity.Y) > 0.25f)
            frameIndex = 3;
        else if (MathF.Abs(lp.velocity.X) > 0.35f)
            frameIndex = 1 + (int)((Main.GameUpdateCount / 6) % 2);
        else
            frameIndex = 0;

        Rectangle srcRect = new(0, frameIndex * frameHeight, sheet.Width, frameHeight);
        Vector2 origin = new(sheet.Width * 0.5f, frameHeight);
        Vector2 screenPos = lp.Bottom - Main.screenPosition + new Vector2(0f, 2f);
        SpriteEffects fx = lp.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        float scale = 30f / Math.Max(16f, frameHeight);
        float time = Main.GlobalTimeWrappedHourly;

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        // Над головой овцы — проклятая печать жертвенного агнца
        EffectDrawing.DrawOccultPentagramSeal(
            sb: sb,
            screenCenter: screenPos + new Vector2(0f, -38f),
            radiusPx: 20f,
            aimRotation: -MathHelper.PiOver2,
            spinRotation: time * 2.4f,
            opacity: 0.85f,
            darkColor: new Color(18, 2, 10),
            crimsonColor: new Color(245, 58, 165),
            coreColor: new Color(255, 225, 245)
        );

        sb.Draw(sheet, screenPos, srcRect, Color.White, 0f, origin, scale, fx, 0f);
        sb.End();
    }

    private static Texture2D GetOrCreateFallbackSheepTexture()
    {
        if (_fallbackSheepTex != null && !_fallbackSheepTex.IsDisposed)
            return _fallbackSheepTex;

        // Процедурный 4-кадровый пиксельный спрайт овцы (16x64 -> 4 кадра по 16x16), если PNG ещё не добавлен
        const int w = 16;
        const int h = 64;
        _fallbackSheepTex = new Texture2D(Main.instance.GraphicsDevice, w, h);
        Color[] data = new Color[w * h];
        Color wool = new(245, 242, 232);
        Color shade = new(202, 198, 188);
        Color dark = new(34, 30, 36);

        for (int f = 0; f < 4; f++)
        {
            int yOff = f * 16;
            for (int y = 4; y <= 11; y++)
            {
                for (int x = 3; x <= 11; x++)
                    data[(yOff + y) * w + x] = (y >= 10 || x == 3) ? shade : wool;
            }
            for (int y = 5; y <= 9; y++)
            {
                for (int x = 11; x <= 14; x++)
                    data[(yOff + y) * w + x] = dark;
            }
            int legShift = f == 1 ? 1 : (f == 2 ? -1 : 0);
            int legY = f == 3 ? 11 : 12;
            data[(yOff + legY) * w + (4 + legShift)] = dark;
            data[(yOff + legY + 1) * w + (4 + legShift)] = dark;
            data[(yOff + legY) * w + (10 - legShift)] = dark;
            data[(yOff + legY + 1) * w + (10 - legShift)] = dark;
        }

        _fallbackSheepTex.SetData(data);
        return _fallbackSheepTex;
    }
}