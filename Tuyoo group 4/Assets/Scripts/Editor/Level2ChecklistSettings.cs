using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class Level2ChecklistSettings
{
    const string DoneKey = "Level2ChecklistSettingsDone";

    static Level2ChecklistSettings()
    {
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += Run;
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        if (SessionState.GetBool(DoneKey, false))
            return;

        var checklists = Object.FindObjectsByType<TutorialChecklist>(FindObjectsInactive.Include);
        int applied = 0;
        foreach (var checklist in checklists)
        {
            if (checklist == null || checklist.gameObject.scene.name != "Level 2")
                continue;

            Apply(checklist);
            EditorSceneManager.MarkSceneDirty(checklist.gameObject.scene);
            EditorSceneManager.SaveScene(checklist.gameObject.scene);
            applied++;
        }

        SessionState.SetBool(DoneKey, true);
        Debug.Log("Level2ChecklistSettings applied count=" + applied);
    }

    static void Apply(TutorialChecklist checklist)
    {
        var panel = checklist.GetComponent<RectTransform>();
        panel.localScale = new Vector3(1.3330406f, 3.319489f, 1f);
        panel.anchorMin = new Vector2(1f, 1f);
        panel.anchorMax = new Vector2(1f, 1f);
        panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = new Vector2(-36f, -289f);
        panel.sizeDelta = new Vector2(420f, 120f);

        var image = checklist.GetComponent<Image>();
        if (image != null)
        {
            image.color = new Color(0f, 0f, 0f, 0.50980395f);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
        }

        var text = checklist.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text == null)
            return;

        var textRect = text.rectTransform;
        textRect.localScale = new Vector3(1.4285713f, 1f, 1f);
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = new Vector2(-3.899994f, 3.2f);
        textRect.sizeDelta = new Vector2(200f, 50f);
        text.fontSize = 10f;
        text.fontStyle = FontStyles.Bold;
        text.horizontalAlignment = HorizontalAlignmentOptions.Left;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.characterSpacing = 0f;
        text.wordSpacing = 0f;
        text.lineSpacing = 50f;
        text.paragraphSpacing = 0f;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Overflow;
        text.margin = new Vector4(-42.199097f, -18.390215f, -50.378296f, -21.749224f);
        text.color = Color.white;
        text.enableAutoSizing = false;
    }
}
