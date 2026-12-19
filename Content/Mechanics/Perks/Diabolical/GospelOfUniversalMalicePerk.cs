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

public sealed record UniversalMaliceProfile(
    float AggroSearchRadiusPx = 1150f,       // Радиус взаимной агрессии врагов
    float InfightingDamageMultiplier = 3.50f,// 350% урона врагов друг по другу
    float PlayerBonusVsInfighting = 1.30f,   // 1.30x урона игрока по дерущимся врагам
    float NonBossProjSpeedMultiplier = 1.75f,// +75% скорости вражеских снарядов (кроме боссов)
    int HostilePierceHitCooldown = 12,       // Кулдаун пронзания одной цели вражеским снарядом
    int PariahDurationTicks = 240            // 4.0 сек метки изгоя на ударенном игроком враге
);

public sealed class GospelOfUniversalMalicePerk : PerkDefinition
{
    public static readonly UniversalMaliceProfile DefaultProfile = new();

    public override string DisplayName => "Gospel of Universal Malice";
    public override PerkRarity Rarity => PerkRarity.Diabolical;
    public override int MaxStacks => 1;

    public override string FlavorQuote =>
        "\"Whisper one word of malice into the abyss, and every beast will tear its own kin apart—while their stray bolts skewer everything in their path.\"";

    public override IReadOnlyList<string> BoonLines =>
    [
        "Shatters faction loyalties: non-boss enemies and boss minions turn hostile toward one another, dealing 350% damage to fellow foes.",
        "Striking an enemy brands it as a pariah, forcing nearby foes to prioritize it; you deal 1.30x multiplicative damage to enemies engaged in infighting."
    ];

    public override IReadOnlyList<string> TollLines =>
    [
        "Non-boss hostile projectiles gain +75% velocity. Their ability to pierce enemies remains with the seal.",
        "Enemy aggression range increases by +30%, filling the arena with high-velocity crossfire that pierces through the entire pack."
    ];

    public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
    {
        if (stacks <= 0)
            return ScreenDistortionProfile.None;

        return new ScreenDistortionProfile(
            Desaturate: 0.14f,
            BlindspotIntensity: 0.18f,
            EdgeDepth: 0.16f
        );
    }

    public override void PreviewVisual(Player player, int nextRank)
    {
        if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
            return;

        ScreenPostProcessSystem.TriggerPixelSort(
            player.MountedCenter,
            strength: 0.45f,
            angle: -0.35f,
            threshold: 0.06f,
            streakLength: 0.18f,
            decay: 0.22f
        );
    }

    public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
    {
        if (stacks <= 0 || target.friendly || target.lifeMax <= 5)
            return;

        if (target.TryGetGlobalNPC(out UniversalMaliceGlobalNPC maliceNpc))
            maliceNpc.PariahTicks = DefaultProfile.PariahDurationTicks;
    }

    public static bool IsAnyPlayerWithMaliceNear(Vector2 worldPos, float maxDistPx = 2200f)
    {
        float maxDistSq = maxDistPx * maxDistPx;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || !p.TryGetModPlayer(out PerkPlayer pp))
                continue;

            if (pp.GetStacks(nameof(GospelOfUniversalMalicePerk)) > 0 &&
                Vector2.DistanceSquared(p.Center, worldPos) <= maxDistSq)
                return true;
        }
        return false;
    }

    public static bool IsBossOrSegment(NPC npc)
    {
        if (npc.boss || (npc.type >= 0 && npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type]))
            return true;

        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[npc.realLife];
            if (head.active && (head.boss || (head.type >= 0 && head.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[head.type])))
                return true;
        }

        return false;
    }
}

public sealed class UniversalMaliceGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private int _rivalNpcIndex = -1;
    private int _meleeInfightCooldown;

    public int PariahTicks { get; set; }
    public int RivalNpcIndex => _rivalNpcIndex;
    public bool IsInfighting => PariahTicks > 0 || (_rivalNpcIndex >= 0 && _rivalNpcIndex < Main.maxNPCs && Main.npc[_rivalNpcIndex].active);

    public override void AI(NPC npc)
    {
        if (PariahTicks > 0)
            PariahTicks--;

        if (_meleeInfightCooldown > 0)
            _meleeInfightCooldown--;

        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter || npc.lifeMax <= 5)
        {
            _rivalNpcIndex = -1;
            return;
        }

        if (GospelOfUniversalMalicePerk.IsBossOrSegment(npc) ||
            !GospelOfUniversalMalicePerk.IsAnyPlayerWithMaliceNear(npc.Center))
        {
            _rivalNpcIndex = -1;
            return;
        }

        UniversalMaliceProfile cfg = GospelOfUniversalMalicePerk.DefaultProfile;

        if (Main.GameUpdateCount % 15 == (uint)(npc.whoAmI % 15) ||
            _rivalNpcIndex < 0 || _rivalNpcIndex >= Main.maxNPCs || !Main.npc[_rivalNpcIndex].active)
        {
            _rivalNpcIndex = FindRivalTarget(npc, cfg.AggroSearchRadiusPx);
        }

        if (_rivalNpcIndex < 0 || _rivalNpcIndex >= Main.maxNPCs)
            return;

        NPC rival = Main.npc[_rivalNpcIndex];
        if (!rival.active || rival.friendly || rival.dontTakeDamage)
        {
            _rivalNpcIndex = -1;
            return;
        }

        // Подтягиваем врагов друг к другу в рукопашную схватку
        Vector2 delta = rival.Center - npc.Center;
        float dist = delta.Length();
        if (dist > 16f && npc.knockBackResist > 0f)
        {
            Vector2 dir = delta / dist;
            npc.direction = Math.Sign(dir.X) == 0 ? npc.direction : Math.Sign(dir.X);
            npc.velocity = Vector2.Lerp(npc.velocity, dir * Math.Max(4.5f, npc.velocity.Length()), 0.06f);
        }

        // Контактный удар врага по врагу
        if (_meleeInfightCooldown <= 0 && npc.damage > 0 && npc.Hitbox.Intersects(rival.Hitbox))
        {
            _meleeInfightCooldown = 28;
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int dmg = Math.Max(1, (int)MathF.Round(npc.damage * cfg.InfightingDamageMultiplier));
                NPC.HitInfo strike = new()
                {
                    Damage = dmg,
                    Knockback = 4f,
                    HitDirection = Math.Sign(rival.Center.X - npc.Center.X),
                    Crit = false,
                    DamageType = DamageClass.Default
                };
                rival.StrikeNPC(strike);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendStrikeNPC(rival, strike);
            }
        }
    }

    public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        if (IsInfighting && player.TryGetModPlayer(out PerkPlayer pp) &&
            pp.GetStacks(nameof(GospelOfUniversalMalicePerk)) > 0)
        {
            modifiers.FinalDamage *= GospelOfUniversalMalicePerk.DefaultProfile.PlayerBonusVsInfighting;
        }
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (!IsInfighting || !projectile.friendly || projectile.hostile)
            return;

        if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers &&
            Main.player[projectile.owner].TryGetModPlayer(out PerkPlayer pp) &&
            pp.GetStacks(nameof(GospelOfUniversalMalicePerk)) > 0)
        {
            modifiers.FinalDamage *= GospelOfUniversalMalicePerk.DefaultProfile.PlayerBonusVsInfighting;
        }
    }

    private static int FindRivalTarget(NPC self, float maxRadiusPx)
    {
        int bestIdx = -1;
        float bestScore = float.MaxValue;
        float maxSq = maxRadiusPx * maxRadiusPx;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == self.whoAmI)
                continue;

            NPC other = Main.npc[i];
            if (!other.active || other.friendly || other.dontTakeDamage || other.CountsAsACritter || other.lifeMax <= 5)
                continue;

            if (GospelOfUniversalMalicePerk.IsBossOrSegment(other))
                continue;

            float dSq = Vector2.DistanceSquared(self.Center, other.Center);
            if (dSq > maxSq)
                continue;

            // Метка изгоя (Pariah) делает цель приоритетной мишенью для всех мобов вокруг
            bool isPariah = other.TryGetGlobalNPC(out UniversalMaliceGlobalNPC m) && m.PariahTicks > 0;
            float score = isPariah ? dSq * 0.25f : dSq;
            if (score < bestScore)
            {
                bestScore = score;
                bestIdx = i;
            }
        }

        return bestIdx;
    }
}

public sealed class UniversalMaliceGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private readonly Dictionary<int, uint> _npcHitCooldowns = new(8);
    private int _shooterNpcIndex = -1;
    private bool _malicePiercingActive;

    public bool IsMalicePiercing => _malicePiercingActive;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!projectile.hostile || projectile.friendly)
            return;

        if (!GospelOfUniversalMalicePerk.IsAnyPlayerWithMaliceNear(projectile.Center))
            return;

        if (source is EntitySource_Parent { Entity: NPC parentNpc })
            _shooterNpcIndex = parentNpc.whoAmI;

        bool fromBoss = (_shooterNpcIndex >= 0 && _shooterNpcIndex < Main.maxNPCs &&
                         Main.npc[_shooterNpcIndex].active &&
                         GospelOfUniversalMalicePerk.IsBossOrSegment(Main.npc[_shooterNpcIndex])) ||
                        IsNearActiveBossOrigin(projectile.Center);

        UniversalMaliceProfile cfg = GospelOfUniversalMalicePerk.DefaultProfile;

        // Почти бесконечный piercing для всех вражеских снарядов
        projectile.penetrate = -1;
        projectile.maxPenetrate = -1;
        _malicePiercingActive = true;

        // Ускорение на +75% для всех снарядов, КРОМЕ боссов
        if (!fromBoss && projectile.velocity.LengthSquared() >= 2.25f)
        {
            float speedGain = 0f;
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                Player player = Main.player[i];
                if (!player.active || player.dead || Vector2.DistanceSquared(player.Center, projectile.Center) > 2200f * 2200f
                    || !player.TryGetModPlayer(out PerkPlayer pp) || pp.GetStacks(nameof(GospelOfUniversalMalicePerk)) <= 0)
                    continue;

                speedGain = Math.Max(speedGain, PerkStatPipeline.ResolveDownside(player, nameof(GospelOfUniversalMalicePerk), "HostileProjectileSpeed", cfg.NonBossProjSpeedMultiplier - 1f));
            }
            projectile.velocity *= 1f + speedGain;
        }
    }

    public override void PostAI(Projectile projectile)
    {
        if (!_malicePiercingActive || !projectile.hostile || !projectile.active)
            return;

        // Удерживаем бесконечный пробой, даже если модовый снаряд сбрасывает penetrate
        if (projectile.penetrate > 0)
            projectile.penetrate = -1;

        if (Main.netMode == NetmodeID.MultiplayerClient || projectile.damage <= 0)
            return;

        uint now = Main.GameUpdateCount;
        UniversalMaliceProfile cfg = GospelOfUniversalMalicePerk.DefaultProfile;
        Rectangle projHb = projectile.Hitbox;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (i == _shooterNpcIndex)
                continue;

            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter || npc.lifeMax <= 5)
                continue;

            if (!projHb.Intersects(npc.Hitbox))
                continue;

            if (_npcHitCooldowns.TryGetValue(i, out uint nextAllowedTick) && now < nextAllowedTick)
                continue;

            _npcHitCooldowns[i] = now + (uint)cfg.HostilePierceHitCooldown;

            int infightDamage = Math.Max(1, (int)MathF.Round(projectile.damage * cfg.InfightingDamageMultiplier));
            NPC.HitInfo strike = new()
            {
                Damage = infightDamage,
                Knockback = 2.5f,
                HitDirection = Math.Sign(projectile.velocity.X),
                Crit = false,
                DamageType = DamageClass.Default
            };
            npc.StrikeNPC(strike);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendStrikeNPC(npc, strike);
        }
    }

    private static bool IsNearActiveBossOrigin(Vector2 spawnPos)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && GospelOfUniversalMalicePerk.IsBossOrSegment(npc) &&
                Vector2.DistanceSquared(npc.Center, spawnPos) <= 180f * 180f)
                return true;
        }
        return false;
    }
}

public sealed class UniversalMaliceVisualSystem : ModSystem, ICinematicScenePass
{
    public int Priority => 27;

    public bool IsActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer is { active: true, dead: false } lp &&
        lp.TryGetModPlayer(out PerkPlayer pp) &&
        pp.GetStacks(nameof(GospelOfUniversalMalicePerk)) > 0;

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

        DrawMaliceLinks(Main.spriteBatch, Main.GameViewMatrix.TransformationMatrix);
    }

    public void DrawColoredOverWorld(SpriteBatch sb, Matrix targetTransform, Matrix screenOffset, int canvasWidth, int canvasHeight)
    {
        if (IsActive)
            DrawMaliceLinks(sb, targetTransform);
    }

    private static void DrawMaliceLinks(SpriteBatch sb, Matrix transform)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Color darkCol = new(16, 2, 6);
        Color crimsonCol = new(238, 18, 64);
        Color coreCol = new(255, 165, 185);

        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);

        int drawnLinks = 0;
        for (int i = 0; i < Main.maxNPCs && drawnLinks < 16; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || !npc.TryGetGlobalNPC(out UniversalMaliceGlobalNPC m))
                continue;

            int rivalIdx = m.RivalNpcIndex;
            if (rivalIdx < 0 || rivalIdx >= Main.maxNPCs || !Main.npc[rivalIdx].active)
                continue;

            drawnLinks++;
            EffectDrawing.DrawUltraHDLightning(
                sb: sb,
                startScreenPos: npc.Center - Main.screenPosition,
                endScreenPos: Main.npc[rivalIdx].Center - Main.screenPosition,
                seed: MathF.Floor(time * 18f) + i * 3.7f,
                thicknessPx: 1.8f,
                maxDisplacementPx: 14f,
                opacity: 0.62f,
                darkShadowColor: darkCol,
                primaryGlowColor: crimsonCol,
                coreColor: coreCol,
                spawnBranches: false
            );
        }

        sb.End();
    }
}