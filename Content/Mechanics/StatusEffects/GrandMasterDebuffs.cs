#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Graphics;
using Terraria.Audio;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace helluvia01.Content.Buffs;

/// <summary>
/// Прямой порт смертельного Hex от Mestarien Mestari из Noita:
/// 1. Twitchy — самопроизвольная стрельба со случайным разбросом углов и отдачей урона в носителя.
/// 2. Heartache — -50% итогового Max Life, блокировка лечения, регенерации и вампиризма.
/// 3. Neutralized — -75% времени полёта и подавление пассивных эффектов пактов.
/// </summary>
public sealed class GrandMasterHexDebuff : ModBuff
{
    // Временная заглушка — удали строку, когда добавишь Content/Buffs/GrandMasterHexDebuff.png
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Cursed}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<AxiomOrbPlayer>().IsHexNeutralized = true;
        player.GetModPlayer<BloodDebtPlayer>().HasHex = true;

        if (!Main.dedServ && Main.rand.NextBool(3))
        {
            Dust d = Dust.NewDustDirect(player.position, player.width, player.height, DustID.PurpleTorch, 0f, -1.5f, 100, default, 1.3f);
            d.noGravity = true;
        }
    }
}

/// <summary>
/// Дебафф возмездия за попадание по кровавым сферам (Blood Orbs).
/// Повышает входящий урон на 12% за стак (до 3 стаков).
/// </summary>
public sealed class BloodDebtDebuff : ModBuff
{
    // Временная заглушка — удали строку, когда добавишь Content/Buffs/BloodDebtDebuff.png
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Bleeding}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<BloodDebtPlayer>().HasBloodDebt = true;
    }
}

public sealed class BloodDebtPlayer : ModPlayer
{
    public bool HasBlindingHex { get; set; }
    public bool HasHex { get; set; }
    public bool HasBloodDebt { get; set; }
    public int Stacks { get; set; }

    public override void ResetEffects()
    {
        if (!HasBloodDebt)
            Stacks = 0;

        HasBloodDebt = false;
        HasHex = false;
        HasBlindingHex = false;
    }
    public override void PostUpdate()
    {
        if (HasBlindingHex && !Main.dedServ && Player.whoAmI == Main.myPlayer)
            ScreenPostProcessSystem.RequestBlindspot(0.72f);
    }

    public void AddStack(Player player, int durationTicks = 300)
    {
        Stacks = Math.Clamp(Stacks + 1, 1, 3);
        HasBloodDebt = true;
        player.AddBuff(ModContent.BuffType<BloodDebtDebuff>(), durationTicks);
    }

    public override void PostUpdateEquips()
    {
        if (!HasHex)
            return;

        // Heartache: режем итоговое HP уже после экипировки Calamity / Fargo's / Thorium
        Player.statLifeMax2 = Math.Max(20, Player.statLifeMax2 / 2);
        if (Player.statLife > Player.statLifeMax2)
            Player.statLife = Player.statLifeMax2;

        // Neutralized: режем итоговый ресурс крыльев и скорость передвижения
        Player.wingTimeMax = (int)(Player.wingTimeMax * 0.25f);
        if (Player.wingTime > Player.wingTimeMax)
            Player.wingTime = Player.wingTimeMax;

        Player.moveSpeed *= 0.80f;
    }

    public override void UpdateBadLifeRegen()
    {
        if (!HasHex)
            return;

        if (Player.lifeRegen > 0)
            Player.lifeRegen = 0;

        Player.lifeRegenTime = 0;
        Player.lifeSteal = 0f;
        Player.moonLeech = true;
    }

    public override bool PreItemCheck()
    {
        if (!HasHex || Player.whoAmI != Main.myPlayer)
            return true;

        Item held = Player.HeldItem;
        if (held is { IsAir: false, damage: > 0, consumable: false } && Main.GameUpdateCount % 16 == 0)
        {
            Player.controlUseItem = true;

            int recoil = Math.Max(1, (int)(held.damage * 0.08f));
            if (Player.statLife > recoil + 12)
            {
                Player.Hurt(
                    PlayerDeathReason.ByCustomReason(NetworkText.FromLiteral($"{Player.name} was unraveled by a twitching formula.")),
                    recoil,
                    0,
                    quiet: true,
                    cooldownCounter: ImmunityCooldownID.WrongBugNet
                );
            }
        }

        return true;
    }

    public override void ModifyShootStats(Item item, ref Vector2 position, ref Vector2 velocity, ref int type, ref int damage, ref float knockback)
    {
        if (HasHex && velocity.LengthSquared() > 0.001f)
            velocity = velocity.RotatedByRandom(0.65f);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (HasBloodDebt && Stacks > 0)
            modifiers.FinalDamage *= 1f + 0.12f * Stacks;
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (HasHex)
            healValue = 0;
    }
    
}
/// <summary>
/// Кратковременное ослепление в духе Noita (Master of Blinding).
/// </summary>
public sealed class GrandMasterBlindingDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Blackout}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<BloodDebtPlayer>().HasBlindingHex = true;
    }
}
public sealed class GrandMasterPolymorphDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.ChaosState}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.GetModPlayer<GrandMasterPolymorphPlayer>().IsPolymorphed = true;
    }
}

public sealed class GrandMasterPolymorphPlayer : ModPlayer
{
    public bool IsPolymorphed;

    public override void ResetEffects() => IsPolymorphed = false;

    public override bool CanUseItem(Item item) => !IsPolymorphed;

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IsPolymorphed)
            modifiers.FinalDamage *= 4f; // +300% входящего урона
    }

    public override void PostUpdateMiscEffects()
    {
        if (!IsPolymorphed || Main.dedServ)
            return;

        if (Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustPerfect(
                Player.Center + Main.rand.NextVector2Circular(18f, 18f),
                DustID.PinkTorch,
                Main.rand.NextVector2Circular(1.8f, 1.8f),
                Alpha: 50,
                Scale: 1.2f
            );
            d.noGravity = true;
        }
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (!IsPolymorphed)
            return;

        // Прячем стандартные слои игрока — сверху отрисуется зверюшка через PlayerDrawLayer
        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
        {
            if (layer is not GrandMasterPolymorphCritterLayer)
                layer.Hide();
        }
    }
}

public sealed class GrandMasterPolymorphCritterLayer : PlayerDrawLayer
{
    
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Head);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        drawInfo.drawPlayer.GetModPlayer<GrandMasterPolymorphPlayer>().IsPolymorphed;
        

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        Vector2 screenPos = p.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;

        // Ореол полиморфина, чтобы хитбокс читался в буллет-хелле
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        drawInfo.DrawDataCache.Add(new Terraria.DataStructures.DrawData(
            ring,
            screenPos,
            null,
            EffectDrawing.Emission(new Color(224, 68, 255), 0.78f),
            time * 2.5f,
            ring.Size() * 0.5f,
            52f / ring.Width,
            SpriteEffects.None,
            0
        ));

        // Спрайт безобидного кролика (NPCID.Bunny), анимированный в движении
        Main.instance.LoadNPC(NPCID.Bunny);
        Texture2D critterTex = TextureAssets.Npc[NPCID.Bunny].Value;
        int frameCount = Main.npcFrameCount[NPCID.Bunny];
        int frameHeight = critterTex.Height / Math.Max(1, frameCount);
        int frameIdx = p.velocity.LengthSquared() > 0.5f ? (int)(time * 12f) % frameCount : 0;
        Rectangle src = new(0, frameIdx * frameHeight, critterTex.Width, frameHeight);

        SpriteEffects fx = p.direction == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        drawInfo.DrawDataCache.Add(new Terraria.DataStructures.DrawData(
            critterTex,
            screenPos,
            src,
            Color.Lerp(drawInfo.colorArmorBody, new Color(255, 200, 255), 0.35f),
            p.velocity.X * 0.03f,
            src.Size() * 0.5f,
            1.35f,
            fx,
            0
        ));
    }
}

