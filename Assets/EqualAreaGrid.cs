using System;
using UnityEngine;

public sealed class EqualAreaGrid
{
    public const float EarthRadiusMeters =
        6371008.8f;
    public const float UnityMetersPerTile =
        611.496f;

    private float triangleSideMeters;
    private float sideUnity;
    private float heightUnity;

    private double originLatitude;
    private double originLongitude;
    private double originX;
    private double originY;

    public float TriangleSideMeters =>
        triangleSideMeters;
    public float SideUnity =>
        sideUnity;
    public float HeightUnity =>
        heightUnity;

    public void Configure(
        double originLatitude,
        double originLongitude,
        float triangleSideMeters)
    {
        this.triangleSideMeters =
            Mathf.Max(
                1f,
                triangleSideMeters);
        this.originLatitude =
            ClampLatitude(
                originLatitude);
        this.originLongitude =
            NormalizeLongitude(
                originLongitude);

        sideUnity =
            this.triangleSideMeters /
            UnityMetersPerTile;
        heightUnity =
            sideUnity *
            Mathf.Sqrt(3f) *
            0.5f;

        originX =
            EqualAreaX(
                originLongitude);
        originY =
            EqualAreaY(
                originLatitude);
    }

    public Vector3 GetLatticePosition(
        double latitude,
        double longitude)
    {
        Vector2 local =
            ProjectRelative(
                latitude,
                longitude);

        double j =
            local.y /
            heightUnity;
        double i =
            (local.x -
             j *
             sideUnity *
             0.5) /
            sideUnity;

        int cellI =
            (int)Math.Floor(i);
        int cellJ =
            (int)Math.Floor(j);

        double localI =
            i - cellI;
        double localJ =
            j - cellJ;

        bool second =
            localI +
            localJ >
            1.0;

        return new Vector3(
            cellI,
            cellJ,
            second
                ? 1f
                : 0f);
    }

    public long GetTriangleId(
        double latitude,
        double longitude)
    {
        Vector3 lattice =
            GetLatticePosition(
                latitude,
                longitude);
        int i =
            (int)lattice.x;
        int j =
            (int)lattice.y;
        bool second =
            lattice.z >
            0.5f;

        return Encode(
            i,
            j,
            second);
    }

    public Vector2 GetPlayerRelativePoint(
        double latitude,
        double longitude)
    {
        return ProjectRelative(
            latitude,
            longitude);
    }

    public Vector2 GetVisualRelativePoint(
        double latitude,
        double longitude)
    {
        double x =
            EqualAreaX(longitude);
        double y =
            MercatorY(latitude);

        return new Vector2(
            (float)(
                (x - originX) /
                UnityMetersPerTile),
            (float)(
                (y - MercatorY(
                    originLatitude)) /
                UnityMetersPerTile));
    }

    public Vector2 GetGridPoint(
        int i,
        int j)
    {
        return new Vector2(
            i * sideUnity +
            j *
            sideUnity *
            0.5f,
            j *
            heightUnity);
    }

    public Vector2 GetTrianglePoint(
        int i,
        int j,
        bool second,
        int corner)
    {
        Vector2 p00 =
            GetGridPoint(i, j);
        Vector2 p10 =
            GetGridPoint(i + 1, j);
        Vector2 p01 =
            GetGridPoint(i, j + 1);
        Vector2 p11 =
            GetGridPoint(i + 1, j + 1);

        if (second)
        {
            Vector2[] points =
            {
                p10,
                p11,
                p01
            };
            return points[
                Mathf.Clamp(
                    corner,
                    0,
                    2)];
        }

        Vector2[] lower =
        {
            p00,
            p10,
            p01
        };
        return lower[
            Mathf.Clamp(
                corner,
                0,
                2)];
    }

    public static long Encode(
        int i,
        int j,
        bool second)
    {
        uint biasedI =
            unchecked(
                (uint)(
                    i +
                    0x7fffffff));
        uint biasedJ =
            unchecked(
                (uint)(
                    j +
                    0x7fffffff));

        return
            ((long)biasedI <<
             33) |
            ((long)biasedJ <<
             1) |
            (second
                ? 1L
                : 0L);
    }

    private Vector2 ProjectRelative(
        double latitude,
        double longitude)
    {
        double x =
            EqualAreaX(
                longitude);
        double y =
            EqualAreaY(
                latitude);

        return new Vector2(
            (float)(
                (x - originX) /
                UnityMetersPerTile),
            (float)(
                (y - originY) /
                UnityMetersPerTile));
    }

    private static double EqualAreaX(
        double longitude)
    {
        double lon =
            NormalizeLongitude(
                longitude);
        return EarthRadiusMeters *
            lon *
            Math.PI /
            180.0;
    }

    private static double EqualAreaY(
        double latitude)
    {
        double lat =
            ClampLatitude(
                latitude);
        double phi =
            lat *
            Math.PI /
            180.0;

        return EarthRadiusMeters *
            Math.Sin(phi);
    }

    private static double MercatorY(
        double latitude)
    {
        double lat =
            ClampLatitude(
                latitude);
        double mercatorLimit =
            85.0511287798066 *
            Math.PI /
            180.0;
        double phi =
            Math.Max(
                -mercatorLimit,
                Math.Min(
                    mercatorLimit,
                    lat *
                    Math.PI /
                    180.0));

        return EarthRadiusMeters *
            Math.Log(
                Math.Tan(
                    Math.PI *
                    0.25 +
                    phi *
                    0.5));
    }

    private static double ClampLatitude(
        double latitude)
    {
        return Math.Max(
            -90.0,
            Math.Min(
                90.0,
                latitude));
    }

    private static double NormalizeLongitude(
        double longitude)
    {
        longitude %= 360.0;
        if (longitude > 180.0)
            longitude -= 360.0;
        else if (longitude <
                 -180.0)
            longitude += 360.0;
        return longitude;
    }
}
