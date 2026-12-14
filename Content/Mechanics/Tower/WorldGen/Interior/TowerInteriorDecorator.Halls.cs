#nullable enable
using System;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

// Границы включительные. Top и Floor — первый и последний ряды воздуха, Platform — ряд самих платформ.
internal readonly record struct InteriorBay(int Left, int Right, int Axis, int Top, int Floor, int Platform)
{
    // У пролётов чётной ширины край платформы бывает длиннее на один тайл.
    // По обеим сторонам проёма оканчиваем карниз и перила на равном расстоянии.
    internal bool HasBalconyAt(int x)
    {
        int mirror = 2 * Axis - x;
        if (mirror < Left || mirror > Right)
            return false;
        static bool IsPlatform(Tile tile) => tile.HasUnactuatedTile && tile.TileType == TileID.Platforms;
        return IsPlatform(Main.tile[x, Platform]) && IsPlatform(Main.tile[mirror, Platform]);
    }
}

public static partial class TowerInteriorDecorator
{
    internal static void DecorateGallery(TowerFloorLayoutData layout, TowerInteriorProfile preset,
        UnifiedRandom rng, string? overrideVfxId, InteriorBay[] domes, int corridorLeft, int corridorRight, int flatCeilingY)
    {
        PrepareInterior(layout, preset, rng);
        var decor = new HallDecor(layout, preset, rng);

        for (int i = 0; i < domes.Length; i++)
        {
            InteriorBay dome = domes[i];
            const int col = HalfBayStep;
            const int windowSpacing = ArchitecturalGridStep;
            TowerMasonryTransformer.ApplyBayRelief(dome with
            {
                Left = i == 0 ? corridorLeft : dome.Left,
                Right = i == domes.Length - 1 ? corridorRight : dome.Right
            }, preset, col);
            decor.Balcony(dome, col);

            // Триптих по осям витражей архетипа. Под вершиной свода окно выше и шире.
            decor.Place(dome, preset.CeilingChandeliers, 0, dome.Top, dome.Top + 5);
            decor.Window(dome, 0, dome.Top + 7, dome.Top + 15);
            decor.Window(dome, windowSpacing, dome.Platform - 15, dome.Platform - 4);
            HangDomeChains(layout, dome);
            decor.Place(dome, preset.WallLighting, col, dome.Platform - 11, dome.Platform - 6);
            decor.Place(dome, preset.FloorLighting, col, dome.Platform - 5, dome.Platform - 1);

            // Сдвигаем статуи с осей колонн, чтобы не терялся силуэт.
            if (preset.FrescoMuralDensity > 0.1f)
                decor.Place(dome, i == domes.Length / 2 ? preset.WallFrescoes : preset.WallReliefsAndSigils,
                    0, dome.Platform + 2, dome.Floor - 3, minWidth: 3);

            if (preset.FloorFurnitureDensity > 0.1f)
            {
                decor.Place(dome, preset.FloorStatues, col / 2, dome.Platform + 2, dome.Floor);
                decor.Place(dome, preset.FloorPropsAndVases, windowSpacing + col / 2, dome.Floor - 4, dome.Floor);
            }
            decor.Place(dome, preset.FloorLighting, windowSpacing, dome.Floor - 4, dome.Floor);
            decor.Accents(dome, windowSpacing);

            if (i + 1 == domes.Length)
                continue;

            // Низкие переходы разделяют высокие своды. Под светильником оставляем место для награды.
            int left = dome.Right + 1;
            int right = domes[i + 1].Left - 1;
            var bridge = new InteriorBay(left, right, (left + right + 1) / 2, flatCeilingY, dome.Floor, dome.Platform);
            TowerMasonryTransformer.ApplyBayRelief(bridge, preset, col, hasBalcony: false);
            decor.Place(bridge, preset.CeilingBanners, col, flatCeilingY, flatCeilingY + 5);
            decor.Place(bridge, preset.CeilingChandeliers, 0, flatCeilingY, flatCeilingY + 5);
            if (preset.FrescoMuralDensity > 0.1f)
                decor.Place(bridge, preset.WallReliefsAndSigils, 0, flatCeilingY + 7, dome.Floor - 9, minWidth: 3);
            decor.Place(bridge, preset.FloorLighting, col, dome.Floor - 5, dome.Floor);
            decor.Bridge(bridge);
        }

        SelectFloorVfx(layout, preset, rng, overrideVfxId);
    }

    internal static void DecorateTerraces(TowerFloorLayoutData layout, TowerInteriorProfile preset,
        UnifiedRandom rng, string? overrideVfxId, InteriorBay[] terraces, int stairWidth)
    {
        PrepareInterior(layout, preset, rng);
        var decor = new HallDecor(layout, preset, rng);

        for (int i = 0; i < terraces.Length; i++)
        {
            InteriorBay bay = terraces[i];
            if (i == 0)
                bay = bay with { Left = Math.Max(bay.Left, layout.EntryTile.X + 6) };
            if (i == terraces.Length - 1)
                bay = bay with { Right = Math.Min(bay.Right, layout.ExitGateTile.X - 9) };

            // Над ступенями есть место для декора. Сами ступени оставляем свободными.
            decor.Landing(bay, -1, angel: i % 2 == 0);
            decor.Landing(bay, 1, angel: i % 2 != 0);
            if (i > 0)
                bay = bay with { Left = bay.Left + stairWidth };

            // Сужаем последний ансамбль перед шахтой, сохраняя ось разрыва платформы.
            int half = Math.Min(bay.Axis - bay.Left, bay.Right - bay.Axis);
            int wing = Math.Min(ArchitecturalGridStep, half - 3);
            int col = (wing + 1) / 2;
            bool frescoBay = i % 2 == 0;
            TowerMasonryTransformer.ApplyBayRelief(terraces[i], preset, col);
            decor.Balcony(terraces[i], col);

            // Чередуем люстру над фреской и два знамени по сторонам центрального окна.
            decor.Window(bay, wing, bay.Top + 1, bay.Platform - 4);
            if (frescoBay)
            {
                decor.Place(bay, preset.CeilingChandeliers, 0, bay.Top, bay.Top + 5);
                if (preset.FrescoMuralDensity > 0.1f)
                    decor.Place(bay, preset.WallFrescoes, 0, bay.Top + 6, bay.Platform - 2);
            }
            else
            {
                decor.Place(bay, preset.CeilingBanners, col, bay.Top, bay.Top + 5);
                decor.Window(bay, 0, bay.Top + 3, bay.Platform - 4);
            }

            decor.Place(bay, preset.WallLighting, col, bay.Top + 6, bay.Platform - 6);
            decor.Place(bay, preset.FloorLighting, col, bay.Platform - 5, bay.Platform - 1);

            // Скульптуры то обрамляют центр, то расходятся к краям пролёта.
            // Свободная середина нужна для сундука, алтаря и прохода между платформами.
            int statue = frescoBay ? col + 4 : wing;
            int lamp = frescoBay ? wing : col;
            if (preset.FloorFurnitureDensity > 0.1f)
                decor.Place(bay, preset.FloorStatues, statue, bay.Platform + 2, bay.Floor);
            decor.Place(bay, preset.FloorLighting, lamp, bay.Floor - 4, bay.Floor);
            if (preset.FrescoMuralDensity > 0.1f)
                decor.Place(bay, preset.WallReliefsAndSigils, lamp, bay.Platform + 1, bay.Floor - 5, minWidth: 3);
            decor.Accents(bay, wing);
        }

        SelectFloorVfx(layout, preset, rng, overrideVfxId);
    }
}
