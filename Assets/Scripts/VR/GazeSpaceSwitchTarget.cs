using UnityEngine;

/// <summary>Optional gaze target that switches the active teaching space after dwell selection.</summary>
public sealed class GazeSpaceSwitchTarget : GazeTarget
{
    [SerializeField] private VRSpaceController controller;
    [SerializeField] private VRSpaceController.Space destination;

    public override void OnGazeSelected()
    {
        if (controller != null) controller.SwitchTo(destination);
    }
}
