using System.Collections;
using TMPro;
using UnityEngine;

public class MascotBubble : MonoBehaviour
{
    [SerializeField] private GameObject bubbleRoot;
    [SerializeField] private TMP_Text bubbleText;
    [SerializeField] private float charDelay = 0.025f;

    private Coroutine _routine;

    public void ShowMessage(string message)
    {
        bubbleRoot.SetActive(true);
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(TypeText(message));
    }

    private IEnumerator TypeText(string fullText)
    {
        bubbleText.text = "";
        foreach (char c in fullText)
        {
            bubbleText.text += c;
            yield return new WaitForSeconds(charDelay);
        }
    }
}