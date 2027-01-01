using UnityEngine;

/// <summary>
/// Simple adapter for existing Race Legends vehicle telemetry.
/// Feed it values from your existing vehicle controller; do not create
/// a second speed/gear/boost calculation system.
/// </summary>
public class RaceLegendsCockpitTelemetry : MonoBehaviour
{
    [Header("Optional steering wheel")]
    public Transform steeringWheel;
    public Vector3 wheelCentreLocalRotation;
    [Range(-1f, 1f)] public float steeringInput;
    public float maxWheelAngle = 220f;

    [Header("Telemetry values (connect to existing controller)")]
    public float speedMph;
    public int gear = 1;
    [Range(0f, 1f)] public float rpmNormalised;
    [Range(0f, 1f)] public float boostNormalised;

    [Header("Optional display references")]
    public TextMesh speedText;
    public TextMesh gearText;
    public TextMesh rpmText;
    public TextMesh boostText;

    void LateUpdate()
    {
        if (steeringWheel != null)
        {
            Quaternion centre = Quaternion.Euler(wheelCentreLocalRotation);
            steeringWheel.localRotation = centre * Quaternion.Euler(0f, 0f, -steeringInput * maxWheelAngle);
        }

        if (speedText != null) speedText.text = Mathf.RoundToInt(speedMph).ToString("000");
        if (gearText != null) gearText.text = "GEAR " + gear;
        if (rpmText != null) rpmText.text = "RPM " + Mathf.RoundToInt(rpmNormalised * 100f) + "%";
        if (boostText != null) boostText.text = "BOOST " + Mathf.RoundToInt(boostNormalised * 100f) + "%";
    }

    /// <summary>
    /// Call this from the existing vehicle controller each frame.
    /// steering: -1 left, +1 right. Speed is in MPH.
    /// </summary>
    public void SetTelemetry(float speed, int currentGear, float rpm01, float boost01, float steering)
    {
        speedMph = speed;
        gear = currentGear;
        rpmNormalised = Mathf.Clamp01(rpm01);
        boostNormalised = Mathf.Clamp01(boost01);
        steeringInput = Mathf.Clamp(steering, -1f, 1f);
    }
}
