using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Items.GothicDecor
{
    // Reuse the existing GothicDecor placement and crafting system.
    // Every Crimson tile is decorative, including railings, columns and arches.
    public abstract class CrimsonDecorTile : GothicDecorTile
    {
        public override void SetStaticDefaults()
        {
            base.SetStaticDefaults();
            Main.tileSolid[Type] = false;
            Main.tileSolidTop[Type] = false;
            Main.tileBlockLight[Type] = false;
        }
    }

    public sealed class CrimsonDecorCandelabrumThreeTile : CrimsonDecorTile
    {
        protected override int Columns => 2;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
        protected override Vector3 LightColor => new Vector3(0.72f, 0.28f, 0.13f);
        protected override int LightRow => 0;
    }
    public sealed class CrimsonDecorCandelabrumThreeItem : GothicDecorItem<CrimsonDecorCandelabrumThreeTile> { }

    public sealed class CrimsonDecorCandelabrumFiveTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
        protected override Vector3 LightColor => new Vector3(0.83f, 0.31f, 0.15f);
        protected override int LightRow => 0;
    }
    public sealed class CrimsonDecorCandelabrumFiveItem : GothicDecorItem<CrimsonDecorCandelabrumFiveTile> { }

    public sealed class CrimsonDecorSconceLeftTile : CrimsonDecorTile
    {
        protected override int Columns => 2;
        protected override int Rows => 3;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
        protected override Vector3 LightColor => new Vector3(0.65f, 0.25f, 0.12f);
        protected override int LightRow => 0;
    }
    public sealed class CrimsonDecorSconceLeftItem : GothicDecorItem<CrimsonDecorSconceLeftTile> { }

    public sealed class CrimsonDecorSconceRightTile : CrimsonDecorTile
    {
        protected override int Columns => 2;
        protected override int Rows => 3;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
        protected override Vector3 LightColor => new Vector3(0.65f, 0.25f, 0.12f);
        protected override int LightRow => 0;
    }
    public sealed class CrimsonDecorSconceRightItem : GothicDecorItem<CrimsonDecorSconceRightTile> { }

    public sealed class CrimsonDecorChandelierTile : CrimsonDecorTile
    {
        protected override int Columns => 4;
        protected override int Rows => 5;
        protected override GothicAnchor Mount => GothicAnchor.Ceiling;
        protected override Vector3 LightColor => new Vector3(0.9f, 0.34f, 0.16f);
        protected override int LightRow => 2;
    }
    public sealed class CrimsonDecorChandelierItem : GothicDecorItem<CrimsonDecorChandelierTile> { }

    public sealed class CrimsonDecorColumnSlenderTile : CrimsonDecorTile
    {
        protected override int Columns => 2;
        protected override int Rows => 6;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorColumnSlenderItem : GothicDecorItem<CrimsonDecorColumnSlenderTile> { }

    public sealed class CrimsonDecorColumnOrnateTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 6;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorColumnOrnateItem : GothicDecorItem<CrimsonDecorColumnOrnateTile> { }

    public sealed class CrimsonDecorArchTile : CrimsonDecorTile
    {
        protected override int Columns => 5;
        protected override int Rows => 6;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorArchItem : GothicDecorItem<CrimsonDecorArchTile> { }

    public sealed class CrimsonDecorLancetWindowTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 6;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
        protected override Vector3 LightColor => new Vector3(0.27f, 0.025f, 0.035f);
        protected override int LightRow => 3;
    }
    public sealed class CrimsonDecorLancetWindowItem : GothicDecorItem<CrimsonDecorLancetWindowTile> { }

    public sealed class CrimsonDecorRoseWindowTile : CrimsonDecorTile
    {
        protected override int Columns => 4;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
        protected override Vector3 LightColor => new Vector3(0.29f, 0.025f, 0.045f);
        protected override int LightRow => 1;
    }
    public sealed class CrimsonDecorRoseWindowItem : GothicDecorItem<CrimsonDecorRoseWindowTile> { }

    public sealed class CrimsonDecorBannerSigilTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Ceiling;
    }
    public sealed class CrimsonDecorBannerSigilItem : GothicDecorItem<CrimsonDecorBannerSigilTile> { }

    public sealed class CrimsonDecorBannerEclipseTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Ceiling;
    }
    public sealed class CrimsonDecorBannerEclipseItem : GothicDecorItem<CrimsonDecorBannerEclipseTile> { }

    public sealed class CrimsonDecorFrescoAngelTile : CrimsonDecorTile
    {
        protected override int Columns => 4;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
    }
    public sealed class CrimsonDecorFrescoAngelItem : GothicDecorItem<CrimsonDecorFrescoAngelTile> { }

    public sealed class CrimsonDecorFrescoSerpentTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
    }
    public sealed class CrimsonDecorFrescoSerpentItem : GothicDecorItem<CrimsonDecorFrescoSerpentTile> { }

    public sealed class CrimsonDecorGargoyleTile : CrimsonDecorTile
    {
        protected override int Columns => 4;
        protected override int Rows => 5;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorGargoyleItem : GothicDecorItem<CrimsonDecorGargoyleTile> { }

    public sealed class CrimsonDecorAltarTile : CrimsonDecorTile
    {
        protected override int Columns => 5;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
        protected override Vector3 LightColor => new Vector3(0.76f, 0.23f, 0.1f);
        protected override int LightRow => 0;
    }
    public sealed class CrimsonDecorAltarItem : GothicDecorItem<CrimsonDecorAltarTile> { }

    public sealed class CrimsonDecorLecternTile : CrimsonDecorTile
    {
        protected override int Columns => 2;
        protected override int Rows => 3;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorLecternItem : GothicDecorItem<CrimsonDecorLecternTile> { }

    public sealed class CrimsonDecorThroneTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 4;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorThroneItem : GothicDecorItem<CrimsonDecorThroneTile> { }

    public sealed class CrimsonDecorBalustradeTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 2;
        protected override GothicAnchor Mount => GothicAnchor.Floor;
    }
    public sealed class CrimsonDecorBalustradeItem : GothicDecorItem<CrimsonDecorBalustradeTile> { }

    public sealed class CrimsonDecorSealTile : CrimsonDecorTile
    {
        protected override int Columns => 3;
        protected override int Rows => 3;
        protected override GothicAnchor Mount => GothicAnchor.Wall;
    }
    public sealed class CrimsonDecorSealItem : GothicDecorItem<CrimsonDecorSealTile> { }

}
