using UnityEngine;

/// <summary>Subtle, inexpensive audience attention behavior; no per-frame Animator required.</summary>
public sealed class AudienceLook : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float attention = 0.82f;
    [SerializeField] private float turnSpeed = 2.5f;

    private Transform presenter;
    private Quaternion idleRotation;
    private float phase;
    private float nextUpdate;

    public void Initialize(Transform target, float phaseOffset)
    {
        presenter = target;
        phase = phaseOffset;
        idleRotation = transform.rotation;
        nextUpdate = Time.unscaledTime + (phaseOffset % 0.1f);
    }

    private void Update()
    {
        if (presenter == null || Time.unscaledTime < nextUpdate) return;
        nextUpdate = Time.unscaledTime + 0.1f;

        Vector3 direction = presenter.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;

        Quaternion look = Quaternion.LookRotation(direction.normalized, Vector3.up);
        // Mild variation keeps a crowd from moving in perfect unison.
        float sway = Mathf.Sin(Time.time * 0.65f + phase) * 2f;
        look *= Quaternion.Euler(0f, sway, 0f);
        Quaternion target = Quaternion.Slerp(idleRotation, look, attention);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, 0.1f * turnSpeed);
    }
}
