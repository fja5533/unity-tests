
using System;
using System.Collections.Generic;
using UnityEngine;

public class GeodesicGrid
{
    private readonly Vector3[] baseVertices;
    private readonly int[,] baseFaces;

    private readonly List<Vector3> vertices = new();
    private readonly Dictionary<long, GeoTriangle> triangles = new();

    private readonly Dictionary<int, List<long>> faceTriangles = new();

    public int Frequency { get; }
    public float FaceEdgeMeters { get; }
    public float TileEdgeMeters { get; }
    public float SubdivisionEdgeMeters { get; }

    public GeodesicGrid(
        Vector3[] vertices,
        int[,] faces,
        int frequency,
        float earthRadiusMeters = 6371008.8f)
    {
        if (frequency < 1)
            throw new ArgumentOutOfRangeException(nameof(frequency));

        if (vertices == null || faces == null ||
            faces.GetLength(0) != 20 ||
            faces.GetLength(1) != 3)
        {
            throw new ArgumentException("Expected an icosahedron.");
        }

        Frequency = frequency;

        baseVertices = new Vector3[vertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            baseVertices[i] =
                vertices[i].normalized * earthRadiusMeters;
        }

        baseFaces = faces;

        if (frequency <= 100)
        {
            BuildMesh();
        }
        else
        {
            // Large grids are generated on demand around the player.
            for (int face = 0; face < 20; face++)
            {
                faceTriangles[face] = new List<long>();
            }
        }

        if (baseFaces.GetLength(0) == 20)
        {
            Vector3 faceA =
                baseVertices[baseFaces[0, 0]];
            Vector3 faceB =
                baseVertices[baseFaces[0, 1]];

            FaceEdgeMeters =
                (faceB - faceA).magnitude;
        }

        TileEdgeMeters = FaceEdgeMeters / frequency;
        SubdivisionEdgeMeters = TileEdgeMeters;
    }

    // Quantized position key lets adjacent faces share vertices.
   
private struct VertexKey : System.IEquatable<VertexKey>
{
    private readonly int kind;
    private readonly int a;
    private readonly int b;
    private readonly int c;

    public VertexKey(int kind, int a, int b, int c)
    {
        this.kind = kind;
        this.a = a;
        this.b = b;
        this.c = c;
    }

    public bool Equals(VertexKey other)
    {
        return kind == other.kind &&
               a == other.a &&
               b == other.b &&
               c == other.c;
    }

    public override bool Equals(object obj)
    {
        return obj is VertexKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        return System.HashCode.Combine(kind, a, b, c);
    }
}


    private readonly Dictionary<VertexKey, int> vertexLookup = new();

    
private int GetOrAddVertex(
    int face,
    int i,
    int j,
    Vector3 position)
{
    int n = Frequency;

    int a = baseFaces[face, 0];
    int b = baseFaces[face, 1];
    int c = baseFaces[face, 2];

    VertexKey key;

    // Original icosahedron corners.
    if (i == 0 && j == 0)
        key = new VertexKey(0, a, 0, 0);
    else if (i == n && j == 0)
        key = new VertexKey(0, b, 0, 0);
    else if (i == 0 && j == n)
        key = new VertexKey(0, c, 0, 0);

    // Edge AB.
    else if (j == 0)
        key = MakeEdgeKey(a, b, i);

    // Edge AC.
    else if (i == 0)
        key = MakeEdgeKey(a, c, j);

    // Edge BC.
    else if (i + j == n)
        key = MakeEdgeKey(b, c, j);

    // Interior vertex: unique to this face.
    else
        key = new VertexKey(2, face, i, j);

    if (vertexLookup.TryGetValue(key, out int id))
        return id;

    id = vertices.Count;

    vertices.Add(position);
    vertexLookup.Add(key, id);

    return id;
}

private VertexKey MakeEdgeKey(int start, int end, int step)
{
    if (start < end)
        return new VertexKey(1, start, end, step);

    return new VertexKey(1, end, start, Frequency - step);
}


    private class TriangleRecord
    {
        public long id;
        public int face;

        public int a;
        public int b;
        public int c;

        public long neighborAB = -1;
        public long neighborBC = -1;
        public long neighborCA = -1;
    }

    private void BuildMesh()
    {
        List<TriangleRecord> records = new();

        for (int face = 0; face < 20; face++)
        {
            BuildFace(face, records);
        }

        BuildNeighbors(records);

        foreach (TriangleRecord record in records)
        {
            triangles[record.id] = new GeoTriangle
            {
                Id = record.id,
                Face = record.face,

                A = vertices[record.a],
                B = vertices[record.b],
                C = vertices[record.c],

                NeighborA = record.neighborAB,
                NeighborB = record.neighborBC,
                NeighborC = record.neighborCA
            };
        }
    }

    
private void BuildFace(
    int face,
    List<TriangleRecord> records)
{
    Vector3 a = baseVertices[baseFaces[face, 0]];
    Vector3 b = baseVertices[baseFaces[face, 1]];
    Vector3 c = baseVertices[baseFaces[face, 2]];

    float radius = baseVertices[baseFaces[face, 0]].magnitude;

    int[,] vertexIds = new int[Frequency + 1, Frequency + 1];

    for (int i = 0; i <= Frequency; i++)
    {
        for (int j = 0; j <= Frequency - i; j++)
        {
            float u = (float)i / Frequency;
            float v = (float)j / Frequency;

            Vector3 position =
                a + (b - a) * u + (c - a) * v;

            vertexIds[i, j] = GetOrAddVertex(
                face, i, j, position);
        }
    }

    List<long> ids = new();
    int localIndex = 0;

    for (int i = 0; i < Frequency; i++)
    {
        for (int j = 0; j < Frequency - i; j++)
        {
            int p00 = vertexIds[i, j];
            int p10 = vertexIds[i + 1, j];
            int p01 = vertexIds[i, j + 1];

            long id = ((long)face << 32) | (uint)localIndex++;

            records.Add(new TriangleRecord
            {
                id = id,
                face = face,
                a = p00,
                b = p10,
                c = p01
            });

            ids.Add(id);

            if (i + j < Frequency - 1)
            {
                int p11 = vertexIds[i + 1, j + 1];

                id = ((long)face << 32) | (uint)localIndex++;

                records.Add(new TriangleRecord
                {
                    id = id,
                    face = face,
                    a = p10,
                    b = p11,
                    c = p01
                });

                ids.Add(id);
            }
        }
    }

    faceTriangles[face] = ids;
}


    private static long MakeEdgeKey(int a, int b)
    {
        int min = Math.Min(a, b);
        int max = Math.Max(a, b);

        return ((long)min << 32) | (uint)max;
    }

    private void BuildNeighbors(List<TriangleRecord> records)
    {
        Dictionary<long, List<(TriangleRecord triangle, int edge)>> edges = new();

        foreach (TriangleRecord triangle in records)
        {
            AddEdge(edges, triangle, triangle.a, triangle.b, 0);
            AddEdge(edges, triangle, triangle.b, triangle.c, 1);
            AddEdge(edges, triangle, triangle.c, triangle.a, 2);
        }

       foreach (var entry in edges)
{
    if (entry.Value.Count != 2)
    {
        Debug.LogError(
            $"Edge has {entry.Value.Count} triangles. " +
            $"Vertex IDs: {entry.Key}"
        );
    }

    if (entry.Value.Count != 2)
        continue;

    var first = entry.Value[0];
    var second = entry.Value[1];

    SetNeighbor(first.triangle, first.edge, second.triangle.id);
    SetNeighbor(second.triangle, second.edge, first.triangle.id);
}
    }

    private static void AddEdge(
        Dictionary<long, List<(TriangleRecord triangle, int edge)>> edges,
        TriangleRecord triangle,
        int a,
        int b,
        int edge)
    {
        long key = MakeEdgeKey(a, b);

        if (!edges.TryGetValue(key, out var list))
        {
            list = new List<(TriangleRecord, int)>();
            edges.Add(key, list);
        }

        list.Add((triangle, edge));
    }

    private static void SetNeighbor(
        TriangleRecord triangle,
        int edge,
        long neighborId)
    {
        switch (edge)
        {
            case 0:
                triangle.neighborAB = neighborId;
                break;
            case 1:
                triangle.neighborBC = neighborId;
                break;
            case 2:
                triangle.neighborCA = neighborId;
                break;
        }
    }

    public GeoTriangle GetTriangle(long triangleId)
    {
        if (!triangles.TryGetValue(triangleId, out GeoTriangle triangle))
        {
            triangle = BuildOnDemandTriangle(triangleId);
            if (triangle == null)
                throw new ArgumentException("Invalid triangle ID.");

            triangles[triangleId] = triangle;
        }

        return triangle;
    }

    public int GetTriangleFace(long triangleId)
    {
        return GetTriangle(triangleId).Face;
    }

    private static long MakeStreamingTriangleId(
        int face,
        int i,
        int j,
        bool secondTriangle)
    {
        return
            ((long)(face & 31) << 56) |
            ((long)(i & 0xffffff) << 28) |
            ((long)(j & 0xffffff) << 1) |
            (secondTriangle ? 1L : 0L);
    }

    private GeoTriangle BuildOnDemandTriangle(long triangleId)
    {
        int face = (int)((triangleId >> 56) & 31);
        int i = (int)((triangleId >> 28) & 0xffffff);
        int j = (int)((triangleId >> 1) & 0xffffff);
        bool second = (triangleId & 1) != 0;

        if (face < 0 || face >= 20 ||
            i < 0 || j < 0 ||
            i + j >= Frequency)
        {
            return null;
        }

        Vector3 a = baseVertices[baseFaces[face, 0]];
        Vector3 b = baseVertices[baseFaces[face, 1]];
        Vector3 c = baseVertices[baseFaces[face, 2]];

        Vector3 GridPoint(int gridI, int gridJ)
        {
            float u = (float)gridI / Frequency;
            float v = (float)gridJ / Frequency;
            return a + (b - a) * u + (c - a) * v;
        }

        Vector3 pointA;
        Vector3 pointB;
        Vector3 pointC;

        if (second)
        {
            pointA = GridPoint(i + 1, j);
            pointB = GridPoint(i + 1, j + 1);
            pointC = GridPoint(i, j + 1);
        }
        else
        {
            pointA = GridPoint(i, j);
            pointB = GridPoint(i + 1, j);
            pointC = GridPoint(i, j + 1);
        }

        long[] neighbors = FindOnDemandNeighbors(
            face,
            i,
            j,
            second);

        return new GeoTriangle
        {
            Id = triangleId,
            Face = face,
            A = pointA,
            B = pointB,
            C = pointC,
            NeighborA = neighbors[0],
            NeighborB = neighbors[1],
            NeighborC = neighbors[2]
        };
    }

    private long[] FindOnDemandNeighbors(
        int face,
        int i,
        int j,
        bool second)
    {
        long[] neighbors = { -1L, -1L, -1L };
        int neighborIndex = 0;

        Vector3[] thisVertices =
            second
                ? new[]
                {
                    GetGridPoint(face, i + 1, j),
                    GetGridPoint(face, i + 1, j + 1),
                    GetGridPoint(face, i, j + 1)
                }
                : new[]
                {
                    GetGridPoint(face, i, j),
                    GetGridPoint(face, i + 1, j),
                    GetGridPoint(face, i, j + 1)
                };

        for (int candidateI = i - 2;
             candidateI <= i + 2;
             candidateI++)
        {
            for (int candidateJ = j - 2;
                 candidateJ <= j + 2;
                 candidateJ++)
            {
                if (candidateI < 0 ||
                    candidateJ < 0 ||
                    candidateI + candidateJ >= Frequency)
                {
                    continue;
                }

                for (int candidateSecond = 0;
                     candidateSecond < 2;
                     candidateSecond++)
                {
                    if (candidateI == i &&
                        candidateJ == j &&
                        candidateSecond == (second ? 1 : 0))
                    {
                        continue;
                    }

                    Vector3[] candidateVertices =
                        candidateSecond != 0
                            ? new[]
                            {
                                GetGridPoint(face, candidateI + 1, candidateJ),
                                GetGridPoint(face, candidateI + 1, candidateJ + 1),
                                GetGridPoint(face, candidateI, candidateJ + 1)
                            }
                            : new[]
                            {
                                GetGridPoint(face, candidateI, candidateJ),
                                GetGridPoint(face, candidateI + 1, candidateJ),
                                GetGridPoint(face, candidateI, candidateJ + 1)
                            };

                    int sharedVertices = 0;
                    foreach (Vector3 a in thisVertices)
                    {
                        foreach (Vector3 b in candidateVertices)
                        {
                            if (a == b)
                            {
                                sharedVertices++;
                                break;
                            }
                        }
                    }

                    if (sharedVertices == 2)
                    {
                        neighbors[neighborIndex++] =
                            MakeStreamingTriangleId(
                                face,
                                candidateI,
                                candidateJ,
                                candidateSecond != 0);

                        if (neighborIndex == 3)
                            return neighbors;
                    }
                }
            }
        }

        return neighbors;
    }

    private Vector3 GetGridPoint(
        int face,
        int i,
        int j)
    {
        Vector3 a = baseVertices[baseFaces[face, 0]];
        Vector3 b = baseVertices[baseFaces[face, 1]];
        Vector3 c = baseVertices[baseFaces[face, 2]];

        float u = (float)i / Frequency;
        float v = (float)j / Frequency;

        return a + (b - a) * u + (c - a) * v;
    }

    public bool TryGetGpsFace(
        double latitude,
        double longitude,
        out int face,
        out Vector3 barycentric)
    {
        Vector3 direction = ToDirection(latitude, longitude);

        for (face = 0; face < 20; face++)
        {
            Vector3 a = baseVertices[baseFaces[face, 0]];
            Vector3 b = baseVertices[baseFaces[face, 1]];
            Vector3 c = baseVertices[baseFaces[face, 2]];

            if (RayIntersectsTrianglePoint(
                direction,
                a,
                b,
                c,
                out Vector3 point))
            {
                barycentric = GetBarycentric(point, face);
                return true;
            }
        }

        face = -1;
        barycentric = Vector3.zero;
        return false;
    }

    public Vector3 GetFaceBarycentric(
        Vector3 point,
        int face)
    {
        return GetBarycentric(point, face);
    }

    public Vector3 GetFaceVertex(int face, int corner)
    {
        if (face < 0 || face >= 20 || corner < 0 || corner >= 3)
            throw new ArgumentOutOfRangeException();

        return baseVertices[baseFaces[face, corner]];
    }

    public int GetFaceVertexIndex(int face, int corner)
    {
        if (face < 0 || face >= 20 || corner < 0 || corner >= 3)
            throw new ArgumentOutOfRangeException();

        return baseFaces[face, corner];
    }

    private Vector3 GetBarycentric(
        Vector3 point,
        int face)
    {
        Vector3 a = baseVertices[baseFaces[face, 0]];
        Vector3 b = baseVertices[baseFaces[face, 1]];
        Vector3 c = baseVertices[baseFaces[face, 2]];

        Vector3 normal = Vector3.Cross(b - a, c - a);
        float denominator = Vector3.Dot(normal, normal);

        if (denominator <= 0.0000001f)
            return Vector3.zero;

        float aWeight = Vector3.Dot(
            Vector3.Cross(b - point, c - point),
            normal) / denominator;

        float bWeight = Vector3.Dot(
            Vector3.Cross(c - point, a - point),
            normal) / denominator;

        float cWeight = 1f - aWeight - bWeight;

        return new Vector3(aWeight, bWeight, cWeight);
    }

    public long FindTriangle(double latitude, double longitude)
    {
        Vector3 direction = ToDirection(latitude, longitude);

        if (Frequency > 100)
        {
            for (int face = 0; face < 20; face++)
            {
                Vector3 a =
                    baseVertices[baseFaces[face, 0]];
                Vector3 b =
                    baseVertices[baseFaces[face, 1]];
                Vector3 c =
                    baseVertices[baseFaces[face, 2]];

                if (!RayIntersectsTrianglePoint(
                    direction,
                    a,
                    b,
                    c,
                    out Vector3 point))
                {
                    continue;
                }

                Vector3 barycentric =
                    GetBarycentric(point, face);

                float u =
                    Mathf.Clamp01(barycentric.y) * Frequency;
                float v =
                    Mathf.Clamp01(barycentric.z) * Frequency;
                int i =
                    Mathf.Clamp(
                        Mathf.FloorToInt(u),
                        0,
                        Frequency - 1);
                int j =
                    Mathf.Clamp(
                        Mathf.FloorToInt(v),
                        0,
                        Frequency - i - 1);

                bool second =
                    (u - i) + (v - j) > 1f;

                if (second && i + j >= Frequency - 1)
                    second = false;

                long id =
                    MakeStreamingTriangleId(
                        face,
                        i,
                        j,
                        second);

                GeoTriangle triangle =
                    BuildOnDemandTriangle(id);

                if (triangle != null &&
                    RayIntersectsTriangle(
                        direction,
                        triangle.A,
                        triangle.B,
                        triangle.C))
                {
                    return id;
                }
            }

            return -1;
        }

        // Find the original icosahedron face hit by the GPS ray.
        for (int face = 0; face < 20; face++)
        {
            Vector3 a = baseVertices[baseFaces[face, 0]];
            Vector3 b = baseVertices[baseFaces[face, 1]];
            Vector3 c = baseVertices[baseFaces[face, 2]];

            if (!RayIntersectsTriangle(direction, a, b, c))
                continue;

            // Only search triangles belonging to this face.
            foreach (long id in faceTriangles[face])
            {
                GeoTriangle triangle = triangles[id];

                if (RayIntersectsTriangle(
                    direction,
                    triangle.A,
                    triangle.B,
                    triangle.C))
                {
                    return id;
                }
            }
        }

        return -1;
    }

    public long FindTriangle(
        double latitude,
        double longitude,
        Vector3 origin,
        Vector3 east,
        Vector3 north)
    {
        Vector3 point = ToDirection(latitude, longitude) *
            baseVertices[0].magnitude;

        Vector2 projectedPoint = Project(
            point,
            origin,
            east,
            north);

        if (float.IsNaN(projectedPoint.x) ||
            float.IsNaN(projectedPoint.y))
        {
            return -1;
        }

        foreach (var triangleEntry in triangles)
        {
            GeoTriangle triangle = triangleEntry.Value;

            Vector2 a = Project(triangle.A, origin, east, north);
            Vector2 b = Project(triangle.B, origin, east, north);
            Vector2 c = Project(triangle.C, origin, east, north);

            if (PointInTriangle(projectedPoint, a, b, c))
                return triangle.Id;
        }

        return -1;
    }

    private static Vector2 Project(
        Vector3 point,
        Vector3 origin,
        Vector3 east,
        Vector3 north)
    {
        Vector3 pointDirection = point.normalized;
        Vector3 originDirection = origin.normalized;

        float denominator =
            Vector3.Dot(pointDirection, originDirection);

        if (denominator <= 0.000001f)
            return new Vector2(float.NaN, float.NaN);

        float radius = origin.magnitude;

        return new Vector2(
            radius *
                Vector3.Dot(pointDirection, east) /
                denominator,
            radius *
                Vector3.Dot(pointDirection, north) /
                denominator);
    }

    private static bool PointInTriangle(
        Vector2 point,
        Vector2 a,
        Vector2 b,
        Vector2 c)
    {
        if (float.IsNaN(point.x) || float.IsNaN(point.y) ||
            float.IsNaN(a.x) || float.IsNaN(a.y) ||
            float.IsNaN(b.x) || float.IsNaN(b.y) ||
            float.IsNaN(c.x) || float.IsNaN(c.y) ||
            float.IsInfinity(point.x) || float.IsInfinity(point.y) ||
            float.IsInfinity(a.x) || float.IsInfinity(a.y) ||
            float.IsInfinity(b.x) || float.IsInfinity(b.y) ||
            float.IsInfinity(c.x) || float.IsInfinity(c.y))
        {
            return false;
        }

        float ab = (b.y - a.y) * (point.x - b.x) -
                   (b.x - a.x) * (point.y - b.y);
        float bc = (c.y - b.y) * (point.x - c.x) -
                   (c.x - b.x) * (point.y - c.y);
        float ca = (a.y - c.y) * (point.x - a.x) -
                   (a.x - c.x) * (point.y - a.y);

        const float epsilon = 0.000001f;

        bool hasNegative =
            ab < -epsilon || bc < -epsilon || ca < -epsilon;
        bool hasPositive =
            ab > epsilon || bc > epsilon || ca > epsilon;

        return !(hasNegative && hasPositive);
    }

    private static Vector3 ToDirection(
        double latitude,
        double longitude)
    {
        double lat = latitude * Math.PI / 180.0;
        double lon = longitude * Math.PI / 180.0;

        return new Vector3(
            (float)(Math.Cos(lat) * Math.Cos(lon)),
            (float)Math.Sin(lat),
            (float)(Math.Cos(lat) * Math.Sin(lon))
        ).normalized;
    }

    private static bool RayIntersectsTriangle(
        Vector3 direction,
        Vector3 a,
        Vector3 b,
        Vector3 c)
    {
        return RayIntersectsTrianglePoint(
            direction,
            a,
            b,
            c,
            out _);
    }

    private static bool RayIntersectsTrianglePoint(
        Vector3 direction,
        Vector3 a,
        Vector3 b,
        Vector3 c,
        out Vector3 point)
    {
        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;

        Vector3 pvec = Vector3.Cross(direction, edge2);

        float det = Vector3.Dot(edge1, pvec);

        if (Mathf.Abs(det) < 0.0000001f)
        {
            point = Vector3.zero;
            return false;
        }

        float invDet = 1f / det;

        Vector3 tvec = -a;

        float u = Vector3.Dot(tvec, pvec) * invDet;

        if (u < 0 || u > 1)
        {
            point = Vector3.zero;
            return false;
        }

        Vector3 qvec = Vector3.Cross(tvec, edge1);

        float v = Vector3.Dot(direction, qvec) * invDet;

        if (v < 0 || u + v > 1)
        {
            point = Vector3.zero;
            return false;
        }

        float t = Vector3.Dot(edge2, qvec) * invDet;

        if (t <= 0)
        {
            point = Vector3.zero;
            return false;
        }

        point = direction * t;
        return true;
    }
}
