using System;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour {
    private static GameManager _instance;
    public static GameManager Instance {
        get {
            if(_instance == null) {
                Debug.LogError("GameManager is null");
            }
            return _instance;
        }
    }
    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public GameObject player;

    GeodesicGrid grid;

    public GameObject trianglePrefab;

    public GameObject playerMarker;

    private readonly Dictionary<long, GameObject> renderedTriangles = new();

    private readonly Dictionary<long, GeoTriangle> triangleCache = new();
    private readonly Vector2[,] facePositions = new Vector2[20, 3];
    private float netFaceSideUnity = 10f;
    private long lastRenderedTriangleId = -1;
    private int lastRenderedFace = -1;
    private double netOriginLatitude;
    private double netOriginLongitude;
    private int netOriginFace = -1;
    private Vector3 netOriginBarycentric;
    private OsmTileMap osmTileMap;
    private bool markerScaleInitialized;

    private GeoTriangle GetCachedTriangle(long id)
    {
        if (!triangleCache.TryGetValue(id, out var triangle))
        {
            triangle = grid.GetTriangle(id);
            triangleCache[id] = triangle;
        }

        return triangle;
    }


    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;

        Vector3[] vertices =
        {
            new(-1,  t,  0),
            new( 1,  t,  0),
            new(-1, -t,  0),
            new( 1, -t,  0),

            new( 0, -1,  t),
            new( 0,  1,  t),
            new( 0, -1, -t),
            new( 0,  1, -t),

            new( t,  0, -1),
            new( t,  0,  1),
            new(-t,  0, -1),
            new(-t,  0,  1)
        };

        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = vertices[i].normalized;

        grid = new GeodesicGrid(vertices, GetIcosahedronFaces(), 13400);
        const float OsmTileMetersAtZoom16 = 611.496f;
        netFaceSideUnity =
            grid.FaceEdgeMeters /
            OsmTileMetersAtZoom16;
        osmTileMap = gameObject.AddComponent<OsmTileMap>();
        osmTileMap.Configure(
            zoom: 16,
            tileRadius: 3);
    }

    private void ClearRenderedTriangles()
{
    foreach (GameObject obj in renderedTriangles.Values)
    {
            Destroy(obj);
    }

    renderedTriangles.Clear();
}

    private void RenderNeighborhood(
        GeoTriangle triangle,
        double latitude,
        double longitude)
    {
        ClearRenderedTriangles();
        netOriginLatitude = latitude;
        netOriginLongitude = longitude;

        playerMarker.SetActive(true);
        playerMarker.transform.position =
            new Vector3(0f, 0f, -1f);

        RenderTriangleMercator(
            triangle,
            latitude,
            longitude,
            true);

        long[] neighbors =
        {
            triangle.NeighborA,
            triangle.NeighborB,
            triangle.NeighborC
        };

        foreach (long id in neighbors)
        {
            if (id < 0)
                continue;

            GeoTriangle neighbor = GetCachedTriangle(id);

            RenderTriangleMercator(
                neighbor,
                latitude,
                longitude,
                false);
        }

        if (!markerScaleInitialized)
        {
            const float markerScale = 0.004f;
            playerMarker.transform.localScale = new Vector3(markerScale, markerScale, 1);
            markerScaleInitialized = true;
        }
    }

    private void BuildFaceNet(int rootFace)
    {
        float side = netFaceSideUnity;
        float height = side * Mathf.Sqrt(3f) * 0.5f;

        for (int face = 0; face < 20; face++)
        {
            facePositions[face, 0] = Vector2.zero;
            facePositions[face, 1] = Vector2.zero;
            facePositions[face, 2] = Vector2.zero;
        }

        facePositions[rootFace, 0] = Vector2.zero;
        facePositions[rootFace, 1] = new Vector2(side, 0f);
        facePositions[rootFace, 2] =
            new Vector2(side * 0.5f, height);

        Queue<int> pending = new();
        bool[] placed = new bool[20];
        placed[rootFace] = true;
        pending.Enqueue(rootFace);

        while (pending.Count > 0)
        {
            int source = pending.Dequeue();

            for (int target = 0; target < 20; target++)
            {
                if (placed[target])
                    continue;

                if (!TryPlaceAdjacentFace(
                    source,
                    target,
                    placed,
                    out bool placedFace))
                {
                    continue;
                }

                if (placedFace)
                    pending.Enqueue(target);
            }
        }
    }

    private bool TryPlaceAdjacentFace(
        int source,
        int target,
        bool[] placed,
        out bool placedFace)
    {
        placedFace = false;

        int sharedCornerCount = 0;
        int sharedSourceA = -1;
        int sharedSourceB = -1;
        int sharedTargetA = -1;
        int sharedTargetB = -1;

        for (int sourceCorner = 0; sourceCorner < 3; sourceCorner++)
        {
            int sourceVertex =
                grid.GetFaceVertexIndex(source, sourceCorner);

            for (int targetCorner = 0; targetCorner < 3; targetCorner++)
            {
                int targetVertex =
                    grid.GetFaceVertexIndex(target, targetCorner);

                if (sourceVertex != targetVertex)
                    continue;

                if (sharedCornerCount == 0)
                {
                    sharedSourceA = sourceCorner;
                    sharedTargetA = targetCorner;
                }
                else
                {
                    sharedSourceB = sourceCorner;
                    sharedTargetB = targetCorner;
                }

                sharedCornerCount++;
            }
        }

        if (sharedCornerCount != 2)
            return false;

        Vector2 sourceA =
            facePositions[source, sharedSourceA];
        Vector2 sourceB =
            facePositions[source, sharedSourceB];

        int targetOppositeCorner = -1;
        for (int corner = 0; corner < 3; corner++)
        {
            if (corner != sharedTargetA &&
                corner != sharedTargetB)
            {
                targetOppositeCorner = corner;
                break;
            }
        }

        int sourceOppositeCorner = -1;
        for (int corner = 0; corner < 3; corner++)
        {
            if (corner != sharedSourceA &&
                corner != sharedSourceB)
            {
                sourceOppositeCorner = corner;
                break;
            }
        }

        if (targetOppositeCorner < 0 ||
            sourceOppositeCorner < 0)
        {
            return false;
        }

        facePositions[target, sharedTargetA] = sourceA;
        facePositions[target, sharedTargetB] = sourceB;

        Vector2 sourceOpposite =
            facePositions[source, sourceOppositeCorner];
        facePositions[target, targetOppositeCorner] =
            ReflectAcrossLine(sourceOpposite, sourceA, sourceB);

        placed[target] = true;
        placedFace = true;
        return true;
    }

    private static Vector2 ReflectAcrossLine(
        Vector2 point,
        Vector2 lineA,
        Vector2 lineB)
    {
        Vector2 direction = (lineB - lineA).normalized;
        Vector2 toPoint = point - lineA;
        Vector2 projection =
            lineA + direction * Vector2.Dot(toPoint, direction);

        return projection * 2f - point;
    }

    private void OrientNetToNorth(
        int face,
        Vector3 faceBarycentric,
        double latitude,
        double longitude)
    {
        double lat = latitude * Mathf.Deg2Rad;
        double lon = longitude * Mathf.Deg2Rad;

        Vector3 northDirection = new Vector3(
            (float)(-Math.Sin(lat) * Math.Cos(lon)),
            (float)Math.Cos(lat),
            (float)(-Math.Sin(lat) * Math.Sin(lon)));

        Vector3 eastDirection = new Vector3(
            (float)-Math.Sin(lon),
            0f,
            (float)Math.Cos(lon));

        Vector3 a = grid.GetFaceVertex(face, 0);
        Vector3 b = grid.GetFaceVertex(face, 1);
        Vector3 c = grid.GetFaceVertex(face, 2);

        Vector3 surfacePoint =
            faceBarycentric.x * a +
            faceBarycentric.y * b +
            faceBarycentric.z * c;

        const float NorthStepMeters = 100000f;
        Vector3 tangentOffset =
            northDirection.normalized *
            NorthStepMeters;
        Vector3 nextSurfacePoint =
            surfacePoint + tangentOffset;

        Vector3 nextBarycentric =
            grid.GetFaceBarycentric(nextSurfacePoint, face);

        Vector2 currentNetPoint =
            MapBarycentric(faceBarycentric, face);
        Vector2 nextNetPoint =
            MapBarycentric(nextBarycentric, face);
        Vector2 northInNet =
            nextNetPoint - currentNetPoint;

        if (northInNet.sqrMagnitude < 0.000001f)
            return;

        Vector3 eastSurfacePoint =
            surfacePoint +
            eastDirection.normalized *
            NorthStepMeters;
        Vector3 eastBarycentric =
            grid.GetFaceBarycentric(
                eastSurfacePoint,
                face);
        Vector2 eastNetPoint =
            MapBarycentric(eastBarycentric, face);
        Vector2 eastInNet =
            eastNetPoint - currentNetPoint;

        if (eastInNet.sqrMagnitude < 0.000001f)
            return;

        float rotation =
            Mathf.PI * 0.5f -
            Mathf.Atan2(northInNet.y, northInNet.x);

        float cos = Mathf.Cos(rotation);
        float sin = Mathf.Sin(rotation);

        Vector2 eastAfterRotation =
            new Vector2(
                eastInNet.x * cos - eastInNet.y * sin,
                eastInNet.x * sin + eastInNet.y * cos);
        bool reflectEast =
            eastAfterRotation.x < 0f;

        for (int netFace = 0; netFace < 20; netFace++)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                Vector2 point =
                    facePositions[netFace, corner];
                Vector2 rotated =
                    new Vector2(
                        point.x * cos - point.y * sin,
                        point.x * sin + point.y * cos);

                facePositions[netFace, corner] =
                    reflectEast
                        ? new Vector2(-rotated.x, rotated.y)
                        : rotated;
            }
        }
    }

    private Vector2 MapBarycentric(
        Vector3 barycentric,
        int face)
    {
        Vector2 a = facePositions[face, 0];
        Vector2 b = facePositions[face, 1];
        Vector2 c = facePositions[face, 2];

        return barycentric.x * a +
               barycentric.y * b +
               barycentric.z * c;
    }

    private void RenderTriangleOnNet(
        GeoTriangle triangle,
        Vector2 anchor,
        bool isCurrent)
    {
        int face = triangle.Face;

        Vector2 a =
            MapBarycentric(
                grid.GetFaceBarycentric(triangle.A, face),
                face) -
            anchor;

        Vector2 b =
            MapBarycentric(
                grid.GetFaceBarycentric(triangle.B, face),
                face) -
            anchor;

        Vector2 c =
            MapBarycentric(
                grid.GetFaceBarycentric(triangle.C, face),
                face) -
            anchor;

        if (trianglePrefab == null)
        {
            Debug.LogError("Triangle Prefab has not been assigned!");
            return;
        }

        GameObject obj = Instantiate(trianglePrefab);
        obj.transform.position = Vector3.zero;

        TriangleRenderer renderer =
            obj.GetComponent<TriangleRenderer>();

        renderer.Initialize(
            a,
            b,
            c,
            isCurrent ? Color.yellow : Color.gray);

        renderedTriangles[triangle.Id] = obj;
    }

    private void ShiftTriangleNet(
        double originLatitude,
        double originLongitude,
        double latitude,
        double longitude)
    {
        Vector2 offset =
            MercatorProjection.Project(
                latitude,
                longitude,
                originLatitude,
                originLongitude);
        Vector3 shift =
            new Vector3(
                -offset.x,
                -offset.y,
                0f);

        foreach (GameObject triangleObject in
                 renderedTriangles.Values)
        {
            triangleObject.transform.position =
                new Vector3(
                    shift.x,
                    shift.y,
                    0f);
        }

        playerMarker.transform.position =
            new Vector3(0f, 0f, -1f);
    }

    private void RenderTriangleMercator(
        GeoTriangle triangle,
        double originLatitude,
        double originLongitude,
        bool isCurrent)
    {
        if (trianglePrefab == null)
        {
            Debug.LogError(
                "Triangle Prefab has not been assigned!");
            return;
        }

        Vector2 a =
            ProjectTrianglePoint(
                triangle.A,
                originLatitude,
                originLongitude);
        Vector2 b =
            ProjectTrianglePoint(
                triangle.B,
                originLatitude,
                originLongitude);
        Vector2 c =
            ProjectTrianglePoint(
                triangle.C,
                originLatitude,
                originLongitude);

        if (!IsFinite(a) ||
            !IsFinite(b) ||
            !IsFinite(c))
        {
            return;
        }

        GameObject obj =
            Instantiate(trianglePrefab);
        obj.transform.position =
            Vector3.zero;

        TriangleRenderer renderer =
            obj.GetComponent<TriangleRenderer>();

        renderer.Initialize(
            a,
            b,
            c,
            isCurrent
                ? Color.yellow
                : Color.gray);

        renderedTriangles[
            triangle.Id] = obj;
    }

    private static Vector2 ProjectTrianglePoint(
        Vector3 direction,
        double originLatitude,
        double originLongitude)
    {
        MercatorProjection.DirectionToGps(
            direction,
            out double latitude,
            out double longitude);

        return MercatorProjection.Project(
            latitude,
            longitude,
            originLatitude,
            originLongitude);
    }

    private static bool IsFinite(
        Vector2 point)
    {
        return
            !float.IsNaN(point.x) &&
            !float.IsInfinity(point.x) &&
            !float.IsNaN(point.y) &&
            !float.IsInfinity(point.y);
    }

    // Update is called once per frame
    void Update()
    {
        TestScript gps = player.GetComponent<TestScript>();
        if (osmTileMap != null)
        {
            osmTileMap.SetLocation(gps.lat, gps.lng);
        }

        if (renderedTriangles.Count > 0)
        {
            ShiftTriangleNet(
                netOriginLatitude,
                netOriginLongitude,
                gps.lat,
                gps.lng);
        }

            long triangleId = grid.FindTriangle(
                gps.lat,
                gps.lng);

            if (triangleId < 0)
                return;

            GeoTriangle triangle = GetCachedTriangle(triangleId);

            if (renderedTriangles.Count == 0 ||
                triangleId != lastRenderedTriangleId)
            {
                lastRenderedTriangleId = triangleId;
                RenderNeighborhood(
                    triangle,
                    gps.lat,
                    gps.lng);
            }
            else
            {
                ShiftTriangleNet(
                    netOriginLatitude,
                    netOriginLongitude,
                    gps.lat,
                    gps.lng);
            }
    }
    private int[,] GetIcosahedronFaces()
    {
        return new int[,]
        {
            // 5 faces around vertex 0
            { 0, 11, 5 },
            { 0, 5, 1 },
            { 0, 1, 7 },
            { 0, 7, 10 },
            { 0, 10, 11 },

            // 5 adjacent faces
            { 1, 5, 9 },
            { 5, 11, 4 },
            { 11, 10, 2 },
            { 10, 7, 6 },
            { 7, 1, 8 },

            // 5 faces around vertex 3
            { 3, 9, 4 },
            { 3, 4, 2 },
            { 3, 2, 6 },
            { 3, 6, 8 },
            { 3, 8, 9 },

            // 5 adjacent faces
            { 4, 9, 5 },
            { 2, 4, 11 },
            { 6, 2, 10 },
            { 8, 6, 7 },
            { 9, 8, 1 }
        };
    }
}