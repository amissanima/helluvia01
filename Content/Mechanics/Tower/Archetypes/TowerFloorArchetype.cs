#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics.Tower.Profiles;
using helluvia01.Content.Mechanics.Tower.Runtime;
using helluvia01.Content.Particles;
using helluvia01.Content.Tiles.Tower;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Tower.Archetypes;
public readonly record struct BackgroundColumnSpec(
    int CenterX,
    int TopTileY,
    int BottomTileY,
    int TileType,
    int Columns,
    int Rows);

public readonly record struct BackgroundBalustradeSpec(
    int LeftTileX,
    int RightTileX,
    int TopTileY,
    int BottomTileY,
    int TileType,
    int Columns,
    int Rows);

public sealed class TowerFloorLayoutData
{
    public readonly List<EffectDrawing.OccultGlyphAnchor> SolidMarginGlyphs = new();
    public readonly List<BackgroundColumnSpec> BackgroundColumns = new();
    public readonly List<BackgroundBalustradeSpec> BackgroundBalustrades = new();
    public readonly List<Point> WindowGlowPoints = new();
    public readonly List<(Point StartTile, Point EndTile, float SagPx)> VfxChainAnchors = new();
    public bool HasCustomHub { get; set; }
    public bool IsVerticalGateSeal { get; set; }
    public Rectangle CustomHubBounds { get; set; }
    public Point HubEvacuatePortalTile { get; set; }
    public Point HubAscendPortalTile { get; set; }
    public string ActiveVfxPresetId { get; set; } = string.Empty;
    public List<Point> VfxCrystalAnchors { get; } = new();
    public List<Point> VfxPentagramAnchors { get; } = new();
    public List<Point> VfxRiftAnchors { get; } = new();
    public int FloorIndex { get; set; }
    public Rectangle TileBounds { get; set; }
    public int WalkableFloorY { get; set; }
    public int MinSpawnTileY { get; set; }
    public int MaxSpawnTileY { get; set; }
    public Point EntryTile { get; set; }
    public Point ExitGateTile { get; set; }
    public Point HubSpawnTile { get; set; }
    public Point? SanctumAltarTile { get; set; }
    public List<Point> ChestTiles { get; } = new();
    public List<Point> SpawnAnchors { get; } = new();
    public List<Point> HazardObelisks { get; } = new();
    public List<Point> StainedGlassHighlights { get; } = new();
}

public abstract class TowerFloorArchetype : ILoadable
{
    public const int FloorBottomOffset = 5;
    public const int MinSpawnClearanceAboveFloor = 9;

    public string Id { get; private set; } = string.Empty;
    public Mod Mod { get; private set; } = null!;

    protected virtual string CustomId => GetType().Name.Replace("Archetype", string.Empty, StringComparison.Ordinal);

    public void Load(Mod mod)
    {
        Mod = mod;
        Id = CustomId;
        TowerArchetypeRegistry.Register(this);
    }

    public virtual void Unload() => TowerArchetypeRegistry.Unregister(this);

    public abstract void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng);
    public virtual void OnFloorEntered(TowerFloorLayoutData layout, TowerFloorProfile profile) { }
    public virtual void UpdateFloor(TowerFloorLayoutData layout, TowerFloorProfile profile, int elapsedFloorTicks) { }

    public virtual void DrawFloorOverlay(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile)
    {
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        DrawFloorChainsAndAtmosphere(sb, layout, interior, Main.GameViewMatrix.TransformationMatrix);

        Vector2 gateWorld = layout.ExitGateTile.ToWorldCoordinates();
        if (Vector2.DistanceSquared(gateWorld, Main.LocalPlayer.Center) <= 2200f * 2200f)
        {
            float time = Main.GlobalTimeWrappedHourly;
            bool cleared = TowerRunSystem.IsFloorCleared;

            EffectDrawing.DrawDemonicHexSeal(
                sb,
                gateWorld - Main.screenPosition,
                radiusPx: cleared ? 54f : 44f,
                rotation: time * (cleared ? 1.1f : 0.55f),
                intensity: cleared ? 0.92f : 0.72f,
                primaryColor: cleared ? new Color(115, 235, 255) : new Color(235, 28, 58),
                accentColor: new Color(255, 200, 80),
                blackOuterRing: false,
                includePentagram: true,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );
        }
    }
    protected static void DrawFloorChainsAndAtmosphere(
        SpriteBatch sb,
        TowerFloorLayoutData layout,
        TowerInteriorProfile interior,
        Matrix transformMatrix)
    {
        if (Main.dedServ)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 playerCenter = Main.LocalPlayer.Center;

        // 1. Мелкозвенные цепи, протянутые сквозь ярусы платформ с креплением в твёрдый камень
        if (layout.VfxChainAnchors.Count > 0)
        {
            Texture2D linkTex = ModContent.Request<Texture2D>(EffectDrawing.ChainLinkSpritePath).Value;
            for (int i = 0; i < layout.VfxChainAnchors.Count; i++)
            {
                var (startTile, endTile, sagPx) = layout.VfxChainAnchors[i];
                Vector2 startWorld = GetAnchoredStoneFaceWorld(startTile);
                Vector2 endWorld = GetAnchoredStoneFaceWorld(endTile);

                Vector2 ab = endWorld - startWorld;
                float lenSq = ab.LengthSquared();
                float proj = lenSq > 0.001f
                    ? Math.Clamp(Vector2.Dot(playerCenter - startWorld, ab) / lenSq, 0f, 1f)
                    : 0f;
                Vector2 closestWorld = startWorld + ab * proj;

                if (Vector2.DistanceSquared(closestWorld, playerCenter) > 1600f * 1600f)
                    continue;

                EffectDrawing.DrawChainTether(
                    sb,
                    linkTex,
                    startWorld - Main.screenPosition,
                    endWorld - Main.screenPosition,
                    time + i * 0.7f,
                    sagPx: sagPx,
                    scale: 0.22f,
                    overlapRatio: 0.28f,
                    tintColor: new Color(175, 155, 165),
                    crimsonGlowColor: new Color(225, 24, 54),
                    opacity: 0.94f,
                    maxLinks: 650,
                    sway: true
                );
            }
        }
        // 1.5. Редкие оккультные глифы в неигровых каменных массивах по краям этажа
        if (layout.SolidMarginGlyphs.Count > 0)
        {
            EffectDrawing.DrawOccultGlyphField(
                sb,
                layout.SolidMarginGlyphs,
                playerCenter,
                primaryColor: new Color(225, 24, 54),
                secondaryColor: new Color(125, 10, 32),
                intensity: 0.62f
            );
        }

        // 2. Объёмное рассеивание алого света из витражей (по объёму всей оконной ниши и вниз в зал)
        if (interior.GodRayShaftIntensity > 0.01f && layout.WindowGlowPoints.Count > 0)
        {
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 bloomOrigin = bloom.Size() * 0.5f;
            float baseIntensity = Math.Clamp(interior.GodRayShaftIntensity * 0.72f, 0.14f, 0.22f);

            for (int i = 0; i < layout.WindowGlowPoints.Count; i++)
            {
                Vector2 winWorld = layout.WindowGlowPoints[i].ToWorldCoordinates(8f, 8f);
                Vector2 winScreen = winWorld - Main.screenPosition;

                if (winScreen.X < -320f || winScreen.X > Main.screenWidth + 320f ||
                    winScreen.Y < -340f || winScreen.Y > Main.screenHeight + 340f)
                    continue;

                float pulse = 0.92f + 0.08f * MathF.Sin(time * 1.6f + i * 1.25f);
                float alpha = baseIntensity * pulse;

                // Слой 1: полупрозрачный широкий багровый ореол вокруг арки и откосов
                sb.Draw(
                    bloom,
                    winScreen + new Vector2(-8f, 14f),
                    null,
                    EffectDrawing.Emission(new Color(165, 14, 36), alpha * 0.28f),
                    -0.18f,
                    bloomOrigin,
                    new Vector2(310f / bloom.Width, 410f / bloom.Height),
                    SpriteEffects.None,
                    0f
                );

                // Слой 2: лёгкая подсветка внутри самого витража
                sb.Draw(
                    bloom,
                    winScreen + new Vector2(-2f, -4f),
                    null,
                    EffectDrawing.Emission(new Color(220, 28, 54), alpha * 0.24f),
                    0f,
                    bloomOrigin,
                    new Vector2(185f / bloom.Width, 245f / bloom.Height),
                    SpriteEffects.None,
                    0f
                );

                // Слой 3: полупрозрачный объёмный поток света (VolumetricRays.fxb)
                EffectDrawing.DrawGodRayPillar(
                    worldBasePos: winWorld + new Vector2(-6f, -54f),
                    heightPx: 295f,
                    baseWidthPx: 128f,
                    directionAngle: MathHelper.PiOver2 - 0.32f,
                    spreadAngle: 0.78f,
                    rayDensity: 2.6f,
                    darkColor: new Color(10, 1, 3),
                    primaryColor: new Color(175, 16, 38),
                    coreColor: new Color(215, 38, 60),
                    intensity: alpha * 0.34f,
                    transformMatrix: transformMatrix
                );
            }
        }

        // 3. Летающие по всему этажу багровые needle-частицы
        Texture2D needleRibbon = EffectDrawing.SoftBeamRibbon;
        Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        for (int p = 0; p < 54; p++)
        {
            float seedX = (p * 197.3f) % 1900f - 950f;
            float seedY = (p * 311.7f) % 1300f - 650f;
            float driftY = ((time * (20f + (p % 5) * 6f) + p * 43f) % 1300f) - 650f;
            float swayX = MathF.Sin(time * (1.35f + (p % 4) * 0.35f) + p) * 32f;

            Vector2 worldPos = new Vector2(camCenter.X + seedX + swayX, camCenter.Y + seedY - driftY);
            Vector2 screenPos = worldPos - Main.screenPosition;
            float needleAlpha = 0.26f + 0.24f * MathF.Sin(time * 3.6f + p * 1.7f);
            float tilt = -0.24f + 0.16f * MathF.Sin(time * 1.8f + p);

            sb.Draw(
                needleRibbon,
                screenPos,
                null,
                EffectDrawing.Emission(new Color(245, 34, 68), needleAlpha),
                tilt,
                needleRibbon.Size() * 0.5f,
                new Vector2(2.2f / needleRibbon.Width, (14f + (p % 3) * 5f) / needleRibbon.Height),
                SpriteEffects.None,
                0f
            );
        }
    }
    private static bool IsSolidTerrainAt(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return true;

        Tile t = Main.tile[x, y];
        return t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType];
    }

    private static Vector2 GetAnchoredStoneFaceWorld(Point solidTile)
    {
        int x = solidTile.X;
        int y = solidTile.Y;
        float offX = 8f;
        float offY = 8f;

        if (!IsSolidTerrainAt(x, y + 1))
            offY = 13f; // Потолок: 3 px внутри нижней грани камня
        else if (!IsSolidTerrainAt(x, y - 1))
            offY = 3f;  // Пол: 3 px внутри верхней грани камня

        if (!IsSolidTerrainAt(x + 1, y))
            offX = 13f; // Левая стена: 3 px внутри правой грани камня
        else if (!IsSolidTerrainAt(x - 1, y))
            offX = 3f;  // Правая стена: 3 px внутри левой грани камня

        return new Vector2(x * 16f + offX, y * 16f + offY);
    }

    protected static Point CarveSidePocket(Rectangle bounds, int outerWall, int centerY, bool leftSide, int wallType)
    {
        int startX = leftSide ? bounds.Left + outerWall : bounds.Right - outerWall - 26;
        int endX = startX + 26;
        int topY = Math.Max(bounds.Top + 8, centerY - 6);
        int bottomY = Math.Min(bounds.Bottom - FloorBottomOffset - 4, centerY + 5);

        for (int y = topY; y <= bottomY; y++)
        {
            for (int x = startX; x <= endX; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        int targetX = leftSide ? startX + 4 : endX - 4;
        return new Point(targetX, bottomY);
    }

    protected static void ClearTileKeepWall(int x, int y, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearTile();
        t.WallType = (ushort)wallType;
    }

    protected static void PlaceSolidMonolith(int x, int y, int tileType, int wallType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.ClearEverything();
        t.TileType = (ushort)tileType;
        t.HasTile = true;
        t.WallType = (ushort)wallType;
    }
     protected static void SmoothCorridorEdges(int minX, int maxX, int topY, int bottomY)
    {
        int monolithType = ModContent.TileType<TowerMonolithTile>();
        for (int y = topY + 1; y <= bottomY - 1; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                if (!WorldGen.InWorld(x, y, 5))
                    continue;

                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType != monolithType)
                    continue;

                bool openLeft = !Main.tile[x - 1, y].HasTile;
                bool openRight = !Main.tile[x + 1, y].HasTile;
                bool openUp = !Main.tile[x, y - 1].HasTile;
                bool openDown = !Main.tile[x, y + 1].HasTile;

                if (openUp && openLeft && !openRight && !openDown)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeDownLeft);
                else if (openUp && openRight && !openLeft && !openDown)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeDownRight);
                else if (openDown && openLeft && !openRight && !openUp)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeUpLeft);
                else if (openDown && openRight && !openLeft && !openUp)
                    WorldGen.SlopeTile(x, y, (int)SlopeType.SlopeUpRight);
            }
        }
    }
}

public static class TowerArchetypeRegistry
{
    private static readonly Dictionary<string, TowerFloorArchetype> _byId = new(StringComparer.OrdinalIgnoreCase);

    internal static void Register(TowerFloorArchetype archetype) => _byId[archetype.Id] = archetype;
    internal static void Unregister(TowerFloorArchetype archetype) => _byId.Remove(archetype.Id);

    public static TowerFloorArchetype GetOrDefault(string id)
    {
        if (_byId.TryGetValue(id, out var found))
            return found;

        foreach (var any in _byId.Values)
            return any;

        throw new InvalidOperationException("No TowerFloorArchetype registered.");
    }
    
}


/// Архетип 1: S-образный вертикальный коридор с ярусами платформ, боковыми карманами и богатым интерьером.
public sealed class LinearGauntletArchetype : TowerFloorArchetype
{
    
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWallThickness = 12;
        int innerLeft = b.Left + outerWallThickness;
        int innerRight = b.Right - outerWallThickness;
        int centerX = (innerLeft + innerRight) / 2;

        int walkableFloorY = b.Bottom - FloorBottomOffset;
        layout.WalkableFloorY = walkableFloorY;
        layout.MinSpawnTileY = b.Top + 14;
        layout.MaxSpawnTileY = walkableFloorY - MinSpawnClearanceAboveFloor;

        int corridorHalfWidth = 44;
        int maxSway = Math.Max(24, (innerRight - innerLeft) / 2 - corridorHalfWidth - 34);

        float phase = rng.NextFloat(0f, MathHelper.TwoPi);
        int floorHeight = walkableFloorY - (b.Top + 2);
        int entryCenterX = centerX;
        int exitCenterX = centerX;

        for (int y = walkableFloorY; y >= b.Top + 2; y--)
        {
            float progress = (walkableFloorY - y) / (float)Math.Max(1, floorHeight);
            int sway = (int)MathF.Round(MathF.Sin(progress * MathHelper.Pi * 2.2f + phase) * maxSway);
            int curCenter = Math.Clamp(centerX + sway, innerLeft + corridorHalfWidth, innerRight - corridorHalfWidth);

            if (y == walkableFloorY)
                entryCenterX = curCenter;
            if (y == b.Top + 2)
                exitCenterX = curCenter;

            int carveMinX = Math.Max(innerLeft, curCenter - corridorHalfWidth);
            int carveMaxX = Math.Min(innerRight, curCenter + corridorHalfWidth);

            for (int x = carveMinX; x <= carveMaxX; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }

            int heightFromFloor = walkableFloorY - y;
            if (heightFromFloor >= MinSpawnClearanceAboveFloor && heightFromFloor % 11 == 0 && y > b.Top + 12)
            {
                int platLeft = carveMinX + 4;
                int platRight = carveMaxX - 4;
                for (int px = platLeft; px <= platRight; px++)
                {
                    if (Math.Abs(px - curCenter) <= 4 || Math.Abs(px - (curCenter - 22)) <= 3 || Math.Abs(px - (curCenter + 22)) <= 3)
                        continue;

                    WorldGen.PlaceTile(px, y, TileID.Platforms, mute: true, forced: true, style: 13);
                }

                layout.SpawnAnchors.Add(new Point(curCenter - 28, y - 1));
                layout.SpawnAnchors.Add(new Point(curCenter - 12, y - 1));
                layout.SpawnAnchors.Add(new Point(curCenter + 12, y - 1));
                layout.SpawnAnchors.Add(new Point(curCenter + 28, y - 1));
            }
        }

        int lowerPocketY = b.Top + (int)(floorHeight * 0.66f);
        int upperPocketY = b.Top + (int)(floorHeight * 0.34f);
        bool leftPocket = rng.NextBool();

        if (rng.NextFloat() <= profile.ChestSpawnChance)
        {
            Point chestPos = CarveSidePocket(b, outerWallThickness, lowerPocketY, leftSide: leftPocket, wallType);
            WorldGen.PlaceTile(chestPos.X, chestPos.Y, chestTile, mute: true, forced: true);
            layout.ChestTiles.Add(chestPos);
        }

        if (profile.HasSanctumAltar)
        {
            Point altarPos = CarveSidePocket(b, outerWallThickness, upperPocketY, leftSide: !leftPocket, wallType);
            WorldGen.PlaceTile(altarPos.X, altarPos.Y, sanctumTile, mute: true, forced: true);
            layout.SanctumAltarTile = altarPos;
        }

        layout.EntryTile = new Point(entryCenterX, walkableFloorY);
        layout.ExitGateTile = new Point(exitCenterX, b.Top + 2);

        for (int gx = exitCenterX - 7; gx <= exitCenterX + 7; gx++)
        {
            ClearTileKeepWall(gx, b.Top + 1, wallType);
            ClearTileKeepWall(gx, b.Top + 2, wallType);
            WorldGen.PlaceTile(gx, b.Top + 1, gateTile, mute: true, forced: true);
        }

        // Применяем выбранный пресет оформления интерьера этажа
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        SmoothCorridorEdges(innerLeft - 1, innerRight + 1, b.Top + 2, walkableFloorY);
        TowerInteriorDecorator.DecorateFloor(layout, interior, rng);
    }
}

/// Архетип 2: Двухколонный соборный зал (центральный неф + 2 боковые галереи, мосты, обелиски и интерьер).
public sealed class TwinPillarsSanctumArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int solidTile = ModContent.TileType<TowerMonolithTile>();
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWallThickness = 12;
        int innerLeft = b.Left + outerWallThickness;
        int innerRight = b.Right - outerWallThickness;
        int centerX = (innerLeft + innerRight) / 2;

        int walkableFloorY = b.Bottom - FloorBottomOffset;
        layout.WalkableFloorY = walkableFloorY;
        layout.MinSpawnTileY = b.Top + 14;
        layout.MaxSpawnTileY = walkableFloorY - MinSpawnClearanceAboveFloor;

        int hallHalfWidth = Math.Min(72, (innerRight - innerLeft) / 2 - 8);
        int hallLeft = centerX - hallHalfWidth;
        int hallRight = centerX + hallHalfWidth;

        for (int y = walkableFloorY; y >= b.Top + 2; y--)
        {
            for (int x = hallLeft; x <= hallRight; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        int pillarOffset = 28;
        int pillarWidth = 5;
        int floorHeight = walkableFloorY - (b.Top + 2);

        for (int y = walkableFloorY - 12; y >= b.Top + 18; y--)
        {
            int relY = walkableFloorY - y;
            bool isArchway = (relY % 36) < 12;
            if (isArchway)
                continue;

            for (int dx = 0; dx < pillarWidth; dx++)
            {
                PlaceSolidMonolith(centerX - pillarOffset - dx, y, solidTile, wallType);
                PlaceSolidMonolith(centerX + pillarOffset + dx, y, solidTile, wallType);
            }
        }

        for (int y = walkableFloorY - MinSpawnClearanceAboveFloor; y >= b.Top + 14; y -= 11)
        {
            for (int x = centerX - pillarOffset + 2; x <= centerX + pillarOffset - 2; x++)
            {
                if (Math.Abs(x - centerX) <= 4)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            for (int x = hallLeft + 3; x <= centerX - pillarOffset - pillarWidth - 2; x++)
            {
                if (Math.Abs(x - (hallLeft + 14)) <= 2)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: 13);
            }
            for (int x = centerX + pillarOffset + pillarWidth + 2; x <= hallRight - 3; x++)
            {
                if (Math.Abs(x - (hallRight - 14)) <= 2)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            layout.SpawnAnchors.Add(new Point(centerX - 15, y - 1));
            layout.SpawnAnchors.Add(new Point(centerX + 15, y - 1));
            layout.SpawnAnchors.Add(new Point(hallLeft + 14, y - 1));
            layout.SpawnAnchors.Add(new Point(hallRight - 14, y - 1));
        }

        layout.HazardObelisks.Add(new Point(centerX, walkableFloorY - (int)(floorHeight * 0.30f)));
        layout.HazardObelisks.Add(new Point(centerX, walkableFloorY - (int)(floorHeight * 0.56f)));
        layout.HazardObelisks.Add(new Point(centerX, walkableFloorY - (int)(floorHeight * 0.80f)));

        bool leftPocket = rng.NextBool();
        if (rng.NextFloat() <= profile.ChestSpawnChance)
        {
            Point chestPos = CarveSidePocket(b, outerWallThickness, walkableFloorY - (int)(floorHeight * 0.45f), leftSide: leftPocket, wallType);
            WorldGen.PlaceTile(chestPos.X, chestPos.Y, chestTile, mute: true, forced: true);
            layout.ChestTiles.Add(chestPos);
        }

        if (profile.HasSanctumAltar)
        {
            Point altarPos = CarveSidePocket(b, outerWallThickness, walkableFloorY - (int)(floorHeight * 0.65f), leftSide: !leftPocket, wallType);
            WorldGen.PlaceTile(altarPos.X, altarPos.Y, sanctumTile, mute: true, forced: true);
            layout.SanctumAltarTile = altarPos;
        }

        layout.EntryTile = new Point(centerX, walkableFloorY);
        layout.ExitGateTile = new Point(centerX, b.Top + 2);

        for (int gx = centerX - 7; gx <= centerX + 7; gx++)
        {
            ClearTileKeepWall(gx, b.Top + 1, wallType);
            ClearTileKeepWall(gx, b.Top + 2, wallType);
            WorldGen.PlaceTile(gx, b.Top + 1, gateTile, mute: true, forced: true);
        }

        // Применяем выбранный пресет оформления интерьера этажа
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        TowerInteriorDecorator.DecorateFloor(layout, interior, rng, profile.OverrideVfxPresetId);
    }

    public override void UpdateFloor(TowerFloorLayoutData layout, TowerFloorProfile profile, int elapsedFloorTicks)
    {
        if (TowerRunSystem.IsFloorCleared || layout.HazardObelisks.Count < 2)
            return;

        int cycle = elapsedFloorTicks % 210;
        if (cycle != 180)
            return;

        for (int i = 0; i < layout.HazardObelisks.Count - 1; i++)
        {
            Vector2 a = layout.HazardObelisks[i].ToWorldCoordinates();
            Vector2 b = layout.HazardObelisks[i + 1].ToWorldCoordinates();

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player plr = Main.player[p];
                if (!plr.active || plr.dead || plr.immune)
                    continue;

                float hitPoint = 0f;
                if (Collision.CheckAABBvLineCollision(plr.position, plr.Size, a, b, 18f, ref hitPoint))
                {
                    int dmg = Math.Max(20, (int)(plr.statLifeMax2 * profile.SpikeDamagePercent));
                    plr.Hurt(PlayerDeathReason.ByCustomReason($"{plr.name} was seared by a Spire Resonance Obelisk."), dmg, 0);
                }
            }
        }
    }
   

    public override void DrawFloorOverlay(SpriteBatch sb, TowerFloorLayoutData layout, TowerFloorProfile profile)
    {
        base.DrawFloorOverlay(sb, layout, profile);

        float time = Main.GlobalTimeWrappedHourly;
        bool cleared = TowerRunSystem.IsFloorCleared;

        for (int i = 0; i < layout.HazardObelisks.Count; i++)
        {
            Vector2 obeliskWorld = layout.HazardObelisks[i].ToWorldCoordinates();
            if (Vector2.DistanceSquared(obeliskWorld, Main.LocalPlayer.Center) > 2000f * 2000f)
                continue;

            EffectDrawing.DrawDemonicHexSeal(
                sb,
                obeliskWorld - Main.screenPosition,
                radiusPx: 28f,
                rotation: -time * 0.9f + i,
                intensity: cleared ? 0.30f : 0.85f,
                primaryColor: cleared ? new Color(115, 235, 255) : new Color(245, 24, 58),
                accentColor: new Color(255, 205, 70),
                blackOuterRing: false,
                includePentagram: true,
                transformMatrix: Main.GameViewMatrix.TransformationMatrix
            );

            if (!cleared && i < layout.HazardObelisks.Count - 1)
            {
                Vector2 nextWorld = layout.HazardObelisks[i + 1].ToWorldCoordinates();
                EffectDrawing.DrawUltraHDLightning(
                    sb,
                    obeliskWorld - Main.screenPosition,
                    nextWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 18f) + i * 11f,
                    thicknessPx: 2.2f,
                    maxDisplacementPx: 14f,
                    opacity: 0.55f,
                    darkShadowColor: new Color(16, 2, 6),
                    primaryGlowColor: new Color(235, 22, 54),
                    coreColor: new Color(255, 210, 220),
                    spawnBranches: false
                );
            }
        }
    }
}
/// Архетип 3 (по эскизу): Прямой горизонтальный коридор вправо с 3 симметричными купольными сводами,
/// 3 витражными окнами под каждым куполом (с выпирающей окантовкой) и прямоугольным двухъярусным хабом справа.
public sealed class DomedGalleryEastArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int solidTile = ModContent.TileType<TowerMonolithTile>();
        int crackedTile = ModContent.TileType<TowerSolidCrackedTile>();
        int passableBrick = ModContent.TileType<TowerSpireBrickTile>();
        int stainedGlassTile = ModContent.TileType<TowerStainedGlassTile>();
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int glassWall = ModContent.WallType<TowerCrimsonGlassWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWall = 12;
        int hubWidth = 54;
        int hubWallDivider = 6;

        int corridorLeft = b.Left + outerWall;
        int corridorRight = b.Right - outerWall - hubWidth - hubWallDivider;
        int corridorWidth = corridorRight - corridorLeft + 1;

        // Вертикально размещаем галерею по центру доступной высоты этажа
        int floorY = b.Top + Math.Max(78, (b.Height / 2) + 22);
        int flatCeilingY = floorY - 24;
        int maxDomeRise = 14;

        layout.WalkableFloorY = floorY;
        layout.MinSpawnTileY = flatCeilingY - maxDomeRise + 3;
        layout.MaxSpawnTileY = floorY - 3;

        // 1. Делим длину коридора на 3 симметричных купольных пролёта и 2 прямых перешейка между ними
        // Структура: [короткий вход 14] + [купол 1] + [прямой перешеек] + [купол 2] + [прямой перешеек] + [купол 3] + [выход к печати 14]
        int entryMargin = 14;
        int exitMargin = 14;
        int usableSpan = Math.Max(150, corridorWidth - entryMargin - exitMargin);
        int bridgeWidth = Math.Max(18, usableSpan / 8);
        int domeWidth = (usableSpan - bridgeWidth * 2) / 3;

        int[] domeStartXs =
        {
            corridorLeft + entryMargin,
            corridorLeft + entryMargin + domeWidth + bridgeWidth,
            corridorLeft + entryMargin + (domeWidth + bridgeWidth) * 2
        };

        // 2. Вырезаем сам коридор с 3 плавными симметричными куполами вверх
        for (int x = corridorLeft; x <= corridorRight; x++)
        {
            int curCeilingY = flatCeilingY;

            for (int d = 0; d < 3; d++)
            {
                int dStart = domeStartXs[d];
                int dEnd = dStart + domeWidth - 1;
                if (x >= dStart && x <= dEnd)
                {
                    float t = (x - dStart) / (float)Math.Max(1, domeWidth - 1); // 0..1
                    float arch = MathF.Sin(t * MathHelper.Pi);
                    int rise = (int)MathF.Round(arch * maxDomeRise);
                    curCeilingY = flatCeilingY - rise;
                    break;
                }
            }

            for (int y = curCeilingY; y <= floorY; y++)
            {
                ClearTileKeepWall(x, y, wallType);
            }

            // Декоративная багровая окантовка пола
            if ((x - corridorLeft) % 4 == 0)
                PlaceSolidMonolith(x, floorY + 1, crackedTile, wallType);
        }

        // Сглаживаем дуги всех 3 куполов скосами
        SmoothCorridorEdges(corridorLeft - 1, corridorRight + 1, flatCeilingY - maxDomeRise - 1, floorY + 1);

        // 3. Под каждым из 3 куполов строим 3 симметричных витражных окна (выпирающие рельефной рамой)
        for (int d = 0; d < 3; d++)
        {
            int domeCenter = domeStartXs[d] + domeWidth / 2;
            int windowSpacing = Math.Max(14, domeWidth / 3);
            int[] winXs = { domeCenter - windowSpacing, domeCenter, domeCenter + windowSpacing };

            for (int w = 0; w < 3; w++)
            {
                int wx = winXs[w];
                int winBottomY = floorY - 5;
                int winTopY = winBottomY - 9;

                for (int y = winTopY; y <= winBottomY; y++)
                {
                    for (int x = wx - 2; x <= wx + 2; x++)
                        ClearTileKeepWall(x, y, glassWall);
                }
            }

            // Ярус платформ внутри купола на высоте floorY - 11 для динамичного боя и люстр
            int platLeft = domeStartXs[d] + 4;
            int platRight = domeStartXs[d] + domeWidth - 5;
            int platY = floorY - 11;
            for (int px = platLeft; px <= platRight; px++)
            {
                if (Math.Abs(px - domeCenter) <= 3)
                    continue;

                WorldGen.PlaceTile(px, platY, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            layout.SpawnAnchors.Add(new Point(domeCenter - windowSpacing, floorY));
            layout.SpawnAnchors.Add(new Point(domeCenter, floorY));
            layout.SpawnAnchors.Add(new Point(domeCenter + windowSpacing, floorY));
            layout.SpawnAnchors.Add(new Point(domeCenter - windowSpacing, platY - 1));
            layout.SpawnAnchors.Add(new Point(domeCenter + windowSpacing, platY - 1));
        }

        // Дополнительные якоря спавна на прямых перешейках между куполами
        for (int bIdx = 0; bIdx < 2; bIdx++)
        {
            int bridgeCenter = domeStartXs[bIdx] + domeWidth + bridgeWidth / 2;
            layout.SpawnAnchors.Add(new Point(bridgeCenter - 4, floorY));
            layout.SpawnAnchors.Add(new Point(bridgeCenter + 4, floorY));

            // Карман с сундуком или алтарём Sanctum в перешейке (ниша в полу или потолке)
            if (bIdx == 0 && rng.NextFloat() <= profile.ChestSpawnChance)
            {
                WorldGen.PlaceTile(bridgeCenter, floorY, chestTile, mute: true, forced: true);
                layout.ChestTiles.Add(new Point(bridgeCenter, floorY));
            }
            else if (bIdx == 1 && profile.HasSanctumAltar)
            {
                WorldGen.PlaceTile(bridgeCenter, floorY, sanctumTile, mute: true, forced: true);
                layout.SanctumAltarTile = new Point(bridgeCenter, floorY);
            }
        }

        // 4. Точка спавна игрока слева (красная точка на эскизе)
        layout.EntryTile = new Point(corridorLeft + 5, floorY);

        // 5. Прямоугольный двухъярусный хаб справа от коридора с выходом на 2-м этаже хаба
        int hubLeft = corridorRight + hubWallDivider + 1;
        int hubRight = hubLeft + hubWidth - 1;
        int hubBottomY = floorY;
        int hubSecondFloorY = floorY - 14; // 2-й этаж хаба
        int hubTopY = hubSecondFloorY - 16;

        layout.HasCustomHub = true;
        layout.IsVerticalGateSeal = true;
        layout.CustomHubBounds = new Rectangle(hubLeft, hubTopY, hubWidth, hubBottomY - hubTopY + 1);
        layout.ExitGateTile = new Point(corridorRight + 3, floorY - 5);

        // Вертикальная печать-барьер в проходе между коридором и хабом
        for (int gy = floorY - 11; gy <= floorY; gy++)
        {
            for (int gx = corridorRight + 1; gx <= corridorRight + hubWallDivider; gx++)
            {
                ClearTileKeepWall(gx, gy, wallType);
                if (gx == corridorRight + 3 || gx == corridorRight + 4)
                    WorldGen.PlaceTile(gx, gy, gateTile, mute: true, forced: true);
            }
        }

        // Вырезаем прямоугольный хаб (1-й этаж: вход из коридора и подъём, 2-й этаж: порталы выхода)
        for (int y = hubTopY; y <= hubBottomY; y++)
        {
            for (int x = hubLeft; x <= hubRight; x++)
            {
                ClearTileKeepWall(x, y, wallType);
            }
        }

        // Перекрытие 2-го этажа хаба с проёмом-лестницей слева для подъёма с 1-го этажа на 2-й
        for (int x = hubLeft; x <= hubRight; x++)
        {
            if (x <= hubLeft + 9)
            {
                // Проём с платформами для подъёма на 2-й этаж хаба
                WorldGen.PlaceTile(x, hubSecondFloorY, TileID.Platforms, mute: true, forced: true, style: 13);
            }
            else
            {
                PlaceSolidMonolith(x, hubSecondFloorY, crackedTile, wallType);
            }
        }

        // Промежуточная платформа-ступень для лёгкого запрыгивания на 2-й этаж хаба
        for (int x = hubLeft + 2; x <= hubLeft + 8; x++)
        {
            WorldGen.PlaceTile(x, floorY - 7, TileID.Platforms, mute: true, forced: true, style: 13);
        }

        // Декор прямоугольного хаба и порталы выхода на 2-м этаже хаба
        int hubMidX = (hubLeft + hubRight) / 2;
        WorldGen.PlaceObject(hubMidX, hubTopY, TileID.Chandeliers, mute: true, style: 29);
        WorldGen.PlaceObject(hubMidX - 12, hubTopY, TileID.HangingLanterns, mute: true, style: 14);
        WorldGen.PlaceObject(hubMidX + 12, hubTopY, TileID.HangingLanterns, mute: true, style: 14);

        // Портал эвакуации (слева на 2-м этаже хаба) и портал подъёма на следующий этаж (справа на 2-м этаже хаба)
        int evacuateX = hubLeft + 18;
        int ascendX = hubRight - 10;

        WorldGen.PlaceObject(evacuateX, hubSecondFloorY - 1, ModContent.TileType<TowerEvacuatePortalTile>(), mute: true);
        layout.HubEvacuatePortalTile = new Point(evacuateX, hubSecondFloorY - 2);

        WorldGen.PlaceObject(ascendX, hubSecondFloorY - 1, ModContent.TileType<TowerAscendPortalTile>(), mute: true);
        layout.HubAscendPortalTile = new Point(ascendX, hubSecondFloorY - 2);
        layout.HubSpawnTile = new Point(hubMidX, hubSecondFloorY - 1);

        // Применяем богатый интерьер к боевому коридору
        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        TowerInteriorDecorator.DecorateFloor(layout, interior, rng, profile.OverrideVfxPresetId);
    }

    private static void PlaceNonSolidTile(int x, int y, int tileType)
    {
        if (!WorldGen.InWorld(x, y, 5))
            return;

        Tile t = Main.tile[x, y];
        t.HasTile = true;
        t.TileType = (ushort)tileType;
    }
}

/// Архетип 4: Ступенчатый соборный неф (горизонтальный подъём террасами слева направо к верхнему порталу).
public sealed class GrandTerracedNaveArchetype : TowerFloorArchetype
{
    public override void CarveFloorGeometry(TowerFloorLayoutData layout, TowerFloorProfile profile, UnifiedRandom rng)
    {
        Rectangle b = layout.TileBounds;
        int solidTile = ModContent.TileType<TowerMonolithTile>();
        int crackedTile = ModContent.TileType<TowerSolidCrackedTile>();
        int wallType = ModContent.WallType<TowerMonolithWall>();
        int chestTile = ModContent.TileType<TowerRelicChestTile>();
        int sanctumTile = ModContent.TileType<TowerSanctumAltarTile>();
        int gateTile = ModContent.TileType<TowerGateSealTile>();

        const int outerWall = 12;
        int leftX = b.Left + outerWall;
        int rightX = b.Right - outerWall;
        int totalWidth = rightX - leftX + 1;

        int baseFloorY = b.Bottom - FloorBottomOffset;
        int terraceCount = 4;
        int terraceStepHeight = 14;
        int terraceWidth = totalWidth / terraceCount;

        layout.WalkableFloorY = baseFloorY;
        layout.MinSpawnTileY = baseFloorY - terraceCount * terraceStepHeight - 24;
        layout.MaxSpawnTileY = baseFloorY - 2;

        for (int tIdx = 0; tIdx < terraceCount; tIdx++)
        {
            int segLeft = leftX + tIdx * terraceWidth;
            int segRight = (tIdx == terraceCount - 1) ? rightX : (segLeft + terraceWidth - 1);
            int segFloorY = baseFloorY - tIdx * terraceStepHeight;
            int segCeilingY = segFloorY - 28;

            for (int x = segLeft; x <= segRight; x++)
            {
                for (int y = segCeilingY; y <= segFloorY; y++)
                {
                    ClearTileKeepWall(x, y, wallType);
                }

                // Соединяем террасы ступеньками в левой части каждого нового яруса
                if (tIdx > 0 && x < segLeft + terraceStepHeight)
                {
                    int stepOffset = x - segLeft;
                    int stairTopY = segFloorY + terraceStepHeight - stepOffset;
                    for (int sy = stairTopY; sy <= segFloorY + terraceStepHeight; sy++)
                    {
                        PlaceSolidMonolith(x, sy, crackedTile, wallType);
                    }
                    WorldGen.SlopeTile(x, stairTopY, (int)SlopeType.SlopeDownLeft);
                }
            }

            // Боевая платформа посередине каждой террасы
            int platY = segFloorY - 12;
            int segCenter = (segLeft + segRight) / 2;
            for (int px = segLeft + 8; px <= segRight - 8; px++)
            {
                if (Math.Abs(px - segCenter) <= 3)
                    continue;

                WorldGen.PlaceTile(px, platY, TileID.Platforms, mute: true, forced: true, style: 13);
            }

            layout.SpawnAnchors.Add(new Point(segCenter - 10, segFloorY));
            layout.SpawnAnchors.Add(new Point(segCenter + 10, segFloorY));
            layout.SpawnAnchors.Add(new Point(segCenter, platY - 1));

            if (tIdx == 1 && rng.NextFloat() <= profile.ChestSpawnChance)
            {
                WorldGen.PlaceTile(segCenter, segFloorY, chestTile, mute: true, forced: true);
                layout.ChestTiles.Add(new Point(segCenter, segFloorY));
            }
            if (tIdx == 2 && profile.HasSanctumAltar)
            {
                WorldGen.PlaceTile(segCenter, segFloorY, sanctumTile, mute: true, forced: true);
                layout.SanctumAltarTile = new Point(segCenter, segFloorY);
            }
        }

        SmoothCorridorEdges(leftX - 1, rightX + 1, layout.MinSpawnTileY - 2, baseFloorY + 1);

        layout.EntryTile = new Point(leftX + 6, baseFloorY);
        int topTerraceFloorY = baseFloorY - (terraceCount - 1) * terraceStepHeight;
        int exitGateX = rightX - 16;
        layout.ExitGateTile = new Point(exitGateX, topTerraceFloorY - 26);

        // Шахта выхода вверх на самой верхней террасе к стандартному хабу
        for (int y = b.Top + 1; y <= topTerraceFloorY - 24; y++)
        {
            for (int gx = exitGateX - 7; gx <= exitGateX + 7; gx++)
            {
                ClearTileKeepWall(gx, y, wallType);
                if (y == b.Top + 1 || y == b.Top + 2)
                    WorldGen.PlaceTile(gx, y, gateTile, mute: true, forced: true);
            }
        }

        TowerInteriorProfile interior = TowerInteriorRegistry.GetOrDefault(profile.InteriorProfileId);
        TowerInteriorDecorator.DecorateFloor(layout, interior, rng, profile.OverrideVfxPresetId);
    }
}