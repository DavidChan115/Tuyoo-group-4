using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Cloud layer parked between the directional light and the level. The visible
/// meshes hide the skybox; a shadow-only child on each cloud blocks the sunlight,
/// so the ground stays dark except where light leaks between the clouds.
/// When every star is collected and the player reaches the endpoint the bank
/// waits for the cinematic camera to find the sky, then drifts apart to both
/// sides and stays there, letting the sunlight back in.
/// </summary>
public class CloudCover : MonoBehaviour
{
    [Tooltip("Horizontal axis the clouds part along. Z matches left/right on screen during the ending cinematic.")]
    public Vector3 partAxis = Vector3.forward;

    [Tooltip("How far each half slides to its side, in metres.")]
    public float partDistance = 38f;

    [Tooltip("How many metres the clouds rise while they leave.")]
    public float riseDistance = 6f;

    [Tooltip("Seconds to hold still after the ending starts, so the cinematic camera can reach the sky first.")]
    public float startDelay = 1.5f;

    [Tooltip("Seconds the clouds take to drift apart.")]
    public float clearDuration = 7f;

    [Tooltip("Cloud colour while the world is black and white.")]
    public Color shadedColor = new Color(0.16f, 0.17f, 0.2f, 0.96f);

    [Tooltip("Cloud colour once the sunlight is back.")]
    public Color litColor = new Color(1f, 1f, 1f, 0.96f);

    [Tooltip("Opaque material used only to cast shadows. The visible cloud material does not.")]
    public Material shadowCasterMaterial;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private Transform[] clouds;
    private Vector3[] startPositions;
    private Vector3[] partDirections;
    private Renderer[] visuals;
    private MaterialPropertyBlock propertyBlock;
    private bool clearing;
    private bool cleared;
    private float clearStartTime;

    void Start()
    {
        int count = transform.childCount;
        clouds = new Transform[count];
        startPositions = new Vector3[count];
        partDirections = new Vector3[count];
        visuals = new Renderer[count];
        propertyBlock = new MaterialPropertyBlock();

        Vector3 axis = partAxis.sqrMagnitude < 0.0001f ? Vector3.forward : partAxis.normalized;
        float centre = 0f;

        for (int i = 0; i < count; i++)
        {
            clouds[i] = transform.GetChild(i);
            EnsureShadowCaster(clouds[i]);

            startPositions[i] = clouds[i].position;
            visuals[i] = clouds[i].GetComponent<Renderer>();
            centre += Vector3.Dot(startPositions[i], axis);
        }

        ApplyCloudColor(shadedColor);

        if (count > 0)
            centre /= count;

        for (int i = 0; i < count; i++)
        {
            float side = Vector3.Dot(startPositions[i], axis) - centre;
            partDirections[i] = axis * (side < 0f ? -1f : 1f);
        }
    }

    void Update()
    {
        if (clearing)
            return;

        bool allCollected = CollectableManager.Instance != null
                         && CollectableManager.Instance.AllCollected();
        bool endpointReached = FinishTrigger.EndpointReached;

        if (allCollected && endpointReached)
        {
            clearing = true;
            clearStartTime = Time.time;
        }
    }

    void LateUpdate()
    {
        if (!clearing || cleared || clouds == null)
            return;

        float elapsed = Time.time - clearStartTime - startDelay;
        if (elapsed < 0f)
            return;

        float duration = Mathf.Max(0.01f, clearDuration);
        float raw = Mathf.Clamp01(elapsed / duration);
        float t = Mathf.SmoothStep(0f, 1f, raw);

        for (int i = 0; i < clouds.Length; i++)
        {
            if (clouds[i] == null)
                continue;

            clouds[i].position = startPositions[i]
                + partDirections[i] * (partDistance * t)
                + Vector3.up * (riseDistance * t);
        }

        ApplyCloudColor(Color.Lerp(shadedColor, litColor, t));

        if (raw >= 1f)
            cleared = true;
    }

    void ApplyCloudColor(Color color)
    {
        if (visuals == null)
            return;

        // The project renders in linear space, so the inspector colour has to be
        // converted or the clouds come out far brighter than the swatch shows.
        propertyBlock.SetColor(BaseColorId, color.linear);
        foreach (Renderer visual in visuals)
        {
            if (visual != null)
                visual.SetPropertyBlock(propertyBlock);
        }
    }

    void EnsureShadowCaster(Transform cloud)
    {
        MeshRenderer visual = cloud.GetComponent<MeshRenderer>();
        if (visual != null)
            visual.shadowCastingMode = ShadowCastingMode.Off;

        if (cloud.Find("ShadowCaster") != null)
            return;

        MeshFilter meshFilter = cloud.GetComponent<MeshFilter>();
        if (meshFilter == null || meshFilter.sharedMesh == null || shadowCasterMaterial == null)
            return;

        GameObject casterObject = new GameObject("ShadowCaster");
        casterObject.transform.SetParent(cloud, false);

        MeshFilter casterFilter = casterObject.AddComponent<MeshFilter>();
        casterFilter.sharedMesh = meshFilter.sharedMesh;

        MeshRenderer casterRenderer = casterObject.AddComponent<MeshRenderer>();
        casterRenderer.sharedMaterial = shadowCasterMaterial;
        casterRenderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        casterRenderer.receiveShadows = false;
        casterRenderer.lightProbeUsage = LightProbeUsage.Off;
        casterRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }
}
