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

public sealed record SanguineDraughtProfile(
    float MaxLifePenaltyPerRank = 0.10f,     // -10% Max HP за ранг (до -30%)
    float DamageBonusPerRank = 0.08f,        // +8% урона за ранг (до +24%)
    float HealRatioPerGlobule = 0.015f,      // 1.5% Max HP за каплю крови
    int HealCapWindowTicks = 240,            // Окно лимита отхила (4.0 сек)
    float MaxHealRatioPerWindow = 0.12f,     // Потолок 12% Max HP за 4 сек
    int GlobuleLifetimeTicks = 600,          // Капля живёт 10 сек на земле
    float PickupRadiusPx = 44f               // Радиус подбора капли
);

public sealed class SanguineDraughtOfTheFlaskPerk : PerkDefinition
{
    public static readonly SanguineDraughtProfile DefaultProfile = new();

    public override string DisplayName => "Sanguine Draught of the Flask";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => 2;

    public override string FlavorQuote =>
        "\"Why carry glass vials when the battlefield itself brims with warm iron?\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Critical hits and kills spill physical Blood Globules onto terrain; touching them heals 1.5% max life (ignoring Potion Sickness, up to 12% per 4s) and grants +8% damage per rank."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Permanently reduces maximum life by 10% per rank (up to -30%), and spilled blood stains the arena and darkens your periphery."
    ];

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0 || !player.TryGetModPlayer(out SanguineDraughtPlayer sp))
            return ScreenDistortionProfile.None;

        float satiation = sp.SatiationRatio;
        return new ScreenDistortionProfile(
            Desaturate: 0.06f * stacks + 0.14f * satiation,
            BlindspotIntensity: 0.10f * stacks + 0.24f * satiation
        );
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.RequestSoftScreenFlash(
            new Color(195, 16, 38),
            peakAlpha: 0.16f,
            fadeInTicks: 2,
            fadeOutTicks: 16,
            worldCenter: player.MountedCenter
        );
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0)
            return;

        SanguineDraughtProfile cfg = DefaultProfile;
        float lifeMult = Math.Max(0.40f, 1f - cfg.MaxLifePenaltyPerRank * stacks);
        player.statLifeMax2 = Math.Max(40, (int)MathF.Round(player.statLifeMax2 * lifeMult));
        player.GetDamage(DamageClass.Generic) += cfg.DamageBonusPerRank * stacks;
    }

    public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
    {
        if (stacks <= 0 || target.friendly || target.lifeMax <= 5)
            return;

        bool killed = target.life <= 0;
        if ((hit.Crit || killed) && player.TryGetModPlayer(out SanguineDraughtPlayer sp))
            sp.SpawnBloodGlobule(target.Center, killed ? 2 : 1);
    }
}

public sealed class SanguineDraughtPlayer : ModPlayer
{
    public struct BloodGlobule
    {
        public Vector2 WorldPos;
        public Vector2 Velocity;
        public int Age;
        public bool Settled;
    }

    private readonly List<BloodGlobule> _globules = new(36);
    private int _windowTicks;
    private int _healedInWindow;

    public IReadOnlyList<BloodGlobule> Globules => _globules;

    public int Stacks =>
        Player.TryGetModPlayer(out PerkPlayer pp) ? pp.GetStacks(nameof(SanguineDraughtOfTheFlaskPerk)) : 0;

    public float SatiationRatio
    {
        get
        {
            int maxWindowHeal = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * SanguineDraughtOfTheFlaskPerk.DefaultProfile.MaxHealRatioPerWindow));
            return Math.Clamp(_healedInWindow / (float)maxWindowHeal, 0f, 1f);
        }
    }

    public override void OnEnterWorld()
    {
        _globules.Clear();
        _windowTicks = 0;
        _healedInWindow = 0;
    }

    public void SpawnBloodGlobule(Vector2 originWorld, int count)
    {
        if (Stacks <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            if (_globules.Count >= 36)
                _globules.RemoveAt(0);

            _globules.Add(new BloodGlobule
            {
                WorldPos = originWorld,
                Velocity = new Vector2(Main.rand.NextFloat(-3.8f, 3.8f), Main.rand.NextFloat(-4.8f, -1.6f)),
                Age = 0,
                Settled = false
            });
        }
    }

    public override void PostUpdate()
    {
        SanguineDraughtProfile cfg = SanguineDraughtOfTheFlaskPerk.DefaultProfile;

        if (_windowTicks > 0)
        {
            _windowTicks--;
            if (_windowTicks == 0)
                _healedInWindow = 0;
        }

        if (Stacks <= 0 || Player.dead || !Player.active)
        {
            _globules.Clear();
            return;
        }

        float pickupSq = cfg.PickupRadiusPx * cfg.PickupRadiusPx;

        for (int i = _globules.Count - 1; i >= 0; i--)
        {
            BloodGlobule g = _globules[i];
            g.Age++;
            if (g.Age >= cfg.GlobuleLifetimeTicks)
            {
                _globules.RemoveAt(i);
                continue;
            }

            if (!g.Settled)
            {
                g.Velocity.Y = Math.Min(10f, g.Velocity.Y + 0.28f);
                g.Velocity.X *= 0.97f;
                Vector2 nextPos = g.WorldPos + g.Velocity;

                Point pt = nextPos.ToTileCoordinates();
                if (WorldGen.InWorld(pt.X, pt.Y, 4))
                {
                    Tile tile = Main.tile[pt.X, pt.Y];
                    if (g.Velocity.Y > 0f && tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
                    {
                        nextPos.Y = pt.Y * 16f - 3f;
                        g.Velocity = Vector2.Zero;
                        g.Settled = true;
                    }
                }

                g.WorldPos = nextPos;
            }

            if (g.Age >= 12 && Vector2.DistanceSquared(Player.MountedCenter, g.WorldPos) <= pickupSq)
            {
                TryConsumeGlobule();
                _globules.RemoveAt(i);
                continue;
            }

            _globules[i] = g;
        }
    }

    private void TryConsumeGlobule()
    {
        SanguineDraughtProfile cfg = SanguineDraughtOfTheFlaskPerk.DefaultProfile;
        int maxWindowHeal = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * cfg.MaxHealRatioPerWindow));
        int remainingBudget = maxWindowHeal - _healedInWindow;
        if (remainingBudget <= 0)
            return;

        int desiredHeal = Math.Max(1, (int)MathF.Round(Player.statLifeMax2 * cfg.HealRatioPerGlobule));
        int actualHeal = Math.Min(desiredHeal, remainingBudget);

        if (_windowTicks <= 0)
            _windowTicks = cfg.HealCapWindowTicks;

        _healedInWindow += actualHeal;
        Player.Heal(actualHeal);

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item3 with { Pitch = -0.35f, Volume = 0.55f }, Player.MountedCenter);
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, Player.MountedCenter, 5, 2f, 6f);
        }
    }
}

public sealed class SanguineDraughtVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 21;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out SanguineDraughtPlayer sp) &&
        sp.Globules.Count > 0;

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

        DrawBloodGlobules(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawBloodGlobules(sb, targetTransform);
    }

    private static void DrawBloodGlobules(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        SanguineDraughtPlayer sp = lp.GetModPlayer<SanguineDraughtPlayer>();
        IReadOnlyList<SanguineDraughtPlayer.BloodGlobule> globules = sp.Globules;
        if (globules.Count == 0)
            return;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 bOrigin = bloom.Size() * 0.5f;
        Vector2 dOrigin = diamond.Size() * 0.5f;

        Color darkBlood = new(16, 2, 6);
        Color arterialRed = new(215, 18, 44);
        Color brightCore = new(255, 95, 115);

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        for (int i = 0; i < globules.Count; i++)
        {
            SanguineDraughtPlayer.BloodGlobule g = globules[i];
            float fade = g.Age > 520 ? (600 - g.Age) / 80f : 1f;
            Vector2 screenPos = g.WorldPos - Main.screenPosition;

            sb.Draw(bloom, screenPos, null, EffectDrawing.Surface(darkBlood, 0.85f * fade),
                0f, bOrigin, 22f / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(arterialRed, 0.88f * fade),
                0f, bOrigin, 16f / bloom.Width, SpriteEffects.None, 0f);

            if (g.Settled)
            {
                sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(brightCore, 0.72f * fade),
                    0f, dOrigin, new Vector2(24f / diamond.Width, 5f / diamond.Height), SpriteEffects.None, 0f);
            }
        }

        sb.End();
    }
}