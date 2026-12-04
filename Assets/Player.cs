
using UnityEngine;

public class Player : MonoBehaviour
{
    public float lat = 40.440624f;
    public float lng = -79.995888f;

    public float movementMeters = 100f;
    public float headingDegrees;

    public bool moved;
    public Vector2 lastmove;

    public float HeadingDegrees => headingDegrees;

    private const float EarthRadiusMeters = 6371008.8f;

    private void Awake()
    {
        lat = 40.440624f;
        lng = -79.995888f;
    }

    private void Start()
    {
        gameObject.name = "Player";
    }

    public void RotateHeading(float degrees)
    {
        headingDegrees = Mathf.Repeat(
            headingDegrees + degrees,
            360f);
    }

    private void FixedUpdate()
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

        float headingRadians =
            HeadingDegrees *
            Mathf.Deg2Rad;
        float forward = north;
        float right = east;
        north =
            forward * Mathf.Cos(headingRadians) -
            right * Mathf.Sin(headingRadians);
        east =
            forward * Mathf.Sin(headingRadians) +
            right * Mathf.Cos(headingRadians);

        float previousLat = lat;
        float previousLng = lng;

        double latitudeRadians =
            lat * Mathf.Deg2Rad;
        double longitudeRadians =
            lng * Mathf.Deg2Rad;

        double northRadians =
            north / EarthRadiusMeters;
        double eastRadians =
            east / EarthRadiusMeters;

        double angularDistance =
            Mathf.Sqrt(
                (float)(
                    northRadians * northRadians +
                    eastRadians * eastRadians));

        if (angularDistance > 0.0000001)
        {
            double bearing =
                Mathf.Atan2(
                    (float)eastRadians,
                    (float)northRadians);

            double destinationLatitude =
                Mathf.Asin(
                    (float)(
                        Mathf.Sin((float)latitudeRadians) *
                        Mathf.Cos((float)angularDistance) +
                        Mathf.Cos((float)latitudeRadians) *
                        Mathf.Sin((float)angularDistance) *
                        Mathf.Cos((float)bearing)));

            double destinationLongitude =
                longitudeRadians +
                Mathf.Atan2(
                    (float)(
                        Mathf.Sin((float)bearing) *
                        Mathf.Sin((float)angularDistance) *
                        Mathf.Cos((float)latitudeRadians)),
                    (float)(
                        Mathf.Cos((float)angularDistance) -
                        Mathf.Sin((float)latitudeRadians) *
                        Mathf.Sin((float)destinationLatitude)));

            lat =
                (float)(
                    destinationLatitude *
                    Mathf.Rad2Deg);
            lng =
                (float)(
                    destinationLongitude *
                    Mathf.Rad2Deg);
        }

        lat = Mathf.Clamp(lat, -90f, 90f);
        lng = (lng + 180f) % 360f - 180f;

        lastmove = new Vector2(
            lat - previousLat,
            lng - previousLng
        );

        moved = true;
    }
}
