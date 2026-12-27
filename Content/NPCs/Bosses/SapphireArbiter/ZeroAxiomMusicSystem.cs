#nullable enable
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.NPCs.Bosses.SapphireArbiter;

/// <summary>
/// Подключает трек Geometry Dash-хореографии для The Zero Axiom, как только файл
/// Content/Sounds/Music/ZeroAxiomTheme.ogg (или .mp3) лежит в проекте.
/// Если аудиофайл ещё не положен, тихо и безопасно не ломает сборку и игру.
/// </summary>
public sealed class ZeroAxiomMusicSceneEffect : ModSceneEffect
{
    private const string TrackPath = "Content/Sounds/Music/ZeroAxiomTheme";
    private int _resolvedSlot = -1;
    private bool _checkedSlot;

    public override SceneEffectPriority Priority => SceneEffectPriority.BossHigh;

    public override int Music
    {
        get
        {
            if (!_checkedSlot)
            {
                _checkedSlot = true;
                try
                {
                    if (Mod.FileExists(TrackPath + ".ogg") || Mod.FileExists(TrackPath + ".mp3") || Mod.FileExists(TrackPath + ".wav"))
                        _resolvedSlot = MusicLoader.GetMusicSlot(Mod, TrackPath);
                }
                catch
                {
                    _resolvedSlot = -1;
                }
            }
            return _resolvedSlot;
        }
    }

    public override bool IsSceneEffectActive(Player player) =>
        Music >= 0 && NPC.AnyNPCs(ModContent.NPCType<SapphireArbiterBoss>());
}
