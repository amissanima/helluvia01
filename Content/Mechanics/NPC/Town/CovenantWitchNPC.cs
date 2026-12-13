#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items.Currency;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Town;

[AutoloadHead]
public sealed class CovenantWitchNPC : ModNPC
{
    private enum DialogueTopic : byte
    {
        Greeting = 0,
        Rarities = 1,
        AngelicTrials = 2
    }

    private DialogueTopic _topic = DialogueTopic.Greeting;

    public override string Texture => "helluvia01/Content/Assets/NPCs/CovenantWitchNPC";
    public override string HeadTexture => "helluvia01/Content/Assets/NPCs/CovenantWitchNPC_Head";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = TotalFrames;
        NPCID.Sets.ExtraFramesCount[Type] = 4;
        NPCID.Sets.AttackFrameCount[Type] = AttackFrameCount;
        NPCID.Sets.DangerDetectRange[Type] = 650;
        NPCID.Sets.AttackType[Type] = 0;
        NPCID.Sets.AttackTime[Type] = 60;
        NPCID.Sets.AttackAverageChance[Type] = 25;
        NPCID.Sets.HatOffsetY[Type] = 4;

        NPCID.Sets.NPCBestiaryDrawModifiers drawModifiers = new()
        {
            Velocity = 1f,
            Direction = -1
        };
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, drawModifiers);
    }

    public override void SetDefaults()
    {
        NPC.townNPC = true;
        NPC.friendly = true;
        NPC.width = 24;
        NPC.height = 46;
        NPC.aiStyle = NPCAIStyleID.Passive;
        NPC.damage = 28;
        NPC.defense = 24;
        NPC.lifeMax = 12450;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0.5f;

        DrawOffsetY = 4f;
    }

    // =========================================================================
    // КАСТОМНАЯ АНИМАЦИЯ (18 кадров: 0 idle, 1 jump, 2..9 walk, 10..13 social/sit, 14..17 attack)
    // =========================================================================
    private const int TotalFrames = 18;
    private const int FrameIdle = 0;
    private const int FrameJump = 1;
    private const int WalkFirstFrame = 2;
    private const int WalkFrameCount = 8;
    private const float WalkPixelsPerFrame = 4.5f;
    private const int IdleResetDelayTicks = 5;
    private const int FrameSit = 11;
    private const int AttackFirstFrame = 14;
    private const int AttackFrameCount = 4;

    private static readonly int[] TalkFrames = { 13, 10, 13, 12 };

    private float _walkAccum;
    private int _walkStep;
    private int _idleGraceTicks;
    private int _airborneTicks;
    private int _socialAnimTicks;
    private int _talkHoldTicks;
    private Vector2 _prevPosition;
    private bool _hasPrevPosition;

    public override void FindFrame(int frameHeight)
    {
        if (Main.dedServ || frameHeight <= 0)
            return;

        Vector2 delta = _hasPrevPosition ? NPC.position - _prevPosition : Vector2.Zero;
        _prevPosition = NPC.position;
        _hasPrevPosition = true;

        bool normalMove = MathF.Abs(delta.X) <= 10f && MathF.Abs(delta.Y) <= 20f;
        float vx = MathF.Abs(NPC.velocity.X);
        if (normalMove)
            vx = MathF.Max(vx, MathF.Abs(delta.X));

        bool verticalAirMotion = !NPC.collideY && MathF.Abs(NPC.velocity.Y) > 3.2f;
        if (verticalAirMotion && !NPC.IsABestiaryIconDummy)
            _airborneTicks++;
        else
            _airborneTicks = 0;

        bool grounded = _airborneTicks < 4;

        int frame = FrameIdle;
        int aiState = (int)NPC.ai[0];

        // 1. Сидение на стуле / скамье
        if (aiState == 5)
        {
            _walkAccum = 0f;
            _walkStep = 0;
            _talkHoldTicks = 0;
            frame = FrameSit;
            if (NPC.direction != 0)
                NPC.spriteDirection = NPC.direction;
        }
        // 2. Атака (каст молнии)
        else if (aiState is 14 or 15)
        {
            _walkAccum = 0f;
            _walkStep = 0;
            _talkHoldTicks = 0;
            float attackTime = Math.Max(1f, NPCID.Sets.AttackTime[Type]);
            float progress = Math.Clamp(NPC.localAI[3] / attackTime, 0f, 0.999f);
            frame = AttackFirstFrame + (int)(progress * AttackFrameCount);

            if (NPC.direction != 0)
                NPC.spriteDirection = NPC.direction;
        }
        // 3. Ходьба по земле / спускам / ступеням
        else if (grounded && vx > 0.14f)
        {
            _idleGraceTicks = 0;
            _socialAnimTicks = 0;
            _talkHoldTicks = 0;
            _walkAccum += Math.Clamp(vx, 0.75f, 2.4f);

            if (_walkAccum >= WalkPixelsPerFrame)
            {
                _walkAccum -= WalkPixelsPerFrame;
                _walkStep = (_walkStep + 1) % WalkFrameCount;
            }

            frame = WalkFirstFrame + _walkStep;

            int moveDir = MathF.Abs(NPC.velocity.X) > 0.05f
                ? MathF.Sign(NPC.velocity.X)
                : (normalMove && MathF.Abs(delta.X) > 0.05f ? MathF.Sign(delta.X) : NPC.direction);
            if (moveDir != 0)
                NPC.spriteDirection = moveDir;
        }
        // 4. Диалог с игроком или другим городским НПС
        else if (grounded && (aiState is 3 or 4 || (!NPC.IsABestiaryIconDummy && Main.LocalPlayer is { active: true } lp && lp.talkNPC == NPC.whoAmI)))
        {
            _walkAccum = 0f;
            _walkStep = 0;
            _talkHoldTicks++;

            if (_talkHoldTicks >= 4)
            {
                _socialAnimTicks++;
                int talkIdx = (_socialAnimTicks / 16) % TalkFrames.Length;
                frame = TalkFrames[talkIdx];
            }
            else
            {
                frame = FrameIdle;
            }

            if (NPC.direction != 0)
                NPC.spriteDirection = NPC.direction;
        }
        // 5. Прыжок/падение или спокойная стойка
        else
        {
            _talkHoldTicks = 0;
            if (!grounded)
            {
                frame = FrameJump;
            }
            else if (_idleGraceTicks < IdleResetDelayTicks)
            {
                _idleGraceTicks++;
                frame = WalkFirstFrame + _walkStep;
            }
            else
            {
                _walkAccum = 0f;
                _walkStep = 0;
                frame = FrameIdle;
            }

            if (NPC.direction != 0)
                NPC.spriteDirection = NPC.direction;
        }

        frame = Math.Clamp(frame, 0, TotalFrames - 1);

        int texHeight = TextureAssets.Npc[Type].IsLoaded
            ? TextureAssets.Npc[Type].Value.Height
            : frameHeight * TotalFrames;

        double exactStep = texHeight / (double)TotalFrames;
        int yStart = (int)Math.Round(frame * exactStep);
        int yEnd = (int)Math.Round((frame + 1) * exactStep);

        NPC.frame.X = 0;
        NPC.frame.Y = yStart;
        NPC.frame.Height = Math.Max(1, yEnd - yStart);
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry bestiaryEntry)
    {
        bestiaryEntry.Info.AddRange(
        [
            BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Surface,
            new FlavorTextBestiaryInfoElement(
                "Veiled beneath a tilted brim of midnight velvet, she inscribes binding covenants in blood and Helluvia sigils."
            )
        ]);
    }

    public override bool CanTownNPCSpawn(int numTownNPCs)
    {
        if (NPC.downedBoss1 || NPC.downedSlimeKing)
            return true;

        int sigilType = ModContent.ItemType<HelluviaSigilItem>();
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && p.CountItem(sigilType) > 0)
                return true;
        }

        return false;
    }

    public override List<string> SetNPCNameList() =>
    [
        "Vespera",
        "Morrigan",
        "Nocturne",
        "Lilith",
        "Seraphina",
        "Carmilla"
    ];

    public override string GetChat()
    {
        _topic = DialogueTopic.Greeting;
        int helluviaCount = Main.LocalPlayer.CountItem(ModContent.ItemType<HelluviaSigilItem>());

        return Main.rand.Next(4) switch
        {
            0 => $"Keep your voice low beneath the brim. Bring me Helluvia sigils—you carry {helluviaCount}—and I will stitch any covenant directly into your soul.",
            1 => "Every boon carries a toll. Some take your armor; others take your sight when the screen bleeds crimson.",
            2 => "The pale veil hides the upper half of my face so I need not look upon the fools who bind four Diabolical pacts at once.",
            _ => "A covenant unbound is merely ink on dead vellum. Open the Codex if you wish to weave—or sever—your fate."
        };
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = "Covenant Codex";
        button2 = _topic switch
        {
            DialogueTopic.Greeting => "Ask: Rarities",
            DialogueTopic.Rarities => "Ask: Angelic Trials",
            _ => "Ask: Rarities"
        };
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (firstButton)
        {
            Main.npcChatText = string.Empty;
            ModContent.GetInstance<PerkSelectionUISystem>().OpenCodexFromNpc(NPC.whoAmI);
            return;
        }

        if (_topic == DialogueTopic.Rarities)
        {
            _topic = DialogueTopic.AngelicTrials;
            Main.npcChatText = BuildAngelicTrialsDialogue();
        }
        else
        {
            _topic = DialogueTopic.Rarities;
            Main.npcChatText = BuildRaritiesDialogue();
        }
    }

    private static string BuildRaritiesDialogue()
    {
        return
            "Six orders govern the Codex:\n" +
            "[c/C62A40:Profane] — raw trade-offs of flesh and steel, stackable up to five ranks.\n" +
            "[c/FFC844:Ascendant] — golden disciplines of rhythm, velocity, and spatial poise.\n" +
            "[c/FF4826:Cataclysmic] — volatile phenomena that scar the battlefield and scorch the unwary.\n" +
            "[c/73E2FF:Angelic] — razor-thin judgment wheels opened only by surviving lethal trials.\n" +
            "[c/EE1240:Diabolical] — ruinous pacts that demand your vision, sanity, or life.\n" +
            "[c/F2722A:Heretic] — forbidden fusions awakened when specific covenants are bound together.";
    }

    private static string BuildAngelicTrialsDialogue()
    {
        int totalAngelic = 0;
        int unlockedAngelic = 0;
        IReadOnlyList<PerkDefinition> all = PerkRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Rarity != PerkRarity.Angelic)
                continue;

            totalAngelic++;
            if (all[i].IsUnlocked(Main.LocalPlayer))
                unlockedAngelic++;
        }

        return
            $"Angelic covenants do not answer mere gold ({unlockedAngelic}/{totalAngelic} awakened):\n" +
            "• [c/73E2FF:Saving Grace] — endure a mortal blow from a boss above 35% Life without dying, or conquer a Master/Infernum trial.\n" +
            "• [c/73E2FF:Litany of the Severed Bell] — survive taking massive single-hit burst damage during a boss encounter.\n" +
            "• [c/73E2FF:Concordat of the Pierced Horizon] — land an unbroken precision streak against a boss without taking a single scratch.";
    }

    public override void TownNPCAttackStrength(ref int damage, ref float knockback)
    {
        damage = 124;
        knockback = 3.5f;
    }

    public override void TownNPCAttackCooldown(ref int cooldown, ref int randExtraCooldown)
    {
        cooldown = 24;
        randExtraCooldown = 16;
    }

    public override void TownNPCAttackProj(ref int projType, ref int attackDelay)
    {
        projType = ModContent.ProjectileType<CovenantWitchRitual>();
        attackDelay = 4;
    }

    public override void TownNPCAttackProjSpeed(ref float multiplier, ref float gravityCorrection, ref float randomOffset)
    {
        multiplier = 12f;
        gravityCorrection = 0f;
        randomOffset = 0f;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        Texture2D tex = TextureAssets.Npc[Type].Value;
        float time = Main.GlobalTimeWrappedHourly;

        SpriteEffects fx = NPC.spriteDirection == 1
            ? SpriteEffects.FlipHorizontally
            : SpriteEffects.None;

        Vector2 origin = new(NPC.frame.Width * 0.5f, NPC.frame.Height - 2f);
        Vector2 drawPos = NPC.Bottom - screenPos + new Vector2(0f, NPC.gfxOffY + DrawOffsetY);

        Color abyssCrimson = new(195, 18, 48);
        Color brightScarlet = new(255, 65, 95);

        // 1. Внутренний слой пиксельного расщепления по контуру спрайта
        float innerDissolve = 0.64f + 0.05f * MathF.Sin(time * 2.8f);
        Vector2 innerDrift = new(MathF.Sin(time * 2.2f) * 1.2f, -1.4f);
        EffectDrawing.DrawErosionDissolve(
            texture: tex,
            screenPos: drawPos + innerDrift,
            sourceRect: NPC.frame,
            baseTint: new Color(220, 40, 72, 175),
            rotation: NPC.rotation,
            origin: origin,
            scale: new Vector2(NPC.scale * 1.08f, NPC.scale * 1.05f),
            dissolveProgress: innerDissolve,
            edgeColor: abyssCrimson,
            coreColor: brightScarlet,
            edgeWidth: 0.21f,
            noiseScale: 42f,
            seed: NPC.whoAmI * 7.13f + 1.5f,
            effects: fx
        );

        // 2. Внешний слой отрывающихся пикселей распада
        float outerDissolve = 0.76f + 0.04f * MathF.Cos(time * 3.3f);
        Vector2 outerDrift = new(MathF.Cos(time * 1.9f) * 1.8f, -2.8f);
        EffectDrawing.DrawErosionDissolve(
            texture: tex,
            screenPos: drawPos + outerDrift,
            sourceRect: NPC.frame,
            baseTint: new Color(245, 55, 85, 130),
            rotation: NPC.rotation,
            origin: origin,
            scale: new Vector2(NPC.scale * 1.14f, NPC.scale * 1.09f),
            dissolveProgress: outerDissolve,
            edgeColor: abyssCrimson,
            coreColor: brightScarlet,
            edgeWidth: 0.24f,
            noiseScale: 48f,
            seed: NPC.whoAmI * 13.37f + 4.2f,
            effects: fx
        );

        // 3. Основной спрайт ведьмы
        spriteBatch.Draw(
            tex,
            drawPos,
            NPC.frame,
            NPC.GetAlpha(drawColor),
            NPC.rotation,
            origin,
            NPC.scale,
            fx,
            0f
        );

        // 4. Деликатный GlowDarks поверх тёмных полей шляпы и платья
        Effect? glowDarks = EffectDrawing.GlowDarksShader;
        if (glowDarks != null && !glowDarks.IsDisposed)
        {
            glowDarks.Parameters["uResolution"]?.SetValue(new Vector2(tex.Width, tex.Height));
            glowDarks.Parameters["uIntensity"]?.SetValue(0.24f);
            glowDarks.Parameters["uThreshold"]?.SetValue(0.36f);
            glowDarks.Parameters["uRadius"]?.SetValue(2.6f);
            glowDarks.Parameters["uDarkTint"]?.SetValue(new Color(175, 18, 46).ToVector3());

            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Additive,
                SamplerState.PointClamp,
                DepthStencilState.None,
                Main.Rasterizer,
                glowDarks,
                Main.GameViewMatrix.TransformationMatrix
            );

            spriteBatch.Draw(
                tex,
                drawPos,
                NPC.frame,
                Color.White * 0.38f,
                NPC.rotation,
                origin,
                NPC.scale,
                fx,
                0f
            );

            spriteBatch.End();
            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix
            );
        }

        // 5. Периодические небольшие разряды HD-молний, пробегающие вокруг ведьмы
        DrawAmbientWitchLightning(spriteBatch, drawPos + new Vector2(0f, -24f), time);

        return false;
    }

    private void DrawAmbientWitchLightning(SpriteBatch sb, Vector2 bodyCenterScreen, float time)
    {
        const float cyclePeriod = 1.85f;
        const float burstDuration = 0.34f;

        float shiftedTime = time + NPC.whoAmI * 0.73f;
        int cycleIndex = (int)MathF.Floor(shiftedTime / cyclePeriod);
        float cycleTime = shiftedTime - cycleIndex * cyclePeriod;

        if (cycleTime > burstDuration)
            return;

        float t = cycleTime / burstDuration;
        float envelope = MathF.Sin(t * MathHelper.Pi);
        if (envelope <= 0.03f)
            return;

        float baseAngle = (cycleIndex * 2.39996f) % MathHelper.TwoPi;
        float startAngle = baseAngle + t * 1.15f;
        float endAngle = startAngle + 1.05f;

        Vector2 startPos = bodyCenterScreen + new Vector2(MathF.Cos(startAngle) * 15f, MathF.Sin(startAngle) * 23f);
        Vector2 endPos = bodyCenterScreen + new Vector2(MathF.Cos(endAngle) * 15f, MathF.Sin(endAngle) * 23f);

        float tickSeed = MathF.Floor(time * 24f) * 3.17f + NPC.whoAmI;
        Color darkShadow = new(18, 2, 6);
        Color crimsonGlow = new(235, 24, 56);
        Color paleCore = new(255, 215, 225);

        EffectDrawing.DrawUltraHDLightning(
            sb: sb,
            startScreenPos: startPos,
            endScreenPos: endPos,
            seed: tickSeed,
            thicknessPx: 1.35f,
            maxDisplacementPx: 5.5f,
            opacity: 0.82f * envelope,
            darkShadowColor: darkShadow,
            primaryGlowColor: crimsonGlow,
            coreColor: paleCore,
            spawnBranches: false
        );

        if ((cycleIndex & 1) == 0)
        {
            float oppStart = baseAngle + MathHelper.Pi - t * 1.05f;
            float oppEnd = oppStart + 0.95f;
            Vector2 p1 = bodyCenterScreen + new Vector2(MathF.Cos(oppStart) * 14f, MathF.Sin(oppStart) * 21f);
            Vector2 p2 = bodyCenterScreen + new Vector2(MathF.Cos(oppEnd) * 14f, MathF.Sin(oppEnd) * 21f);

            EffectDrawing.DrawUltraHDLightning(
                sb: sb,
                startScreenPos: p1,
                endScreenPos: p2,
                seed: tickSeed + 19.4f,
                thicknessPx: 1.15f,
                maxDisplacementPx: 4.8f,
                opacity: 0.68f * envelope,
                darkShadowColor: darkShadow,
                primaryGlowColor: crimsonGlow,
                coreColor: paleCore,
                spawnBranches: false
            );
        }
    }

    public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.gamePaused || !Main.rand.NextBool(3))
            return;

        Vector2 motePos = NPC.Bottom + new Vector2(Main.rand.NextFloat(-15f, 15f), Main.rand.NextFloat(-38f, -4f));
        Dust d = Dust.NewDustPerfect(
            motePos,
            DustID.CrimsonTorch,
            new Vector2(Main.rand.NextFloat(-0.35f, 0.35f), Main.rand.NextFloat(-1.15f, -0.45f)),
            Alpha: 85,
            Scale: Main.rand.NextFloat(0.60f, 0.90f)
        );
        d.noGravity = true;
    }
}