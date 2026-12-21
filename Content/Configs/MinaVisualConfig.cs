using System.ComponentModel;
using Terraria.ModLoader.Config;

namespace helluvia01.Content.Configs;

public sealed class MinaVisualConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;

    [DefaultValue(false)]
    public bool ReduceFlashes { get; set; }
}