using UnityEngine;
using UnityEngine.EventSystems;

public class ButtonSelectionFrame : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public GameObject frame;

    void Awake()
    {
        if (frame != null)
            frame.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (frame != null)
            frame.SetActive(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (frame != null)
            frame.SetActive(false);
    }
}
