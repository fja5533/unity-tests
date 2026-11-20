using System;
using UnityEngine;

public static class GeoCoordinates
{
    public static Vector3 ToDirection(
        double latitude,
        double longitude)
    {
        double lat = latitude * Mathf.Deg2Rad;
        double lon = longitude * Mathf.Deg2Rad;

        float x = (float)(Math.Cos(lat) * Math.Cos(lon));
        float y = (float)Math.Sin(lat);
        float z = (float)(Math.Cos(lat) * Math.Sin(lon));

        return new Vector3(x, y, z).normalized;
    }
}