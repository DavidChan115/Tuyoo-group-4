using UnityEngine;

/// <summary>
/// Ground marker that shows the player where to stand and which way to face.
/// While the player is on it, facing along the arrow, and still holding the
/// light, the assigned prompt is shown.
/// </summary>
public class StandHereMarker : MonoBehaviour
{
    [Header("Goal")]
    [Tooltip("Object the arrow points at. The player has to face it.")]
    [SerializeField] private Transform lookTarget;
    [Tooltip("Prompt shown while the player stands here facing the target.")]
    [SerializeField] private GameObject prompt;
    [Tooltip("How far from the centre, in metres, still counts as standing on the marker.")]
    [SerializeField] private float standRadius = 0.6f;
    [Tooltip("Degrees the player may be turned away from the arrow.")]
    [SerializeField] private float facingTolerance = 25f;

    [Header("Pulse")]
    [SerializeField] private float pulseSpeed = 2.5f;
    [Range(0f, 1f)]
    [SerializeField] private float pulseAmount = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private PlayerController player;
    private PointLightController heldLight;
    private Renderer markerRenderer;
    private MaterialPropertyBlock block;
    private Color baseColor;

    void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        // Cached now: once dropped, the light is no longer under the player.
        if (player != null)
            heldLight = player.GetComponentInChildren<PointLightController>();

        markerRenderer = GetComponent<Renderer>();
        if (markerRenderer != null)
        {
            block = new MaterialPropertyBlock();
            baseColor = markerRenderer.sharedMaterial.GetColor(BaseColorId);
        }

        if (prompt != null)
            prompt.SetActive(false);
    }

    void Update()
    {
        Pulse();

        if (prompt == null)
            return;

        bool show = player != null && player.isActiveAndEnabled && lookTarget != null
                    && (heldLight == null || heldLight.IsHeld)
                    && IsStandingOnMarker()
                    && IsFacingTarget();

        if (prompt.activeSelf != show)
            prompt.SetActive(show);
    }

    bool IsStandingOnMarker()
    {
        Vector3 offset = player.transform.position - transform.position;
        offset.y = 0f;
        return offset.magnitude <= standRadius;
    }

    bool IsFacingTarget()
    {
        Vector3 wanted = lookTarget.position - transform.position;
        Vector3 facing = player.transform.forward;
        wanted.y = 0f;
        facing.y = 0f;
        if (wanted.sqrMagnitude < 0.0001f || facing.sqrMagnitude < 0.0001f)
            return false;
        return Vector3.Angle(facing, wanted) <= facingTolerance;
    }

    void Pulse()
    {
        if (markerRenderer == null)
            return;

        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI);
        Color c = baseColor;
        c.a *= 1f - pulseAmount * wave;
        // Property blocks skip the sRGB-to-linear step a material colour gets.
        block.SetColor(BaseColorId, c.linear);
        markerRenderer.SetPropertyBlock(block);
    }
}
