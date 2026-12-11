using UnityEngine;

/// <summary>
/// Holds the sky dome on its night cubemap while the world is black and white.
/// Once every star is collected and the player reaches the endpoint, the dome
/// blends across to the day cubemap alongside the clouds parting.
/// </summary>
public class SkyTransition : MonoBehaviour
{
    [Tooltip("Seconds to wait after the ending starts, so the cinematic camera reaches the sky first.")]
    public float startDelay = 1.5f;

    [Tooltip("Seconds the sky takes to turn from night to day.")]
    public float transitionDuration = 8f;

    private static readonly int BlendId = Shader.PropertyToID("_Blend");

    private Material sky;
    private bool changing;
    private bool changed;
    private float changeStartTime;

    void Start()
    {
        Renderer domeRenderer = GetComponent<Renderer>();
        if (domeRenderer == null)
            return;

        // material, not sharedMaterial: the dome gets its own copy so the asset
        // keeps its night setting for the next run.
        sky = domeRenderer.material;
        sky.SetFloat(BlendId, 0f);
    }

    void Update()
    {
        if (changing || sky == null)
            return;

        bool allCollected = CollectableManager.Instance != null
                         && CollectableManager.Instance.AllCollected();
        bool endpointReached = FinishTrigger.EndpointReached;

        if (allCollected && endpointReached)
        {
            changing = true;
            changeStartTime = Time.time;
        }
    }

    void LateUpdate()
    {
        if (!changing || changed || sky == null)
            return;

        float elapsed = Time.time - changeStartTime - startDelay;
        if (elapsed < 0f)
            return;

        float raw = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, transitionDuration));
        sky.SetFloat(BlendId, Mathf.SmoothStep(0f, 1f, raw));

        if (raw >= 1f)
            changed = true;
    }
}
