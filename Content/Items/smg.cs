using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Items
{
    public sealed class Smg : CustomFireGun, ICustomFireWeapon
    {
        public override string Texture => "helluvia01/Content/Items/smg";

        public static readonly Vector2 GripPixel = new(45, 21);
        public static readonly Vector2 MuzzleFromGrip = new(44, -8);
        public static readonly Vector2 EjectionFromGrip = new(16, -4);

        public const int Damage = 3;
        public const float Knockback = 0f;
        public const float WeaponScale = 0.53f;

        public static WeaponFireProfile Profile { get; private set; }
        public override WeaponFireProfile FireProfile => Profile;

        public new string LocalizationCategory => "Items.Weapons.Ranged";


        public override void SetStaticDefaults()
        {
            Profile = new WeaponFireProfile
            {
                Identity = "helluvia01.Smg",
				AutoReuse = true,
				CooldownTicks = null, // Работает на стандартных useTime и autoReuse
				AmmoType = AmmoID.Bullet,
				AmmoSaveChance = 50,
				OverrideProjectileType = ModContent.ProjectileType<LowCalBullet>(),
				ProjectileType = ProjectileID.Bullet,
				PelletCount = 2,
				PelletSpreadY = 2.5f,
				SpreadDegrees = 17f,
				PelletSpeed = 35f,

                // Геометрия
                GripOffset = GripPixel,
                MuzzleOffset = MuzzleFromGrip,
                EjectionOffset = EjectionFromGrip,
                Scale = WeaponScale,
                AlwaysDrawInHand = true,
                DualWieldInHand = true,
                IdleHoldAngle = 0.44f,


                // Легкая быстрая отдача для ПП
                RecoilReturnTicks = 8,
                RecoilKickPixels = 2.5f,
                RecoilLiftPixels = 0.8f,
                RecoilKickAngle = 0.08f,

                // Камера и звук
                ScreenShakeStrength = 0.1f,
                ScreenShakeSpeed = 0.1f,
                ScreenShakeFrames = 35,
                FireSound = Main.dedServ ? null : SoundID.Item40,
                ReadySound = null, // ПП не требует звука перезарядки затвора

                // Текстуры (можно указать текстуры ПП или оставить null, если не нужны)
                ShellTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Particles/LowCalBulletShell"),
                ShellScale = 0.30f,

                SmokeTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Particles/ShotgunSmoke"),
                SmokeForwardOffset = 18f,
                SmokeScale = 0.5f,

                FlashTexture = Main.dedServ ? null : ModContent.Request<Texture2D>("helluvia01/Content/Particles/gunflash"),
				FlashCount = 2,
				FlashSpreadY = 6f, // Разброс по локальной оси Y (между верхним и нижним стволом)
				FlashScale = 0.95f,

                // Индивидуальные размеры эффектов вспышки для Regulators
                FlashStretchX = 2.8f,
                FlashStretchY = 1.25f,
                FlashCoreScale = 0.85f,
                FlashIntensity = 1.4f,
                FlashLifeTicks = 4,

                EnableMuzzleFlare = false,
                FlareCrossLength = 56f,
                FlareForwardLength = 74f,
                FlareThickness = 5.5f,

                EnableMuzzleShockwave = false,
                ShockwaveStartRadius = 15f,
                ShockwaveExpandRadius = 42f,
                ShockwaveAspectX = 0.36f,
                ShockwaveTravelDistance = 32f,
                ShockwaveThickness = 1.8f,
                ShockwaveLifeTicks = 8,

                // Пробивные искры из спины врага
                EnableImpactSparks = true,
                ImpactSparkColor = new Color(255, 190, 60),
                ImpactSparkCount = 2,
                ImpactSparkSpread = 0.36f,
                ImpactSparkSpeedMin = 10f,
                ImpactSparkSpeedMax = 22f,
                ImpactSparkBaseLength = 9f,
                ImpactSparkVelocityLengthScale = 2.7f,
                ImpactSparkThickness = 3.4f,
                ImpactExitFlashLength = 48f,

            };
        }

        public override void SetDefaults()
        {
            Item.width = 119;
            Item.height = 62;
            Item.scale = WeaponScale;
            Item.damage = Damage;
            Item.DamageType = DamageClass.Ranged;
            Item.knockBack = Knockback;
            Item.useStyle = ItemUseStyleID.Shoot;
          	Item.useTime = Item.useAnimation = 5;
    		Item.autoReuse = true;
            Item.noMelee = true;
            Item.shoot = ProjectileID.Bullet;
            Item.shootSpeed = 15f;
            Item.useAmmo = AmmoID.Bullet;
            Item.crit = 40;
            Item.rare = ItemRarityID.Blue;
            Item.value = Item.buyPrice(silver: 1);
        }


        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.DirtBlock, 10)
                .AddTile(TileID.WorkBenches)
                .Register();
        }
    }
}
