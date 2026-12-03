using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using System.Collections.Generic;
using Terraria.Localization;
using Terraria.DataStructures;

namespace helluvia01.Content.Projectiles;

public sealed class CrimsonAvengerSpin : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/CrimsonAvenger/CrimsonAvenger";

    // === Настройки визуала багрового круговорота ===
    private const float VortexScale = 1.38f;          // Общий масштаб радиуса круговорота относительно длины топора
    private const float VortexOpacity = 0.95f;        // Общая непрозрачность вихря (0..1)
    private const int SpinAfterimages = 12;             // Количество тёмно-багровых теней за вращающимся топором
    private const float HpDrainPerSecond = 0.15f;       // 10% макс. ХП в секунду при пробуждённом топоре
    private const float UnawakenedDrainMult = 2.0f;     // x2 расход ХП (20%/сек), если крутить без пробуждения
    private const float UnawakenedDamageMult = 0.55f;   // Снижение урона вихря без заряда пробуждения
    private const int SpinFireInterval = 8;             // Выпуск полумесяца раз в 8 тиков вместо 4
    private const float SpinProjectileDamageMult = 0.40f; // Множитель урона вылетающих полумесяцев
    private const int ReleaseCooldownTicks = 350;       // Откат 2.5 сек после завершения вихря
    private const string NovaTexturePath = "helluvia01/Content/Assets/CrimsonAvenger/CrimsonNova";
    private const int MinSpinTicksForNova = 40;     // Минимум тиков раскрутки для срабатывания новы
    private const int NovaImplosionTicks = 4;       // Стяжка вихря перед взрывом
    private const int NovaBlastTicks = 28;          // Длительность расширения самой новы
    private const float NovaBaseRadius = 670f;      // Базовый радиус поражения новы (px)

    private int novaAge;
    private float novaPower;        // 0.3..1.0 в зависимости от времени раскрутки
    private bool novaDetonated;
    private Vector2 novaCenter;

    private int hpDrainTimer;
    private int awakenDrainTimer;
    private float hpDrainBuffer;
    private bool isEmpoweredSpin;           

    private static readonly Color VortexDarkColor = new(24, 2, 7);       // Глубокий черно-бордовый цвет воронки
    private static readonly Color VortexCrimsonColor = new(195, 14, 34); // Насыщенный кроваво-красный поток
    private static readonly Color VortexCoreColor = new(255, 95, 115);   // Яркие алые прожилки внутри вихря

    private Player Owner => Main.player[Projectile.owner];
    private int ItemType => (int)Projectile.ai[1];
    private MeleeWeaponProfile Profile => MeleeWeaponProfile.For(ItemType);

    private ref float SpinAngle => ref Projectile.ai[0];
    private bool Released => Projectile.ai[2] >= 1f;

    private int age;
    private int fireTimer;
    private int soundTimer;


    public override void SetDefaults()
    {
        Projectile.width = 40;
        Projectile.height = 40;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = true;
        Projectile.hide = true; // Скрываем из стандартного прохода, чтобы рисовать через overPlayers
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9;
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        overPlayers.Add(index);
    }
   

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Owner.CCed || Owner.noItems || Owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var comboPlayer = Owner.GetModPlayer<MeleeComboPlayer>();

        if (Projectile.owner == Main.myPlayer && !Released && !Main.mouseRight)
        {
            if (age < MinSpinTicksForNova)
            {
                Projectile.Kill();
                return;
            }

            Projectile.ai[2] = 1f;
            novaPower = Math.Clamp((age - MinSpinTicksForNova) / 65f, 0.3f, 1f);
            Projectile.netUpdate = true;
        }

        if (Released)
        {
            RunBloodNovaAI();
            return;
        }

        age++;

        // Каждые 25 тиков вихрь поглощает 1 стак Пробуждения
        if (age == 1 || ++awakenDrainTimer >= 25)
        {
            awakenDrainTimer = 0;
            isEmpoweredSpin = comboPlayer.DrainAwakeningForSpin();
        }

        // Штраф к скорости передвижения из-за тяжести раскрученного топора
        Owner.moveSpeed *= 0.75f;
        Owner.maxRunSpeed *= 0.75f;

        // Блокируем естественный реген и списываем ХП/сек (x2 без пробуждения)
        Owner.lifeRegenTime = 0;
        if (Owner.lifeRegen > 0)
            Owner.lifeRegen = 0;

        if (age == 1 || ++hpDrainTimer >= 15)
        {
            hpDrainTimer = 0;
            float mult = isEmpoweredSpin ? 1f : UnawakenedDrainMult;
            hpDrainBuffer += Owner.statLifeMax2 * (HpDrainPerSecond * mult * 0.25f);

            int drain = (int)hpDrainBuffer;
            if (drain >= 1)
            {
                hpDrainBuffer -= drain;
                Owner.statLife -= drain;

                if (!Main.dedServ)
                    CombatText.NewText(Owner.getRect(), new Color(200, 18, 42), drain, dramatic: false, dot: true);

                if (Owner.statLife <= 0 && Projectile.owner == Main.myPlayer)
                {
                    Owner.KillMe(PlayerDeathReason.ByCustomReason(
                        NetworkText.FromLiteral($"{Owner.name} was drained dry by the Crimson Avenger.")), drain, 0);
                    Projectile.Kill();
                    return;
                }
            }
        }

        Owner.itemAnimation = 2;
        Owner.itemTime = 2;

        int spinDir = Owner.direction;
        SpinAngle = MathHelper.WrapAngle(SpinAngle + 0.42f * spinDir * Owner.gravDir);
        Projectile.rotation = SpinAngle;
        Projectile.Center = Owner.MountedCenter;

        // Обе руки удерживают топор широким хватом при вращении
        Vector2 shaftDir = SpinAngle.ToRotationVector2();
        Vector2 gripCenter = Owner.MountedCenter + shaftDir * 6f;

        Vector2 frontShoulder = Owner.MountedCenter + new Vector2(-4f * Owner.direction, -2f * Owner.gravDir);
        Vector2 frontHandPos = gripCenter - shaftDir * 6f;
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
            (frontHandPos - frontShoulder).ToRotation() - MathHelper.PiOver2);

        Vector2 backShoulder = Owner.MountedCenter + new Vector2(6f * Owner.direction, -2f * Owner.gravDir);
        Vector2 backHandPos = gripCenter + shaftDir * 22f;
        Owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full,
            (backHandPos - backShoulder).ToRotation() - MathHelper.PiOver2);

        if (++soundTimer >= 12)
        {
            soundTimer = 0;
            if (!Main.dedServ)
                SoundEngine.PlaySound(Profile?.SwingSound ?? SoundID.Item1, Owner.Center);
        }

        if (++fireTimer >= SpinFireInterval)
        {
            fireTimer = 0;
            SpawnSpinProjectile();
        }

        if (!Main.dedServ)
            EmitVortexEffects();
    }

    public override void OnKill(int timeLeft)
    {
        if (Owner.active)
            Owner.GetModPlayer<MeleeComboPlayer>().SetSpinCooldown(ReleaseCooldownTicks);
    }

    private void EmitVortexEffects()
    {
        float ramp = MathHelper.Clamp(age / 10f, 0f, 1f);
        float length = (Profile?.Length ?? 100f) * (Profile?.Scale ?? 1f) * VortexScale;
        float spinSign = Owner.direction * Owner.gravDir;

        // Багровое освещение в центре круговорота
        Lighting.AddLight(Owner.MountedCenter, new Vector3(0.95f, 0.08f, 0.16f) * ramp);

        // Частицы, закручивающиеся по спирали вокруг персонажа
        for (int i = 0; i < 3; i++)
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            float dist = length * Main.rand.NextFloat(0.22f, 1.05f);
            Vector2 radial = angle.ToRotationVector2();
            Vector2 tangent = new Vector2(-radial.Y, radial.X) * spinSign;

            Vector2 pos = Owner.MountedCenter + radial * dist;
            // Скорость по касательной + лёгкое затягивание к центру воронки
            Vector2 vel = tangent * Main.rand.NextFloat(5.5f, 10.5f) - radial * Main.rand.NextFloat(1.2f, 3.0f) + Owner.velocity * 0.4f;

            int dustType = i == 0 ? DustID.Blood : DustID.CrimsonTorch;
            Dust d = Dust.NewDustPerfect(pos, dustType, vel, Alpha: 75, Scale: Main.rand.NextFloat(1.1f, 1.65f) * (0.6f + 0.4f * ramp));
            d.noGravity = true;
        }
    }

   private void SpawnSpinProjectile()
    {
        var profile = Profile;
        if (profile?.Crescent is not { } shot)
            return;

        Vector2 dir = SpinAngle.ToRotationVector2();
        float length = (profile.Length ?? 100f) * (profile.Scale ?? 1f);
        float speed = shot.Speed ?? 18f;
        Vector2 tip = Owner.MountedCenter + dir * length;

        if (Projectile.owner == Main.myPlayer)
        {
            float empowerMult = isEmpoweredSpin ? 1f : UnawakenedDamageMult;
            int projDamage = (int)MathF.Round(Projectile.damage * SpinProjectileDamageMult * empowerMult);
            int projType = ModContent.ProjectileType<BladeCrescent>();

            void FireInDirection(Vector2 fireDir)
            {
                Vector2 spawnTip = Owner.MountedCenter + fireDir * length;
                Vector2 origin = Collision.CanHitLine(Owner.MountedCenter, 1, 1, spawnTip - new Vector2(8f), 16, 16)
                    ? spawnTip
                    : Owner.MountedCenter;

                Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, fireDir * speed,
                    projType, projDamage, Projectile.knockBack,
                    Projectile.owner, ai2: ItemType);
            }

            // Основной прожектайл по углу вращения
            FireInDirection(dir);

            // По 1 дополнительному прожектайлу по бокам слева и справа
            FireInDirection((SpinAngle - MathHelper.PiOver2).ToRotationVector2());
        }

        if (!Main.dedServ && shot.LaunchSound is { } sound)
            SoundEngine.PlaySound(sound with { Volume = 0.55f, PitchVariance = 0.25f }, tip);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        var profile = Profile;
        float length = (profile?.Length ?? 100f) * (profile?.Scale ?? 1f);
        Vector2 start = Owner.MountedCenter;
        Vector2 end = start + SpinAngle.ToRotationVector2() * length;
        float collisionPoint = 0f;

        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 28f, ref collisionPoint);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.HitDirectionOverride = target.Center.X >= Owner.Center.X ? 1 : -1;
        modifiers.SourceDamage *= isEmpoweredSpin ? 1f : UnawakenedDamageMult;
    }

    public override bool PreDraw(ref Color lightColor){
    Main.instance.LoadItem(ItemType);
        Texture2D tex = TextureAssets.Item[ItemType].Value;

        var profile = Profile;
        float itemScale = Owner.GetAdjustedItemScale(Owner.HeldItem);
        float scale = (profile?.Scale ?? 1.1f) * itemScale;
        float length = (profile?.Length ?? 100f) * scale * VortexScale;

        float ramp = MathHelper.Clamp(age / 10f, 0f, 1f);
        float easeRamp = 1f - MathF.Pow(1f - ramp, 2.5f);
        float alpha = VortexOpacity * easeRamp;
        float currentRadius = length * (0.45f + 0.55f * easeRamp);

        bool showVortex = !Released || novaAge <= NovaImplosionTicks;

        // Во время 6 тиков стяжки вихрь сжимается к игроку перед взрывом
        if (Released && novaAge <= NovaImplosionTicks)
        {
            float implode = 1f - (novaAge / (float)NovaImplosionTicks);
            currentRadius *= 0.25f + 0.75f * implode;
        }

        bool clockwise = (Owner.direction * Owner.gravDir) >= 0f;
        float spinSign = clockwise ? 1f : -1f;
        float baseTime = age * 0.34f * spinSign;

        // 1. Задний слой вихря (исчезает в момент взрыва Новы)
        if (showVortex)
        {
            DrawVortexCore(Owner.MountedCenter, currentRadius, baseTime, alpha, isForeground: false);
            DrawVortexRings(profile, Owner.MountedCenter, currentRadius, baseTime, alpha, clockwise, isForeground: false);
        }

        // 2. Шлейф топора (только пока вихрь активен) + сам топор + glow-маска
        float tipAngle = profile?.TipAngle ?? -MathHelper.PiOver4;
        Vector2 grip = profile?.Grip ?? new Vector2(16f, tex.Height - 16f);
        bool flip = Owner.direction < 0;
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 origin = flip ? new Vector2(grip.X, tex.Height - grip.Y) : grip;
        float tipOffset = -(flip ? -tipAngle : tipAngle);

        if (showVortex)
        {
            for (int i = SpinAfterimages; i >= 1; i--)
            {
                float pastAngle = SpinAngle - i * 0.17f * spinSign;
                Vector2 pastPos = Owner.MountedCenter + pastAngle.ToRotationVector2() * 6f - Main.screenPosition;
                float ghostFade = (1f - i / (float)(SpinAfterimages + 1)) * 0.52f * easeRamp;

                Main.EntitySpriteDraw(tex, pastPos, null, EffectDrawing.Surface(VortexDarkColor, ghostFade),
                    pastAngle + tipOffset, origin, scale, fx, 0f);
                Main.EntitySpriteDraw(tex, pastPos, null, EffectDrawing.Emission(VortexCrimsonColor, ghostFade * 0.7f),
                    pastAngle + tipOffset, origin, scale, fx, 0f);
            }
        }

        Vector2 handPos = Owner.MountedCenter + SpinAngle.ToRotationVector2() * 6f - Main.screenPosition;
        Main.EntitySpriteDraw(tex, handPos, null, lightColor, SpinAngle + tipOffset, origin, scale, fx, 0f);

        if (profile?.BladeGlowTexture is string glowPath)
        {
            Texture2D glowTex = EffectDrawing.Texture(glowPath).Value;
            float pulse = 0.78f + 0.22f * MathF.Sin(age * 0.35f);
            Main.EntitySpriteDraw(glowTex, handPos, null, EffectDrawing.Emission(VortexCrimsonColor, 0.95f * pulse * easeRamp),
                SpinAngle + tipOffset, origin, scale, fx, 0f);
        }

        // 3. Передний слой вихря (исчезает в момент взрыва Новы)
        if (showVortex)
        {
            DrawVortexRings(profile, Owner.MountedCenter, currentRadius, baseTime, alpha, clockwise, isForeground: true);
            DrawVortexCore(Owner.MountedCenter, currentRadius, baseTime, alpha, isForeground: true);
        }

        // 4. Расширяющаяся Кровавая Нова
        if (Released && novaAge > NovaImplosionTicks)
        {
            float blastT = (novaAge - NovaImplosionTicks) / (float)NovaBlastTicks;
            float expand = 1f - MathF.Pow(1f - blastT, 2.4f);
            float novaFade = 1f - MathF.Pow(blastT, 1.7f);

            float maxDiameter = NovaBaseRadius * 2f * (0.85f + 0.35f * novaPower) * (isEmpoweredSpin ? 1.22f : 1f);
            float currentDiameter = maxDiameter * (0.15f + 0.85f * expand);

            Texture2D novaTex = EffectDrawing.Texture(NovaTexturePath).Value;
            Vector2 drawPos = novaCenter - Main.screenPosition;
            Vector2 novaOrigin = novaTex.Size() * 0.5f;
            float baseScale = currentDiameter / novaTex.Width;
            float rot = novaPower * 2f + blastT * 0.45f * spinSign;

            // Слой 1: плотная тёмно-багровая ударная волна (видна на любом фоне)
            Main.EntitySpriteDraw(novaTex, drawPos, null, EffectDrawing.Surface(VortexDarkColor, 0.92f * novaFade),
                rot, novaOrigin, baseScale * 1.04f, SpriteEffects.None, 0f);

            // Слой 2: насыщенное кроваво-алое кольцо взрыва
            Main.EntitySpriteDraw(novaTex, drawPos, null, EffectDrawing.Emission(VortexCrimsonColor, 0.95f * novaFade),
                -rot * 0.8f, novaOrigin, baseScale, SpriteEffects.None, 0f);

            // Слой 3: яркая внутренняя вспышка в первые тики взрыва
            float coreFade = MathF.Max(0f, 1f - blastT * 2.2f);
            if (coreFade > 0.01f)
            {
                Main.EntitySpriteDraw(novaTex, drawPos, null, EffectDrawing.Emission(VortexCoreColor, 0.85f * coreFade),
                    rot * 1.4f, novaOrigin, baseScale * 0.72f, SpriteEffects.None, 0f);
            }
        }
        return false;
    }

    private void DrawVortexCore(Vector2 centerWorld, float radius, float baseTime, float alpha, bool isForeground)
    {
        string? corePath = Profile?.ChargeTexture;
        if (string.IsNullOrEmpty(corePath))
            return;

        Texture2D coreTex = EffectDrawing.Texture(corePath).Value;
        Vector2 drawPos = centerWorld - Main.screenPosition;
        Vector2 origin = coreTex.Size() * 0.5f;
        float pulse = 0.92f + 0.08f * MathF.Sin(age * 0.45f);

        if (!isForeground)
        {
            // Плотная багрово-чёрная сердцевина в центре персонажа (видна даже днём)
            float darkUnit = (radius * 1.15f * pulse) / coreTex.Width;
            Main.EntitySpriteDraw(coreTex, drawPos, null, EffectDrawing.Surface(VortexDarkColor, 0.82f * alpha),
                baseTime * 0.6f, origin, darkUnit, SpriteEffects.None, 0f);
            Main.EntitySpriteDraw(coreTex, drawPos, null, EffectDrawing.Surface(VortexDarkColor, 0.65f * alpha),
                -baseTime * 0.9f + MathHelper.PiOver4, origin, darkUnit * 0.82f, SpriteEffects.None, 0f);
        }
        else
        {
            // Внутренний алый вихрь поверх центра
            float crimsonUnit = (radius * 0.78f * pulse) / coreTex.Width;
            Main.EntitySpriteDraw(coreTex, drawPos, null, EffectDrawing.Emission(VortexCrimsonColor, 0.75f * alpha),
                baseTime * 1.35f, origin, crimsonUnit, SpriteEffects.None, 0f);
            Main.EntitySpriteDraw(coreTex, drawPos, null, EffectDrawing.Emission(VortexCoreColor, 0.45f * alpha),
                baseTime * 1.85f + MathHelper.PiOver4, origin, crimsonUnit * 0.48f, SpriteEffects.None, 0f);
        }
    }

    private void DrawVortexRings(MeleeWeaponProfile? profile, Vector2 centerWorld, float maxRadius, float baseTime,
        float alpha, bool clockwise, bool isForeground)
    {
        // Берём текстуру дуги из Profile.Arcs (если не задана — используем текстуру Crescent)
        Texture2D? arcTex = null;
        Vector2 top = Vector2.Zero;
        Vector2 bottom = Vector2.Zero;
        float sourceDepth = 0f;

        if (profile?.Arcs is { Count: > 0 })
        {
            foreach (var arc in profile.Arcs)
            {
                if (arc?.Texture == null) continue;
                arcTex = EffectDrawing.Texture(arc.Texture).Value;
                top = arc.Top ?? Vector2.Zero;
                bottom = arc.Bottom ?? new Vector2(0, arcTex.Height);
                sourceDepth = arc.Depth ?? arcTex.Width;
                if (arc.Normalized)
                {
                    top *= arcTex.Size();
                    bottom *= arcTex.Size();
                    sourceDepth *= arcTex.Width;
                }
                break;
            }
        }

        if (arcTex == null && profile?.Crescent?.Texture is string crescentPath)
        {
            arcTex = EffectDrawing.Texture(crescentPath).Value;
            top = Vector2.Zero;
            bottom = new Vector2(0, arcTex.Height);
            sourceDepth = arcTex.Width;
        }

        if (arcTex == null || bottom.Y <= top.Y)
            return;

        if (!isForeground)
        {
            // Задний слой: 3 широких тёмно-багровых и кровавых вихревых потока
            for (int i = 0; i < 3; i++)
            {
                float phase = baseTime + i * (MathHelper.TwoPi / 3f);
                float ringRadius = maxRadius * (0.58f + i * 0.21f);

                // Тёмная багрово-чёрная подложка потока
                DrawArcSegment(arcTex, centerWorld, top, bottom, sourceDepth,
                    phase - 0.12f * (clockwise ? 1f : -1f), 2.35f, ringRadius * 1.03f, 1.55f,
                    EffectDrawing.Surface(VortexDarkColor, 0.85f * alpha), clockwise);

                // Насыщенный кроваво-красный вихрь
                DrawArcSegment(arcTex, centerWorld, top, bottom, sourceDepth,
                    phase, 2.25f, ringRadius, 1.25f,
                    EffectDrawing.Emission(VortexCrimsonColor, 0.88f * alpha), clockwise);
            }
        }
        else
        {
            // Передний слой: 2 быстрых режущих алых потока по внешнему и среднему контуру
            for (int i = 0; i < 2; i++)
            {
                float phase = baseTime * 1.45f + i * MathHelper.Pi + 0.5f;
                float ringRadius = maxRadius * (0.68f + i * 0.30f);

                DrawArcSegment(arcTex, centerWorld, top, bottom, sourceDepth,
                    phase, 2.05f, ringRadius, 0.72f,
                    EffectDrawing.Emission(VortexCoreColor, 0.72f * alpha), clockwise);
            }
        }
    }

    private static void DrawArcSegment(Texture2D texture, Vector2 centerWorld, Vector2 top, Vector2 bottom,
        float sourceDepth, float middleAngle, float span, float radius, float thicknessScale,
        Color color, bool clockwise)
    {
        if (bottom.Y <= top.Y || sourceDepth <= 0.01f || span <= 0.05f)
            return;

        float half = Math.Min(span * 0.5f, 1.35f);
        float scaleX = (radius * (1f - MathF.Cos(half)) / sourceDepth) * thicknessScale;
        float chord = 2f * radius * MathF.Sin(half);
        float dx = (bottom.X - top.X) * scaleX;
        float dySq = chord * chord - dx * dx;
        if (dySq <= 1f)
            return;

        float dy = MathF.Sqrt(dySq);
        float slope = MathF.Atan2(dy, dx);
        Vector2 scale = new(scaleX, dy / (bottom.Y - top.Y));

        if (!clockwise)
        {
            Vector2 topPosition = centerWorld + (middleAngle - half).ToRotationVector2() * radius;
            float rotation = middleAngle + MathHelper.PiOver2 - slope;
            Main.EntitySpriteDraw(texture, topPosition - Main.screenPosition, null,
                color, rotation, top, scale, SpriteEffects.None, 0f);
        }
        else
        {
            Vector2 leadingPosition = centerWorld + (middleAngle + half).ToRotationVector2() * radius;
            Vector2 flippedTop = new(top.X, texture.Height - top.Y);
            float rotation = middleAngle - MathHelper.PiOver2 + slope;
            Main.EntitySpriteDraw(texture, leadingPosition - Main.screenPosition, null,
                color, rotation, flippedTop, scale, SpriteEffects.FlipVertically, 0f);
        }
    }
    private void RunBloodNovaAI()
{
    age++;
    novaAge++;
    int totalNovaTicks = NovaImplosionTicks + NovaBlastTicks;
    if (novaAge > totalNovaTicks)
    {
        Projectile.Kill();
        return;
    }

    Owner.itemAnimation = 2;
    Owner.itemTime = 2;
    Projectile.Center = Owner.MountedCenter;

    // Во время стяжки топор ускоряет вращение перед выбросом энергии
    float spinRate = novaAge <= NovaImplosionTicks ? 0.62f : 0.14f;
    SpinAngle = MathHelper.WrapAngle(SpinAngle + spinRate * Owner.direction * Owner.gravDir);
    Projectile.rotation = SpinAngle;

    if (novaAge == NovaImplosionTicks && !novaDetonated)
    {
        novaDetonated = true;
        novaCenter = Owner.MountedCenter;
        DetonateBloodNova();
    }
}

private void DetonateBloodNova()
{
    float radius = NovaBaseRadius * (0.85f + 0.35f * novaPower) * (isEmpoweredSpin ? 1.22f : 1f);
    float intensity = (0.75f + 0.45f * novaPower) * (isEmpoweredSpin ? 1.2f : 0.9f);

    // 1. Полноэкранный кровавый туман и дисторшен в стиле Moon Lord
    CrimsonScreenEffects.TriggerBloodNovaWave(novaCenter, intensity, durationTicks: 65);

    if (!Main.dedServ)
    {
        SoundEngine.PlaySound((Profile?.SwingSound ?? SoundID.Item74) with { Pitch = -0.35f, Volume = 1.2f }, novaCenter);

        var punch = new Terraria.Graphics.CameraModifiers.PunchCameraModifier(
            novaCenter, Main.rand.NextVector2CircularEdge(1f, 1f), 8.5f * intensity, 7f, 15, 1000f);
        Main.instance.CameraModifiers.Add(punch);

        // Кольцо багровых частиц и капель крови
        for (int i = 0; i < 55; i++)
        {
            float angle = MathHelper.TwoPi * i / 55f + Main.rand.NextFloat(-0.04f, 0.04f);
            Vector2 dir = angle.ToRotationVector2();
            Vector2 vel = dir * Main.rand.NextFloat(8f, 18f) * (0.8f + 0.3f * novaPower);
            int dustType = i % 3 == 0 ? DustID.Blood : DustID.CrimsonTorch;

            Dust d = Dust.NewDustPerfect(novaCenter + dir * 18f, dustType, vel, Alpha: 45, Scale: Main.rand.NextFloat(1.5f, 2.3f));
            d.noGravity = true;
        }
    }

    // 2. Прямой взрывной урон по всем врагам в радиусе новы (только на стороне владельца)
    if (Projectile.owner == Main.myPlayer)
    {
        float empowerMult = isEmpoweredSpin ? 1.45f : 0.85f;
        int novaDamage = (int)MathF.Round(Projectile.damage * (2.1f + 1.1f * novaPower) * empowerMult);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.immortal)
                continue;

            float dist = Vector2.Distance(novaCenter, npc.Hitbox.ClosestPointInRect(novaCenter));
            if (dist <= radius)
            {
                int hitDir = npc.Center.X >= novaCenter.X ? 1 : -1;
                bool isCrit = Main.rand.Next(100) < Owner.GetWeaponCrit(Owner.HeldItem);
                Owner.ApplyDamageToNPC(npc, novaDamage, Projectile.knockBack * 1.8f, hitDir, crit: isCrit);
            }
        }
    }
}
}