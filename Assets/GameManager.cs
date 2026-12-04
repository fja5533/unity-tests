using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    private static GameManager _instance;

    public static GameManager Instance
    {
        get
        {
            if (_instance == null)
                Debug.LogError("GameManager is null");

            return _instance;
        }
    }

    public GameObject player;
    public GameObject trianglePrefab;
    public GameObject playerMarker;

    private MercatorTriangleGrid mapGrid;
    private OsmTileMap osmTileMap;
    private readonly Dictionary<long, GameObject> renderedTriangles = new();
    private long currentCellId = -1;
    private long lastRenderedCellId = -1;
    private double netOriginLatitude;
    private double netOriginLongitude;
    private bool markerScaleInitialized;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        mapGrid = new MercatorTriangleGrid(500.0);
        osmTileMap = gameObject.AddComponent<OsmTileMap>();
        osmTileMap.Configure(
            zoom: MercatorProjection.Zoom,
            tileRadius: 3);
    }

    private void ClearRenderedTriangles()
    {
        foreach (GameObject obj in renderedTriangles.Values)
            Destroy(obj);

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

        RenderProjectedTriangle(
            triangle,
            ToVector2(triangle.A),
            ToVector2(triangle.B),
            ToVector2(triangle.C),
            true);

        long[] neighbors =
        {
            triangle.NeighborA,
            triangle.NeighborB,
            triangle.NeighborC
        };

        foreach (long neighborId in neighbors)
        {
            GeoTriangle neighbor = mapGrid.GetTriangle(
                neighborId,
                latitude,
                longitude);
            RenderProjectedTriangle(
                neighbor,
                ToVector2(neighbor.A),
                ToVector2(neighbor.B),
                ToVector2(neighbor.C),
                false);
        }

        if (!markerScaleInitialized)
        {
            const float markerScale = 0.004f;
            playerMarker.transform.localScale =
                new Vector3(markerScale, markerScale, 1f);
            markerScaleInitialized = true;
        }
    }

    private void ShiftTriangleNet(
        double latitude,
        double longitude)
    {
        Vector2 offset =
            MercatorProjection.Project(
                latitude,
                longitude,
                netOriginLatitude,
                netOriginLongitude);
        Vector3 shift =
            new Vector3(-offset.x, -offset.y, 0f);

        foreach (GameObject triangleObject in renderedTriangles.Values)
            triangleObject.transform.position = shift;

        playerMarker.transform.position =
            new Vector3(0f, 0f, -1f);
    }

    private void RenderProjectedTriangle(
        GeoTriangle triangle,
        Vector2 a,
        Vector2 b,
        Vector2 c,
        bool isCurrent)
    {
        if (trianglePrefab == null)
        {
            Debug.LogError("Triangle Prefab has not been assigned!");
            return;
        }

        if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
            return;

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

    private static Vector2 ToVector2(Vector3 point)
    {
        return new Vector2(point.x, point.y);
    }

    private static bool IsFinite(Vector2 point)
    {
        return
            !float.IsNaN(point.x) &&
            !float.IsInfinity(point.x) &&
            !float.IsNaN(point.y) &&
            !float.IsInfinity(point.y);
    }

    private void Update()
    {
        TestScript gps = player.GetComponent<TestScript>();
        if (osmTileMap != null)
            osmTileMap.SetLocation(gps.lat, gps.lng);

        long triangleId = mapGrid.FindTriangle(gps.lat, gps.lng);
        if (triangleId < 0)
            return;

        if (triangleId != currentCellId)
        {
            currentCellId = triangleId;
            Debug.Log($"Current cell ID: {triangleId}");
        }

        if (renderedTriangles.Count == 0 ||
            triangleId != lastRenderedCellId)
        {
            lastRenderedCellId = triangleId;
            GeoTriangle triangle = mapGrid.GetTriangle(
                triangleId,
                gps.lat,
                gps.lng);
            RenderNeighborhood(
                triangle,
                gps.lat,
                gps.lng);
        }
        else
        {
            ShiftTriangleNet(gps.lat, gps.lng);
        }
    }
}
