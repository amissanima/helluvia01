#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;
using static helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss.MinaAmuletWardOrbProjectile;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed class MinaArenaPlayer : ModPlayer
{
    private const int EvadeClashTicks = MinaCommittedPalmPlayer.NormalParryClashTicks;
    private const int SpikeDamage = 75;
    private const int SpikeCooldownTicks = 32;

    private MinaAmuletWardOrbProjectile? ward;
    private ushort sequence;
    private Vector2 home;
    private int dash, dashCooldown, dashGrace, dashDir, tap, tapDir, previousAxis;
    private int spikeCooldown;
    private bool movedToTunnel;

    private bool _evadeClashActive;
    private ulong _evadeClashBirth;
    private Vector2 _evadeClashOrigin;
    private float _evadeClashToMinaAngle;

    internal bool Active => ward is { WhiteFieldActive: true, Span: > 0 } && ward.Projectile.active && !Player.dead;

    private bool LocalClashVisible =>
        _evadeClashActive && Main.GameUpdateCount - _evadeClashBirth < EvadeClashTicks && Player.active && !Player.dead;

    internal static bool LocalEvadeVisible =>
        !Main.dedServ && !Main.gameMenu && Main.LocalPlayer.GetModPlayer<MinaArenaPlayer>().LocalClashVisible;

    internal bool Dodged(int dir, bool vertical)
    {
        if (dash > 0 || dashGrace > 0)
            return true;
        var vec = Player.GetModPlayer<VectorOfPerditionPlayer>();
        if (vec.IsDashing)
            return true;
        return Player.dashDelay < 0;
    }

    internal void PlayIvoryEvadeClash(MinaTheWitchBoss boss, float strikeAngle)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || Player.dead)
            return;

        float toMinaAngle = MathHelper.WrapAngle(strikeAngle + MathHelper.Pi);
        Vector2 origin = Player.Center + toMinaAngle.ToRotationVector2() * 12f;

        if (Player.HasBuff<FlawlessAdvanceBuff>())
        {
            Player.GetModPlayer<FlawlessAdvancePlayer>().TriggerAzureParryCounter(boss, origin, toMinaAngle);
            return;
        }

        _evadeClashActive = true;
        _evadeClashBirth = Main.GameUpdateCount;
        _evadeClashOrigin = origin;
        _evadeClashToMinaAngle = toMinaAngle;

        MinaCommittedPalmPlayer.EmitParryImpactFeedback(origin, toMinaAngle, isPhase2Transition: false, streak: 1);
    }

    internal static void DrawLocalIvoryEvade(SpriteBatch sb, Matrix targetTransform)
    {
        if (!LocalEvadeVisible) return;
        var ap = Main.LocalPlayer.GetModPlayer<MinaArenaPlayer>();
        float t = (Main.GameUpdateCount - ap._evadeClashBirth) / (float)EvadeClashTicks;
        EffectDrawing.DrawMinaParryClashImpact(
            sb: sb,
            originWorld: ap._evadeClashOrigin,
            toMinaAngle: ap._evadeClashToMinaAngle,
            progress: t,
            streak: 1,
            transformMatrix: targetTransform,
            isPhase2Transition: false
        );
    }

    private void Leave()
    {
        if (ward == null) return;
        ward = null;
        if (!Player.dead && Player.active)
            MinaAntiCheeseSystem.RelocatePlayerByBoss(Player, home);
        dash = dashCooldown = dashGrace = tap = spikeCooldown = 0;
    }

    public override void UpdateDead() => Leave();

    public override void OnEnterWorld()
    {
        ward = null;
        _evadeClashActive = false;
        dash = dashCooldown = dashGrace = tap = spikeCooldown = 0;
    }

    public override void PreUpdate()
    {
        if (Player.whoAmI != Main.myPlayer || Main.dedServ) return;
        if (!Active) Leave();
        if (Active || Player.dead || !MinaScenePass.IsBossFightActive) return;

        foreach (var p in Main.ActiveProjectiles)
        {
            if (p.ModProjectile is not MinaAmuletWardOrbProjectile { WhiteFieldActive: true, Span: > 0 } w ||
                w.ArenaOwner != Player.whoAmI)
                continue;

            ward = w;
            sequence = w.ArenaSequence;
            home = w.ReturnPoint;
            if (Player.mount.Active) Player.mount.Dismount(Player);

            Vector2 spawnPos = w.ArenaTick >= TunnelStart
                ? new Vector2(w.LeftSpawnX, w.TunnelMidY)
                : new Vector2(w.Left + w.Span * 0.5f, w.BaseFloor - w.Stage1Height * 0.45f);

            MinaAntiCheeseSystem.RelocatePlayerByBoss(Player, spawnPos);
            movedToTunnel = w.ArenaTick >= TunnelStart;
            previousAxis = 0;
            dash = dashCooldown = dashGrace = 0;
            spikeCooldown = 20;
            return;
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot) => !Active;
    public override bool CanBeHitByProjectile(Projectile proj) => !Active;

    public override void SetControls()
    {
        if (!Active || ward == null) return;
        Player.controlHook = Player.controlMount = false;
    }

    public override void PreUpdateMovement()
    {
        if (!Active || ward == null) return;
        if (Player.mount.Active) Player.mount.Dismount(Player);

        int tick = ward.ArenaTick;
        bool inTransition = tick >= RhythmTicks && tick < TunnelStart;
        bool inTunnel = tick >= TunnelStart;

        Player.gravDir = 1;
        Player.fallStart = (int)(Player.position.Y / 16f);
        if (spikeCooldown > 0) spikeCooldown--;
        if (dashCooldown > 0) dashCooldown--;
        if (dashGrace > 0) dashGrace--;

        if (Player.wingTimeMax > 0) Player.wingTime = Player.wingTimeMax;
        if (Player.rocketTimeMax > 0) Player.rocketTime = Player.rocketTimeMax;

        int axis = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);
        bool pressed = axis != 0 && previousAxis != axis;
        previousAxis = axis;
        if (axis != 0) Player.ChangeDir(axis);

        if (inTransition)
        {
            if (!movedToTunnel)
            {
                movedToTunnel = true;
                dash = dashCooldown = tap = 0;
                Player.ChangeDir(1);
            }
            Vector2 entryTarget = new(ward.LeftSpawnX, ward.TunnelMidY);
            Vector2 next = Vector2.Lerp(Player.Center, entryTarget, 0.16f);
            MinaAntiCheeseSystem.RelocatePlayerByBoss(Player, next);
            Player.velocity = Vector2.Zero;
            return;
        }

        Player.gravity = 0.22f;
        float maxFlyY = inTunnel ? 8.2f : 9.0f;
        if (Player.controlUp || Player.controlJump)
            Player.velocity.Y = Math.Max(Player.velocity.Y - 0.90f, -maxFlyY);
        else if (Player.controlDown)
            Player.velocity.Y = Math.Min(Player.velocity.Y + 0.88f, maxFlyY);
        else
            Player.velocity.Y *= 0.85f;

        if (tap > 0) tap--;
        if (dash > 0 && --dash == 0)
        {
            Player.velocity.X = Math.Clamp(Player.velocity.X, -8.5f, 8.5f);
            dashGrace = 3;
            dashCooldown = inTunnel ? 4 : 7;
        }

        bool vecActive = Player.GetModPlayer<VectorOfPerditionPlayer>().IsDashing;
        if (vecActive)
            dashGrace = Math.Max(dashGrace, 3);

        if (!vecActive)
        {
            bool trigger = VectorOfPerditionKeybinds.DashKey is { JustPressed: true } || (pressed && tap > 0 && tapDir == axis);
            if (pressed) { tapDir = axis; tap = trigger ? 0 : 14; }
            if (trigger && dash == 0 && dashCooldown == 0)
            {
                dash = inTunnel ? 8 : 9;
                dashDir = axis != 0 ? axis : Player.direction;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = inTunnel ? 0.30f : 0.24f, Volume = 0.55f }, Player.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(Player.Center, 8, 5f, 16f,
                        new Color(145, 224, 255), Color.White, drag: 0.85f, minLife: 8, maxLife: 16, lengthScale: 0.68f,
                        coneAngle: dashDir > 0 ? MathHelper.Pi : 0f, coneSpread: 0.65f);
                }
            }

            if (dash > 0)
            {
                float spd = Player.HasBuff<FlawlessAdvanceBuff>() ? 24.0f : 19.2f;
                Player.velocity.X = spd * dashDir;
            }
            else if (axis != 0)
            {
                Player.velocity.X = MathHelper.Lerp(Player.velocity.X, axis * 9.8f, 0.24f);
            }
            else
            {
                Player.velocity.X *= 0.86f;
            }
        }
    }

    public override void PostUpdate()
    {
        if (ward == null) return;
        if (!Active || sequence != ward.ArenaSequence) { Leave(); return; }

        float ceilY = ward.Ceiling(Player);
        float floorY = ward.Floor;
        float minX = ward.PlayableLeft + 10f;
        float maxX = ward.Right(Player) - Player.width - 10f;

        float x = Math.Clamp(Player.position.X, minX, maxX);
        float y = Math.Clamp(Player.position.Y, ceilY + 2f, floorY - Player.height);

        if (x != Player.position.X) Player.velocity.X = 0f;
        if (y != Player.position.Y) Player.velocity.Y = 0f;

        Player.position = new Vector2(x, y);

        if (!Main.dedServ)
            Lighting.AddLight(Player.Center, 0.78f, 0.86f, 0.98f);

        if (ward.SpikesArmed && spikeCooldown <= 0 && !Player.dead && !Player.creativeGodMode)
        {
            bool hitCeilingSpikes = Player.Top.Y <= ceilY + SpikeHitDepth;
            bool hitFloorSpikes = Player.Bottom.Y >= floorY - SpikeHitDepth;

            if (hitCeilingSpikes || hitFloorSpikes)
            {
                spikeCooldown = SpikeCooldownTicks;
                float bounceSign = hitCeilingSpikes ? 1f : -1f;
                Player.velocity.Y = bounceSign * 7.2f;

                if (hitCeilingSpikes)
                    Player.position.Y = Math.Max(Player.position.Y, ceilY + SpikeHitDepth + 4f);
                else
                    Player.position.Y = Math.Min(Player.position.Y, floorY - SpikeHitDepth - Player.height - 4f);

                PlayerDeathReason reason = (uint)ward.ArenaBoss < Main.maxNPCs
                    ? PlayerDeathReason.ByNPC(ward.ArenaBoss)
                    : PlayerDeathReason.ByOther(3);

                Player.Hurt(reason, SpikeDamage, 0, dodgeable: false);

                if (!Main.dedServ)
                {
                    Vector2 sparkPos = new(Player.Center.X, hitCeilingSpikes ? ceilY + 18f : floorY - 18f);
                    SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.85f, Pitch = 0.15f }, sparkPos);
                    SoundEngine.PlaySound(SoundID.NPCHit4 with { Volume = 0.70f, Pitch = 0.25f }, sparkPos);
                    EffectDrawing.SpawnParallaxNeedleWave(sparkPos, 18, 6f, 22f,
                        new Color(255, 36, 74), new Color(176, 236, 255), drag: 0.87f, minLife: 10, maxLife: 20, lengthScale: 1.0f);
                    ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 42, 78), 0.16f, 1, 10, sparkPos);
                }
            }
        }
    }

    public override void ModifyScreenPosition()
    {
        if (Active && ward != null)
            Main.screenPosition = ward.CameraCenter(Player) - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
    }
}
