using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class SceneTransition : MonoBehaviour
{
    public static SceneTransition Instance
    {
        get
        {
            if (_instance == null)
            {
                GameObject obj = new GameObject("SceneTransition");
                _instance = obj.AddComponent<SceneTransition>();
            }
            return _instance;
        }
        private set { _instance = value; }
    }
    private static SceneTransition _instance;

    [Header("Timing")]
    public float fadeInDuration = 1f;
    public float holdDuration = 2f;
    public float fadeOutDuration = 1f;

    const float ButtonFadeDuration = 0.8f;

    private Canvas canvas;
    private Image blackOverlay;
    private TextMeshProUGUI levelText;
    private bool fading;

    void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlay();
    }

    void BuildOverlay()
    {
        GameObject canvasObj = new GameObject("TransitionCanvas");
        canvasObj.transform.SetParent(transform);
        canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        canvasObj.AddComponent<CanvasScaler>();
        canvasObj.AddComponent<GraphicRaycaster>();

        GameObject overlayObj = new GameObject("BlackOverlay");
        overlayObj.transform.SetParent(canvasObj.transform, false);
        blackOverlay = overlayObj.AddComponent<Image>();
        blackOverlay.color = Color.clear;
        RectTransform overlayRect = overlayObj.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.sizeDelta = Vector2.zero;

        GameObject textObj = new GameObject("LevelText");
        textObj.transform.SetParent(canvasObj.transform, false);
        levelText = textObj.AddComponent<TextMeshProUGUI>();
        levelText.fontSize = 48;
        levelText.alignment = TextAlignmentOptions.Center;
        levelText.color = new Color(1, 1, 1, 0);
        if (TMP_Settings.defaultFontAsset != null)
            levelText.font = TMP_Settings.defaultFontAsset;
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.sizeDelta = new Vector2(1200, 100);
        textRect.anchoredPosition = Vector2.zero;

        canvasObj.SetActive(false);
    }

    public static string GetLevelDisplayName(string sceneName)
    {
        switch (ResolveSceneName(sceneName))
        {
            case "Tutorial": return "Tutorial: Step on the Shadow";
            case "Level 1":  return "Level 1: Multi Shadows";
            case "Level 2":  return "Level 2: Movable Objects";
            case "Level 3":  return "Level 3: Mirror Reflection";
            case "Level 4":  return "Level 4: Chain Reflection";
            default:         return sceneName;
        }
    }

    // Saves written before the scenes were renamed still hold the old names,
    // so map those onto the current ones rather than failing to load.
    public static string ResolveSceneName(string sceneName)
    {
        switch (sceneName)
        {
            case "SampleScene": return "Tutorial";
            case "level2":      return "Level 1";
            case "Real level2": return "Level 2";
            case "Level3":      return "Level 3";
            case "Level4":      return "Level 4";
            default:            return sceneName;
        }
    }

    public void TransitionToScene(string sceneName, string levelDisplayName)
    {
        StartCoroutine(Transition(ResolveSceneName(sceneName), levelDisplayName));
    }

    // Darkens the screen over 0.8s, then runs the scene change or quit.
    // revealAfter clears the black once a new scene is loaded. Quit leaves the screen black.
    public void FadeOutThen(System.Action next, bool revealAfter = true)
    {
        if (fading)
            return;

        StartCoroutine(FadeOut(next, revealAfter));
    }

    IEnumerator FadeOut(System.Action next, bool revealAfter)
    {
        fading = true;
        canvas.gameObject.SetActive(true);
        levelText.color = new Color(1f, 1f, 1f, 0f);
        blackOverlay.color = new Color(0f, 0f, 0f, 0f);

        float elapsed = 0f;
        while (elapsed < ButtonFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / ButtonFadeDuration);
            blackOverlay.color = new Color(0f, 0f, 0f, t);
            yield return null;
        }

        blackOverlay.color = Color.black;
        if (next != null)
            next();

        if (revealAfter)
        {
            // LoadScene switches scenes after this frame is drawn. Keep the
            // cover up through that draw so the old screen cannot flash through.
            yield return null;
            yield return null;
            blackOverlay.color = Color.clear;
            canvas.gameObject.SetActive(false);
        }

        fading = false;
    }

    IEnumerator Transition(string sceneName, string displayName)
    {
        canvas.gameObject.SetActive(true);
        levelText.text = displayName;

        // Fade in black
        float elapsed = 0f;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            blackOverlay.color = new Color(0, 0, 0, t);
            yield return null;
        }
        blackOverlay.color = Color.black;

        // Fade in text
        elapsed = 0f;
        float textFadeDuration = 0.5f;
        while (elapsed < textFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / textFadeDuration);
            levelText.color = new Color(1, 1, 1, t);
            yield return null;
        }
        levelText.color = Color.white;

        // Hold
        yield return new WaitForSecondsRealtime(holdDuration);

        // Load scene while screen is still black — no flash of the old scene
        SceneManager.LoadScene(sceneName);

        // Now fade out to reveal the new scene
        elapsed = 0f;
        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeOutDuration);
            blackOverlay.color = new Color(0, 0, 0, 1f - t);
            levelText.color = new Color(1, 1, 1, 1f - t);
            yield return null;
        }

        canvas.gameObject.SetActive(false);
    }
}
