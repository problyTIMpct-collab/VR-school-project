using UnityEngine;

/// <summary>On-device diagnostic for checking that the XR provider updates the head camera pose.</summary>
public sealed class HeadTrackingCheck : MonoBehaviour
{
    [SerializeField] private Transform xrCamera;
    [SerializeField, Min(0.1f)] private float reportEverySeconds = 2f;
    [SerializeField, Min(0.1f)] private float movementThresholdDegrees = 1f;

    private Quaternion previousRotation;
    private Quaternion startRotation;
    private float nextReport;
    private float totalAngularTravel;
    private float maxFrameDelta;
    private int samples;

    private void Start()
    {
        if (xrCamera == null) xrCamera = transform;
        previousRotation = startRotation = xrCamera.rotation;
        nextReport = Time.unscaledTime + reportEverySeconds;
        Debug.Log("[HeadTrackingCheck] Started. Look left/right/up/down, then recenter using the Cardboard action.");
    }

    private void Update()
    {
        Quaternion current = xrCamera.rotation;
        float delta = Quaternion.Angle(previousRotation, current);
        totalAngularTravel += delta;
        maxFrameDelta = Mathf.Max(maxFrameDelta, delta);
        samples++;
        previousRotation = current;

        if (Time.unscaledTime >= nextReport)
        {
            float fromStart = Quaternion.Angle(startRotation, current);
            string state = fromStart >= movementThresholdDegrees || totalAngularTravel >= movementThresholdDegrees
                ? "POSE_UPDATING" : "WAITING_FOR_HEAD_MOVEMENT";
            Debug.Log($"[HeadTrackingCheck] {state} | poseChange={fromStart:F1}° | accumulated={totalAngularTravel:F1}° | maxFrameStep={maxFrameDelta:F2}° | samples={samples}");
            nextReport = Time.unscaledTime + reportEverySeconds;
        }
    }

    /// <summary>Call from a debug UI button after the viewer's recenter action.</summary>
    public void ResetMeasurement()
    {
        startRotation = previousRotation = xrCamera != null ? xrCamera.rotation : transform.rotation;
        totalAngularTravel = 0f;
        maxFrameDelta = 0f;
        samples = 0;
        Debug.Log("[HeadTrackingCheck] Measurement reset.");
    }
}
