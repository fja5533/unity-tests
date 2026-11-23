using UnityEngine;

public class GeoTriangle
{
    public long Id { get; set; }
    public int Face { get; set; }

    public Vector3 A { get; set; }
    public Vector3 B { get; set; }
    public Vector3 C { get; set; }
    public float AreaMeters2 { get; set; }
    public float GroundAreaMeters2 { get; set; }

    public long NeighborA { get; set; }
    public long NeighborB { get; set; }
    public long NeighborC { get; set; }

    public Vector3 Center => (A + B + C).normalized;
}