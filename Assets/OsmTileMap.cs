using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class OsmTileMap : MonoBehaviour
{
    private const float EarthCircumferenceMeters = 40075016.68557849f;
    private const int TileSizePixels = 256;

    private readonly Dictionary<string, Texture2D> textureCache = new();
    private readonly Dictionary<string, GameObject> renderedTiles = new();
    private readonly HashSet<string> loadingTiles = new();

    private int zoom = 14;
    private int tileRadius = 3;
    private float unityPerMeter = 1f;
    private const float UnityUnitsPerOsmTile = 1f;

    private double latitude;
    private double longitude;
    private bool locationInitialized;
    private string lastLocationKey;

    public void Configure(
        int zoom,
        int tileRadius,
        float unityPerMeter)
    {
        this.zoom = Mathf.Clamp(zoom, 0, 19);
        this.tileRadius = Mathf.Max(1, tileRadius);
        this.unityPerMeter = unityPerMeter;

        if (locationInitialized)
            RefreshTiles();
    }

    public void SetLocation(
        double latitude,
        double longitude)
    {
        this.latitude = latitude;
        this.longitude = longitude;
        locationInitialized = true;

        string key =
            GetTileX(latitude, longitude).ToString() + ":" +
            GetTileY(latitude, longitude).ToString();

        if (key == lastLocationKey)
        {
            UpdateExistingTilePositions(
                GetTileX(latitude, longitude),
                GetTileY(latitude, longitude));
            return;
        }

        lastLocationKey = key;
        RefreshTiles();
    }

    private void RefreshTiles()
    {
        int centerX = GetTileX(latitude, longitude);
        int centerY = GetTileY(latitude, longitude);
        int tileCount = 1 << zoom;

        HashSet<string> wanted = new();

        for (int y = centerY - tileRadius;
             y <= centerY + tileRadius;
             y++)
        {
            if (y < 0 || y >= tileCount)
                continue;

            for (int x = centerX - tileRadius;
                 x <= centerX + tileRadius;
                 x++)
            {
                int wrappedX =
                    (x % tileCount + tileCount) % tileCount;
                string key =
                    wrappedX + ":" + y + ":" + zoom;
                wanted.Add(key);

                if (!renderedTiles.ContainsKey(key) &&
                    !loadingTiles.Contains(key))
                {
                    StartCoroutine(
                        DownloadTile(wrappedX, y, zoom, key));
                }
            }
        }

        List<string> stale = new();
        foreach (var entry in renderedTiles)
        {
            if (!wanted.Contains(entry.Key))
                stale.Add(entry.Key);
        }

        foreach (string key in stale)
        {
            Destroy(renderedTiles[key]);
            renderedTiles.Remove(key);
        }

        UpdateExistingTilePositions(centerX, centerY);
    }

    private IEnumerator DownloadTile(
        int tileX,
        int tileY,
        int tileZoom,
        string key)
    {
        loadingTiles.Add(key);

        string url =
            "https://tile.openstreetmap.org/" +
            tileZoom + "/" +
            tileX + "/" +
            tileY + ".png";

        using UnityWebRequest request =
            UnityWebRequestTexture.GetTexture(url);
        request.SetRequestHeader(
            "User-Agent",
            "Unity-Icosahedron-Grid/1.0");
        request.timeout = 15;

        yield return request.SendWebRequest();

        loadingTiles.Remove(key);

        if (request.result ==
                UnityWebRequest.Result.ConnectionError ||
            request.result ==
                UnityWebRequest.Result.ProtocolError)
        {
            Debug.LogWarning(
                "OSM tile download failed: " +
                key + " " + request.error);
            yield break;
        }

        Texture2D texture =
            DownloadHandlerTexture.GetContent(request);

        if (texture == null)
            yield break;

        texture.wrapMode = TextureWrapMode.Clamp;
        textureCache[key] = texture;

        CreateTileGameObject(
            key,
            tileX,
            tileY,
            tileZoom,
            texture);
        UpdateExistingTilePositions(
            GetTileX(latitude, longitude),
            GetTileY(latitude, longitude));
    }

    private void CreateTileGameObject(
        string key,
        int tileX,
        int tileY,
        int tileZoom,
        Texture2D texture)
    {
        Sprite sprite = Sprite.Create(
            texture,
            new Rect(
                0,
                0,
                texture.width,
                texture.height),
            new Vector2(0.5f, 0.5f),
            TileSizePixels);

        GameObject tile =
            new("OSM_" + key);
        tile.transform.SetParent(transform);

        SpriteRenderer renderer =
            tile.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = -10;
        renderer.color = Color.white;

        renderedTiles[key] = tile;
        Debug.Log("Loaded OSM tile " + key);
    }

    private void UpdateExistingTilePositions(
        int centerTileX,
        int centerTileY)
    {
        if (!locationInitialized)
            return;

        double playerPixelX =
            LongitudeToPixelX(longitude, zoom);
        double playerPixelY =
            LatitudeToPixelY(latitude, zoom);

        double metersPerPixel =
            EarthCircumferenceMeters /
            (double)(TileSizePixels * (1 << zoom));
        metersPerPixel = Math.Max(
            metersPerPixel,
            0.000001);

        foreach (var entry in renderedTiles)
        {
            string[] parts = entry.Key.Split(':');
            int tileX = int.Parse(parts[0]);
            int tileY = int.Parse(parts[1]);

            double tileCenterPixelX =
                tileX * TileSizePixels +
                TileSizePixels * 0.5;
            double tileCenterPixelY =
                tileY * TileSizePixels +
                TileSizePixels * 0.5;

            double deltaPixelX =
                tileCenterPixelX - playerPixelX;
            double worldPixelWidth =
                TileSizePixels * (double)(1 << zoom);

            if (deltaPixelX > worldPixelWidth * 0.5)
                deltaPixelX -= worldPixelWidth;
            else if (deltaPixelX < -worldPixelWidth * 0.5)
                deltaPixelX += worldPixelWidth;

            double deltaPixelY =
                playerPixelY - tileCenterPixelY;

            float size =
                UnityUnitsPerOsmTile;

            entry.Value.transform.position =
                new Vector3(
                    (float)(deltaPixelX /
                        TileSizePixels),
                    (float)(deltaPixelY /
                        TileSizePixels),
                    1f);

            entry.Value.transform.localScale =
                Vector3.one * size;
        }
    }

    private int GetTileX(
        double latitude,
        double longitude)
    {
        double normalized =
            (longitude + 180.0) / 360.0;
        int count = 1 << zoom;
        return (int)Math.Floor(normalized * count);
    }

    private int GetTileY(
        double latitude,
        double longitude)
    {
        double lat =
            Math.Max(
                -85.05112878,
                Math.Min(
                    85.05112878,
                    latitude));
        double sinLat = Math.Sin(
            lat * Math.PI / 180.0);
        double normalized =
            0.5 -
            Math.Log(
                (1.0 + sinLat) /
                (1.0 - sinLat)) /
            (4.0 * Math.PI);
        int count = 1 << zoom;
        return (int)Math.Floor(normalized * count);
    }

    private static double LongitudeToPixelX(
        double longitude,
        int zoom)
    {
        int count = 1 << zoom;
        return
            (longitude + 180.0) /
            360.0 *
            TileSizePixels *
            count;
    }

    private static double LatitudeToPixelY(
        double latitude,
        int zoom)
    {
        double lat =
            Math.Max(
                -85.05112878,
                Math.Min(
                    85.05112878,
                    latitude));
        double sinLat = Math.Sin(
            lat * Math.PI / 180.0);
        int count = 1 << zoom;
        return
            (0.5 -
             Math.Log(
                 (1.0 + sinLat) /
                 (1.0 - sinLat)) /
             (4.0 * Math.PI)) *
            TileSizePixels *
            count;
    }

    public static Vector2 GetUnityOffset(
        double originLatitude,
        double originLongitude,
        double latitude,
        double longitude,
        int zoom)
    {
        double originPixelX =
            LongitudeToPixelX(originLongitude, zoom);
        double originPixelY =
            LatitudeToPixelY(originLatitude, zoom);
        double playerPixelX =
            LongitudeToPixelX(longitude, zoom);
        double playerPixelY =
            LatitudeToPixelY(latitude, zoom);

        double wrappedWorldPixelWidth =
            TileSizePixels *
            (double)(1 << zoom);
        double eastPixels =
            playerPixelX - originPixelX;

        if (eastPixels >
            wrappedWorldPixelWidth * 0.5)
        {
            eastPixels -= wrappedWorldPixelWidth;
        }
        else if (eastPixels <
            -wrappedWorldPixelWidth * 0.5)
        {
            eastPixels += wrappedWorldPixelWidth;
        }

        double northPixels =
            originPixelY - playerPixelY;

        return new Vector2(
            (float)(eastPixels / TileSizePixels),
            (float)(northPixels / TileSizePixels));
    }

    private void OnDestroy()
    {
        foreach (Texture2D texture in textureCache.Values)
        {
            if (texture != null)
                Destroy(texture);
        }

        textureCache.Clear();
    }
}
