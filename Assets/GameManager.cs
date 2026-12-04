using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

public class GameManager : MonoBehaviour
{
    private const float MouseRotationDegreesPerPixel = 0.25f;
    private const float IsometricViewTiltDegrees = 60f;
    private const float ViewCameraDistance = 2.2f;
    private const float ViewFieldOfViewDegrees = 50f;
    private const int FadeRingSegments = 96;
    private const int FadeRingSteps = 24;
    private const float FadeRingInnerRadius = 2.7f;
    private const float FadeRingFadeEndRadius = 4.2f;
    private const float FadeRingOuterRadius = 6f;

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
    private Player playerState;
    private Transform mapPlaneRoot;
    private Camera mapCamera;
    private Mesh mapFadeMesh;
    private Material mapFadeMaterial;
    private readonly Dictionary<long, GameObject> renderedTriangles = new();
    private long currentCellId = -1;
    private long lastRenderedCellId = -1;
    private double netOriginLatitude;
    private double netOriginLongitude;
    private bool markerScaleInitialized;
    private bool isTopDownView;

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
        if (player == null)
        {
            Debug.LogError("Player GameObject has not been assigned.");
            return;
        }

        playerState = player.GetComponent<Player>();
        if (playerState == null)
        {
            Debug.LogError(
                "The assigned Player GameObject is missing its Player component.");
            return;
        }

        mapGrid = new MercatorTriangleGrid(500.0);

        mapPlaneRoot =
            new GameObject("Mercator Map Plane").transform;
        mapPlaneRoot.SetParent(transform, false);

        mapCamera = Camera.main;
        if (mapCamera == null)
        {
            Debug.LogError(
                "A Main Camera is required for the tilted map view.");
        }
        else
        {
            mapCamera.transform.SetParent(transform, false);
            mapCamera.transform.localScale = Vector3.one;
            mapCamera.orthographic = false;
            mapCamera.fieldOfView = ViewFieldOfViewDegrees;
            mapCamera.nearClipPlane = 0.01f;
            UpdateCameraView();
            CreateMapFadeRing();
        }

        GameObject tileMapObject = new GameObject("OSM Tile Map");
        tileMapObject.transform.SetParent(mapPlaneRoot, false);
        osmTileMap = tileMapObject.AddComponent<OsmTileMap>();
        osmTileMap.Configure(
            zoom: MercatorProjection.Zoom,
            tileRadius: 3);
    }

    private void CreateMapFadeRing()
    {
        Shader shader =
            Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null)
        {
            Debug.LogError(
                "Could not find the sprite unlit shader for the map fade.");
            return;
        }

        GameObject fadeObject = new GameObject("Map Fade Ring");
        fadeObject.transform.SetParent(mapPlaneRoot, false);
        fadeObject.transform.localPosition =
            new Vector3(0f, 0f, 0.005f);

        MeshFilter meshFilter =
            fadeObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer =
            fadeObject.AddComponent<MeshRenderer>();
        meshRenderer.sortingOrder = -5;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        mapFadeMaterial = new Material(shader);
        mapFadeMaterial.mainTexture = Texture2D.whiteTexture;
        mapFadeMaterial.color = Color.white;
        meshRenderer.sharedMaterial = mapFadeMaterial;

        int ringCount = FadeRingSteps + 2;
        int vertexCount = 1 + ringCount * FadeRingSegments;
        Vector3[] vertices = new Vector3[vertexCount];
        Color[] colors = new Color[vertexCount];
        Color background = mapCamera.backgroundColor;
        colors[0] = new Color(
            background.r,
            background.g,
            background.b,
            0f);

        for (int ring = 0; ring < ringCount; ring++)
        {
            float progress = Mathf.Min(
                ring / (float)FadeRingSteps,
                1f);
            float radius = ring <= FadeRingSteps
                ? Mathf.Lerp(
                    FadeRingInnerRadius,
                    FadeRingFadeEndRadius,
                    progress)
                : FadeRingOuterRadius;
            float alpha =
                progress * progress * (3f - 2f * progress);

            for (int segment = 0;
                 segment < FadeRingSegments;
                 segment++)
            {
                float angle =
                    segment * Mathf.PI * 2f / FadeRingSegments;
                int vertex = 1 + ring * FadeRingSegments + segment;
                vertices[vertex] = new Vector3(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius,
                    0f);
                colors[vertex] = new Color(
                    background.r,
                    background.g,
                    background.b,
                    alpha);
            }
        }

        int[] triangles = CreateFadeRingTriangles();
        mapFadeMesh = new Mesh
        {
            name = "Map Fade Ring",
            vertices = vertices,
            colors = colors,
            triangles = triangles,
            normals = CreateFadeRingNormals(vertexCount)
        };
        mapFadeMesh.RecalculateBounds();
        meshFilter.sharedMesh = mapFadeMesh;
    }

    private static int[] CreateFadeRingTriangles()
    {
        int triangleCount =
            FadeRingSegments * 3 +
            (FadeRingSteps + 1) * FadeRingSegments * 6;
        int[] triangles = new int[triangleCount];
        int index = 0;
        int firstRing = 1;

        for (int segment = 0;
             segment < FadeRingSegments;
             segment++)
        {
            int next = (segment + 1) % FadeRingSegments;
            triangles[index++] = 0;
            triangles[index++] = firstRing + next;
            triangles[index++] = firstRing + segment;
        }

        for (int ring = 0; ring < FadeRingSteps + 1; ring++)
        {
            int innerRing = 1 + ring * FadeRingSegments;
            int outerRing = innerRing + FadeRingSegments;

            for (int segment = 0;
                 segment < FadeRingSegments;
                 segment++)
            {
                int next = (segment + 1) % FadeRingSegments;
                int inner = innerRing + segment;
                int innerNext = innerRing + next;
                int outer = outerRing + segment;
                int outerNext = outerRing + next;

                triangles[index++] = inner;
                triangles[index++] = innerNext;
                triangles[index++] = outerNext;
                triangles[index++] = inner;
                triangles[index++] = outerNext;
                triangles[index++] = outer;
            }
        }

        return triangles;
    }

    private static Vector3[] CreateFadeRingNormals(int vertexCount)
    {
        Vector3[] normals = new Vector3[vertexCount];
        for (int i = 0; i < normals.Length; i++)
            normals[i] = Vector3.back;

        return normals;
    }

    private void ClearRenderedTriangles()
    {
        foreach (GameObject obj in renderedTriangles.Values)
            Destroy(obj);

        renderedTriangles.Clear();
    }

    private void RenderCurrentCell(
        GeoTriangle triangle,
        double latitude,
        double longitude)
    {
        ClearRenderedTriangles();
        netOriginLatitude = latitude;
        netOriginLongitude = longitude;

        playerMarker.SetActive(true);
        playerMarker.transform.position =
            new Vector3(0f, 0f, -0.01f);

        RenderProjectedTriangle(
            triangle,
            ToVector2(triangle.A),
            ToVector2(triangle.B),
            ToVector2(triangle.C),
            true);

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
            triangleObject.transform.localPosition = shift;

        playerMarker.transform.position =
            new Vector3(0f, 0f, -0.01f);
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
        obj.transform.SetParent(mapPlaneRoot, false);
        obj.transform.localPosition = Vector3.zero;

        TriangleRenderer renderer =
            obj.GetComponent<TriangleRenderer>();
        renderer.Initialize(
            a,
            b,
            c,
            isCurrent ? Color.white : Color.gray,
            isCurrent);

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
        if (playerState == null)
            return;

        UpdateMapRotation();
        UpdateViewModeToggle();

        if (osmTileMap != null)
            osmTileMap.SetLocation(playerState.lat, playerState.lng);

        long triangleId = mapGrid.FindTriangle(
            playerState.lat,
            playerState.lng);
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
                playerState.lat,
                playerState.lng);
            RenderCurrentCell(
                triangle,
                playerState.lat,
                playerState.lng);
        }
        else
        {
            ShiftTriangleNet(
                playerState.lat,
                playerState.lng);
        }
    }

    private void UpdateMapRotation()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.isPressed)
            return;

        playerState.RotateHeading(
            mouse.delta.ReadValue().x *
            MouseRotationDegreesPerPixel);
        UpdateCameraView();
    }

    private void UpdateViewModeToggle()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null ||
            !keyboard.spaceKey.wasPressedThisFrame)
        {
            return;
        }

        isTopDownView = !isTopDownView;
        UpdateCameraView();
    }

    private void UpdateCameraView()
    {
        if (mapCamera == null)
            return;

        float headingRadians =
            playerState.HeadingDegrees * Mathf.Deg2Rad;
        float tiltRadians =
            (isTopDownView ? 0f : IsometricViewTiltDegrees) *
            Mathf.Deg2Rad;
        Vector3 headingDirection = new Vector3(
            Mathf.Sin(headingRadians),
            Mathf.Cos(headingRadians),
            0f);
        Vector3 mapNormal = Vector3.forward;
        Vector3 cameraForward =
            headingDirection * Mathf.Sin(tiltRadians) +
            mapNormal * Mathf.Cos(tiltRadians);
        Vector3 cameraUp =
            headingDirection * Mathf.Cos(tiltRadians) -
            mapNormal * Mathf.Sin(tiltRadians);

        mapCamera.transform.localPosition =
            -headingDirection *
                (ViewCameraDistance * Mathf.Sin(tiltRadians)) -
            mapNormal *
                (ViewCameraDistance * Mathf.Cos(tiltRadians));
        mapCamera.transform.localRotation =
            Quaternion.LookRotation(cameraForward, cameraUp);
    }

    private void OnDestroy()
    {
        Destroy(mapFadeMesh);
        Destroy(mapFadeMaterial);
    }
}
