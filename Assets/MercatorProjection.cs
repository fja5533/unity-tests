using System;
using UnityEngine;

public static class MercatorProjection
{
    public const int Zoom = 16;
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
