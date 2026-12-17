using UnityEngine;

/// <summary>
/// Interaction prompt pinned above an object in the world but drawn on a
/// screen-space overlay canvas, so it is never hidden behind the character,
/// keeps a fixed on-screen size, and is not greyed out by post-processing.
/// Showing and hiding is left to whoever owns the prompt (e.g. PushableObject).
///
/// Do not leave this canvas parented under the 3D object. Overlay UI lives in
/// screen-pixel space, so Unity's Move tool (Center) treats that as the
/// selection bounds and the handle appears far from the mesh. This script
/// keeps the prompt at the scene root and follows <see cref="target"/> instead.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(Canvas))]
[DefaultExecutionOrder(1000)]
public class FloatingPrompt : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("Object the prompt floats above. Defaults to the parent it was placed under.")]
    [SerializeField] private Transform target;
    [Tooltip("UI element moved to sit over the target.")]
    [SerializeField] private RectTransform follower;
    [Tooltip("Metres between the top of the target and the prompt.")]
    [SerializeField] private float heightAboveTarget = 0.25f;
    [Tooltip("Tall objects anchor no higher than this above their base, so the prompt stays in view instead of floating above a pillar.")]
    [SerializeField] private float maxAnchorHeight = 2f;

    [Header("Fade In")]
    [SerializeField] private float fadeInDuration = 0.15f;

    private CanvasGroup group;
    private Camera cachedCamera;
    private float shownAt;
    private bool fadeComplete;

    // Local to the target so the world anchor does not re-sample collider
    // bounds every frame (those can drift when physics or the player nudge
    // the object, which shows up as the prompt buzzing in place).
    private Vector3 localAnchor;
    private bool hasLocalAnchor;

    public Transform Target => target;

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        CacheLocalAnchor();
    }

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        DetachFromTargetHierarchy();
    }

    void OnEnable()
    {
        DetachFromTargetHierarchy();

        if (!Application.isPlaying)
            return;

        shownAt = Time.unscaledTime;
        fadeComplete = fadeInDuration <= 0f;
        if (group != null)
            group.alpha = fadeComplete ? 1f : 0f;

        // After every camera finishes moving in LateUpdate, so WorldToScreen
        // uses the same pose the frame will render. Without this the third-
        // person camera and this script fight over order and the prompt
        // orbits the object instead of sitting still above it.
        Camera.onPreCull += OnCameraPreCull;
        ProjectOntoScreen();
        UpdateFade();
    }

    void OnDisable()
    {
        if (Application.isPlaying)
            Camera.onPreCull -= OnCameraPreCull;
    }

    void LateUpdate()
    {
        if (!Application.isPlaying)
            return;

        // Fallback when PreCull does not run (paused Step, some editor paths).
        // Execution order keeps this after the third-person camera.
        ProjectOntoScreen();
        UpdateFade();
    }

    void OnCameraPreCull(Camera cam)
    {
        if (cam == null || !cam.isActiveAndEnabled || cam.targetTexture != null)
            return;

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
            cachedCamera = FindViewCamera();

        if (cam != cachedCamera)
            return;

        ProjectOntoScreen();
    }

    // Overlay canvases must not stay under gameplay objects: their RectTransform
    // is in screen pixels, and that pulls the editor Move gizmo away from the mesh.
    void DetachFromTargetHierarchy()
    {
        bool changed = false;
        if (target == null && transform.parent != null)
        {
            target = transform.parent;
            changed = true;
        }

        if (transform.parent != null)
        {
            transform.SetParent(null, false);
            changed = true;
        }

#if UNITY_EDITOR
        // In edit mode the new target has to be saved with the scene, or it is
        // lost on reload and the prompt no longer knows which object it follows.
        if (changed && !Application.isPlaying)
        {
            UnityEditor.EditorUtility.SetDirty(this);
            if (gameObject.scene.IsValid())
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }
#endif

        // Overlay root pose is unused until ProjectOntoScreen runs; reset so the
        // stray screen-space position cannot affect editor gizmos or bounds.
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        CacheLocalAnchor();
    }

    void CacheLocalAnchor()
    {
        hasLocalAnchor = false;
        if (target == null)
            return;

        Collider col = target.GetComponentInChildren<Collider>();
        Renderer rend = target.GetComponentInChildren<Renderer>();

        Vector3 worldTop;
        if (col != null || rend != null)
        {
            Bounds b = col != null ? col.bounds : rend.bounds;
            float y = Mathf.Min(b.max.y, b.min.y + maxAnchorHeight);
            worldTop = new Vector3(b.center.x, y, b.center.z);
        }
        else
        {
            worldTop = target.position;
        }

        localAnchor = target.InverseTransformPoint(worldTop);
        hasLocalAnchor = true;
    }

    void ProjectOntoScreen()
    {
        if (target == null)
        {
            if (follower != null && follower.gameObject.activeSelf)
                follower.gameObject.SetActive(false);
            return;
        }

        if (follower == null)
            return;

        if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
            cachedCamera = FindViewCamera();
        if (cachedCamera == null)
            return;

        Vector3 worldPoint = hasLocalAnchor
            ? target.TransformPoint(localAnchor)
            : target.position;
        worldPoint += Vector3.up * heightAboveTarget;

        Vector3 screenPoint = cachedCamera.WorldToScreenPoint(worldPoint);
        bool inFront = screenPoint.z > 0f;
        if (follower.gameObject.activeSelf != inFront)
            follower.gameObject.SetActive(inFront);

        if (inFront)
        {
            // Whole pixels kill the 1-pixel shimmer you get when the camera
            // orbit lands between two screen samples.
            follower.position = new Vector3(
                Mathf.Round(screenPoint.x),
                Mathf.Round(screenPoint.y),
                0f);
        }
    }

    void UpdateFade()
    {
        if (fadeComplete || group == null)
            return;

        float t = Mathf.Clamp01((Time.unscaledTime - shownAt) / fadeInDuration);
        group.alpha = t;
        if (t >= 1f)
            fadeComplete = true;
    }

    // Not every scene tags its gameplay camera MainCamera, so fall back to the
    // enabled camera drawn last, which is the one the player sees.
    static Camera FindViewCamera()
    {
        if (Camera.main != null)
            return Camera.main;

        Camera best = null;
        foreach (Camera c in Camera.allCameras)
        {
            if (c.targetTexture != null)
                continue;
            if (best == null || c.depth > best.depth)
                best = c;
        }
        return best;
    }
}
