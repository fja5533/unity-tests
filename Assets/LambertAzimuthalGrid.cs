using System;
using UnityEngine;

public sealed class LambertAzimuthalGrid
{
    public const float EarthRadiusMeters =
        6371008.8f;
    public const float UnityMetersPerTile =
        611.496f;

    private double originLatitude;
    private double originLongitude;
    private float sideUnity;
    private float heightUnity;

    public float SideUnity => sideUnity;
    public float HeightUnity => heightUnity;


    public void Configure(
        double originLatitude,
        double originLongitude,
        float triangleSideMeters)
    {
        this.originLatitude =
            ClampLatitude(originLatitude);
        this.originLongitude =
            NormalizeLongitude(originLongitude);
        sideUnity =
            triangleSideMeters /
            UnityMetersPerTile;
        heightUnity =
            sideUnity *
            Mathf.Sqrt(3f) *
            0.5f;
    }

    public Vector3 GetPlayerLatticePosition(
        double latitude,
        double longitude)
    {
        Vector2 planar =
            ProjectRelative(
                latitude,
                longitude);

        double basisU =
            sideUnity;
        double basisVY =
            heightUnity;
        double basisVX =
            sideUnity *
            0.5;

        double determinant =
            basisU * basisVY;
        double j =
            planar.y /
            basisVY;
        double i =
            (planar.x -
             j * basisVX) /
            basisU;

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
            second ? 1f : 0f);
    }

    public Vector2 GetPlayerPoint(
        double latitude,
        double longitude)
    {
        return ProjectRelative(
            latitude,
            longitude);
    }

    public Vector2 GetRelativeScreenPoint(
        double originLatitude,
        double originLongitude,
        double latitude,
        double longitude)
    {
        Vector2 origin =
            GetPlayerPoint(
                originLatitude,
                originLongitude);
        Vector2 point =
            GetPlayerPoint(
                latitude,
                longitude);

        return
            point - origin;
    }


    public long GetTriangleId(
        double latitude,
        double longitude)
    {
        Vector3 lattice =
            GetPlayerLatticePosition(
                latitude,
                longitude);
        int i =
            (int)lattice.x;
        int j =
            (int)lattice.y;
        bool second =
            lattice.z > 0.5f;

        return EncodeTriangleId(
            i,
            j,
            second);
    }

    public Vector2 GetTriangleAnchor(
        double latitude,
        double longitude)
    {
        Vector2 planar =
            GetPlayerPoint(
                latitude,
                longitude);
        return planar;
    }

    public Vector2 GetGridPoint(
        int i,
        int j)
    {
        return new Vector2(
            i * sideUnity +
            j * sideUnity *
            0.5f,
            j * heightUnity);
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

    public void GetNeighbor(
        int i,
        int j,
        bool second,
        int index,
        out int neighborI,
        out int neighborJ,
        out bool neighborSecond)
    {
        neighborI = i;
        neighborJ = j;
        neighborSecond = second;

        if (!second)
        {
            switch (index)
            {
                case 0:
                    neighborSecond = true;
                    break;
                case 1:
                    neighborJ = j - 1;
                    neighborSecond = true;
                    break;
                case 2:
                    neighborI = i - 1;
                    neighborSecond = true;
                    break;
            }
        }
        else
        {
            switch (index)
            {
                case 0:
                    neighborSecond = false;
                    break;
                case 1:
                    neighborI = i + 1;
                    neighborSecond = false;
                    break;
                case 2:
                    neighborI = i;
                    neighborJ = j + 1;
                    neighborSecond = false;
                    break;
            }
        }
    }

    public static long EncodeTriangleId(
        int i,
        int j,
        bool second)
    {
        uint biasedI =
            unchecked(
                (uint)(i +
                       0x7fffffff));
        uint biasedJ =
            unchecked(
                (uint)(j +
                       0x7fffffff));

        return
            ((long)biasedI << 33) |
            ((long)biasedJ << 1) |
            (second ? 1L : 0L);
}

    private Vector2 ProjectRelative(
        double latitude,
        double longitude)
    {
        double lat =
            ClampLatitude(
                latitude);
        double lon =
            NormalizeLongitude(
                longitude);
        double originLat =
            ClampLatitude(
                originLatitude);
        double originLon =
            NormalizeLongitude(
                originLongitude);

        double phi =
            lat *
            Math.PI /
            180.0;
        double phi0 =
            originLat *
            Math.PI /
            180.0;
        double deltaLambda =
            (lon -
             originLon) *
            Math.PI /
            180.0;

        while (deltaLambda > Math.PI)
            deltaLambda -=
                2.0 * Math.PI;
        while (deltaLambda <
               -Math.PI)
            deltaLambda +=
                2.0 * Math.PI;

        double cosPhi =
            Math.Cos(phi);
        double sinPhi =
            Math.Sin(phi);
        double cosPhi0 =
            Math.Cos(phi0);
        double sinPhi0 =
            Math.Sin(phi0);
        double cosLambda =
            Math.Cos(deltaLambda);

        double k =
            Math.Sqrt(
                2.0 /
                (1.0 +
                 sinPhi0 *
                 sinPhi +
                 cosPhi0 *
                 cosPhi *
                 cosLambda));

        double x =
            EarthRadiusMeters *
            k *
            cosPhi *
            Math.Sin(deltaLambda);
        double y =
            EarthRadiusMeters *
            k *
            (cosPhi0 *
             sinPhi -
             sinPhi0 *
             cosPhi *
             cosLambda);

        return new Vector2(
            (float)(x /
                    UnityMetersPerTile),
            (float)(y /
                    UnityMetersPerTile));
    }

    private Vector2 InverseBasis(
        Vector2 point)
    {
        double denominator =
            sideUnity *
            heightUnity;

        if (Math.Abs(
            denominator) <
            0.0000001)
        {
            return Vector2.zero;
        }

        double j =
            point.y /
            heightUnity;
        double i =
            (point.x -
             j *
             sideUnity *
             0.5) /
            sideUnity;

        return new Vector2(
            (float)i,
            (float)j);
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
