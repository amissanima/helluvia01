#nullable enable
using System.Collections.Generic;
using System.Collections.ObjectModel;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Items.Weapons.Melee;

public sealed class LonginusCrimsonSpear : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/LonginusCrimsonSpear/LonginusCrimsonSpear";

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Tooltip = new(
            PrimaryColor: new Color(225, 22, 48),
            DarkColor: new Color(48, 3, 10),
            HighlightColor: new Color(255, 175, 190),
            AuraColor: new Color(190, 12, 32),
            OutlineColor: new Color(18, 1, 4),
            WaveSpeed: 6.6f,
            BobAmplitude: 1.35f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 340f,
            AbilityMarker: "◈"
        ),
        HeavySwing = new(
        AfterimageCount: 12,
        AfterimageStep: 0.028f,
        AfterimageColor: new Color(85, 6, 16),
        AfterimageOpacity: 0.55f,
        WindupGlow: true,
        WindupColor: new Color(220, 18, 42),
        HitstopTicks: 12,
        HitstopShake: 5.8f
        ),

        Texture = AssetPath,
        ItemSize = new Point(512, 512),
        Damage = 185,
        Crit = 16,
        Knockback = 5.5f,
        UseTicks = 18,
        AutoReuse = true,
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 24),

        // Точная точка хвата на спрайте 512x512 (в пикселях текстуры) и угол диагонали острия (-45°)
        Grip = new(195, 317),
        TipAngle = -MathHelper.PiOver4,
        Length = 340f,
        Scale = 0.36f,

        // Задаём 3 шага комбо для MeleeComboPlayer (чтобы ComboCount == 3)
        Combo = new MeleeStroke[]
        {
            new(Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f, WindupEnd: 0.2f, CutEnd: 0.8f),
            new(Ready: 0f, Drawn: 0f, Follow: 0f, Rest: 0f, WindupEnd: 0.2f, CutEnd: 0.8f)
        },
        ComboWindowTicks = 30,

        LaunchEffect = new MeleeStroke.LaunchEffectProfile(
            FlashColor: new Color(195, 16, 36),
            FlashDarkColor: new Color(45, 4, 10),
            FlashCoreColor: new Color(255, 130, 145)
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = DamageClass.MeleeNoSpeed;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.channel = true;
        Item.shoot = ModContent.ProjectileType<LonginusSpearHoldout>();
        Item.shootSpeed = 12f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (!base.CanUseItem(player))
            return false;

        return player.ownedProjectileCounts[ModContent.ProjectileType<LonginusSpearHoldout>()] == 0;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        bool isRightClick = player.altFunctionUse == 2;
        Vector2 aimDir = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        var combo = player.GetModPlayer<MeleeComboPlayer>();

        if (isRightClick)
        {
            combo.Begin(alternate: true, duration: 12, Profile);

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aimDir,
                ModContent.ProjectileType<LonginusSpearHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 1f,
                ai1: Type
            );
        }
        else
        {
            int comboStep = combo.Begin(alternate: false, duration: 21, Profile);

            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aimDir,
                ModContent.ProjectileType<LonginusSpearHoldout>(),
                damage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: Type,
                ai2: comboStep
            );
        }

        return false;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "Tooltip0",
            "[c/E88A98:Реликвия эпохи богоубийц, выкованная из застывшей крови умирающей звезды.]"));

        tooltips.Add(new TooltipLine(Mod, "LonginusLMB",
            "◈ [c/FF4D66:ЛКМ — Рассекающий Танец]\n" +
            "   [c/DFC7CC:Серия колющих и режущих выпадов; в точке удара небеса разверзаются багровой молнией.]"));

        tooltips.Add(new TooltipLine(Mod, "LonginusRMBHold",
            "◈ [c/FF2E4C:ПКМ (Удержание) — Багровое Затмение (3 стадии)]\n" +
            "   [c/DFC7CC:Искривляет пространство, призывает] [c/FF99A8:6 фантомных копий] [c/DFC7CC:и погружает мир в багровую тьму.]"));

        tooltips.Add(new TooltipLine(Mod, "LonginusRMBRelease",
            "◈ [c/FF758A:Отпускание ПКМ — Коллапс Вселенной]\n" +
            "   [c/DFC7CC:Сжимает реальность в] [c/FF4D66:чёрную сингулярность][c/DFC7CC:, разрывая пространство трещинами и чёрными молниями.]"));

        tooltips.Add(new TooltipLine(Mod, "LonginusQuote",
            "[c/A87985:«Даже у бесконечности есть точка разрыва. Это копьё — её координаты».]"));

        base.ModifyTooltips(tooltips);
    }

    public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        if (Profile.Tooltip is TooltipProfile cfg)
            return CustomTooltipRenderer.PreDrawTooltip(this, lines, cfg, ref x, ref y);

        return base.PreDrawTooltip(lines, ref x, ref y);
    }
}