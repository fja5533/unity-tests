using System;
using UnityEngine;

public static class MercatorProjection
{
    public const int Zoom = 16;
    public const double TileMetersAtZoom16 = 611.496;
    private const int TileSizePixels = 256;

    public static Vector2 Project(
        double latitude,
        double longitude,
        double originLatitude,
        double originLongitude)
    {
        double playerX =
            LongitudeToPixelX(longitude, Zoom);
        double playerY =
            LatitudeToPixelY(latitude, Zoom);
        double originX =
            LongitudeToPixelX(originLongitude, Zoom);
        double originY =
            LatitudeToPixelY(originLatitude, Zoom);

        double worldWidth =
            TileSizePixels *
            (double)(1 << Zoom);
        double eastPixels =
            playerX - originX;

        if (eastPixels > worldWidth * 0.5)
            eastPixels -= worldWidth;
        else if (eastPixels < -worldWidth * 0.5)
            eastPixels += worldWidth;

        return new Vector2(
            (float)(eastPixels / TileSizePixels),
            (float)((originY - playerY) / TileSizePixels));
    }

    public static double LongitudeToPixelX(
        double longitude,
        int zoom)
    {
        int tileCount = 1 << zoom;
        longitude = NormalizeLongitude(longitude);

        return
            (longitude + 180.0) /
            360.0 *
            TileSizePixels *
            tileCount;
    }

    public static double LatitudeToPixelY(
        double latitude,
        int zoom)
    {
        double lat =
            Math.Max(
                -85.05112878,
                Math.Min(
                    85.05112878,
                    latitude));
        double sinLat =
            Math.Sin(
                lat * Math.PI / 180.0);
        int tileCount =
            1 << zoom;

        return
            (0.5 -
             Math.Log(
                 (1.0 + sinLat) /
                 (1.0 - sinLat)) /
             (4.0 * Math.PI)) *
            TileSizePixels *
            tileCount;
    }

    public static void DirectionToGps(
        Vector3 direction,
        out double latitude,
        out double longitude)
    {
        direction.Normalize();

        latitude =
            Math.Asin(
                Math.Max(
                    -1.0,
                    Math.Min(
                        1.0,
                        (double)direction.y))) *
            Mathf.Rad2Deg;

        longitude =
            Math.Atan2(
                (double)direction.z,
                (double)direction.x) *
            Mathf.Rad2Deg;
    }

    private static double NormalizeLongitude(
        double longitude)
    {
        longitude %= 360.0;
        if (longitude > 180.0)
            longitude -= 360.0;
        else if (longitude < -180.0)
            longitude += 360.0;

        return longitude;
    }
}

public sealed class MercatorTriangleGrid
{
    private const int TileSizePixels = 256;
    private const int IndexBits = 17;
    private const int IndexMask = (1 << IndexBits) - 1;
    private const int RowBits = 27;
    private const int RowMask = (1 << RowBits) - 1;
    private const int RowSignBit = 1 << (RowBits - 1);
    private const int Zoom = MercatorProjection.Zoom;

    private readonly int columns;
    private readonly double worldWidthTiles;
    private readonly double sideLengthTiles;
    private readonly double rowHeightTiles;

    public MercatorTriangleGrid(double sideLengthMeters)
    {
        if (sideLengthMeters <= 0 ||
            double.IsNaN(sideLengthMeters) ||
            double.IsInfinity(sideLengthMeters))
        {
            throw new ArgumentOutOfRangeException(
                nameof(sideLengthMeters));
        }

        worldWidthTiles = 1 << Zoom;
        double nominalSideLengthTiles =
            sideLengthMeters /
            MercatorProjection.TileMetersAtZoom16;
        columns = (int)Math.Round(
            worldWidthTiles / nominalSideLengthTiles,
            MidpointRounding.AwayFromZero);

        if (columns < 1 || columns > IndexMask)
        {
            throw new ArgumentOutOfRangeException(
                nameof(sideLengthMeters),
                "The requested grid is too dense for stable cell IDs.");
        }

        sideLengthTiles = worldWidthTiles / columns;
        rowHeightTiles = sideLengthTiles * Math.Sqrt(3.0) * 0.5;
    }

    public long FindTriangle(
        double latitude,
        double longitude)
    {
        double x = GetMapX(longitude);
        double y = GetMapY(latitude);

        double rowCoordinate = y / rowHeightTiles;
        int row = (int)Math.Floor(rowCoordinate);
        double columnCoordinate =
            x / sideLengthTiles -
            rowCoordinate * 0.5;
        int column = (int)Math.Floor(columnCoordinate);
        double localColumn = columnCoordinate - column;
        double localRow = rowCoordinate - row;

        bool second = localColumn + localRow > 1.0;
        return MakeId(column, row, second);
    }

    public GeoTriangle GetTriangle(
        long triangleId,
        double originLatitude,
        double originLongitude)
    {
        DecodeId(
            triangleId,
            out int column,
            out int row,
            out bool second);

        double originX = GetMapX(originLongitude);
        double originY = GetMapY(originLatitude);

        Vector3 a;
        Vector3 b;
        Vector3 c;
        long neighborA;
        long neighborB;
        long neighborC;

        if (second)
        {
            a = GetLocalVertex(
                column + 1,
                row,
                originX,
                originY);
            b = GetLocalVertex(
                column + 1,
                row + 1,
                originX,
                originY);
            c = GetLocalVertex(
                column,
                row + 1,
                originX,
                originY);

            neighborA = MakeId(column + 1, row, false);
            neighborB = MakeId(column, row + 1, false);
            neighborC = MakeId(column, row, false);
        }
        else
        {
            a = GetLocalVertex(
                column,
                row,
                originX,
                originY);
            b = GetLocalVertex(
                column + 1,
                row,
                originX,
                originY);
            c = GetLocalVertex(
                column,
                row + 1,
                originX,
                originY);

            neighborA = MakeId(column, row - 1, true);
            neighborB = MakeId(column, row, true);
            neighborC = MakeId(column - 1, row, true);
        }

        return new GeoTriangle
        {
            Id = triangleId,
            Face = 0,
            A = a,
            B = b,
            C = c,
            NeighborA = neighborA,
            NeighborB = neighborB,
            NeighborC = neighborC
        };
    }

    private Vector3 GetLocalVertex(
        int column,
        int row,
        double originX,
        double originY)
    {
        double x =
            (column + row * 0.5) *
            sideLengthTiles;
        double y = row * rowHeightTiles;
        double localX = (x - originX) % worldWidthTiles;

        if (localX > worldWidthTiles * 0.5)
            localX -= worldWidthTiles;
        else if (localX < -worldWidthTiles * 0.5)
            localX += worldWidthTiles;

        return new Vector3(
            (float)localX,
            (float)(originY - y),
            0f);
    }

    private double GetMapX(double longitude)
    {
        return
            MercatorProjection.LongitudeToPixelX(
                longitude,
                Zoom) /
            TileSizePixels;
    }

    private double GetMapY(double latitude)
    {
        return
            MercatorProjection.LatitudeToPixelY(
                latitude,
                Zoom) /
            TileSizePixels;
    }

    private long MakeId(
        int column,
        int row,
        bool second)
    {
        int wrappedColumn = column % columns;
        if (wrappedColumn < 0)
            wrappedColumn += columns;

        long encodedRow = row & RowMask;
        return
            (encodedRow << (IndexBits + 1)) |
            ((long)wrappedColumn << 1) |
            (second ? 1L : 0L);
    }

    private static void DecodeId(
        long triangleId,
        out int column,
        out int row,
        out bool second)
    {
        column =
            (int)((triangleId >> 1) & IndexMask);

        int encodedRow =
            (int)((triangleId >> (IndexBits + 1)) &
                  RowMask);
        row =
            (encodedRow & RowSignBit) != 0
                ? encodedRow - (1 << RowBits)
                : encodedRow;
        second = (triangleId & 1L) != 0;
    }
}
