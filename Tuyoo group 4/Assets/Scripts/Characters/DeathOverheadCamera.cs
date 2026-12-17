using Unity.Cinemachine;
using UnityEngine;

// Stays directly above the player without rendering.
// On a void fall, the live character camera is moved to this overhead view and held there.
[DefaultExecutionOrder(10000)]
public class DeathOverheadCamera : MonoBehaviour
{
    public static DeathOverheadCamera Instance { get; private set; }

    const float HeightAboveHead = 8f;
    const float TransitionDuration = 0.5f;

    Transform target;
    Transform liveCamera;
    bool following = true;
    bool transitioning;
    float transitionElapsed;
    Vector3 transitionStartPosition;
    Quaternion transitionStartRotation;

    public static void Ensure(Transform player)
    {
        if (player == null)
            return;

        if (Instance == null)
        {
            var anchor = new GameObject("Death Camera");
            Instance = anchor.AddComponent<DeathOverheadCamera>();
        }

        Instance.target = player;
        Instance.Snap();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void LateUpdate()
    {
        if (target == null)
            return;

        if (following)
        {
            Snap();
            return;
        }

        if (liveCamera == null)
            return;

        if (transitioning)
        {
            transitionElapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transitionElapsed / TransitionDuration));
            liveCamera.SetPositionAndRotation(
                Vector3.Lerp(transitionStartPosition, transform.position, blend),
                Quaternion.Slerp(transitionStartRotation, transform.rotation, blend));
            if (blend >= 1f)
                transitioning = false;
            return;
        }

        liveCamera.SetPositionAndRotation(transform.position, transform.rotation);
    }

    public void TakeOver()
    {
        if (target != null)
            Snap();

        following = false;

        Camera view = FindLiveCamera();
        if (view == null)
            return;

        foreach (var brain in Object.FindObjectsByType<CinemachineBrain>(FindObjectsInactive.Include))
            brain.enabled = false;

        foreach (var virtualCamera in Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include))
            virtualCamera.enabled = false;

        view.transform.SetParent(null, true);
        view.enabled = true;
        liveCamera = view.transform;
        transitionStartPosition = liveCamera.position;
        transitionStartRotation = liveCamera.rotation;
        transitionElapsed = 0f;
        transitioning = true;

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
        {
            if (cam != view)
                cam.enabled = false;
        }
    }

    void Snap()
    {
        float head = target.position.y;
        Collider body = target.GetComponent<Collider>();
        if (body != null)
            head = body.bounds.max.y;

        transform.SetPositionAndRotation(
            new Vector3(target.position.x, head + HeightAboveHead, target.position.z),
            Quaternion.Euler(90f, 0f, 0f));
    }

    static Camera FindLiveCamera()
    {
        if (Camera.main != null && Camera.main.isActiveAndEnabled)
            return Camera.main;

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
        {
            if (cam.GetComponent<CinemachineBrain>() != null)
                return cam;
        }

        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude))
        {
            if (cam.isActiveAndEnabled)
                return cam;
        }

        return null;
    }
}
