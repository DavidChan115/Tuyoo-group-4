using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class FinishTrigger : MonoBehaviour
{
    public static bool EndpointReached { get; private set; }

    // True for BOTH full and half completion — blocks pause menu and other input
    // from the moment the player touches the endpoint.
    public static bool LevelEndTriggered { get; private set; }

    [Header("Scene")]
    [Tooltip("Type the exact name of the next scene (as it appears in Build Settings).")]
    public string nextSceneName;

    [Header("UI")]
    [Tooltip("Optional: assign a pre-made Canvas to override the auto-created one.")]
    [SerializeField] public GameObject uiPanel;

    [Tooltip("Canvas shown when the player reaches the endpoint but has NOT collected " +
             "all collectibles. Leave null to fall back to the normal finish canvas.")]
    [SerializeField] private GameObject incompletePanel;

    private GameObject finishCanvas;
    private bool triggered;

    void Start()
    {
        EndpointReached = false;
        LevelEndTriggered = false;

        if (uiPanel != null)
        {
            finishCanvas = uiPanel;
            WireButtons();
        }
        else
        {
            BuildFinishUI();
        }

        finishCanvas.SetActive(false);

        if (incompletePanel != null)
        {
            WireIncompleteButtons();
            incompletePanel.SetActive(false);
        }
    }

    void WireButtons()
    {
        WireButtonPanel(finishCanvas.transform);
    }

    void WireIncompleteButtons()
    {
        if (incompletePanel != null)
            WireButtonPanel(incompletePanel.transform);
    }

    void WireButtonPanel(Transform panel)
    {
        Button retryBtn = panel.Find("RetryButton")?.GetComponent<Button>();
        if (retryBtn != null) retryBtn.onClick.AddListener(Retry);

        Button nextBtn = panel.Find("NextLevelButton")?.GetComponent<Button>();
        if (nextBtn != null) nextBtn.onClick.AddListener(NextLevel);

        Button menuBtn = panel.Find("ReturnToMenuButton")?.GetComponent<Button>();
        if (menuBtn != null) menuBtn.onClick.AddListener(ReturnToMainMenu);
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || triggered)
            return;

        triggered = true;
        LevelEndTriggered = true;

        // ── Common: disable player, free cursor ──
        PlayerController controller = other.GetComponent<PlayerController>();
        if (controller != null) controller.enabled = false;

        Rigidbody rb = other.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // ── Branch: all collected vs half-complete ──
        bool allCollected = CollectableManager.Instance != null
                         && CollectableManager.Instance.AllCollected();

        if (allCollected)
        {
            // Full completion — trigger world effects + cinematic + finish UI.
            EndpointReached = true;

            PlayerPrefs.DeleteKey("LastLevel");
            PlayerPrefs.Save();

            if (EndingCinematicManager.Instance != null)
            {
                EndingCinematicManager.Instance.endUIPanel = finishCanvas;
                EndingCinematicManager.Instance.PlayEndingCinematic();
            }
            else
            {
                finishCanvas.SetActive(true);
            }
        }
        else
        {
            // Half-complete — play cinematic, then show incomplete panel.
            // EndpointReached stays false so SaturationController / RockGrow won't fire.
            GameObject panelToShow = incompletePanel != null ? incompletePanel : finishCanvas;

            if (EndingCinematicManager.Instance != null)
            {
                EndingCinematicManager.Instance.endUIPanel = panelToShow;
                EndingCinematicManager.Instance.PlayEndingCinematic();
            }
            else
            {
                panelToShow.SetActive(true);
            }
        }
    }

    public void Retry()
    {
        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        SceneTransition.Instance.FadeOutThen(() =>
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(sceneIndex);
        });
    }

    public void ReturnToMainMenu()
    {
        SceneTransition.Instance.FadeOutThen(() =>
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene("MainMenuScene");
        });
    }

    public void NextLevel()
    {
        if (string.IsNullOrEmpty(nextSceneName))
            return;

        if (SceneTransition.Instance != null)
            SceneTransition.Instance.TransitionToScene(nextSceneName, SceneTransition.GetLevelDisplayName(nextSceneName));
        else
            SceneManager.LoadScene(nextSceneName);
    }

    void BuildFinishUI()
    {
        EnsureEventSystem();

        finishCanvas = new GameObject("FinishCanvas");
        Canvas canvas = finishCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        finishCanvas.AddComponent<CanvasScaler>();
        finishCanvas.AddComponent<GraphicRaycaster>();

        GameObject panel = new GameObject("FinishPanel");
        panel.transform.SetParent(finishCanvas.transform, false);
        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = new Color(0, 0, 0, 0.75f);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.sizeDelta = Vector2.zero;

        GameObject textObj = new GameObject("FinishText");
        textObj.transform.SetParent(panel.transform, false);
        TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();
        text.text = "Level Completed";
        text.fontSize = 64;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.green;
        if (TMP_Settings.defaultFontAsset != null)
            text.font = TMP_Settings.defaultFontAsset;
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.sizeDelta = new Vector2(600, 100);
        textRect.anchoredPosition = new Vector2(0, 80);

        BuildButton(panel.transform, "RetryButton", "Retry", new Vector2(-110, -40), Retry);
        BuildButton(panel.transform, "NextLevelButton", "Next Level", new Vector2(110, -40), NextLevel);
        BuildButton(panel.transform, "ReturnToMenuButton", "Return to Menu", new Vector2(0, -110), ReturnToMainMenu);
    }

    void BuildButton(Transform parent, string name, string label, Vector2 position, UnityAction action)
    {
        GameObject buttonObj = new GameObject(name);
        buttonObj.transform.SetParent(parent, false);
        Button button = buttonObj.AddComponent<Button>();
        Image buttonImage = buttonObj.AddComponent<Image>();
        buttonImage.color = Color.white;
        RectTransform buttonRect = buttonObj.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
        buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
        buttonRect.sizeDelta = new Vector2(180, 50);
        buttonRect.anchoredPosition = position;

        GameObject buttonTextObj = new GameObject("ButtonText");
        buttonTextObj.transform.SetParent(buttonObj.transform, false);
        TextMeshProUGUI buttonText = buttonTextObj.AddComponent<TextMeshProUGUI>();
        buttonText.text = label;
        buttonText.fontSize = 24;
        buttonText.alignment = TextAlignmentOptions.Center;
        buttonText.color = Color.black;
        if (TMP_Settings.defaultFontAsset != null)
            buttonText.font = TMP_Settings.defaultFontAsset;
        RectTransform buttonTextRect = buttonTextObj.GetComponent<RectTransform>();
        buttonTextRect.anchorMin = Vector2.zero;
        buttonTextRect.anchorMax = Vector2.one;
        buttonTextRect.sizeDelta = Vector2.zero;

        button.onClick.AddListener(action);
    }

    void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<StandaloneInputModule>();
        }
    }
}
