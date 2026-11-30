using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;

namespace helluvia01.Content.Projectiles;

public sealed class CrimsonAvengerSpin : ModProjectile
{
    public override string Texture => "helluvia01/Content/Assets/CrimsonAvenger/CrimsonAvenger";

    private Player Owner => Main.player[Projectile.owner];
    private int ItemType => (int)Projectile.ai[1];
    private MeleeWeaponProfile Profile => MeleeWeaponProfile.For(ItemType);

    private ref float SpinAngle => ref Projectile.ai[0];
    private bool Released => Projectile.ai[2] >= 1f;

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
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 9; // Быстрый урон по врагам в радиусе вращения
    }

    public override void AI()
{
    if (!Owner.active || Owner.dead || Owner.CCed || Owner.noItems || Owner.HeldItem.type != ItemType)
    {
        Projectile.Kill();
        return;
    }

    // Проверяем удержание ПКМ на клиенте владельца
    if (Projectile.owner == Main.myPlayer && !Released && !Main.mouseRight)
    {
        Projectile.ai[2] = 1f;
        Projectile.netUpdate = true;
    }

    if (Released)
    {
        Projectile.Kill();
        return;
    }

    // Удерживаем персонажа в состоянии использования оружия
    Owner.itemAnimation = 2;
    Owner.itemTime = 2;
    Owner.heldProj = Projectile.whoAmI;

    // Быстрое вращение вокруг персонажа (в сторону взгляда)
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

    // Звук свиста при каждом обороте
    if (++soundTimer >= 12)
    {
        soundTimer = 0;
        if (!Main.dedServ)
            SoundEngine.PlaySound(Profile?.SwingSound ?? SoundID.Item1, Owner.Center);
    }

    // Очень быстрый выпуск прожектайлов в разные стороны по ходу вращения
    if (++fireTimer >= 4)
    {
        fireTimer = 0;
        SpawnSpinProjectile();
    }
}

    private void SpawnSpinProjectile()
    {
        var profile = Profile;
        if (profile?.Crescent is not { } shot)
            return;

        Vector2 dir = SpinAngle.ToRotationVector2();
        float length = (profile.Length ?? 100f) * (profile.Scale ?? 1f);
        Vector2 tip = Owner.MountedCenter + dir * length;

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 origin = Collision.CanHitLine(Owner.MountedCenter, 1, 1, tip - new Vector2(8f), 16, 16)
                ? tip
                : Owner.MountedCenter;

            int projDamage = (int)MathF.Round(Projectile.damage * (shot.DamageMultiplier ?? 0.85f));
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, dir * (shot.Speed ?? 18f),
                ModContent.ProjectileType<BladeCrescent>(), projDamage, Projectile.knockBack,
                Projectile.owner, ai2: ItemType);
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

    public override bool PreDraw(ref Color lightColor)
    {
        Main.instance.LoadItem(ItemType);
        Texture2D tex = TextureAssets.Item[ItemType].Value;

        var profile = Profile;
        float scale = (profile?.Scale ?? 1.1f) * Owner.GetAdjustedItemScale(Owner.HeldItem);
        float tipAngle = profile?.TipAngle ?? -MathHelper.PiOver4;
        Vector2 grip = profile?.Grip ?? new Vector2(16f, tex.Height - 16f);

        bool flip = Owner.direction < 0;
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 origin = flip ? new Vector2(grip.X, tex.Height - grip.Y) : grip;
        float drawRot = SpinAngle - (flip ? -tipAngle : tipAngle);

        Vector2 handPos = Owner.MountedCenter + SpinAngle.ToRotationVector2() * 6f - Main.screenPosition;
        Main.EntitySpriteDraw(tex, handPos, null, lightColor, drawRot, origin, scale, fx, 0f);

        return false;
    }
}