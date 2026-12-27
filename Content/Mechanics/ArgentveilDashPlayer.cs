#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Items.Weapons;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles.Weapons;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Управляет грациозным серебряным дэшем и пробуждением лука Argentveil:
/// - Дэш открывается, если лук находится в руках игрока > 8.0 секунд (480 тиков);
/// - ПКМ перехватывается напрямую в PostUpdate, поэтому дэш срабатывает МГНОВЕННО даже во время зажатого ЛКМ!
/// - Дэш проходит сквозь врагов БЕЗ контактного урона (CanBeHitByNPC => false во время дэша),
///   но сквозь вражеские прожектайлы урон СОХРАНЯЕТСЯ, при этом проход сквозь снаряд вызывает доп. фантома!
/// - На месте старта дэша всегда спавнится фантом с луком (+35% урона игрока);
/// - Если дэш прошёл сквозь врага — на месте окончания дэша спавнится ещё один фантом!
/// </summary>
public sealed class ArgentveilDashPlayer : ModPlayer
{
    private int _heldWarmupTicks;
    private bool _announcedAwaken;
    private bool _wasRmbDown;

    private int _dashTicks;
    private int _dashMaxTicks;
    private Vector2 _dashVelocity;
    private Vector2 _dashStartWorld;
    private int _dashBaseDamage;
    private float _dashKnockback;
    private bool _passedThroughEnemy;
    private bool _spawnedProjectilePhantom;
    private int _postDashContactGrace;

    public bool IsHoldingArgentveil =>
        Player.active && !Player.dead && Player.HeldItem.type == ModContent.ItemType<Argentveil>();

    public bool IsDashUnlocked => IsHoldingArgentveil && _heldWarmupTicks >= GetConfig().EquipWarmupTicks;
    public float WarmupProgress01 => Math.Clamp(_heldWarmupTicks / (float)Math.Max(1, GetConfig().EquipWarmupTicks), 0f, 1f);
    public bool IsDashing => _dashTicks > 0;
    public float DashProgress01 => _dashMaxTicks > 0 ? Math.Clamp(1f - _dashTicks / (float)_dashMaxTicks, 0f, 1f) : 0f;
    public Vector2 DashDirection => _dashVelocity.SafeNormalize(new Vector2(Player.direction, 0f));

    private ArgentveilProfile GetConfig() =>
        BowWeaponProfile.For(ModContent.ItemType<Argentveil>())?.Argentveil ?? new ArgentveilProfile();

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_dashTicks > 0 || _postDashContactGrace > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public Vector2 ResolveDashDirection()
    {
        float x = (Player.controlRight ? 1f : 0f) - (Player.controlLeft ? 1f : 0f);
        float y = (Player.controlDown ? 1f : 0f) - (Player.controlUp ? 1f : 0f);
        Vector2 v = new(x, y);
        if (v.LengthSquared() > 0.01f)
            return Vector2.Normalize(v);

        if (Player.whoAmI == Main.myPlayer)
        {
            Vector2 toCursor = Main.MouseWorld - Player.Center;
            if (toCursor.LengthSquared() > 16f)
                return Vector2.Normalize(toCursor);
        }
        return new Vector2(Player.direction, 0f);
    }

    public void StartGracefulDash(int weaponDamage, float knockback, ArgentveilProfile cfg)
    {
        Vector2 dir = ResolveDashDirection();
        _dashMaxTicks = Math.Max(6, cfg.DashDurationTicks);
        _dashTicks = _dashMaxTicks;
        _dashVelocity = dir * cfg.DashSpeedPxPerTick;
        _dashStartWorld = Player.Center;
        _dashBaseDamage = Math.Max(1, weaponDamage);
        _dashKnockback = knockback;
        _passedThroughEnemy = false;
        _spawnedProjectilePhantom = false;
        _postDashContactGrace = 0;

        Player.RemoveAllGrapplingHooks();
        Player.velocity = _dashVelocity;
        Player.ChangeDir(dir.X >= 0f ? 1 : -1);
        Player.fallStart = (int)(Player.position.Y / 16f);

        SpawnPhantomAt(_dashStartWorld, dir.ToRotation(), cfg);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f, Volume = 0.88f }, _dashStartWorld);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.55f, Volume = 0.72f }, _dashStartWorld);
            EffectDrawing.SpawnArgentveilDashBurst(_dashStartWorld, dir.ToRotation(), isExit: false);
            if (Player.whoAmI == Main.myPlayer)
                WeaponScreenEffectSystem.AddCameraPunch(Player, _dashStartWorld, dir, 5.2f, 10f, 7, 1100f, "ArgentDash", Player.HeldItem, 0.94f);
        }
    }

    public bool TryTriggerRmbDash(ArgentveilProfile cfg)
    {
        if (IsDashing || !IsDashUnlocked || Player.CCed || Player.noItems)
            return false;

        OccultCooldownPlayer cd = Player.GetModPlayer<OccultCooldownPlayer>();
        if (!cd.IsReady(cfg.DashCooldownKey))
            return false;

        Item held = Player.HeldItem;
        int resolvedCd = OccultWeaponCooldownSystem.ResolveCooldownTicks(Player, held, cfg.DashCooldownTicks, cfg.DashCooldownKey);
        cd.StartCooldown(
            cfg.DashCooldownKey,
            resolvedCd,
            readyLabel: cfg.DashReadyLabel,
            readyColor: new Color(224, 240, 255),
            readySound: SoundID.Item29 with { Pitch = 0.65f, Volume = 0.65f }
        );

        int dmg = Math.Max(1, Player.GetWeaponDamage(held));
        float kb = Player.GetWeaponKnockback(held, held.knockBack);
        StartGracefulDash(dmg, kb, cfg);
        return true;
    }

    private void SpawnPhantomAt(Vector2 worldPos, float initialAngle, ArgentveilProfile cfg)
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        int phantomDmg = Math.Max(1, (int)MathF.Round(_dashBaseDamage * cfg.PhantomDamageMult));
        Projectile.NewProjectile(
            Player.GetSource_ItemUse(Player.HeldItem),
            worldPos,
            initialAngle.ToRotationVector2(),
            ModContent.ProjectileType<ArgentveilPhantomArcher>(),
            phantomDmg,
            _dashKnockback * 1.15f,
            Player.whoAmI,
            ai0: Player.direction,
            ai1: 0f,
            ai2: ModContent.ItemType<Argentveil>()
        );
    }

    public override void PostUpdate()
    {
        ArgentveilProfile cfg = GetConfig();

        if (_postDashContactGrace > 0)
            _postDashContactGrace--;

        if (IsHoldingArgentveil)
        {
            if (_heldWarmupTicks < cfg.EquipWarmupTicks)
            {
                _heldWarmupTicks++;
                if (_heldWarmupTicks >= cfg.EquipWarmupTicks && !_announcedAwaken)
                {
                    _announcedAwaken = true;
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.60f, Volume = 0.78f }, Player.MountedCenter);
                        EffectDrawing.SpawnArgentveilAwakenRing(Player.MountedCenter);
                        if (Player.whoAmI == Main.myPlayer)
                            CombatText.NewText(Player.Hitbox, new Color(220, 238, 255), "ARGENTVEIL DASH READY!", dramatic: false);
                    }
                }
            }

            if (Player.whoAmI == Main.myPlayer)
            {
                bool rmbDown = Main.mouseRight && !Player.mouseInterface && !Main.mapFullscreen;
                bool rmbJustPressed = rmbDown && !_wasRmbDown;
                _wasRmbDown = rmbDown;

                if (rmbJustPressed)
                    TryTriggerRmbDash(cfg);
            }
        }
        else
        {
            _heldWarmupTicks = 0;
            _announcedAwaken = false;
            _wasRmbDown = false;
        }
    }

    public override void PreUpdateMovement()
    {
        if (_dashTicks <= 0)
            return;

        ArgentveilProfile cfg = GetConfig();

        Player.gravity = 0f;
        Player.noFallDmg = true;
        Player.fallStart = (int)(Player.position.Y / 16f);

        float t = 1f - (_dashTicks / (float)Math.Max(1, _dashMaxTicks));
        float speedCurve = MathHelper.Lerp(1.18f, 0.72f, t * t);
        Player.velocity = _dashVelocity * speedCurve;

        Rectangle expandedPlayer = Player.Hitbox;
        expandedPlayer.Inflate(10, 10);
        if (!_passedThroughEnemy)
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                    continue;
                if (NPCID.Sets.CountsAsCritter[npc.type])
                    continue;
                if (expandedPlayer.Intersects(npc.Hitbox))
                {
                    _passedThroughEnemy = true;
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.65f, Volume = 0.75f }, Player.Center);
                        EffectDrawing.SpawnArgentveilPhaseCut(Player.Center, _dashVelocity.ToRotation());
                    }
                    break;
                }
            }
        }

        if (!_spawnedProjectilePhantom)
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active || !p.hostile || p.damage <= 0)
                    continue;
                if (expandedPlayer.Intersects(p.Hitbox))
                {
                    _spawnedProjectilePhantom = true;
                    SpawnPhantomAt(Player.Center, _dashVelocity.ToRotation(), cfg);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.70f, Volume = 0.80f }, Player.Center);
                        EffectDrawing.SpawnArgentveilPhaseCut(Player.Center, _dashVelocity.ToRotation());
                    }
                    break;
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Player.Center, new Vector3(0.85f, 0.96f, 1.25f));
            EffectDrawing.SpawnArgentveilDashAfterimage(Player.Center, _dashVelocity.ToRotation(), Player.direction);
            ParticleSystem.Spawn(
                Main.rand.NextBool(2) ? EffectDrawing.ArgentveilSilverSparkParticle : EffectDrawing.ArgentveilSteelNeedleParticle,
                Player.Center + Main.rand.NextVector2Circular(16f, 22f),
                -_dashVelocity * 0.22f + Main.rand.NextVector2Circular(3.2f, 3.2f),
                scaleMult: Main.rand.NextFloat(0.65f, 1.35f),
                lifetimeOverride: 15
            );
        }

        _dashTicks--;
        if (_dashTicks == 0)
        {
            _postDashContactGrace = 8;
            Player.velocity = _dashVelocity * 0.42f;

            if (!Main.dedServ)
                EffectDrawing.SpawnArgentveilDashBurst(Player.Center, _dashVelocity.ToRotation(), isExit: true);

            if (_passedThroughEnemy)
                SpawnPhantomAt(Player.Center, _dashVelocity.ToRotation(), cfg);
        }
    }

    public override void UpdateDead()
    {
        _heldWarmupTicks = 0;
        _announcedAwaken = false;
        _wasRmbDown = false;
        _dashTicks = 0;
        _postDashContactGrace = 0;
    }

    public override void OnEnterWorld()
    {
        _heldWarmupTicks = 0;
        _announcedAwaken = false;
        _wasRmbDown = false;
        _dashTicks = 0;
        _postDashContactGrace = 0;
    }
}
