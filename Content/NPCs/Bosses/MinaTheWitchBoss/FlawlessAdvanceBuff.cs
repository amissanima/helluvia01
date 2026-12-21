#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed class FlawlessAdvanceBuff : ModBuff
{
    public const int DurationTicks = 180 * 60; // Держится весь остаток боя с Миной (пока игрок не получит palmhit)

    public override string Texture => $"Terraria/Images/Buff_{BuffID.Featherfall}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = false;
        Main.buffNoSave[Type] = true;
        Main.buffNoTimeDisplay[Type] = false;
    }

    public override void ModifyBuffText(ref string buffName, ref string tip, ref int rare)
    {
        buffName = "Flawless Advance";
        tip = "Mina's rhythm is yours.\nGreatly increased dash speed and reduced dash cooldown.\nParrying Mina unleashes an azure shockwave dealing 4% max HP damage.\nLost if struck by Mina's palm dash.";
        rare = ItemRarityID.Cyan;
    }
}

public sealed class FlawlessAdvancePlayer : ModPlayer
{
    private const int HistoryCapacity = 10;
    private const int AzureParryBurstTicks = 28;

    private readonly Vector2[] _posHistory = new Vector2[HistoryCapacity];
    private int _historyCount;
    private int _lastVanillaDashDelay;

    private bool _azureBurstActive;
    private ulong _azureBurstBirth;
    private Vector2 _azureBurstOrigin;
    private float _azureBurstToMinaAngle;

    public bool IsActive => Player.HasBuff<FlawlessAdvanceBuff>();

    private bool AzureBurstVisible =>
        _azureBurstActive &&
        Main.GameUpdateCount - _azureBurstBirth < AzureParryBurstTicks &&
        Player.active && !Player.dead;

    internal static bool LocalBurstActive =>
        !Main.dedServ && !Main.gameMenu &&
        Main.LocalPlayer.GetModPlayer<FlawlessAdvancePlayer>().AzureBurstVisible;

    public override void OnEnterWorld()
    {
        _historyCount = 0;
        _azureBurstActive = false;
        _lastVanillaDashDelay = 0;
    }

    public override void UpdateDead()
    {
        _historyCount = 0;
        _azureBurstActive = false;
        _lastVanillaDashDelay = 0;
    }

    internal void BreakOnPalmHit()
    {
        if (!IsActive)
            return;

        Player.ClearBuff(ModContent.BuffType<FlawlessAdvanceBuff>());
        _historyCount = 0;

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.65f, Pitch = -0.25f }, Player.Center);
            CombatText.NewText(Player.Hitbox, new Color(255, 88, 120), "FLAWLESS BROKEN", dramatic: true);
        }
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (!MinaScenePass.IsPhase2RushActive)
            return;

        int bossType = ModContent.NPCType<MinaTheWitchBoss>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == bossType && npc.ModNPC is MinaTheWitchBoss boss)
            {
                boss.NotifyPhase2RushHit();
                break;
            }
        }
    }

    public override void PreUpdateMovement()
    {
        if (!IsActive)
        {
            _lastVanillaDashDelay = Player.dashDelay;
            return;
        }

        if (Player.dashDelay > 6)
            Player.dashDelay = Math.Max(6, Player.dashDelay - 2);

        if (Player.dashDelay < 0 && _lastVanillaDashDelay >= 0 && Player.velocity.LengthSquared() > 16f)
        {
            float boosted = Math.Min(30f, Player.velocity.Length() * 1.32f);
            Player.velocity = Vector2.Normalize(Player.velocity) * boosted;
        }

        _lastVanillaDashDelay = Player.dashDelay;
    }

    public override void PostUpdate()
    {
        if (!IsActive)
        {
            _historyCount = 0;
            return;
        }

        if (!MinaScenePass.IsBossFightActive)
        {
            int idx = Player.FindBuffIndex(ModContent.BuffType<FlawlessAdvanceBuff>());
            if (idx >= 0 && Player.buffTime[idx] > 180)
                Player.buffTime[idx] = 180;
        }

        for (int i = HistoryCapacity - 1; i > 0; i--)
            _posHistory[i] = _posHistory[i - 1];
        _posHistory[0] = Player.position;
        if (_historyCount < HistoryCapacity)
            _historyCount++;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Player.Center, 0.16f, 0.62f, 0.95f);
            if (Player.velocity.LengthSquared() > 36f && Main.rand.NextBool(3))
            {
                Color tint = Main.rand.NextBool() ? new Color(64, 224, 255) : Color.White;
                Dust d = Dust.NewDustPerfect(
                    Player.Center + Main.rand.NextVector2Circular(14f, 20f),
                    DustID.UltraBrightTorch,
                    -Player.velocity * 0.16f,
                    Alpha: 60,
                    newColor: tint,
                    Scale: Main.rand.NextFloat(0.85f, 1.35f)
                );
                d.noGravity = true;
            }
        }
    }

    internal void GetAfterimageOffsets(out Vector2 azureOffset, out Vector2 whiteOffset)
    {
        Vector2 cur = Player.position;
        Vector2 backDir = Player.velocity.LengthSquared() > 9f
            ? -Vector2.Normalize(Player.velocity)
            : new Vector2(-Player.direction, 0f);

        Vector2 rawWhite = _historyCount > 3 ? _posHistory[3] - cur : backDir * 10f;
        Vector2 rawAzure = _historyCount > 6 ? _posHistory[6] - cur : backDir * 22f;

        if (rawWhite.LengthSquared() < 81f)
            rawWhite = Vector2.Lerp(rawWhite, backDir * 10f + new Vector2(0f, -1.5f), 0.72f);
        if (rawAzure.LengthSquared() < 361f)
            rawAzure = Vector2.Lerp(rawAzure, backDir * 22f + new Vector2(0f, -3.0f), 0.72f);

        if (rawWhite.LengthSquared() > 140f * 140f)
            rawWhite = Vector2.Normalize(rawWhite) * 52f;
        if (rawAzure.LengthSquared() > 220f * 220f)
            rawAzure = Vector2.Normalize(rawAzure) * 104f;

        whiteOffset = rawWhite;
        azureOffset = rawAzure;
    }

    internal void TriggerAzureParryCounter(MinaTheWitchBoss boss, Vector2 clashWorld, float toMinaAngle)
    {
        if (!IsActive || Player.dead)
            return;

        _azureBurstActive = true;
        _azureBurstBirth = Main.GameUpdateCount;
        _azureBurstOrigin = clashWorld;
        _azureBurstToMinaAngle = toMinaAngle;

        boss.ApplyFlawlessAdvanceParryDamage(Player, toMinaAngle.ToRotationVector2());

        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;

        Color electricAzure = new(52, 220, 255);

        SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.84f, Pitch = 0.25f }, clashWorld);
        SoundEngine.PlaySound(SoundID.Item74 with { Volume = 0.72f, Pitch = 0.35f }, clashWorld);
        SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.55f, Pitch = 0.40f }, clashWorld);

        ScreenPostProcessSystem.RequestSoftScreenFlash(electricAzure, peakAlpha: 0.20f, fadeInTicks: 1, fadeOutTicks: 13, worldCenter: clashWorld);
        ScreenPostProcessSystem.TriggerPixelSort(clashWorld, 0.75f, toMinaAngle, 0.14f, 0.22f, 0.22f);
        ScreenPostProcessSystem.TriggerEdgeDepth(clashWorld, 0.65f, 1.18f, 0.18f);

        // Лазурный выброс по боковым крыльям + обратная волна в сторону Мины
        for (int side = -1; side <= 1; side += 2)
        {
            float wingAng = toMinaAngle + side * EffectDrawing.ParryDeflectWingAngleRad;
            EffectDrawing.SpawnParallaxNeedleWave(clashWorld, 12, 10f, 36f, electricAzure, Color.White,
                drag: 0.88f, minLife: 12, maxLife: 24, lengthScale: 1.35f,
                coneAngle: wingAng, coneSpread: 0.38f);
        }
        EffectDrawing.SpawnParallaxNeedleWave(clashWorld, 12, 12f, 38f, electricAzure, Color.White,
            drag: 0.89f, minLife: 12, maxLife: 22, lengthScale: 1.30f,
            coneAngle: toMinaAngle, coneSpread: 0.38f);

        CombatText.NewText(Player.Hitbox, electricAzure, "FLAWLESS COUNTER!", dramatic: true);
    }

    internal static void DrawLocalAzureParry(SpriteBatch sb, Matrix targetTransform)
    {
        if (!LocalBurstActive) return;
        var modPlayer = Main.LocalPlayer.GetModPlayer<FlawlessAdvancePlayer>();
        float p = (Main.GameUpdateCount - modPlayer._azureBurstBirth) / (float)AzureParryBurstTicks;
        EffectDrawing.DrawMinaFlawlessAzureParry(
            sb,
            modPlayer._azureBurstOrigin,
            modPlayer._azureBurstToMinaAngle,
            p,
            targetTransform
        );
    }
}

public sealed class FlawlessAdvanceAfterimageLayer : PlayerDrawLayer
{
    [ThreadStatic] private static List<DrawData>? _scratch;

    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet info) =>
        !Main.dedServ && !info.headOnlyRender && info.shadow == 0f &&
        !info.drawPlayer.dead && !info.drawPlayer.invis &&
        info.drawPlayer.GetModPlayer<FlawlessAdvancePlayer>().IsActive;

    protected override void Draw(ref PlayerDrawSet info)
    {
        int origCount = info.DrawDataCache.Count;
        if (origCount <= 0)
            return;

        var fa = info.drawPlayer.GetModPlayer<FlawlessAdvancePlayer>();
        fa.GetAfterimageOffsets(out Vector2 azureOffset, out Vector2 whiteOffset);

        float time = Main.GlobalTimeWrappedHourly;
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 9.5f);

        Color azureTint = new Color(46, 214, 255, 195) * (0.78f * pulse);
        Color whiteTint = new Color(246, 252, 255, 205) * (0.82f * pulse);

        _scratch ??= new List<DrawData>(256);
        _scratch.Clear();

        for (int i = 0; i < origCount; i++)
        {
            DrawData d = info.DrawDataCache[i];
            if (d.texture == null) continue;
            if (d.color.A == 0 && d.color.R == 0 && d.color.G == 0 && d.color.B == 0) continue;

            d.position += azureOffset;
            d.color = azureTint;
            d.shader = 0;
            _scratch.Add(d);
        }

        for (int i = 0; i < origCount; i++)
        {
            DrawData d = info.DrawDataCache[i];
            if (d.texture == null) continue;
            if (d.color.A == 0 && d.color.R == 0 && d.color.G == 0 && d.color.B == 0) continue;

            d.position += whiteOffset;
            d.color = whiteTint;
            d.shader = 0;
            _scratch.Add(d);
        }

        if (_scratch.Count > 0)
            info.DrawDataCache.InsertRange(0, _scratch);
    }
}
