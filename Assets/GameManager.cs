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

    private const float MapScale = 0.001f;

    private readonly Dictionary<long, GeoTriangle> triangleCache = new();

    private Vector3 mapEast;
    private Vector3 mapNorth;
    private Vector3 mapOrigin;
    private bool mapBasisInitialized;

    private GeoTriangle GetCachedTriangle(long id)
    {
        if (!triangleCache.TryGetValue(id, out var triangle))
        {
            triangle = grid.GetTriangle(id);
            triangleCache[id] = triangle;
        }

        return triangle;
    }

    private void InitializeMapBasis(
    double latitude,
    double longitude)
{
    GeoProjection.GetBasis(
        latitude,
        longitude,
        out mapOrigin,
        out mapEast,
        out mapNorth
    );

    mapBasisInitialized = true;
}

    
    private void RenderTriangle(
        GeoTriangle triangle,
        Vector3 origin,
        Vector3 east,
        Vector3 north,
        bool isCurrent)
    {
         if (trianglePrefab == null)
    {
        Debug.LogError("Triangle Prefab has not been assigned!");
        return;
    }
        Vector2 a = GeoProjection.Project(
            triangle.A, origin, east, north, MapScale);

        Vector2 b = GeoProjection.Project(
            triangle.B, origin, east, north, MapScale);

        Vector2 c = GeoProjection.Project(
            triangle.C, origin, east, north, MapScale);

        if (float.IsNaN(a.x) || float.IsNaN(a.y) ||
            float.IsNaN(b.x) || float.IsNaN(b.y) ||
            float.IsNaN(c.x) || float.IsNaN(c.y) ||
            float.IsInfinity(a.x) || float.IsInfinity(a.y) ||
            float.IsInfinity(b.x) || float.IsInfinity(b.y) ||
            float.IsInfinity(c.x) || float.IsInfinity(c.y))
        {
            return;
        }

        GameObject obj = Instantiate(trianglePrefab);
        obj.transform.position = Vector3.zero;

        TriangleRenderer renderer =
            obj.GetComponent<TriangleRenderer>();

        renderer.Initialize(
            a, b, c,
            isCurrent ? Color.yellow : Color.gray
        );

        renderedTriangles[triangle.Id] = obj;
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

        grid = new GeodesicGrid(vertices, GetIcosahedronFaces(), 10);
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

    if (!mapBasisInitialized)
    {
        InitializeMapBasis(latitude, longitude);
    }

    RenderTriangle(
        triangle,
        mapOrigin,
        mapEast,
        mapNorth,
        true
    );

    long[] neighbors =
    {
        triangle.NeighborA,
        triangle.NeighborB,
        triangle.NeighborC
    };

    foreach (long id in neighbors)
    {
        GeoTriangle neighbor = GetCachedTriangle(id);

        RenderTriangle(
            neighbor,
            mapOrigin,
            mapEast,
            mapNorth,
            false
        );
    }
    Vector2 markerPosition = GeoProjection.ProjectGps(
    latitude,
    longitude,
    mapOrigin,
    mapEast,
    mapNorth,
    MapScale
);

playerMarker.transform.position = new Vector3(
    markerPosition.x,
    markerPosition.y,
    -1f
);
}

    // Update is called once per frame
    void Update()
    {
        TestScript gps = player.GetComponent<TestScript>();

            if (!mapBasisInitialized)
            {
                InitializeMapBasis(gps.lat, gps.lng);
            }

            long triangleId = grid.FindTriangle(
                gps.lat,
                gps.lng,
                mapOrigin,
                mapEast,
                mapNorth
            );

            GeoTriangle triangle = GetCachedTriangle(triangleId);

            Debug.Log($"Current triangle: {triangle.Id}");
            Debug.Log($"Neighbor A: {triangle.NeighborA}");
            Debug.Log($"Neighbor B: {triangle.NeighborB}");
            Debug.Log($"Neighbor C: {triangle.NeighborC}");
            
    
            RenderNeighborhood(
                triangle,
                gps.lat,
                gps.lng);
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