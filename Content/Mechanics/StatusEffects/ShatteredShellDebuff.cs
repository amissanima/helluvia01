#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

public sealed class ShatteredShellDebuff : ModBuff
{
    // Используем ванильную иконку как временный плейсхолдер, если нет своей текстуры 32x32
    public override string Texture => $"Terraria/Images/Buff_{BuffID.BrokenArmor}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.pvpBuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}

public sealed class ShatteredShellNpc : GlobalNPC
{
    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (npc.HasBuff<ShatteredShellDebuff>())
        {
            modifiers.Defense.Flat -= VectorOfPerditionProfile.Default.Dash.ShatteredShellDefensePenalty;
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (!npc.HasBuff<ShatteredShellDebuff>()) return;

        drawColor = Color.Lerp(drawColor, new Color(255, 110, 70), 0.35f);
        if (Main.rand.NextBool(3))
        {
            int d = Dust.NewDust(npc.position, npc.width, npc.height, DustID.Torch, 0f, -1.8f, 90, default, 1.25f);
            Main.dust[d].noGravity = true;
        }
    }
}