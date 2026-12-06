using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace helluvia01.Content.Configs; // Укажи тот же namespace, что и в AffixClientConfig

public class AffixServerConfig : ModConfig
{
    // ServerSide: в мультиплеере настройки задаёт сервер/хост и синхронизирует их со всеми игроками
    public override ConfigScope Mode => ConfigScope.ServerSide;

    public static AffixServerConfig Instance => ModContent.GetInstance<AffixServerConfig>();

    [Header("SpawnRates")]

    [DefaultValue(20)]
    [Range(0, 100)]
    [Increment(1)]
    [Slider]
    public int AffixSpawnChancePercent { get; set; }

    [DefaultValue(25)]
    [Range(0, 100)]
    [Increment(5)]
    [Slider]
    public int SecondAffixChancePercent { get; set; }

    [DefaultValue(2.0f)]
    [Range(0f, 50f)]
    [Increment(0.5f)]
    [Slider]
    public float UltimateAffixChancePercent { get; set; }

    [Header("Restrictions")]

    [DefaultValue(false)]
    public bool AllowInPreHardmodeUltimate { get; set; }

    [DefaultValue(true)]
    public bool AnnounceUltimateSpawn { get; set; }
}