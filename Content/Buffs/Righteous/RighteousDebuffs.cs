#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Righteousness;

namespace helluvia01.Content.Buffs.Righteous;

public sealed class SanctumBrandDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.CursedInferno}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.TryGetModPlayer(out RighteousDebuffPlayer dp))
            dp.HasSanctumBrand = true;
    }
}

public sealed class PenitentShackleDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Slow}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.LongerExpertDebuff[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.TryGetModPlayer(out RighteousDebuffPlayer dp))
            dp.HasPenitentShackle = true;
    }
}

public sealed class AzureBlindnessDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Blackout}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.TryGetModPlayer(out RighteousDebuffPlayer dp))
            dp.HasAzureBlindness = true;
    }
}

public sealed class AzureDisarmDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Cursed}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.TryGetModPlayer(out RighteousDebuffPlayer dp))
            dp.HasAzureDisarm = true;
    }
}

public sealed class AzurePolymorphDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.BunnyMount}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.TryGetModPlayer(out RighteousDebuffPlayer dp))
            dp.HasAzurePolymorph = true;
    }
}

public sealed class AzureStuporDebuff : ModBuff
{
    public override string Texture => $"Terraria/Images/Buff_{BuffID.Stoned}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.TryGetModPlayer(out RighteousDebuffPlayer dp))
            dp.HasAzureStupor = true;
    }
}

public sealed class RighteousDebuffPlayer : ModPlayer
{
    public bool HasSanctumBrand { get; set; }
    public bool HasPenitentShackle { get; set; }
    public bool HasAzureBlindness { get; set; }
    public bool HasAzureDisarm { get; set; }
    public bool HasAzurePolymorph { get; set; }
    public bool HasAzureStupor { get; set; }

    private float EffectiveCorruption =>
        Player.TryGetModPlayer(out RighteousnessPlayer rp)
            ? Math.Max(0.25f, rp.CorruptionRatio)
            : 0.25f;

    public override void ResetEffects()
    {
        HasSanctumBrand = false;
        HasPenitentShackle = false;
        HasAzureBlindness = false;
        HasAzureDisarm = false;
        HasAzurePolymorph = false;
        HasAzureStupor = false;
    }

    public override bool CanUseItem(Item item)
    {
        if (HasAzureStupor || HasAzurePolymorph)
            return false;

        if (HasAzureDisarm && item.damage > 0)
            return false;

        return base.CanUseItem(item);
    }

    public override void PreUpdateMovement()
    {
        if (HasAzureStupor)
        {
            Player.velocity *= 0.25f;
            Player.controlLeft = Player.controlRight = Player.controlJump = Player.controlUp = Player.controlDown = false;
            Player.controlHook = false;
            Player.RemoveAllGrapplingHooks();
        }
        else if (HasAzurePolymorph)
        {
            Player.moveSpeed *= 0.85f;
            Player.noItems = true;
        }
    }

    public override void UpdateBadLifeRegen()
    {
        if (!HasSanctumBrand)
            return;

        float c = EffectiveCorruption;
        float progressionMult = NPC.downedMoonlord ? 2.1f : (Main.hardMode ? 1.45f : 1.0f);

        if (Player.lifeRegen > 0)
            Player.lifeRegen = 0;

        Player.lifeRegenTime = 0;
        int drain = (int)MathF.Round(MathHelper.Lerp(10f, 30f, c) * progressionMult);
        Player.lifeRegen -= drain;
    }

    public override void PostUpdateEquips()
    {
        float c = EffectiveCorruption;

        if (HasSanctumBrand)
            Player.statDefense *= MathHelper.Lerp(0.88f, 0.70f, c);

        if (HasAzurePolymorph)
            Player.statDefense *= 0.45f;

        if (HasPenitentShackle)
        {
            float moveMult = MathHelper.Lerp(0.86f, 0.68f, c);
            Player.moveSpeed *= moveMult;
            Player.maxRunSpeed *= moveMult;

            if (Player.wingTimeMax > 0)
            {
                float wingMult = MathHelper.Lerp(0.85f, 0.60f, c);
                Player.wingTimeMax = Math.Max(15, (int)MathF.Round(Player.wingTimeMax * wingMult));
                if (Player.wingTime > Player.wingTimeMax)
                    Player.wingTime = Player.wingTimeMax;
            }
        }
    }

    public override void PostUpdate()
    {
        if (Main.dedServ || !Player.active || Player.dead)
            return;

        if (HasSanctumBrand)
        {
            if (Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustPerfect(
                    Player.Center + Main.rand.NextVector2Circular(18f, 24f),
                    DustID.DungeonSpirit,
                    new Vector2(0f, -1.6f),
                    Alpha: 90,
                    Scale: 1.05f
                );
                d.noGravity = true;
            }

            if (Main.myPlayer == Player.whoAmI)
            {
                float c = EffectiveCorruption;
                var glare = new ScreenDistortionProfile(
                    Desaturate: 0.14f * c,
                    FocusWarp: 0.22f * c,
                    BlindspotIntensity: 0.24f * c,
                    EdgeDepth: 0.28f * c
                );
                glare.SubmitTo(Player.MountedCenter);
            }
        }

        if (HasPenitentShackle && Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustPerfect(
                Player.Bottom + Main.rand.NextVector2Circular(14f, 6f),
                DustID.GoldFlame,
                new Vector2(0f, 0.6f),
                Alpha: 110,
                Scale: 0.85f
            );
            d.noGravity = true;
        }

        if (Main.myPlayer == Player.whoAmI && (HasAzureBlindness || HasAzureStupor))
        {
            var blindProfile = new ScreenDistortionProfile(
                Desaturate: HasAzureStupor ? 0.85f : 0.60f,
                FocusWarp: HasAzureStupor ? 0.55f : 0.35f,
                Fisheye: HasAzureStupor ? -0.35f : 0.28f,
                BlindspotIntensity: HasAzureStupor ? 0.82f : 0.78f,
                EdgeDepth: 0.85f
            );
            blindProfile.SubmitTo(Player.MountedCenter);
        }
    }
}
