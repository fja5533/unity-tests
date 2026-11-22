
using UnityEngine;
using System;

public static class GeoProjection
{
    public static Vector2 Project(
        Vector3 point,
        Vector3 origin,
        Vector3 east,
        Vector3 north,
        float scale)
    {
        Vector3 pointDirection = point.normalized;
        Vector3 originDirection = origin.normalized;

        float denominator =
            Vector3.Dot(pointDirection, originDirection);

        if (denominator <= 0.000001f)
            return new Vector2(float.NaN, float.NaN);

        const float EarthRadiusMeters = 6371008.8f;

        float x =
            EarthRadiusMeters *
            Vector3.Dot(pointDirection, east) /
            denominator *
            scale;

        float y =
            EarthRadiusMeters *
            Vector3.Dot(pointDirection, north) /
            denominator *
            scale;

        return new Vector2(x, y);
    }

    public static Vector2 ProjectGps(
        double latitude,
        double longitude,
        Vector3 origin,
        Vector3 east,
        Vector3 north,
        float scale)
    {
        double lat = latitude * Math.PI / 180.0;
        double lon = longitude * Math.PI / 180.0;

        Vector3 direction = new Vector3(
            (float)(Math.Cos(lat) * Math.Cos(lon)),
            (float)Math.Sin(lat),
            (float)(Math.Cos(lat) * Math.Sin(lon))
        ).normalized;

        const float EarthRadiusMeters = 6371008.8f;

        Vector3 position = direction * EarthRadiusMeters;

        return Project(position, origin, east, north, scale);
    }

    public static void GetBasis(
        double latitude,
        double longitude,
        out Vector3 origin,
        out Vector3 east,
        out Vector3 north)
    {
        double lat = latitude * Math.PI / 180.0;
        double lon = longitude * Math.PI / 180.0;

        Vector3 direction = new Vector3(
            (float)(Math.Cos(lat) * Math.Cos(lon)),
            (float)Math.Sin(lat),
            (float)(Math.Cos(lat) * Math.Sin(lon))
        ).normalized;

        const float EarthRadiusMeters = 6371008.8f;

        origin = direction * EarthRadiusMeters;

        east = new Vector3(
            (float)-Math.Sin(lon),
            0,
            (float)Math.Cos(lon)
        ).normalized;

        north = Vector3.Cross(east, direction).normalized;
    }
}
