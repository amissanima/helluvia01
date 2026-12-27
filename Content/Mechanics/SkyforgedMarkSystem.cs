#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Хранит родительского NPC у вражеских снарядов, чтобы точно сбивать метки SkyforgedRapier,
/// если игрок получил урон именно от этого моба или его снаряда.
/// </summary>
public sealed class SkyforgedSourceTrackingProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    public int SourceNpcWhoAmI = -1;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!projectile.hostile)
            return;

        if (source is EntitySource_Parent { Entity: NPC npc } && npc.active)
        {
            SourceNpcWhoAmI = npc.realLife >= 0 ? npc.realLife : npc.whoAmI;
        }
        else if (source is EntitySource_Parent { Entity: Projectile parentProj } && parentProj.active
            && parentProj.TryGetGlobalProjectile(out SkyforgedSourceTrackingProjectile parentTrack))
        {
            SourceNpcWhoAmI = parentTrack.SourceNpcWhoAmI;
        }
    }
}

/// <summary>
/// Состояние меток SkyforgedRapier на каждом NPC:
/// - До 100 стаков (+1 плоского урона рапирой за каждую метку);
/// - Сбрасываются, если игрок не бьёт этого врага 2.5 сек (150 тиков);
/// - Сбрасываются, если этот враг (или его снаряд) наносит урон игроку.
/// </summary>
public sealed class SkyforgedMarkGlobalNPC : GlobalNPC
{
    public const int MaxMarks = 100;
    public const int MarkDecayTicks = 150; // Ровно 2.5 секунды (2.5 * 60)

    private static readonly Color SkyDark = new(16, 32, 56);
    private static readonly Color SkyCyan = new(76, 226, 255);
    private static readonly Color SkyGold = new(255, 214, 102);
    private static readonly Color SkyWhite = new(245, 253, 255);

    public override bool InstancePerEntity => true;

    public int Marks { get; private set; }
    public int RemainingTicks { get; private set; }
    public int OwnerPlayerIdx { get; private set; } = -1;

    public static int GetEffectiveMarks(NPC npc, int playerWhoAmI)
    {
        NPC root = ResolveRootNpc(npc);
        if (!root.active || !root.TryGetGlobalNPC(out SkyforgedMarkGlobalNPC g))
            return 0;

        return g.OwnerPlayerIdx == playerWhoAmI ? g.Marks : 0;
    }

    public static int AddMarks(NPC npc, int playerWhoAmI, int amount)
    {
        if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
            return 0;

        NPC root = ResolveRootNpc(npc);
        if (!root.TryGetGlobalNPC(out SkyforgedMarkGlobalNPC g))
            return 0;

        if (g.OwnerPlayerIdx != playerWhoAmI)
        {
            g.OwnerPlayerIdx = playerWhoAmI;
            g.Marks = 0;
        }

        g.Marks = Math.Clamp(g.Marks + Math.Max(1, amount), 0, MaxMarks);
        g.RemainingTicks = MarkDecayTicks;
        return g.Marks;
    }

    public static void ClearMarksOnNpc(NPC npc, int playerWhoAmI, bool playFeedback = true)
    {
        if (!npc.active)
            return;

        NPC root = ResolveRootNpc(npc);
        if (!root.TryGetGlobalNPC(out SkyforgedMarkGlobalNPC g))
            return;

        if (g.Marks <= 0 || g.OwnerPlayerIdx != playerWhoAmI)
            return;

        g.Marks = 0;
        g.RemainingTicks = 0;
        g.OwnerPlayerIdx = -1;

        if (playFeedback && !Main.dedServ && playerWhoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = 0.25f, Volume = 0.55f }, root.Center);
            CombatText.NewText(root.Hitbox, new Color(255, 138, 152), "MARKS BROKEN", dramatic: false);
        }
    }

    private static NPC ResolveRootNpc(NPC npc)
    {
        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[npc.realLife];
            if (head.active)
                return head;
        }
        return npc;
    }

    public override void PostAI(NPC npc)
    {
        if (Marks <= 0)
            return;

        RemainingTicks--;
        if (RemainingTicks <= 0)
        {
            Marks = 0;
            RemainingTicks = 0;
            OwnerPlayerIdx = -1;
            return;
        }

        if (!Main.dedServ && Marks >= 35 && Main.GameUpdateCount % (Marks >= 75 ? 4 : 7) == 0)
        {
            Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            ParticleSystem.Spawn(
                Marks >= 75 && Main.rand.NextBool(2) ? EffectDrawing.SkyforgedGoldSparkParticle : EffectDrawing.SkyforgedWindNeedleParticle,
                pos,
                new Vector2(Main.rand.NextFloat(-1.5f, 1.5f), Main.rand.NextFloat(-3.2f, -1.0f)),
                scaleMult: Main.rand.NextFloat(0.50f, 0.90f),
                lifetimeOverride: 12
            );
        }
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.dedServ || Marks <= 0 || OwnerPlayerIdx != Main.myPlayer)
            return;

        float ratio = Marks / (float)MaxMarks;
        float timer01 = Math.Clamp(RemainingTicks / (float)MarkDecayTicks, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        // Тонкий циано-золотой счётчик меток + 2.5с полоска удержания над целью
        string label = $"×{Marks}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 textSize = font.MeasureString(label);
        Vector2 badgePos = npc.Top - screenPos + new Vector2(0f, -24f);
        float scale = Marks >= MaxMarks ? 0.92f : 0.78f;
        Vector2 origin = textSize * 0.5f;

        Color textCol = Color.Lerp(SkyCyan, SkyGold, ratio);
        if (Marks >= MaxMarks)
            textCol = Color.Lerp(SkyGold, SkyWhite, 0.5f + 0.5f * MathF.Sin(time * 12f));

        Color outline = new(10, 20, 36, 230);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(-1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, -1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, 1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos, textCol, 0f, origin, scale, SpriteEffects.None, 0f);

        // Тонкая 2.5-секундная полоска таймера под числом
        Texture2D ribbon = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        const float barW = 34f;
        Vector2 barLeft = badgePos + new Vector2(-barW * 0.5f, 11f);
        spriteBatch.Draw(ribbon, barLeft - new Vector2(1f, 0f), null, EffectDrawing.Surface(SkyDark, 0.85f),
            0f, ribOrig, new Vector2((barW + 2f) / ribbon.Width, 4.4f / ribbon.Height), SpriteEffects.None, 0f);
        spriteBatch.Draw(ribbon, barLeft, null, EffectDrawing.Emission(textCol, 0.95f),
            0f, ribOrig, new Vector2((barW * timer01) / ribbon.Width, 2.2f / ribbon.Height), SpriteEffects.None, 0f);
    }
}

/// <summary>
/// При получении урона игроком от помеченного моба (или его снаряда) — сбивает метки на этом мобе!
/// </summary>
public sealed class SkyforgedMarkPlayer : ModPlayer
{
    public override void OnHurt(Player.HurtInfo info)
    {
        if (info.DamageSource.TryGetCausingEntity(out Entity? cause))
        {
            if (cause is NPC attackerNpc && attackerNpc.active)
            {
                SkyforgedMarkGlobalNPC.ClearMarksOnNpc(attackerNpc, Player.whoAmI, playFeedback: true);
                return;
            }

            if (cause is Projectile hostileProj && hostileProj.active)
            {
                if (hostileProj.TryGetGlobalProjectile(out SkyforgedSourceTrackingProjectile track)
                    && track.SourceNpcWhoAmI >= 0 && track.SourceNpcWhoAmI < Main.maxNPCs)
                {
                    NPC parent = Main.npc[track.SourceNpcWhoAmI];
                    if (parent.active)
                    {
                        SkyforgedMarkGlobalNPC.ClearMarksOnNpc(parent, Player.whoAmI, playFeedback: true);
                        return;
                    }
                }

                // Фоллбек, если сторонний модовый снаряд заспавнен без EntitySource_Parent:
                // сбиваем метки на ближайшем помеченном боссе/враге в пределах экрана
                int nearestMarked = -1;
                float bestDistSq = 1200f * 1200f;
                for (int i = 0; i < Main.maxNPCs; i++)
                {
                    NPC n = Main.npc[i];
                    if (!n.active || SkyforgedMarkGlobalNPC.GetEffectiveMarks(n, Player.whoAmI) <= 0)
                        continue;

                    float dSq = Vector2.DistanceSquared(hostileProj.Center, n.Center);
                    if (n.boss)
                        dSq *= 0.25f; // Приоритет активному боссу
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        nearestMarked = i;
                    }
                }

                if (nearestMarked >= 0)
                    SkyforgedMarkGlobalNPC.ClearMarksOnNpc(Main.npc[nearestMarked], Player.whoAmI, playFeedback: true);
            }
        }
    }
}
