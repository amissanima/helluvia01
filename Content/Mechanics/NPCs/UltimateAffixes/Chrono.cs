using System;
using System.Collections.Generic;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class Chrono : MonsterAffix
{
    private int _blinkCooldown = 150;
    private Vector2 _blinkTargetPos;

    private int _timeStopCooldown = 120; // Первый залп наводящихся орбов уже через 2 секунды
    private int _frozenReleaseTimer;
    private readonly List<int> _frozenProjectiles = new();

    private bool _phaseTwoTriggered;
    private int _phaseWaveVisualTimer;
    private int _spiralTimer;
    private float _spiralAngle;
    private int _abilityDamage;

    public override int Weight => 5;
    public override bool IsUltimate => true;
    public override Color? TintColor => new Color(110, 245, 220);

    public override void OnSpawn(NPC npc)
    {
        _abilityDamage = Math.Max(15, (int)(npc.damage * 0.75f));

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            npc.lifeMax = (int)(npc.lifeMax * 3.1f);
            npc.life = npc.lifeMax;
            npc.damage = (int)(npc.damage * 1.3f);
            npc.defense += 12;
            npc.knockBackResist = 0.05f;
        }

        Vector2 oldBottom = npc.Bottom;
        npc.scale *= 1.35f;
        npc.width = (int)(npc.width * 1.35f);
        npc.height = (int)(npc.height * 1.35f);
        npc.Bottom = oldBottom;
    }

    public override void AI(NPC npc)
    {
        if (_phaseWaveVisualTimer > 0)
            _phaseWaveVisualTimer--;

        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(npc.Center, 0.25f, 1.0f, 0.95f);

            if (Main.rand.NextBool(_phaseTwoTriggered ? 1 : 2))
            {
                Vector2 orbit = npc.Center + Main.rand.NextVector2CircularEdge(npc.width * 0.85f, npc.height * 0.85f);
                Dust d = Dust.NewDustPerfect(orbit, DustID.UltraBrightTorch, Vector2.Zero, Scale: _phaseTwoTriggered ? 1.5f : 1.2f);
                d.noGravity = true;
            }
        }

        int orbType = ModContent.ProjectileType<ChronoRiftOrb>();

        // --- 1. ЗАМОРОЗКА ВРЕМЕНИ: БЫСТРЫЙ СПАВН СФЕР С ПРИЦЕЛЬНЫМИ НИТЯМИ ---
        _timeStopCooldown--;

        if (_timeStopCooldown <= 0)
        {
            // Чаще перезаряжается: раз в 3.6 сек в 1-й фазе и раз в 2.5 сек во 2-й
            _timeStopCooldown = _phaseTwoTriggered ? 150 : 215;
            _frozenReleaseTimer = 48; // 0.8 секунды на прицеливание, затем резкий залп

            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item15, npc.Center);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                _frozenProjectiles.Clear();
                int count = _phaseTwoTriggered ? 12 : 8;
                float radius = 105f;

                for (int i = 0; i < count; i++)
                {
                    float angle = MathHelper.TwoPi / count * i;
                    Vector2 spawnPos = npc.Center + angle.ToRotationVector2() * radius;

                    int p = Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        spawnPos,
                        Vector2.Zero,
                        orbType,
                        (int)(_abilityDamage * 1.1f),
                        2f,
                        Main.myPlayer,
                        ai0: 1f // Режим стазиса (рисует нить прицела на игрока)
                    );

                    if (Main.projectile.IndexInRange(p))
                    {
                        Main.projectile[p].netUpdate = true;
                        _frozenProjectiles.Add(p);
                    }
                }
            }
        }

        if (_frozenReleaseTimer > 0)
        {
            _frozenReleaseTimer--;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (_frozenReleaseTimer > 0)
                {
                    for (int i = 0; i < _frozenProjectiles.Count; i++)
                    {
                        int p = _frozenProjectiles[i];
                        if (Main.projectile.IndexInRange(p) && Main.projectile[p].active && Main.projectile[p].type == orbType)
                        {
                            Main.projectile[p].velocity = Vector2.Zero;
                        }
                    }
                }
                else
                {
                    npc.TargetClosest();
                    Player target = Main.player[npc.target];
                    Vector2 aimPos = (target.active && !target.dead) ? target.Center : npc.Center + Vector2.UnitX * 100f;

                    for (int i = 0; i < _frozenProjectiles.Count; i++)
                    {
                        int p = _frozenProjectiles[i];
                        if (Main.projectile.IndexInRange(p) && Main.projectile[p].active && Main.projectile[p].type == orbType)
                        {
                            Vector2 dir = (aimPos - Main.projectile[p].Center).SafeNormalize(Vector2.UnitX);
                            Main.projectile[p].ai[0] = 0f; // Выключаем нить прицела, включаем полёт
                            Main.projectile[p].velocity = dir * (_phaseTwoTriggered ? 14.5f : 12f);
                            Main.projectile[p].netUpdate = true;
                        }
                    }
                    _frozenProjectiles.Clear();
                }
            }

            if (_frozenReleaseTimer == 0 && Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item12, npc.Center);
        }

        // --- 2. ВРЕМЕННОЙ СКАЧОК: ВЫБРОС ОРБОВ ИЗ ТОЧКИ ИСЧЕЗНОВЕНИЯ И ТОЧКИ ПОЯВЛЕНИЯ ---
        _blinkCooldown--;

        if (_blinkCooldown == 35)
        {
            npc.TargetClosest();
            Player target = Main.player[npc.target];
            if (target.active && !target.dead)
            {
                Vector2 candidate = target.Center + new Vector2(-target.direction * 145f, -24f);
                _blinkTargetPos = Collision.SolidCollision(candidate - npc.Size * 0.5f, npc.width, npc.height)
                    ? target.Center + new Vector2(0f, -95f)
                    : candidate;
            }
            else
            {
                _blinkTargetPos = npc.Center;
            }
        }

        if (_blinkCooldown <= 0)
        {
            _blinkCooldown = _phaseTwoTriggered ? 135 : 195;
            Vector2 oldCenter = npc.Center;

            if (Main.netMode != NetmodeID.MultiplayerClient && _blinkTargetPos != Vector2.Zero)
            {
                npc.Center = _blinkTargetPos;
                npc.velocity = (Main.player[npc.target].Center - npc.Center).SafeNormalize(Vector2.Zero) * 4f;
                npc.netUpdate = true;

                // 6 орбов из старой точки (где исчез)
                for (int i = 0; i < 6; i++)
                {
                    float angle = MathHelper.TwoPi / 6f * i;
                    Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        oldCenter,
                        angle.ToRotationVector2() * 8f,
                        orbType,
                        _abilityDamage,
                        2f,
                        Main.myPlayer
                    );
                }

                // 6 орбов из новой точки появления (со сдвигом угла на 30° для перекрёстного огня)
                for (int i = 0; i < 6; i++)
                {
                    float angle = MathHelper.TwoPi / 6f * i + (MathHelper.Pi / 6f);
                    Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        angle.ToRotationVector2() * 8.5f,
                        orbType,
                        _abilityDamage,
                        2f,
                        Main.myPlayer
                    );
                }
            }

            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Item8, npc.Center);
                for (int i = 0; i < 24; i++)
                {
                    Dust.NewDustPerfect(oldCenter, DustID.UltraBrightTorch, Main.rand.NextVector2Circular(6f, 6f), Scale: 1.5f).noGravity = true;
                    Dust.NewDustPerfect(npc.Center, DustID.UltraBrightTorch, Main.rand.NextVector2Circular(6f, 6f), Scale: 1.5f).noGravity = true;
                }
            }

            _blinkTargetPos = Vector2.Zero;
        }

        // --- 3. ВТОРАЯ ФАЗА ПРИ <= 50% ХП: «ПЕТЛЯ ВРЕМЕНИ» ---
        if (!_phaseTwoTriggered && npc.life > 0 && npc.life <= npc.lifeMax * 0.5f)
        {
            _phaseTwoTriggered = true;
            _phaseWaveVisualTimer = 45;
            _spiralTimer = 110;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                int heal = (int)(npc.lifeMax * 0.15f);
                npc.life = Math.Min(npc.lifeMax, npc.life + heal);
                npc.HealEffect(heal, broadcast: true);
                npc.damage = (int)(npc.damage * 1.25f);
                _abilityDamage = (int)(_abilityDamage * 1.2f);
                npc.netUpdate = true;
            }

            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Roar, npc.Center);

                Player localPlayer = Main.LocalPlayer;
                if (localPlayer.active && !localPlayer.dead && Vector2.Distance(npc.Center, localPlayer.Center) <= 380f)
                {
                    localPlayer.AddBuff(BuffID.Slow, 240);
                    localPlayer.velocity *= 0.15f;
                }
            }
        }

        if (_spiralTimer > 0)
        {
            _spiralTimer--;
            _spiralAngle += 0.35f;

            if (Main.netMode != NetmodeID.MultiplayerClient && _spiralTimer % 4 == 0)
            {
                for (int arm = 0; arm < 2; arm++)
                {
                    float angle = _spiralAngle + arm * MathHelper.Pi;
                    Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        angle.ToRotationVector2() * 9f,
                        orbType,
                        _abilityDamage,
                        2f,
                        Main.myPlayer
                    );
                }
            }
        }
    }

    // --- 4. КАСТОМНЫЙ GLOW-РЕНДЕР АУРЫ, ЦИФЕРБЛАТА И ПОРТАЛА ---
    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        var style = EffectDrawing.GlowPresets.ChronoStasis;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 npcScreen = npc.Center - screenPos;

        float auraScale = (_phaseTwoTriggered ? 0.65f : 0.48f) * npc.scale;
        EffectDrawing.DrawGlowOnly(
            bloom,
            npcScreen,
            bloomOrigin,
            Main.GlobalTimeWrappedHourly * 2f,
            new Vector2(auraScale),
            style,
            opacity: _phaseTwoTriggered ? 0.85f : 0.6f,
            worldPosForLight: npc.Center
        );

        float clockRot = Main.GlobalTimeWrappedHourly * (_phaseTwoTriggered ? 2.4f : 1.1f);
        float armLen = (_phaseTwoTriggered ? 130f : 90f) * npc.scale;
        for (int i = 0; i < 4; i++)
        {
            float rot = clockRot + MathHelper.PiOver2 * i;
            Main.EntitySpriteDraw(
                ribbon,
                npcScreen,
                null,
                EffectDrawing.Emission(style.PrimaryColor, _phaseTwoTriggered ? 0.55f : 0.35f),
                rot,
                new Vector2(0f, ribbon.Height * 0.5f),
                new Vector2(armLen / ribbon.Width, 12f / ribbon.Height),
                SpriteEffects.None,
                0f
            );
        }

        if (_blinkCooldown > 0 && _blinkCooldown <= 35 && _blinkTargetPos != Vector2.Zero)
        {
            float charge = 1f - (_blinkCooldown / 35f);
            Vector2 portalScreen = _blinkTargetPos - screenPos;

            EffectDrawing.DrawGlowOnly(
                bloom,
                portalScreen,
                bloomOrigin,
                -Main.GlobalTimeWrappedHourly * 8f,
                new Vector2(0.15f + charge * 0.45f),
                style,
                opacity: 0.4f + charge * 0.6f
            );

            Vector2 diff = _blinkTargetPos - npc.Center;
            float dist = diff.Length();
            if (dist > 8f)
            {
                Main.EntitySpriteDraw(
                    ribbon,
                    npcScreen,
                    null,
                    EffectDrawing.Emission(style.SecondaryColor, 0.4f * charge),
                    diff.ToRotation(),
                    new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(dist / ribbon.Width, 10f / ribbon.Height),
                    SpriteEffects.None,
                    0f
                );
            }
        }

        if (_phaseWaveVisualTimer > 0)
        {
            float waveProgress = 1f - (_phaseWaveVisualTimer / 45f);
            float diameter = MathHelper.Lerp(60f, 760f, waveProgress);
            float alpha = (1f - waveProgress) * 0.85f;

            Main.EntitySpriteDraw(
                bloom,
                npcScreen,
                null,
                EffectDrawing.Emission(style.PrimaryColor, alpha),
                0f,
                bloomOrigin,
                new Vector2(diameter / bloom.Width),
                SpriteEffects.None,
                0f
            );
        }
    }

    // --- 5. ПОСМЕРТНЫЙ КОЛЛАПС ВРЕМЕНИ ---
    public override void OnKill(NPC npc)
    {
        int blastDamage = Math.Max(35, (int)(_abilityDamage * 1.6f));
        int orbType = ModContent.ProjectileType<ChronoRiftOrb>();

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            for (int i = 0; i < 12; i++)
            {
                float angle = MathHelper.TwoPi / 12f * i;
                Vector2 startPos = npc.Center + angle.ToRotationVector2() * 240f;
                Vector2 inwardVel = -angle.ToRotationVector2() * 8f;

                int p = Projectile.NewProjectile(
                    npc.GetSource_Death(),
                    startPos,
                    inwardVel,
                    orbType,
                    blastDamage,
                    4f,
                    Main.myPlayer
                );

                if (Main.projectile.IndexInRange(p))
                {
                    Main.projectile[p].timeLeft = 110;
                    Main.projectile[p].netUpdate = true;
                }
            }
        }

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item15, npc.Center);

            Player localPlayer = Main.LocalPlayer;
            if (localPlayer.active && !localPlayer.dead && Vector2.Distance(npc.Center, localPlayer.Center) < 320f)
            {
                Vector2 pullDir = (npc.Center - localPlayer.Center).SafeNormalize(Vector2.Zero);
                localPlayer.velocity = pullDir * 9f;
            }
        }
    }
}