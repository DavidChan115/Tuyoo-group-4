using UnityEngine;

public class HideOnLevelEnd : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("Seconds to wait after the player reaches the endpoint before hiding.")]
    [SerializeField] private float hideDelay = 0f;

    [Tooltip("Optional: extra objects hidden alongside this one.")]
    [SerializeField] private GameObject[] alsoHide;

    private float triggerTime = -1f;

    void Update()
    {
        if (triggerTime < 0f)
        {
            if (!FinishTrigger.LevelEndTriggered)
                return;

            triggerTime = Time.time;
        }

        if (Time.time - triggerTime < hideDelay)
            return;

        foreach (GameObject target in alsoHide)
        {
            if (target != null)
                target.SetActive(false);
        }

        gameObject.SetActive(false);
    }
}
