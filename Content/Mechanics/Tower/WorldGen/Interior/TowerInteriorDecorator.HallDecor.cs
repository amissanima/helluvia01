#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items.GothicDecor;
using helluvia01.Content.Mechanics.Tower.Archetypes;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Profiles;

public static partial class TowerInteriorDecorator
{
    private sealed class HallDecor
    {
        private readonly TowerFloorLayoutData _layout;
        private readonly TowerInteriorProfile _preset;
        private readonly UnifiedRandom _rng;
        private readonly BalancedDecorSelector _selector = new();
        private readonly Dictionary<GothicDecorEntry[], GothicDecorEntry[]> _pools = new();

        internal HallDecor(TowerFloorLayoutData layout, TowerInteriorProfile preset, UnifiedRandom rng)
        {
            _layout = layout;
            _preset = preset;
            _rng = rng;
        }

        // Размеры в каталоге включают запас. Для зеркальной пары и нарезки фоновых
        // текстур нужны реальные размеры спрайта и точка крепления из GothicDecorTile.
        private GothicDecorEntry[] Measure(GothicDecorEntry[] pool)
        {
            if (_pools.TryGetValue(pool, out var cached))
                return cached;

            var measured = new List<GothicDecorEntry>(pool.Length);
            foreach (var entry in pool)
            {
                var data = TileObjectData.GetTileData(entry.TileType, 0);
                if (data == null || data.Origin.X != (data.Width - 1) / 2)
                    continue;

                int originY = entry.Anchor switch
                {
                    GothicAnchor.Floor => data.Height - 1,
                    GothicAnchor.Ceiling => 0,
                    _ => (data.Height - 1) / 2
                };
                if (data.Origin.Y == originY)
                    measured.Add(entry with { Columns = data.Width, Rows = data.Height });
            }
            return _pools[pool] = measured.ToArray();
        }

        private static GothicDecorEntry[] Single<T>(GothicAnchor anchor) where T : CrimsonDecorTile
        {
            int type = ModContent.TileType<T>();
            var data = TileObjectData.GetTileData(type, 0);
            return new[] { new GothicDecorEntry(type, data.Width, data.Height, anchor) };
        }

        private readonly GothicDecorEntry[] _rose = Single<TowerRoseWindowTile>(GothicAnchor.Wall);
        private readonly GothicDecorEntry[] _lancet = Single<TowerLancetWindowTile>(GothicAnchor.Wall);
        private readonly GothicDecorEntry[] _arch = Single<CrimsonDecorArchTile>(GothicAnchor.Floor);
        private readonly GothicDecorEntry[] _gargoyle = Single<CrimsonDecorGargoyleTile>(GothicAnchor.Floor);
        private readonly GothicDecorEntry[] _banner = Single<CrimsonDecorBannerEclipseTile>(GothicAnchor.Ceiling);
        private readonly GothicDecorEntry[] _angel = Single<CrimsonDecorFrescoAngelTile>(GothicAnchor.Wall);
        private readonly GothicDecorEntry[] _serpent = Single<CrimsonDecorFrescoSerpentTile>(GothicAnchor.Wall);

        internal void Window(InteriorBay bay, int offset, int top, int bottom)
        {
            if (_preset.StainedGlassDensity > 0.1f)
                Place(bay, offset == 0 ? _rose : _lancet, offset, top, bottom, window: true);
        }

        internal void Bridge(InteriorBay bridge)
        {
            if (_preset.FloorFurnitureDensity > 0.1f)
                Place(bridge, _arch, HalfBayStep / 2, bridge.Floor - 6, bridge.Floor);
            if (_preset.FrescoMuralDensity > 0.1f)
                Place(bridge, _angel, HalfBayStep, bridge.Top + 8, bridge.Top + 12);
        }

        // Верхняя часть лестницы свободна для настенных панно и подвесов.
        // Напольная мебель ставится только на ровную часть площадки.
        internal void Landing(InteriorBay bay, int side, bool angel)
        {
            int columnX = bay.Axis + side * (3 * HalfBayStep);
            int x = columnX + side * (HalfBayStep / 2);
            int bannerX = columnX + side * HalfBayStep;
            if (Math.Min(columnX, bannerX) - 1 < bay.Left || Math.Max(columnX, bannerX) + 1 > bay.Right)
                return;

            var landing = bay with { Axis = x };
            if (_preset.NonSolidColumnDensity > 0.1f)
            {
                _layout.BackgroundColumns.Add(new BackgroundColumnSpec(columnX, bay.Top, bay.Floor,
                    ModContent.TileType<CrimsonDecorColumnOrnateTile>(), 3, 6));
            }
            Place(landing with { Axis = bannerX }, _banner, 0, bay.Top, bay.Top + 4);
            // Оставляем по две клетки до центра знамени и подвешиваем цепь к колонне.
            int end = bannerX - side * 2;
            HangChain(_layout, Math.Min(columnX, end), Math.Max(columnX, end), bay.Top);
            if (_preset.FrescoMuralDensity > 0.1f)
                Place(landing, angel ? _angel : _serpent, 0, bay.Platform + 1, bay.Floor - 6);
            if (_preset.FloorFurnitureDensity > 0.1f)
            {
                Place(landing, _arch, 0, bay.Platform - 7, bay.Platform - 1);
                if (side > 0)
                    Place(landing, _gargoyle, 0, bay.Floor - 5, bay.Floor);
            }
        }

        // offset = 0 задаёт одиночный акцент. Для пары тип и габариты выбираются один раз.
        internal void Place(InteriorBay bay, GothicDecorEntry[] pool, int offset, int top, int bottom,
            int minWidth = 1, bool window = false)
        {
            if (offset < 0 || top < bay.Top || bottom > bay.Floor || top > bottom)
                return;

            int right = bay.Axis + offset;
            int left = bay.Axis - offset;

            bool Fits(GothicDecorEntry e, int x) =>
                CanPlaceEntryAt(e, x, bay.Left, bay.Right, top, bottom, centerWallVertically: window);

            var chosen = _selector.PickBalanced(Measure(pool), _rng, e =>
                e.Columns >= minWidth &&
                (e.Anchor != GothicAnchor.Ceiling || _preset.ChandelierDensity > 0.1f) &&
                Fits(e, right) && (offset == 0 || (e.Columns < 2 * offset && Fits(e, left))));
            if (chosen == null)
                return;

            void Put(int x)
            {
                if (!TryPlaceSingleEntryAt(chosen, x, bay.Left, bay.Right, top, bottom, _layout, window))
                    return;

                _selector.RecordSpawn(chosen.TileType);
            }

            Put(right);
            if (offset > 0)
                Put(left);
        }

        internal void Balcony(InteriorBay bay, int columnOffset)
        {
            if (_preset.NonSolidColumnDensity > 0.1f)
            {
                var column = _selector.PickBalanced(Measure(_preset.ColumnsOnly), _rng, e => e.Columns == 3);
                if (column != null)
                {
                    foreach (int x in new[] { bay.Axis - columnOffset, bay.Axis + columnOffset })
                    {
                        int top = bay.Floor;
                        while (top > bay.Top && !IsSolidStoneTile(x, top - 1))
                            top--;
                        _layout.BackgroundColumns.Add(new BackgroundColumnSpec(
                            x, top, bay.Floor, column.TileType, column.Columns, column.Rows));
                        _selector.RecordSpawn(column.TileType);
                    }
                }
            }

            // Обрамляем уже построенные платформы. Ни одна секция перил не пересекает проём.
            var rail = _selector.PickBalanced(Measure(_preset.ArchesAndBalustrades), _rng,
                e => e.Anchor == GothicAnchor.Floor && e.Rows == 2 && e.Columns >= 3);
            if (rail == null)
                return;

            int start = -1;
            for (int x = bay.Left; x <= bay.Right + 1; x++)
            {
                if (x <= bay.Right && bay.HasBalconyAt(x))
                {
                    if (start < 0)
                        start = x;
                    continue;
                }

                if (start >= 0 && x - start >= rail.Columns)
                {
                    _layout.BackgroundBalustrades.Add(new BackgroundBalustradeSpec(
                        start, x - 1, bay.Platform - rail.Rows, bay.Platform - 1,
                        rail.TileType, rail.Columns, rail.Rows));
                    _selector.RecordSpawn(rail.TileType);
                }
                start = -1;
            }
        }

        internal void Accents(InteriorBay bay, int wing)
        {
            _layout.VfxCrystalAnchors.Add(new Point(bay.Axis, bay.Platform - 3));
            _layout.VfxPentagramAnchors.Add(new Point(bay.Axis, bay.Floor - 5));
            _layout.VfxRiftAnchors.Add(new Point(bay.Axis - wing, bay.Platform + 3));
            _layout.VfxRiftAnchors.Add(new Point(bay.Axis + wing, bay.Platform + 3));
        }
    }
}
