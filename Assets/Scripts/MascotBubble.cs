using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MascotBubble : MonoBehaviour
{
    [SerializeField] private GameObject bubbleRoot;
    [SerializeField] private TMP_Text bubbleText;
    [SerializeField] private RectTransform layoutRoot;

    // Lifecycle
    private void Awake()
    {
        if (bubbleRoot == null) bubbleRoot = gameObject;
        if (layoutRoot == null && bubbleRoot != null)
        {
            layoutRoot = bubbleRoot.GetComponent<RectTransform>();
        }
    }

    // PublicAPI
    public void ShowMessage(string message)
    {
        SetText(message);
        SetVisible(!string.IsNullOrWhiteSpace(message));
    }

    public void SetText(string message)
    {
        if (bubbleText != null)
        {
            bubbleText.text = message ?? string.Empty;
        }

        if (layoutRoot != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutRoot);
        }
    }

    public void SetVisible(bool visible)
    {
        if (bubbleRoot != null)
        {
            bubbleRoot.SetActive(visible);
        }
    }

    public void Hide()
    {
        SetVisible(false);
    }
}