#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed record ConcentratedIntentProfile(
    float SpreadReductionRank1 = 0.75f,      // -75% разброса на 1-м ранге
    float SpreadReductionRank2 = 1.00f,      // 100% точечная фокусировка на 2-м ранге
    float BonusHitRatioRank1 = 0.22f,        // +22% доп. урона при попадании на 1-м ранге
    float BonusHitRatioRank2 = 0.38f,        // +38% доп. урона при попадании на 2-м ранге
    int FlatArmorPen = 15,                   // +15 пробивания брони
    float AttackSpeedPenaltyPerRank = 0.10f, // -10% скорости атаки за ранг
    float RecoilImpulsePerRank = 3.1f        // Физическая отдача против прицела
);

public sealed class CovenantOfConcentratedIntentPerk : PerkDefinition
{
    public static readonly ConcentratedIntentProfile DefaultProfile = new();

    public override string DisplayName => "Covenant of Concentrated Intent";
    public override PerkRarity Rarity => PerkRarity.Ascendant;
    public override int MaxStacks => 2;

    public override string FlavorQuote =>
        "\"Compress every stray spark into a single merciless point—and brace your ribs against the kick.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Reduces projectile spread by 75% (100% pinpoint accuracy at Rank II) and infuses attacks with +22% bonus hit damage (+38% at Rank II) and +15 armor penetration."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Every attack unleashes heavy physical recoil opposite your aim, reduces attack speed by 10% per rank, and detonates blinding flares on impact."
    ];

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 36 != 0)
            return;

        ScreenPostProcessSystem.RequestSoftScreenFlash(
            new Color(255, 225, 110),
            peakAlpha: 0.16f,
            fadeInTicks: 1,
            fadeOutTicks: 12,
            worldCenter: player.MountedCenter + new Vector2(player.direction * 120f, 0f)
        );
    }

    public override void PostUpdateEquips(Player player, int stacks)
    {
        if (stacks <= 0)
            return;

        ConcentratedIntentProfile cfg = DefaultProfile;
        player.GetArmorPenetration(DamageClass.Generic) += cfg.FlatArmorPen;
        player.GetAttackSpeed(DamageClass.Generic) -= cfg.AttackSpeedPenaltyPerRank * stacks;
    }

    public override float ModifyUseTimeMultiplier(Player player, Item item, int stacks)
    {
        if (stacks <= 0)
            return 1f;

        float penalty = Math.Min(0.45f, DefaultProfile.AttackSpeedPenaltyPerRank * stacks);
        return 1f / (1f - penalty);
    }

    public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
    {
        if (stacks <= 0 || hit.SourceDamage <= 0 || target.friendly || target.lifeMax <= 5)
            return;

        if (player.TryGetModPlayer(out ConcentratedIntentPlayer cip) && cip.IsApplyingConcentratedBonus)
            return;

        ConcentratedIntentProfile cfg = DefaultProfile;
        float bonusRatio = stacks >= 2 ? cfg.BonusHitRatioRank2 : cfg.BonusHitRatioRank1;
        int extraDamage = Math.Max(1, (int)MathF.Round(hit.SourceDamage * bonusRatio));

        if (player.TryGetModPlayer(out ConcentratedIntentPlayer modPlayer))
        {
            modPlayer.ApplyConcentratedHit(target, extraDamage);
        }
    }
}

public sealed class ConcentratedIntentPlayer : ModPlayer
{
    public readonly struct ImpactFlare
    {
        public readonly Vector2 WorldPos;
        public readonly uint SpawnTick;
        public readonly float Scale;

        public ImpactFlare(Vector2 worldPos, uint spawnTick, float scale)
        {
            WorldPos = worldPos;
            SpawnTick = spawnTick;
            Scale = scale;
        }
    }

    private readonly List<ImpactFlare> _flares = new(24);
    private uint _lastRecoilTick;

    public bool IsApplyingConcentratedBonus { get; private set; }
    public IReadOnlyList<ImpactFlare> Flares => _flares;

    public int Stacks =>
        Player.TryGetModPlayer(out PerkPlayer pp) ? pp.GetStacks(nameof(CovenantOfConcentratedIntentPerk)) : 0;

    public override void PostUpdate()
    {
        uint now = Main.GameUpdateCount;
        for (int i = _flares.Count - 1; i >= 0; i--)
        {
            if (now - _flares[i].SpawnTick > 18u)
                _flares.RemoveAt(i);
        }

        int stacks = Stacks;
        if (stacks <= 0 || Player.dead || !Player.active)
            return;

        // Физическая отдача при каждом срабатывании атаки
        if (Player.itemAnimation == Player.itemAnimationMax - 1 && _lastRecoilTick != now)
        {
            _lastRecoilTick = now;
            Vector2 aimDir = Player.whoAmI == Main.myPlayer && !Main.dedServ
                ? (Main.MouseWorld - Player.MountedCenter).SafeNormalize(new Vector2(Player.direction, 0f))
                : new Vector2(Player.direction, 0f);

            float impulse = CovenantOfConcentratedIntentPerk.DefaultProfile.RecoilImpulsePerRank * stacks;
            Player.velocity -= aimDir * impulse;
            if (Player.velocity.Length() > 18f)
                Player.velocity = Player.velocity.SafeNormalize(Vector2.Zero) * 18f;
        }
    }

    public void ApplyConcentratedHit(NPC target, int extraDamage)
    {
        if (Player.whoAmI == Main.myPlayer)
        {
            IsApplyingConcentratedBonus = true;
            try
            {
                Player.ApplyDamageToNPC(target, extraDamage, 0f, Player.direction, crit: false);
            }
            finally
            {
                IsApplyingConcentratedBonus = false;
            }
        }

        if (!Main.dedServ)
        {
            if (_flares.Count >= 24)
                _flares.RemoveAt(0);

            _flares.Add(new ImpactFlare(target.Center, Main.GameUpdateCount, Stacks >= 2 ? 1.35f : 1.0f));
            ParticleSystem.SpawnBurst(ParticlePresets.SolarSpark, target.Center, 7, 3f, 8f);
        }
    }
}

public sealed class ConcentratedIntentGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private bool _focused;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (_focused || !projectile.friendly || projectile.hostile)
            return;

        if (projectile.owner < 0 || projectile.owner >= Main.maxPlayers)
            return;

        Player owner = Main.player[projectile.owner];
        if (!owner.active || !owner.TryGetModPlayer(out ConcentratedIntentPlayer cip) || cip.Stacks <= 0)
            return;

        if (owner.heldProj == projectile.whoAmI ||
            projectile.aiStyle is ProjAIStyleID.HeldProjectile or ProjAIStyleID.Spear or ProjAIStyleID.ShortSword or ProjAIStyleID.Whip or ProjAIStyleID.Yoyo)
            return;

        float speed = projectile.velocity.Length();
        if (speed < 2f || projectile.owner != Main.myPlayer || Main.dedServ)
            return;

        _focused = true;
        Vector2 aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(projectile.velocity.SafeNormalize(Vector2.UnitX));
        Vector2 currentDir = projectile.velocity / speed;

        ConcentratedIntentProfile cfg = CovenantOfConcentratedIntentPerk.DefaultProfile;
        float focusLerp = cip.Stacks >= 2 ? cfg.SpreadReductionRank2 : cfg.SpreadReductionRank1;
        Vector2 compressedDir = Vector2.Lerp(currentDir, aimDir, focusLerp).SafeNormalize(aimDir);
        projectile.velocity = compressedDir * speed;
    }
}

public sealed class ConcentratedIntentVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 26;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out ConcentratedIntentPlayer cip) &&
        cip.Flares.Count > 0;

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

        DrawImpactFlares(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawImpactFlares(sb, targetTransform);
    }

    private static void DrawImpactFlares(SpriteBatch sb, Matrix transform)
    {
        Player lp = Main.LocalPlayer;
        ConcentratedIntentPlayer cip = lp.GetModPlayer<ConcentratedIntentPlayer>();
        IReadOnlyList<ConcentratedIntentPlayer.ImpactFlare> flares = cip.Flares;
        if (flares.Count == 0)
            return;

        uint now = Main.GameUpdateCount;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        for (int i = 0; i < flares.Count; i++)
        {
            float age = now - flares[i].SpawnTick;
            float t = Math.Clamp(age / 18f, 0f, 1f);
            float fade = 1f - t;

            EffectDrawing.DrawSapphireRays(
                sb: sb,
                screenPos: flares[i].WorldPos - Main.screenPosition,
                diameterPx: 145f * flares[i].Scale * (0.65f + 0.35f * fade),
                rotation: t * 1.8f + i,
                outerColor: new Color(36, 12, 4),
                innerColor: new Color(255, 200, 68),
                coreColor: new Color(255, 252, 235),
                intensity: 1.35f * fade,
                rayDensity: 1.5f,
                coreRadius: 0.16f,
                transformMatrix: transform
            );
        }

        sb.End();
    }
}