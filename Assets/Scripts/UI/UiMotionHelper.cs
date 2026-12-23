using System.Collections;
using TMPro;
using UnityEngine;

public static class UiMotionHelper
{
    // Fade and small vertical slide for entering tab panels
    public static IEnumerator TabEnter(RectTransform rect, CanvasGroup group, float slideOffset = 14f, float duration = 0.16f)
    {
        if (rect != null)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -slideOffset);
        }
        if (group != null)
        {
            group.alpha = 0f;
        }

        float safeDuration = Mathf.Max(0.05f, duration);
        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            if (group != null) group.alpha = eased;
            if (rect != null)
            {
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Mathf.Lerp(-slideOffset, 0f, eased));
            }
            yield return null;
        }

        if (group != null) group.alpha = 1f;
        if (rect != null)
        {
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, 0f);
        }
    }

    // Light press punch scale (1.0 -> 0.96 -> 1.0)
    public static IEnumerator PunchScale(Transform target, float minScale = 0.96f, float duration = 0.14f)
    {
        if (target == null)
        {
            yield break;
        }

        float half = Mathf.Max(0.04f, duration * 0.5f);
        float elapsed = 0f;

        while (elapsed < half)
        {
            if (target == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float s = Mathf.Lerp(1f, minScale, Mathf.Clamp01(elapsed / half));
            target.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            if (target == null) yield break;
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / half);
            float s = Mathf.Lerp(minScale, 1f, 1f - Mathf.Pow(1f - t, 2f));
            target.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        if (target != null)
        {
            target.localScale = Vector3.one;
        }
    }

    // Smooth integer count-up that locks to the exact final value
    public static IEnumerator CountUp(TMP_Text label, int targetValue, float duration = 0.32f, string suffix = "")
    {
        if (label == null)
        {
            yield break;
        }

        float safeDuration = Mathf.Max(0.08f, duration);
        float elapsed = 0f;
        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            int current = Mathf.RoundToInt(Mathf.Lerp(0f, targetValue, eased));
            label.text = current + suffix;
            yield return null;
        }

        label.text = targetValue + suffix;
    }

    // Gentle pulse loop for loading indicators
    public static IEnumerator PulseLoop(Transform target, float minScale = 0.9f, float maxScale = 1.08f, float speed = 3.2f)
    {
        float time = 0f;
        while (target != null)
        {
            time += Time.unscaledDeltaTime * speed;
            float wave = (Mathf.Sin(time) + 1f) * 0.5f;
            float s = Mathf.Lerp(minScale, maxScale, wave);
            target.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
    }

    // Smooth horizontal lerp for active tab indicator
    public static void LerpAnchoredX(RectTransform target, float targetX, float speed = 15f)
    {
        if (target == null)
        {
            return;
        }

        Vector2 pos = target.anchoredPosition;
        pos.x = Mathf.Lerp(pos.x, targetX, 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime));
        target.anchoredPosition = pos;
    }
}
