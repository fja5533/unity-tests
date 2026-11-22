using UnityEngine;

public interface IGeodesicGrid
{
    long FindTriangle(double latitude, double longitude);
    long FindTriangle(
        double latitude,
        double longitude,
        Vector3 origin,
        Vector3 east,
        Vector3 north);

    GeoTriangle GetTriangle(long triangleId);
}