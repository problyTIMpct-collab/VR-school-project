using UnityEngine;

/// <summary>Stable interaction boundary for gaze. Implement selection in the owning feature.</summary>
public interface IGazeTarget
{
    Transform GazeTransform { get; }
    void OnGazeChanged(bool isTarget);
    void OnGazeProgress(float normalizedProgress);
    void OnGazeSelected();
}

/// <summary>Convenience component for scene objects; extend or replace for feature-specific behavior.</summary>
public class GazeTarget : MonoBehaviour, IGazeTarget
{
    [SerializeField] private Transform gazeTransform;

    public Transform GazeTransform => gazeTransform != null ? gazeTransform : transform;

    public virtual void OnGazeChanged(bool isTarget) { }
    public virtual void OnGazeProgress(float normalizedProgress) { }
    public virtual void OnGazeSelected() { }
}
