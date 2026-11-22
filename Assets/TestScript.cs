
using UnityEngine;

public class TestScript : MonoBehaviour
{
    public float lat = 40.440624f;
    public float lng = -79.995888f;

    public float movementMeters = 100f;

    public bool moved;
    public Vector2 lastmove;

    private const float EarthRadiusMeters = 6371008.8f;

    private void Awake()
    {
        lat = 40.440624f;
        lng = -79.995888f;
    }

    void Start()
    {
        gameObject.name = "Mr. Unlimited";
    }

    void FixedUpdate()
    {
        float north = 0f;
        float east = 0f;

        if (Input.GetKey(KeyCode.W))
            north += movementMeters;

        if (Input.GetKey(KeyCode.S))
            north -= movementMeters;

        if (Input.GetKey(KeyCode.D))
            east += movementMeters;

        if (Input.GetKey(KeyCode.A))
            east -= movementMeters;

        if (north == 0 && east == 0)
        {
            moved = false;
            return;
        }

        float previousLat = lat;
        float previousLng = lng;

        double latRadians = lat * Mathf.Deg2Rad;

        lat += north / EarthRadiusMeters * Mathf.Rad2Deg;

        float longitudeScale =
            Mathf.Cos((float)(latRadians));

        if (Mathf.Abs(longitudeScale) > 0.000001f)
        {
            lng += east /
                (EarthRadiusMeters * longitudeScale) *
                Mathf.Rad2Deg;
        }

        lastmove = new Vector2(
            lat - previousLat,
            lng - previousLng
        );

        moved = true;
    }
}
