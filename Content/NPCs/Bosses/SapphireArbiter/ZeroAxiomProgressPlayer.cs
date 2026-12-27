#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

/// <summary>
/// Хранит персонажные флаги прогресса The Zero Axiom (включая секретный флаг из Акта 3 перехода в Фазу 2).
/// </summary>
public sealed class ZeroAxiomProgressPlayer : ModPlayer
{
    private const string SecretSaveKey = "ZeroAxiomPhase2Secret";

    /// <summary>Выставляется в true, когда игрок подбирает секретный процедурный артефакт в чёрной ветке лабиринта!</summary>
    public bool CollectedPhase2Secret { get; set; }

    public void MarkPhase2SecretCollected(Vector2 relicWorldPos)
    {
        CollectedPhase2Secret = true;

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.95f }, relicWorldPos);
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.85f }, relicWorldPos);
            CombatText.NewText(
                Player.Hitbox,
                new Color(228, 186, 255),
                "SECRET AXIOM FRAGMENT — REACH THE EXIT!",
                dramatic: true
            );
        }
    }

    public override void SaveData(TagCompound tag)
    {
        if (CollectedPhase2Secret)
            tag[SecretSaveKey] = true;
    }

    public override void LoadData(TagCompound tag)
    {
        CollectedPhase2Secret = tag.ContainsKey(SecretSaveKey) && tag.GetBool(SecretSaveKey);
    }
}
