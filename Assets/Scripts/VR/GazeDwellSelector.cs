using System;
using UnityEngine;

/// <summary>
/// Ray/dwell fallback input for a phone VR viewer. The XR provider owns head pose;
/// this component only converts the center camera ray into gaze events.
/// </summary>
public sealed class GazeDwellSelector : MonoBehaviour
{
    [SerializeField] private Camera xrCamera;
    [SerializeField] private LayerMask interactionLayers = ~0;
    [SerializeField, Min(0.1f)] private float maxDistance = 8f;
    [SerializeField, Min(0.1f)] private float dwellSeconds = 1.2f;

    public event Action<IGazeTarget> GazeChanged;
    public event Action<IGazeTarget, float> GazeProgress;
    public event Action<IGazeTarget> GazeSelected;

    public bool Enabled { get; set; } = true;
    public IGazeTarget CurrentTarget => currentTarget;

    private IGazeTarget currentTarget;
    private float dwellElapsed;
    private bool selected;

    private void Update()
    {
        if (!Enabled || xrCamera == null)
        {
            SetTarget(null);
            return;
        }

        IGazeTarget hitTarget = null;
        if (Physics.Raycast(xrCamera.transform.position, xrCamera.transform.forward,
                out RaycastHit hit, maxDistance, interactionLayers, QueryTriggerInteraction.Ignore))
        {
            MonoBehaviour[] behaviours = hit.collider.GetComponentsInParent<MonoBehaviour>();
            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour is IGazeTarget target)
                {
                    hitTarget = target;
                    break;
                }
            }
        }

        if (!ReferenceEquals(hitTarget, currentTarget)) SetTarget(hitTarget);
        if (currentTarget == null || selected) return;

        dwellElapsed += Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(dwellElapsed / dwellSeconds);
        currentTarget.OnGazeProgress(progress);
        GazeProgress?.Invoke(currentTarget, progress);

        if (progress >= 1f)
        {
            selected = true; // Require leaving the target before another activation.
            currentTarget.OnGazeSelected();
            GazeSelected?.Invoke(currentTarget);
        }
    }

    private void SetTarget(IGazeTarget next)
    {
        if (ReferenceEquals(currentTarget, next)) return;
        if (currentTarget != null)
        {
            currentTarget.OnGazeChanged(false);
            currentTarget.OnGazeProgress(0f);
        }

        currentTarget = next;
        dwellElapsed = 0f;
        selected = false;

        if (currentTarget != null) currentTarget.OnGazeChanged(true);
        GazeChanged?.Invoke(currentTarget);
        GazeProgress?.Invoke(currentTarget, 0f);
    }

    private void OnDisable() => SetTarget(null);
}
