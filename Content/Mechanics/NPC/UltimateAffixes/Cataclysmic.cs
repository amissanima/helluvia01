using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Affixes;

public class Cataclysmic : MonsterAffix
{
    private int _novaCooldown = 180;
    private int _novaStep;

    // Таймеры для огненного лазера (раз в 6 секунд = 360 тиков)
    private int _laserCooldown = 360;
    private Vector2 _lockedLaserDir;

    private bool _phaseTwoTriggered;
    private int _meteorStormTimer;
    private int _abilityDamage;

    public override int Weight => 5;
    public override bool IsUltimate => true;
    public override Color? TintColor => new Color(255, 110, 60);

    public override void OnSpawn(NPC npc)
    {
        _abilityDamage = Math.Max(15, (int)(npc.damage * 0.75f));

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            npc.lifeMax = (int)(npc.lifeMax * 3.2f);
            npc.life = npc.lifeMax;
            npc.damage = (int)(npc.damage * 1.35f);
            npc.defense += 12;
            npc.knockBackResist = 0.05f;
        }

        Vector2 oldBottom = npc.Bottom;
        npc.scale *= 1.4f;
        npc.width = (int)(npc.width * 1.4f);
        npc.height = (int)(npc.height * 1.4f);
        npc.Bottom = oldBottom;
    }

    public override void AI(NPC npc)
    {
        // Постоянная огненная аура
        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(npc.Center, _phaseTwoTriggered ? 1.2f : 0.8f, 0.35f, 0.1f);

            if (Main.rand.NextBool(_phaseTwoTriggered ? 1 : 2))
            {
                Dust d = Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Torch, Scale: _phaseTwoTriggered ? 1.8f : 1.4f);
                d.velocity = new Vector2(Main.rand.NextFloat(-1.5f, 1.5f), -2.2f);
                d.noGravity = true;
            }
        }

        // --- 1. НАВОДЯЩИЙСЯ ОГНЕННЫЙ ЛАЗЕР В СТИЛЕ MOON LORD (РАЗ В 6 СЕКУНД) ---
        _laserCooldown--;

        // За 50 тиков (~0.8 сек) до выстрела фиксируем направление на игрока
        if (_laserCooldown == 50)
        {
            npc.TargetClosest();
            Player target = Main.player[npc.target];
            if (target.active && !target.dead)
                _lockedLaserDir = (target.Center - npc.Center).SafeNormalize(Vector2.UnitX);
            else
                _lockedLaserDir = Vector2.UnitX * npc.direction;

            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item15, npc.Center);
        }

        // Телеграф прицеливания: стягивание искр к ядру и тонкая линия прицела
        if (_laserCooldown > 0 && _laserCooldown <= 50 && Main.netMode != NetmodeID.Server)
        {
            float chargeProgress = 1f - (_laserCooldown / 50f);

            // Яркая точка зарядки в центре мини-босса
            Dust coreCharge = Dust.NewDustPerfect(
                npc.Center + Main.rand.NextVector2Circular(12f * (1f - chargeProgress), 12f * (1f - chargeProgress)),
                DustID.SolarFlare,
                Vector2.Zero,
                Scale: 1.2f + chargeProgress * 1.4f
            );
            coreCharge.noGravity = true;

            // Тонкая линия-прицел вперёд
            for (int dist = 28; dist <= 900; dist += 28)
            {
                Vector2 pos = npc.Center + _lockedLaserDir * dist;
                Dust line = Dust.NewDustPerfect(pos, DustID.SolarFlare, Vector2.Zero, Scale: 0.75f + chargeProgress * 0.45f);
                line.noGravity = true;
            }
        }

        // Выстрел полноценным огненным лучом вперёд
        if (_laserCooldown <= 0)
        {
            _laserCooldown = 360; // КД 6 секунд

            if (Main.netMode != NetmodeID.Server)
            {
                // Мощный звук луча в духе Лунного Лорда
                SoundEngine.PlaySound(SoundID.Zombie104 with { Pitch = 0.25f, Volume = 0.9f }, npc.Center);
            }

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                float angle = _lockedLaserDir.ToRotation();
                Projectile.NewProjectile(
                    npc.GetSource_FromAI(),
                    npc.Center,
                    _lockedLaserDir,
                    ModContent.ProjectileType<CataclysmicFireBeam>(),
                    (int)(_abilityDamage * 1.35f),
                    3f,
                    Main.myPlayer,
                    ai0: npc.whoAmI, // Привязка к позиции мини-босса
                    ai1: angle       // Фиксированный угол выстрела вперёд
                );
            }
        }

        // --- 2. ПЕРИОДИЧЕСКИЙ КРУГОВОЙ ЗАЛП ИЗ 8 СНАРЯДОВ ---
        _novaCooldown--;

        if (_novaCooldown == 30 && Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item20, npc.Center);
            for (int i = 0; i < 16; i++)
            {
                float angle = MathHelper.TwoPi / 16f * i;
                Vector2 offset = angle.ToRotationVector2() * 48f;
                Dust d = Dust.NewDustPerfect(npc.Center + offset, DustID.SolarFlare, -offset * 0.08f, Scale: 1.5f);
                d.noGravity = true;
            }
        }

        if (_novaCooldown <= 0)
        {
            _novaCooldown = _phaseTwoTriggered ? 210 : 300;
            _novaStep++;

            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item73, npc.Center);

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                float angleOffset = (_novaStep % 2 == 0) ? (MathHelper.Pi / 8f) : 0f;
                float speed = _phaseTwoTriggered ? 8.5f : 7f;

                for (int i = 0; i < 8; i++)
                {
                    float angle = MathHelper.TwoPi / 8f * i + angleOffset;
                    Vector2 vel = angle.ToRotationVector2() * speed;

                    int p = Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        vel,
                        ProjectileID.CultistBossFireBall,
                        _abilityDamage,
                        2f,
                        Main.myPlayer
                    );

                    if (Main.projectile.IndexInRange(p))
                    {
                        Main.projectile[p].hostile = true;
                        Main.projectile[p].friendly = false;
                        Main.projectile[p].netUpdate = true;
                    }
                }
            }
        }

        // --- 3. ПЕРЕХОД НА ВТОРУЮ ФАЗУ ПРИ <= 50% ХП ---
        if (!_phaseTwoTriggered && npc.life > 0 && npc.life <= npc.lifeMax * 0.5f)
        {
            _phaseTwoTriggered = true;
            _meteorStormTimer = 90;

            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                npc.damage = (int)(npc.damage * 1.25f);
                _abilityDamage = (int)(_abilityDamage * 1.2f);
                npc.netUpdate = true;

                for (int i = 0; i < 16; i++)
                {
                    float angle = MathHelper.TwoPi / 16f * i;
                    Vector2 vel = angle.ToRotationVector2() * 9.5f;
                    int p = Projectile.NewProjectile(
                        npc.GetSource_FromAI(),
                        npc.Center,
                        vel,
                        ProjectileID.InfernoHostileBolt,
                        _abilityDamage,
                        3f,
                        Main.myPlayer
                    );

                    if (Main.projectile.IndexInRange(p))
                    {
                        Main.projectile[p].hostile = true;
                        Main.projectile[p].friendly = false;
                        Main.projectile[p].netUpdate = true;
                    }
                }
            }

            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Roar, npc.Center);

                for (int i = 0; i < 45; i++)
                {
                    Vector2 vel = Main.rand.NextVector2CircularEdge(10f, 10f);
                    Dust d = Dust.NewDustPerfect(npc.Center, DustID.SolarFlare, vel, Scale: 2.2f);
                    d.noGravity = true;
                }

                Player localPlayer = Main.LocalPlayer;
                if (localPlayer.active && !localPlayer.dead && Vector2.Distance(npc.Center, localPlayer.Center) < 280f)
                {
                    Vector2 pushDir = (localPlayer.Center - npc.Center).SafeNormalize(-Vector2.UnitY);
                    localPlayer.velocity = pushDir * 12f + new Vector2(0f, -4f);
                    localPlayer.AddBuff(BuffID.OnFire, 360);
                }
            }
        }

        // --- 4. МЕТЕОРИТНЫЙ ШТОРМ ВО ВТОРОЙ ФАЗЕ ---
        if (_meteorStormTimer > 0)
        {
            _meteorStormTimer--;

            if (Main.netMode != NetmodeID.MultiplayerClient && _meteorStormTimer % 7 == 0)
            {
                npc.TargetClosest();
                Player target = Main.player[npc.target];
                Vector2 focusPos = (target.active && !target.dead) ? target.Center : npc.Center;

                Vector2 spawnPos = focusPos + new Vector2(Main.rand.NextFloat(-340f, 340f), -560f);
                Vector2 targetPoint = focusPos + new Vector2(Main.rand.NextFloat(-120f, 120f), 0f);
                Vector2 vel = (targetPoint - spawnPos).SafeNormalize(Vector2.UnitY) * 13f;

                int meteorType = Main.rand.Next(new[] { ProjectileID.Meteor1, ProjectileID.Meteor2, ProjectileID.Meteor3 });
                int p = Projectile.NewProjectile(
                    npc.GetSource_FromAI(),
                    spawnPos,
                    vel,
                    meteorType,
                    (int)(_abilityDamage * 1.15f),
                    3f,
                    Main.myPlayer
                );

                if (Main.projectile.IndexInRange(p))
                {
                    Main.projectile[p].hostile = true;
                    Main.projectile[p].friendly = false;
                    Main.projectile[p].netUpdate = true;
                }
            }
        }
    }

    // --- 5. ПОСМЕРТНЫЙ ВЗРЫВ НА ПОЛ-ЭКРАНА ЧЕРЕЗ 2 СЕКУНДЫ ---
    public override void OnKill(NPC npc)
    {
        int blastDamage = Math.Max(40, (int)(_abilityDamage * 1.8f));

        // Спавним враждебный снаряд-детонатор с задержкой ровно 120 тиков (2 секунды).
        // ProjectileID.InfernoHostileBolt при взрыве создаёт огромный огненный шар и волну урона;
        // используем медленно пульсирующее ядро (ProjectileID.CultistBossFireBallClone / HappyBomb) с timeLeft = 120.
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            // Запускаем 24 разлетающихся с задержкой огненных ядра и центральный мега-взрыв
            int core = Projectile.NewProjectile(
                npc.GetSource_Death(),
                npc.Center,
                Vector2.Zero,
                ProjectileID.HappyBomb, // Не разрушает блоки, но имеет огромный радиус взрыва при истечении timeLeft
                blastDamage,
                8f,
                Main.myPlayer
            );

            if (Main.projectile.IndexInRange(core))
            {
                Projectile proj = Main.projectile[core];
                proj.hostile = true;
                proj.friendly = false;
                proj.timeLeft = 120; // Ровно 2 секунды до детонации
                proj.scale = 2.5f;
                proj.Resize(460, 460); // Огромный хитбокс взрыва (почти пол-экрана)
                proj.netUpdate = true;
            }
        }

        // Визуальное предупреждение на клиенте: вспышка и стягивающееся кольцо в месте гибели
        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item20, npc.Center);
            for (int i = 0; i < 60; i++)
            {
                float angle = MathHelper.TwoPi / 60f * i;
                Vector2 ringPos = npc.Center + angle.ToRotationVector2() * 230f; // Обозначаем границу будущего взрыва
                Dust d = Dust.NewDustPerfect(ringPos, DustID.SolarFlare, -angle.ToRotationVector2() * 1.9f, Scale: 2.0f);
                d.noGravity = true;
            }
        }
    }
}