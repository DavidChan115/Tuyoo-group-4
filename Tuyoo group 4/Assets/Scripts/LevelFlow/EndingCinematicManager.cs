using UnityEngine;
using System.Collections;

public class EndingCinematicManager : MonoBehaviour
{
    public static EndingCinematicManager Instance { get; private set; }

    [Header("Target Transform")]
    [Tooltip("An empty Transform placed in the scene that defines the final camera position and rotation.")]
    public Transform targetTransform;

    [Header("Transition Settings")]
    [Tooltip("How long the camera transition takes in seconds.")]
    public float transitionDuration = 2f;

    [Tooltip("Controls the pacing of the camera movement. The X axis is normalized time (0 to 1) and the Y axis is the blend factor.")]
    public AnimationCurve movementCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("UI")]
    [Tooltip("Reference to the ending UI panel. It stays hidden until the delay below, then fades in.")]
    public GameObject endUIPanel;

    [Tooltip("Seconds after the player reaches the endpoint before the ending UI starts fading in.")]
    public float uiAppearDelay = 2.5f;

    [Tooltip("How long the ending UI takes to fade in. Its buttons stay unclickable until the fade finishes.")]
    public float uiFadeDuration = 2f;

    private Coroutine activeTransition;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public Coroutine PlayEndingCinematic()
    {
        if (activeTransition != null)
            return activeTransition;

        activeTransition = StartCoroutine(TransitionToTarget());
        return activeTransition;
    }

    private IEnumerator TransitionToTarget()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            cam = FindObjectOfType<Camera>();
            if (cam != null)
                Debug.Log("[Cinematic] Camera.main was null, fell back to FindObjectOfType: " + cam.name);
        }

        if (cam == null)
        {
            Debug.LogWarning("[Cinematic] No camera found in the scene at all.");
            activeTransition = null;
            yield break;
        }

        Debug.Log("[Cinematic] Using camera: " + cam.name);

        if (targetTransform == null)
        {
            Debug.LogWarning("[Cinematic] Target Transform is not assigned.");
            activeTransition = null;
            yield break;
        }

        Coroutine uiFade = null;
        if (endUIPanel != null)
        {
            endUIPanel.SetActive(false);
            uiFade = StartCoroutine(ShowEndUIAfterDelay());
            Debug.Log("[Cinematic] End UI panel fades in after " + uiAppearDelay + "s.");
        }

        PlayerController playerController = FindObjectOfType<PlayerController>();
        if (playerController != null)
        {
            playerController.enabled = false;
            Debug.Log("[Cinematic] Disabled PlayerController on " + playerController.name);
        }
        else
        {
            Debug.Log("[Cinematic] PlayerController not found via FindObjectOfType (may already be disabled).");
        }

        cam.transform.SetParent(null);

        Behaviour brain = cam.GetComponent("CinemachineBrain") as Behaviour;
        if (brain != null)
        {
            brain.enabled = false;
            Debug.Log("[Cinematic] Disabled CinemachineBrain on camera.");
        }
        else
        {
            Debug.LogWarning("[Cinematic] No CinemachineBrain found on camera — if a Cinemachine virtual camera is active it may fight this transition.");
        }

        Vector3 startPosition = cam.transform.position;
        Quaternion startRotation = cam.transform.rotation;

        Debug.Log("[Cinematic] Camera start pos: " + startPosition + " rot: " + startRotation.eulerAngles);
        Debug.Log("[Cinematic] Camera target pos: " + targetTransform.position + " rot: " + targetTransform.rotation.eulerAngles);
        Debug.Log("[Cinematic] Duration: " + transitionDuration + "s. Beginning transition loop.");

        float elapsed = 0f;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / transitionDuration);
            float curveValue = movementCurve.Evaluate(normalizedTime);

            cam.transform.position = Vector3.Lerp(startPosition, targetTransform.position, curveValue);
            cam.transform.rotation = Quaternion.Slerp(startRotation, targetTransform.rotation, curveValue);

            yield return null;
        }

        cam.transform.position = targetTransform.position;
        cam.transform.rotation = targetTransform.rotation;

        Debug.Log("[Cinematic] Transition complete.");

        if (uiFade != null)
            yield return uiFade;

        activeTransition = null;
    }

    private IEnumerator ShowEndUIAfterDelay()
    {
        if (uiAppearDelay > 0f)
            yield return new WaitForSeconds(uiAppearDelay);

        yield return FadeInEndUI();
    }

    private IEnumerator FadeInEndUI()
    {
        CanvasGroup group = endUIPanel.GetComponent<CanvasGroup>();
        if (group == null)
            group = endUIPanel.AddComponent<CanvasGroup>();

        group.alpha = 0f;
        // The panel is clickable only once it is fully visible.
        group.interactable = false;
        group.blocksRaycasts = false;
        endUIPanel.SetActive(true);

        Debug.Log("[Cinematic] End UI panel fading in over " + uiFadeDuration + "s.");

        float elapsed = 0f;
        while (elapsed < uiFadeDuration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / uiFadeDuration));
            yield return null;
        }

        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;

        Debug.Log("[Cinematic] End UI panel shown and interactive.");
    }
}
