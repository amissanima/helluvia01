using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Items;

public sealed class TheLastWitness : CustomFireGun
{
    internal static readonly WitnessFireProfile Settings = new()
    {
        Identity = nameof(TheLastWitness), CooldownTicks = 18, PelletSpeed = 18f, Scale = .24f,
        ScreenShakeStrength = 3f, ScreenShakeFrames = 12
    };
    public override WeaponFireProfile FireProfile => Settings;
    public override string Texture => WitnessArt.Root + "weapon/revolver";
    public override void SetDefaults()
    {
        Item.width = 42;
        Item.height = 24;
        Item.scale = Settings.Scale;
        Item.damage = Settings.BaseDamage;
        Item.DamageType = DamageClass.Ranged;
        Item.knockBack = Settings.Knockback;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.useAnimation = Item.useTime = Settings.CooldownTicks.Value;
        Item.noUseGraphic = Item.noMelee = true;

        Item.shoot = ModContent.ProjectileType<WitnessRound>();
        Item.shootSpeed = Settings.PelletSpeed;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(gold: 5);
    }
    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player)
    {
        var state = player.GetModPlayer<WitnessPlayer>();
        if (player.altFunctionUse == 2)
            return state.CanToggle;
        return state.Reload == 0 && player.ownedProjectileCounts[ModContent.ProjectileType<WitnessHoldout>()] == 0;
    }
    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<WitnessPlayer>();
        if (player.whoAmI != Main.myPlayer) return false;
        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        if (player.altFunctionUse == 2)
        {
            state.RequestToggle();
            return false;
        }
        Vector2 target = Main.MouseWorld;
        Vector2 muzzle = WitnessRevolverArt.ShotOrigin(player, aim);
        // Кисть и ось ствола смещены относительно центра игрока.
        // Уточняем направление из дула, чтобы на малой дистанции пуля шла в прицел.
        for (int i = 0; i < 3 && Vector2.DistanceSquared(target, player.Center) > 48 * 48; i++)
        {
            aim = (target - muzzle).SafeNormalize(aim);
            muzzle = WitnessRevolverArt.ShotOrigin(player, aim);
        }
        if (--state.Chambers == 0) state.Reload = Settings.ReloadTicks;
        Projectile.NewProjectile(source, position, aim, ModContent.ProjectileType<WitnessHoldout>(), 0, 0,
            player.whoAmI, state.Reload);
        Projectile.NewProjectile(source,muzzle,(target-muzzle).SafeNormalize(aim)*velocity.Length(),type,
            damage,knockback,player.whoAmI, ai1: Vector2.Distance(muzzle,target), ai2: state.PrimeRound() ? 1 : 0);
        return false;
    }
    public override void ModifyTooltips(System.Collections.Generic.List<TooltipLine> tooltips)
    {
        if (Main.gameMenu) return;
        var state = Main.LocalPlayer.GetModPlayer<WitnessPlayer>();
        string key = state.IsInPaintedWorld ? "PaintedStatus" : "RealityStatus";
        tooltips.Add(new TooltipLine(Mod,key,Terraria.Localization.Language.GetTextValue(
            "Mods.helluvia01.Witness."+key,state.IsInPaintedWorld ? state.PaintedTicks/60 : state.Chambers)));
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Revolver)
        .AddIngredient(ItemID.SoulofFright, 12).AddTile(TileID.MythrilAnvil).Register();
}

public sealed class WitnessPlayer : ModPlayer
{
    internal int Chambers = TheLastWitness.Settings.Capacity, Reload;
    private int lastScenery = -1;
    private int lastPaintedScenery = -1;
    internal int PaintedSceneSeed { get; private set; }
    internal int NextSceneSeed()
    {
        lastScenery = lastScenery < 0 ? Main.rand.Next(3) : (lastScenery + 1 + Main.rand.Next(2)) % 3;
        return Main.rand.Next(1, 1 << 20) * 3 + lastScenery;
    }

    internal int RiftIndex = -1;
    internal WitnessRift Rift => RiftIndex >= 0 && Main.projectile[RiftIndex] is { active: true } p &&
        p.owner == Player.whoAmI ? p.ModProjectile as WitnessRift : null;

    private static WitnessFireProfile Cfg => TheLastWitness.Settings;
    internal bool IsInPaintedWorld;
    internal int PaintedTicks, PaintedWorldCooldown, ShieldTicks, Transition;
    internal Vector2? EntryRiftCenter;
    internal int ExitRiftTicks, ExitRiftSeed;
    internal Vector2 ExitRiftAnchor;
    private bool hadPaintedRift;
    internal bool ShowPaintedWorld => IsInPaintedWorld && (EntryRiftCenter == null || PaintedTicks >= Cfg.RiftEntryWindupTicks);
    private int damageDealt, shots;
    internal bool CanToggle => IsInPaintedWorld ? PaintedTicks >= Cfg.PaintedWorldMinDurationTicks : PaintedWorldCooldown == 0;
    internal float HallucinationProgress => Math.Min(1, PaintedTicks/(float)Cfg.PaintedMaxHallucinationTicks);
    internal bool PrimeRound()
    {
        if (IsInPaintedWorld || ++shots < Cfg.ShotsToOpenRift) return false;
        shots = 0;
        return true;
    }

    internal void RequestToggle()
    {
        if (!CanToggle) return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            var packet = Mod.GetPacket();
            packet.Write((byte)ModPacketType.Witness);
            packet.Write(IsInPaintedWorld && damageDealt >= Cfg.PaintedExitRewardThresholdDamage);
            packet.Send();
        }
        else Toggle(damageDealt >= Cfg.PaintedExitRewardThresholdDamage);
    }

    internal void Toggle(bool earned)
    {
        IsInPaintedWorld = !IsInPaintedWorld;
        PaintedTicks = damageDealt = 0;
        if (!IsInPaintedWorld)
        {
            CloseRift();
            PaintedWorldCooldown = Cfg.PaintedWorldCooldownTicks;
            ShieldTicks = earned ? Cfg.PaintedExitShieldTicks : 0;
            if (earned) Refill();
        }
        Feedback();
    }
    private void CloseRift()
    {
        // Keep the live projectile indexed so the renderer can finish the closing animation.
        RiftIndex = -1;
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI == Main.myPlayer)
        {
            foreach (var p in Main.ActiveProjectiles)
            {
                if (p.owner != Player.whoAmI) continue;
                if (p.ModProjectile is WitnessRift rift)
                {
                    rift.BeginClosing(true);
                    if (p.active) RiftIndex = p.whoAmI;
                }
                else if (p.ModProjectile is WitnessRound && p.ai[2] == 1)
                {
                    // A primed shot still in flight must not reopen an old rift.
                    p.ai[2] = 0;
                    p.netUpdate = true;
                }
            }
        }
        ExitRiftTicks = RiftIndex < 0 && hadPaintedRift ? Cfg.EdgeFadeOutTicks : 0;
        hadPaintedRift = false;
        shots = nextTear = 0;
        Distortion = Visual = 0;
        ScarAge = 300;
        Scar = Vector2.Zero;
        Array.Clear(Tears);
    }
    private void Refill()
    {
        Reload = 0;
        Chambers = Cfg.Capacity;
        if (Player.whoAmI == Main.myPlayer)
            foreach (var p in Main.ActiveProjectiles)
                if (p.owner == Player.whoAmI && p.ModProjectile is WitnessHoldout && p.ai[0]>0) p.Kill();
    }
    private void Feedback()
    {
        if (IsInPaintedWorld && !Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            ExitRiftTicks = 0;
            hadPaintedRift = false;
            RememberPaintedRift();
            // Client-only layout seed: independent of the defensive rift.
            // Consecutive ultimate activations cannot pick the same theme.
            lastPaintedScenery = lastPaintedScenery < 0 ? Main.rand.Next(3) :
                (lastPaintedScenery + 1 + Main.rand.Next(2)) % 3;
            PaintedSceneSeed = Main.rand.Next(1, 1 << 20) * 3 + lastPaintedScenery;
        }
        EntryRiftCenter = IsInPaintedWorld && PaintedTicks == 0 && Rift is { Open: true } rift
            ? rift.Projectile.Center : null;
        Transition = IsInPaintedWorld ? Cfg.TransitionTicks : Cfg.RiftExitFlashTicks;
        if (!Main.dedServ) Terraria.Audio.SoundEngine.PlaySound(IsInPaintedWorld ? SoundID.Item122 : SoundID.Item4,Player.Center);
    }
    public override void SyncPlayer(int toWho,int fromWho,bool newPlayer)
    {
        if (Main.netMode != NetmodeID.Server) return;
        var packet = Mod.GetPacket();
        packet.Write((byte)ModPacketType.Witness);
        packet.Write((byte)Player.whoAmI);
        packet.Write(IsInPaintedWorld);
        packet.Write(PaintedTicks);
        packet.Write(PaintedWorldCooldown);
        packet.Write(ShieldTicks);
        packet.Send(toWho);
    }
    internal void ReadState(System.IO.BinaryReader reader)
    {
        bool previous = IsInPaintedWorld;
        IsInPaintedWorld = reader.ReadBoolean();
        PaintedTicks = reader.ReadInt32();
        PaintedWorldCooldown = reader.ReadInt32();
        ShieldTicks = reader.ReadInt32();
        if (previous == IsInPaintedWorld) return;
        damageDealt = 0;
        if (previous && !IsInPaintedWorld) CloseRift();
        if (previous && ShieldTicks > 0) Refill();
        Feedback();
    }
    public override void OnHitNPC(NPC target,NPC.HitInfo hit,int damageDone)
    {
        if (IsInPaintedWorld && !target.friendly && damageDealt < Cfg.PaintedExitRewardThresholdDamage)
            damageDealt += Math.Min(damageDone,Cfg.PaintedExitRewardThresholdDamage-damageDealt);
    }
    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IsInPaintedWorld)
            modifiers.FinalDamage *= Cfg.PaintedBaseIncomingDamageMult +
                Math.Max(0,PaintedTicks-Cfg.PaintedWorldMinDurationTicks)/60f * Cfg.PaintedExtraIncomingDamagePerSec;
        else if (ShieldTicks > 0) modifiers.FinalDamage *= 1-Cfg.PaintedExitShieldReduction;
    }
    public override void PostUpdateEquips()
    {
        bool inside = Rift is { } rift && rift.Contains(Player.Center);
        if (IsInPaintedWorld)
        {
            Player.statDefense *= 0;
            Player.endurance = 0;
            float boost = inside ? Cfg.PaintedRiftBoost : 1;
            Player.GetDamage(DamageClass.Generic) += Cfg.PaintedDamageBonus*boost;
            Player.GetAttackSpeed(DamageClass.Generic) += Cfg.PaintedAttackSpeedBonus*boost;
            Player.moveSpeed += Cfg.PaintedMoveSpeedBonus*boost;
            Player.maxRunSpeed *= 1+Cfg.PaintedMoveSpeedBonus*boost;
        }
        else if (inside)
        {
            Player.statDefense += Cfg.RiftDefenseBonus;
            Player.endurance += Cfg.RiftEnduranceBonus;
            Player.lifeRegen += Cfg.RiftRegenBonus;
        }
    }
    internal float Distortion, Visual;
    internal Vector2 Scar;
    internal readonly (Vector2 Start, Vector2 End, int Age, int Life)[] Tears = new (Vector2, Vector2, int, int)[4];
    private int nextTear;

    internal void OpenTear(Vector2 start, Vector2 end, bool empowered)
    {
        if (Visual == 0 && Distortion == 0) return;
        Vector2 delta = end - start;
        if (delta.LengthSquared() < 4) return;
        start = end - delta.SafeNormalize(Vector2.UnitX) * Math.Min(delta.Length(), 240);
        Tears[nextTear] = (start, end, 0, empowered ? 110 : 52);
        nextTear = (nextTear + 1) % Tears.Length;
    }

    internal int ScarAge = 300;
    private void RememberPaintedRift()
    {
        if (Rift is not { Open: true } rift) return;
        hadPaintedRift = true;
        ExitRiftAnchor = rift.Projectile.Center;
        ExitRiftSeed = (int)rift.Projectile.ai[2];
    }
    public override void PostUpdate()
    {
        if (IsInPaintedWorld)
        {
            PaintedTicks++;
            if (!Main.dedServ && Player.whoAmI == Main.myPlayer) RememberPaintedRift();
        }
        else if (ExitRiftTicks > 0) ExitRiftTicks--;
        if (PaintedTicks >= Cfg.RiftEntryWindupTicks + Cfg.RiftEntryBurstTicks) EntryRiftCenter = null;
        else if (PaintedWorldCooldown > 0) PaintedWorldCooldown--;
        if (ShieldTicks > 0) ShieldTicks--;
        if (Transition > 0) Transition--;
        if (Reload > 0 && --Reload == 0) Chambers = TheLastWitness.Settings.Capacity;
        if (ScarAge < 10000) ScarAge++;
        for (int i = 0; i < Tears.Length; i++)
            if (Tears[i].Age < Tears[i].Life) Tears[i].Age++;
        if (ScarAge > TheLastWitness.Settings.ScarHoldTicks) Distortion = Math.Max(0, Distortion - TheLastWitness.Settings.DistortionDecay);
        Visual = MathHelper.Lerp(Visual, Distortion, TheLastWitness.Settings.VisualResponse);
        if (Visual < .001f) Visual = 0;
    }
    public override void UpdateDead()
    {
        EntryRiftCenter = null;
        ExitRiftTicks = 0;
        hadPaintedRift = false;
        IsInPaintedWorld = false;
        shots = damageDealt = PaintedTicks = PaintedWorldCooldown = ShieldTicks = Transition = 0;
        Distortion = Visual = 0;
        Reload = 0;
        Chambers = TheLastWitness.Settings.Capacity;
        ScarAge = 300;
        Array.Clear(Tears);
    }
}
