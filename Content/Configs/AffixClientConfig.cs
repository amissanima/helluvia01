using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace helluvia01.Content.Configs; // Замени на свой namespace

public enum AffixDisplayMode
{
    IconsAndText,       // Иконки + текст сверху
    IconsOnly,          // Только иконки
    TextOnly,           // Только текст
    IconsAlwaysTextHover,// Иконки всегда, текст при наведении/уроне
    Disabled            // Отключить индикаторы над головой (оставить только префиксы в имени)
}

public class AffixClientConfig : ModConfig
{
    // ClientSide означает, что каждый игрок на сервере настраивает интерфейс локально под себя
    public override ConfigScope Mode => ConfigScope.ClientSide;

    // Удобный статический доступ к текущим настройкам из любого места кода
    public static AffixClientConfig Instance => ModContent.GetInstance<AffixClientConfig>();

    [Header("Visuals")]

    [DefaultValue(AffixDisplayMode.IconsAlwaysTextHover)]
    public AffixDisplayMode DisplayMode { get; set; }

    [DefaultValue(0.8f)]
    [Range(0.1f, 1.5f)]
    [Increment(0.05f)]
    [Slider]
    public float IconScale { get; set; }

    [DefaultValue(0.75f)]
    [Range(0.1f, 1.3f)]
    [Increment(0.05f)]
    [Slider]
    public float TextScale { get; set; }

    [DefaultValue(4)]
    [Range(-10, 40)]
    [Increment(2)]
    [Slider]
    public int VerticalOffset { get; set; }

    [DefaultValue(false)]
    public bool DrawIconBackground { get; set; }

    [DefaultValue(true)]
    public bool ShowPrefixesInHoverName { get; set; }
}