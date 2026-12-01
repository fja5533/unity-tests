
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
    private readonly Dictionary<long, long[]> onDemandNeighborsCache = new();
    public int Frequency { get; }
    public float FaceEdgeMeters { get; }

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
                AreaMeters2 =
                    Vector3.Cross(
                        vertices[record.b] -
                        vertices[record.a],
                        vertices[record.c] -
                        vertices[record.a])
                        .magnitude *
                    0.5f,
                GroundAreaMeters2 =
                    CalculateSphericalArea(
                        vertices[record.a],
                        vertices[record.b],
                        vertices[record.c]),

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
            position = position.normalized * radius;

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

    public long[] GetAdjacentTriangleIds(long triangleId)
    {
        GeoTriangle triangle = GetTriangle(triangleId);

        return new[]
        {
            FindTriangleAcrossEdge(
                triangleId,
                triangle.A,
                triangle.B,
                triangle.C),
            FindTriangleAcrossEdge(
                triangleId,
                triangle.B,
                triangle.C,
                triangle.A),
            FindTriangleAcrossEdge(
                triangleId,
                triangle.C,
                triangle.A,
                triangle.B)
        };
    }

    private long FindTriangleAcrossEdge(
        long triangleId,
        Vector3 edgeStart,
        Vector3 edgeEnd,
        Vector3 oppositeVertex)
    {
        Vector3 startDirection = edgeStart.normalized;
        Vector3 endDirection = edgeEnd.normalized;
        Vector3 edgeCross =
            Vector3.Cross(
                startDirection,
                endDirection);
        float edgeCrossMagnitude =
            edgeCross.magnitude;
        if (edgeCrossMagnitude <= 0.000000000001f)
        {
            throw new InvalidOperationException(
                "Triangle edge has zero spherical length.");
        }

        Vector3 edgeNormal =
            edgeCross / edgeCrossMagnitude;
        float interiorSide =
            Vector3.Dot(
                edgeNormal,
                oppositeVertex.normalized);

        Vector3 midpoint =
            (startDirection + endDirection).normalized;
        float edgeAngleRadians =
            Mathf.Atan2(
                edgeCrossMagnitude,
                Mathf.Clamp(
                    Vector3.Dot(
                        startDirection,
                        endDirection),
                    -1f,
                    1f));
        float offsetRadians =
            Mathf.Min(
                edgeAngleRadians * 0.1f,
                0.01f);
        Vector3 outsideDirection =
            interiorSide > 0f
                ? -edgeNormal
                : edgeNormal;
        Vector3 sampleDirection =
            (midpoint * Mathf.Cos(offsetRadians) +
             outsideDirection * Mathf.Sin(offsetRadians))
            .normalized;

        MercatorProjection.DirectionToGps(
            sampleDirection,
            out double latitude,
            out double longitude);

        long adjacentId =
            FindTriangle(
                latitude,
                longitude);

        if (adjacentId < 0 ||
            adjacentId == triangleId)
        {
            throw new InvalidOperationException(
                "Could not locate the triangle across a shared edge.");
        }

        return adjacentId;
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
        float radius = a.magnitude;

        Vector3 GridPoint(int gridI, int gridJ)
        {
            float u = (float)gridI / Frequency;
            float v = (float)gridJ / Frequency;
            return (a + (b - a) * u + (c - a) * v).normalized *
                radius;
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
            AreaMeters2 =
                Vector3.Cross(
                    pointB - pointA,
                    pointC - pointA)
                    .magnitude *
                0.5f,
            GroundAreaMeters2 =
                CalculateSphericalArea(
                    pointA,
                    pointB,
                    pointC),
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
        long thisId =
            MakeStreamingTriangleId(
                face,
                i,
                j,
                second);

        if (onDemandNeighborsCache.TryGetValue(
            thisId,
            out long[] cached))
        {
            return cached;
        }

        long[] neighbors = { -1L, -1L, -1L };
        int neighborIndex = 0;

        if (!second)
        {
            TryAddNeighbor(neighbors, ref neighborIndex,
                face, i, j, true);
            TryAddNeighbor(neighbors, ref neighborIndex,
                face, i, j - 1, true);
            TryAddNeighbor(neighbors, ref neighborIndex,
                face, i - 1, j, true);
        }
        else
        {
            TryAddNeighbor(neighbors, ref neighborIndex,
                face, i, j, false);
            TryAddNeighbor(neighbors, ref neighborIndex,
                face, i + 1, j, false);
            TryAddNeighbor(neighbors, ref neighborIndex,
                face, i, j + 1, false);
        }

        onDemandNeighborsCache[thisId] =
            neighbors;
        return neighbors;
    }

    private void TryAddNeighbor(
        long[] neighbors,
        ref int neighborIndex,
        int face,
        int i,
        int j,
        bool second)
    {
        if (neighborIndex >= 3 ||
            i < 0 ||
            j < 0 ||
            i + j >= Frequency)
        {
            return;
        }

        if (second &&
            i + j + 1 >= Frequency)
        {
            return;
        }

        neighbors[neighborIndex++] =
            MakeStreamingTriangleId(
                face,
                i,
                j,
                second);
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
        latitude = Math.Max(-90.0, Math.Min(90.0, latitude));
        longitude = NormalizeLongitude(longitude);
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

    public bool TryGetLattice(
        double latitude,
        double longitude,
        out int face,
        out int i,
        out int j,
        out bool second,
        out Vector3 barycentric)
    {
        latitude = Math.Max(-90.0, Math.Min(90.0, latitude));
        longitude = NormalizeLongitude(longitude);

        Vector3 direction = ToDirection(latitude, longitude);
        face = -1;
        i = 0;
        j = 0;
        second = false;
        barycentric = Vector3.zero;

        for (int candidateFace = 0;
             candidateFace < 20;
             candidateFace++)
        {
            Vector3 a =
                baseVertices[
                    baseFaces[candidateFace, 0]];
            Vector3 b =
                baseVertices[
                    baseFaces[candidateFace, 1]];
            Vector3 c =
                baseVertices[
                    baseFaces[candidateFace, 2]];

            if (!RayIntersectsTrianglePoint(
                direction,
                a,
                b,
                c,
                out Vector3 point))
            {
                continue;
            }

            barycentric =
                GetBarycentric(
                    point,
                    candidateFace);

            double u =
                QuantizeBarycentric(
                    Mathf.Clamp01(
                        barycentric.y)) *
                Frequency;
            double v =
                QuantizeBarycentric(
                    Mathf.Clamp01(
                        barycentric.z)) *
                Frequency;

            i = Mathf.Clamp(
                Mathf.FloorToInt(
                    (float)u),
                0,
                Frequency - 1);
            j = Mathf.Clamp(
                Mathf.FloorToInt(
                    (float)v),
                0,
                Frequency - 1);

            if (i + j >= Frequency)
            {
                j = Frequency - i - 1;
            }

            j = Mathf.Max(0, j);

            double localU =
                u - i;
            double localV =
                v - j;

            const double diagonalEpsilon =
                0.0000001;

            second =
                localU + localV >
                1.0 + diagonalEpsilon &&
                i + j + 1 < Frequency;

            face = candidateFace;
            return true;
        }

        return false;
    }

    public long FindTriangle(double latitude, double longitude)
    {
        latitude = Math.Max(-90.0, Math.Min(90.0, latitude));
        longitude = NormalizeLongitude(longitude);
        Vector3 direction = ToDirection(latitude, longitude);

        if (Frequency > 100)
        {
            if (!TryGetLattice(
                latitude,
                longitude,
                out int face,
                out int i,
                out int j,
                out bool second,
                out _))
            {
                return -1;
            }

            return MakeStreamingTriangleId(
                face,
                i,
                j,
                second);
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

    private static float QuantizeBarycentric(float value)
    {
        const float precision =
            100000000f;
        return Mathf.Round(value * precision) /
            precision;
    }

    private static double NormalizeLongitude(double longitude)
    {
        longitude %= 360.0;
        if (longitude > 180.0)
            longitude -= 360.0;
        else if (longitude < -180.0)
            longitude += 360.0;
        return longitude;
    }

    private static float CalculateSphericalArea(
        Vector3 a,
        Vector3 b,
        Vector3 c)
    {
        const float EarthRadiusMeters =
            6371008.8f;

        Vector3 aDirection =
            a.normalized;
        Vector3 bDirection =
            b.normalized;
        Vector3 cDirection =
            c.normalized;

        double determinant =
            Vector3.Dot(
                Vector3.Cross(
                    aDirection,
                    bDirection),
                cDirection);

        double denominator =
            1.0 +
            Vector3.Dot(aDirection, bDirection) +
            Vector3.Dot(bDirection, cDirection) +
            Vector3.Dot(cDirection, aDirection);

        double excess =
            2.0 *
            Math.Atan2(
                determinant,
                denominator);

        return
            (float)(
                Math.Abs(excess) *
                EarthRadiusMeters *
                EarthRadiusMeters);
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

        const float edgeEpsilon = 0.000001f;

        if (u < -edgeEpsilon || u > 1f + edgeEpsilon)
        {
            point = Vector3.zero;
            return false;
        }

        Vector3 qvec = Vector3.Cross(tvec, edge1);

        float v = Vector3.Dot(direction, qvec) * invDet;

        if (v < -edgeEpsilon || u + v > 1f + edgeEpsilon)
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
