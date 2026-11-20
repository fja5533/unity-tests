public interface IGeodesicGrid
{
    long FindTriangle(double latitude, double longitude);

    GeoTriangle GetTriangle(long triangleId);
}