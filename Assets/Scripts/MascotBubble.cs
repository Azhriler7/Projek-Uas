using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MascotBubble : MonoBehaviour
{
    [SerializeField] private GameObject bubbleRoot;
    [SerializeField] private TMP_Text bubbleText;
    [SerializeField] private float charDelay = 0.025f;

    private Coroutine _routine;
    private static readonly Dictionary<string, Sprite> SpriteCache =
        new Dictionary<string, Sprite>();

    private const float TailHeight = 56f;
    private const float CornerRadius = 54f;
    private const float OutlineWidth = 10f;

    public void Hide()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }

    public void ShowMessage(string message)
    {
        bubbleRoot.SetActive(true);
        ResizeBubbleForText(message);
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(TypeText(message));
    }

    // Bubble digambar prosedural sebagai SATU bentuk menyatu (kotak
    // membulat + ekor segitiga) memakai signed distance field, jadi
    // tidak ada sambungan, notch, atau outline putus di pertemuan
    // ekor dan badan, berapa pun ukuran teksnya. Tunas tetap sprite
    // terpisah dari MascotModelAttacher.
    private void ResizeBubbleForText(string message)
    {
        if (bubbleRoot == null || bubbleText == null) return;

        RectTransform canvasRect = bubbleRoot.transform.parent as RectTransform;
        if (canvasRect == null) return;

        bubbleText.enableAutoSizing = true;
        bubbleText.fontSizeMin = 20f;
        bubbleText.fontSizeMax = 32f;

        const float maxTextWidth = 330f;
        Vector2 preferred = bubbleText.GetPreferredValues(message, maxTextWidth, 0f);

        float bodyWidth = Mathf.Clamp(preferred.x + 75f, 270f, 460f);
        float bodyHeight = Mathf.Clamp(preferred.y + 65f, 160f, 430f);
        float totalHeight = bodyHeight + TailHeight;
        canvasRect.sizeDelta = new Vector2(bodyWidth, totalHeight);

        // Ujung ekor tetap menunjuk ke kepala Raku berapa pun tinggi
        // bubble-nya. Skala canvas 0,0009 dari MascotModelAttacher.
        float heightMeters = totalHeight * 0.0009f;
        canvasRect.anchoredPosition =
            new Vector2(0f, 0.38f + heightMeters * 0.5f);

        Image bubbleImage = bubbleRoot.GetComponent<Image>();
        if (bubbleImage != null)
        {
            bubbleImage.sprite = GetBubbleSprite(bodyWidth, bodyHeight);
            bubbleImage.color = Color.white;
            bubbleImage.type = Image.Type.Simple;
            bubbleImage.preserveAspect = false;
            RectTransform imageRect = bubbleImage.rectTransform;
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
        }

        Transform oldTail = bubbleRoot.transform.Find("BubbleTail");
        if (oldTail != null) oldTail.gameObject.SetActive(false);

        RectTransform textRect = bubbleText.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(32f, TailHeight + 14f);
        textRect.offsetMax = new Vector2(-32f, -16f);
        textRect.SetAsLastSibling();
    }

    private static Sprite GetBubbleSprite(float bodyWidth, float bodyHeight)
    {
        string key = Mathf.RoundToInt(bodyWidth) + "x" + Mathf.RoundToInt(bodyHeight);
        Sprite cached;
        if (SpriteCache.TryGetValue(key, out cached)) return cached;

        const int scale = 2;
        int width = Mathf.RoundToInt(bodyWidth) * scale;
        int height = Mathf.RoundToInt(bodyHeight + TailHeight) * scale;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;

        Color cream = new Color(1f, 242f / 255f, 219f / 255f, 1f);
        Color green = new Color(69f / 255f, 113f / 255f, 59f / 255f, 1f);
        Color[] pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // Koordinat canvas, origin kiri bawah.
                Vector2 p = new Vector2(x / (float)scale, y / (float)scale);
                float outer = BubbleDistance(p, bodyWidth, bodyHeight, 0f);
                float inner = BubbleDistance(p, bodyWidth, bodyHeight, OutlineWidth);

                Color color;
                if (inner <= 0f)
                {
                    color = cream;
                }
                else if (outer <= 0f)
                {
                    color = green;
                }
                else
                {
                    color = new Color(0f, 0f, 0f, 0f);
                }

                // Anti-alias tepi luar selebar sekitar satu piksel canvas.
                float alpha = Mathf.Clamp01(0.5f - outer);
                color.a *= alpha;
                pixels[y * width + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        Sprite sprite = Sprite.Create(
            texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        SpriteCache[key] = sprite;
        return sprite;
    }

    // Jarak bertanda ke gabungan kotak membulat dan segitiga ekor.
    // inset mengecilkan bentuk untuk lapisan krem di dalam outline.
    private static float BubbleDistance(
        Vector2 p, float bodyWidth, float bodyHeight, float inset)
    {
        Vector2 center = new Vector2(bodyWidth * 0.5f, TailHeight + bodyHeight * 0.5f);
        Vector2 half = new Vector2(
            bodyWidth * 0.5f - inset, bodyHeight * 0.5f - inset);
        float radius = Mathf.Max(CornerRadius - inset, 1f);
        Vector2 q = new Vector2(
            Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - (half - new Vector2(radius, radius));
        float box = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude
            + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;

        float tailHalfBase = 46f - inset * 0.9f;
        // Basis segitiga masuk jauh ke badan supaya lapisan krem ekor
        // menyatu dengan krem badan tanpa garis outline pemisah.
        Vector2 a = new Vector2(bodyWidth * 0.5f - tailHalfBase, TailHeight + 34f);
        Vector2 b = new Vector2(bodyWidth * 0.5f + tailHalfBase, TailHeight + 34f);
        Vector2 c = new Vector2(bodyWidth * 0.5f, 4f + inset * 1.4f);
        float triangle = TriangleDistance(p, a, b, c);

        return Mathf.Min(box, triangle);
    }

    private static float TriangleDistance(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = SegmentDistance(p, a, b);
        float d2 = SegmentDistance(p, b, c);
        float d3 = SegmentDistance(p, c, a);
        float distance = Mathf.Min(d1, Mathf.Min(d2, d3));

        float sign1 = Cross(b - a, p - a);
        float sign2 = Cross(c - b, p - b);
        float sign3 = Cross(a - c, p - c);
        bool inside = (sign1 >= 0f && sign2 >= 0f && sign3 >= 0f)
            || (sign1 <= 0f && sign2 <= 0f && sign3 <= 0f);
        return inside ? -distance : distance;
    }

    private static float Cross(Vector2 u, Vector2 v)
    {
        return u.x * v.y - u.y * v.x;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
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
