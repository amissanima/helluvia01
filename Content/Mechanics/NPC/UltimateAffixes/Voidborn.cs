using System;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class Voidborn : MonsterAffix
{
    private int _singularityCooldown = 210;

    // Веер пронзающих лучей-копий пустоты
    private int _spearCooldown = 240;
    private int _spearChargeTimer;
    private readonly float[] _spearAngles = new float[5];
    private int _activeSpearCount;

    private bool _phaseTwoTriggered;
    private int _eclipseWaveTimer;
    private float _orbitAngle;
    private int _orbitFireTimer;
    private int _abilityDamage;

    // Круговорот осколков пустоты на 360° (шаг 0.2 сек = 12 тиков)
    private int _vortexCooldown = 180;
    private int _vortexShotsRemaining;
    private int _vortexShotTimer;
    private float _vortexCurrentAngle;


    public override int Weight => 5;
    public override bool IsUltimate => true;
    public override Color? TintColor => new Color(175, 110, 255);

    public override void OnSpawn(NPC npc)
    {
        _abilityDamage = Math.Max(15, (int)(npc.damage * 0.75f));

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            npc.lifeMax = (int)(npc.lifeMax * 3.15f);
            npc.life = npc.lifeMax;
            npc.damage = (int)(npc.damage * 1.3f);
            npc.defense += 14;
            npc.knockBackResist = 0.05f;
        }

        Vector2 oldBottom = npc.Bottom;
        npc.scale *= 1.38f;
        npc.width = (int)(npc.width * 1.38f);
        npc.height = (int)(npc.height * 1.38f);
        npc.Bottom = oldBottom;
    }

    public override void AI(NPC npc)
    {
        _orbitAngle += _phaseTwoTriggered ? 0.055f : 0.03f;
        if (_eclipseWaveTimer > 0)
            _eclipseWaveTimer--;

        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(npc.Center, 0.65f, 0.20f, 1.15f);
            if (Main.rand.NextBool(_phaseTwoTriggered ? 1 : 2))
            {
                Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Shadowflame, Scale: 1.4f);
                d.velocity = new Vector2(0f, -1.6f);
                d.noGravity = true;
            }
        }

        int voidType = ModContent.ProjectileType<VoidSingularity>();

        // --- 1. ГРАВИТАЦИОННАЯ СИНГУЛЯРНОСТЬ (ЧЁРНАЯ ДЫРА) ---
        _singularityCooldown--;
        if (_singularityCooldown <= 0)
        {
            _singularityCooldown = _phaseTwoTriggered ? 240 : 330;

            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item103, npc.Center);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                npc.TargetClosest();
                Player target = Main.player[npc.target];
                Vector2 spawnPos = (target.active && !target.dead)
                    ? target.Center + Main.rand.NextVector2CircularEdge(220f, 160f)
                    : npc.Center + new Vector2(npc.direction * 160f, -40f);

                Projectile.NewProjectile(
                    npc.GetSource_FromAI(),
                    spawnPos,
                    (target.Center - spawnPos).SafeNormalize(Vector2.Zero) * 3.5f,
                    voidType,
                    _abilityDamage,
                    3f,
                    Main.myPlayer,
                    ai0: 0f // Режим чёрной дыры
                );
            }
        }

       // --- 2. КРУГОВОРОТ ОСКОЛКОВ ПУСТОТЫ НА 360° (КАЖДЫЕ 0.2 СЕК) ---
        _vortexCooldown--;
        if (_vortexCooldown <= 0 && _vortexShotsRemaining <= 0)
        {
            _vortexCooldown = _phaseTwoTriggered ? 210 : 280;
            _vortexShotsRemaining = 12; // Полный оборот 360° (12 выстрелов по 30°)
            _vortexShotTimer = 0;

            npc.TargetClosest();
            Player target = Main.player[npc.target];
            _vortexCurrentAngle = (target.active && !target.dead)
                ? (target.Center - npc.Center).ToRotation()
                : 0f;
        }

        if (_vortexShotsRemaining > 0)
        {
            _vortexShotTimer--;
            if (_vortexShotTimer <= 0)
            {
                _vortexShotTimer = 12; // Ровно 0.2 секунды (12 тиков при 60 FPS)
                _vortexShotsRemaining--;

                if (Main.netMode != NetmodeID.Server)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f, Volume = 0.7f }, npc.Center);

                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    int arms = _phaseTwoTriggered ? 2 : 1; // Во 2-й фазе — двойной круговорот!
                    for (int arm = 0; arm < arms; arm++)
                    {
                        float angle = _vortexCurrentAngle + arm * MathHelper.Pi;
                        Vector2 dir = angle.ToRotationVector2();

                        Projectile.NewProjectile(
                            npc.GetSource_FromAI(),
                            npc.Center + dir * 28f,
                            dir * 12.5f,
                            voidType,
                            (int)(_abilityDamage * 1.1f),
                            3f,
                            Main.myPlayer,
                            ai0: 1f // Режим острого осколка пустоты
                        );
                    }
                }

                // Сдвигаем угол на 30° (2*Pi / 12) для следующего выстрела
                _vortexCurrentAngle += MathHelper.TwoPi / 12f;
            }
        }

        // --- 3. ВТОРАЯ ФАЗА ПРИ <= 50% ХП: «ЗАТМЕНИЕ ПУСТОТЫ» ---
        if (!_phaseTwoTriggered && npc.life > 0 && npc.life <= npc.lifeMax * 0.5f)
        {
            _phaseTwoTriggered = true;
            _eclipseWaveTimer = 45;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                npc.damage = (int)(npc.damage * 1.25f);
                _abilityDamage = (int)(_abilityDamage * 1.2f);
                npc.netUpdate = true;
            }

            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Roar, npc.Center);
                Player localPlayer = Main.LocalPlayer;
                if (localPlayer.active && !localPlayer.dead && Vector2.Distance(npc.Center, localPlayer.Center) <= 450f)
                {
                    localPlayer.AddBuff(BuffID.Darkness, 300);
                    localPlayer.AddBuff(BuffID.ShadowFlame, 240);
                }
            }
        }

        // Во 2-й фазе вокруг босса вращаются 3 пустотных разлома, периодически стреляющие в игрока
        if (_phaseTwoTriggered)
        {
            _orbitFireTimer++;
            if (_orbitFireTimer >= 75)
            {
                _orbitFireTimer = 0;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    npc.TargetClosest();
                    Player target = Main.player[npc.target];
                    Vector2 aimPos = (target.active && !target.dead) ? target.Center : npc.Center + Vector2.UnitY * 100f;

                    for (int i = 0; i < 3; i++)
                    {
                        float angle = _orbitAngle + MathHelper.TwoPi / 3f * i;
                        Vector2 nodePos = npc.Center + angle.ToRotationVector2() * 85f;
                        Vector2 vel = (aimPos - nodePos).SafeNormalize(Vector2.UnitX) * 11.5f;

                        Projectile.NewProjectile(
                            npc.GetSource_FromAI(),
                            nodePos,
                            vel,
                            voidType,
                            _abilityDamage,
                            2f,
                            Main.myPlayer,
                            ai0: 1f
                        );
                    }
                }
            }
        }
    }

    // --- 4. КАСТОМНЫЙ GLOW-РЕНДЕР ЗАТМЕНИЯ, ТЕЛЕГРАФОВ И ОРБИТАЛЬНЫХ УЗЛОВ ---
    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        var style = EffectDrawing.GlowPresets.VoidEclipse;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 bloomOrigin = bloom.Size() * 0.5f;
        Vector2 npcScreen = npc.Center - screenPos;

        // 1. Аура затмения за спиной мини-босса
        EffectDrawing.DrawGlowOnly(
            bloom,
            npcScreen,
            bloomOrigin,
            -_orbitAngle,
            new Vector2((_phaseTwoTriggered ? 0.72f : 0.52f) * npc.scale),
            style,
            opacity: _phaseTwoTriggered ? 0.9f : 0.65f,
            worldPosForLight: npc.Center
        );

        // Тёмное ядро затмения внутри ауры
        Main.EntitySpriteDraw(
            bloom,
            npcScreen,
            null,
            new Color(10, 4, 22, 220),
            0f,
            bloomOrigin,
            new Vector2(0.22f * npc.scale),
            SpriteEffects.None,
            0f
        );

        // 2. Телеграфные линии копий пустоты перед выстрелом
        if (_spearChargeTimer > 0)
        {
            float charge = 1f - (_spearChargeTimer / 42f);
            for (int i = 0; i < _activeSpearCount; i++)
            {
                Main.EntitySpriteDraw(
                    ribbon,
                    npcScreen,
                    null,
                    EffectDrawing.Emission(style.PrimaryColor, 0.25f + charge * 0.55f),
                    _spearAngles[i],
                    new Vector2(0f, ribbon.Height * 0.5f),
                    new Vector2(950f / ribbon.Width, (4f + charge * 8f) / ribbon.Height),
                    SpriteEffects.None,
                    0f
                );
            }
        }

        // 3. Орбитальные узлы пустоты во 2-й фазе
        if (_phaseTwoTriggered)
        {
            for (int i = 0; i < 3; i++)
            {
                float angle = _orbitAngle + MathHelper.TwoPi / 3f * i;
                Vector2 orbScreen = npcScreen + angle.ToRotationVector2() * 85f;
                EffectDrawing.DrawGlowOnly(
                    bloom,
                    orbScreen,
                    bloomOrigin,
                    angle * 2f,
                    new Vector2(0.24f),
                    style,
                    opacity: 0.95f
                );
            }
        }

        // 4. Волна затмения при переходе на 2-ю фазу
        if (_eclipseWaveTimer > 0)
        {
            float progress = 1f - (_eclipseWaveTimer / 45f);
            float diameter = MathHelper.Lerp(60f, 840f, progress);
            Main.EntitySpriteDraw(
                bloom,
                npcScreen,
                null,
                EffectDrawing.Emission(style.PrimaryColor, (1f - progress) * 0.9f),
                0f,
                bloomOrigin,
                new Vector2(diameter / bloom.Width),
                SpriteEffects.None,
                0f
            );
        }
    }

    // --- 5. ПОСМЕРТНАЯ СУПЕРНОВА ПУСТОТЫ ---
    public override void OnKill(NPC npc)
    {
        int blastDamage = Math.Max(38, (int)(_abilityDamage * 1.65f));
        int voidType = ModContent.ProjectileType<VoidSingularity>();

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            // Спавним центральную чёрную дыру + 8 разлетающихся теневых копий
            int hole = Projectile.NewProjectile(
                npc.GetSource_Death(),
                npc.Center,
                Vector2.Zero,
                voidType,
                blastDamage,
                5f,
                Main.myPlayer,
                ai0: 0f
            );
            if (Main.projectile.IndexInRange(hole))
            {
                Main.projectile[hole].timeLeft = 90; // Взорвётся осколками через 1.5 сек
                Main.projectile[hole].netUpdate = true;
            }

            for (int i = 0; i < 8; i++)
            {
                float angle = MathHelper.TwoPi / 8f * i;
                Projectile.NewProjectile(
                    npc.GetSource_Death(),
                    npc.Center,
                    angle.ToRotationVector2() * 11f,
                    voidType,
                    blastDamage,
                    3f,
                    Main.myPlayer,
                    ai0: 1f
                );
            }
        }

        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item103, npc.Center);
    }
}