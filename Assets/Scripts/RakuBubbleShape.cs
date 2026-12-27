using UnityEngine;
using UnityEngine.UI;

// Satu mesh UI untuk semua ukuran. Ekor termasuk dalam kontur, tanpa garis sambungan.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RakuBubbleShape : MaskableGraphic
{
    public const float TailHeight = 46f;
    private const int Steps = 10;
    private const int Count = 4 * (Steps + 1) + 3;
    private static readonly Color32 Green = new Color32(69, 113, 59, 255);
    private static readonly Color32 Cream = new Color32(255, 242, 219, 255);

    public static void Attach(GameObject root)
    {
        Image image = root.GetComponent<Image>();
        if (image != null) image.enabled = false;
        if (root.transform.Find("BubbleShape") != null) return;
        var shape = new GameObject("BubbleShape", typeof(RectTransform), typeof(RakuBubbleShape))
            .GetComponent<RakuBubbleShape>();
        shape.raycastTarget = false;
        RectTransform rt = shape.rectTransform;
        rt.SetParent(root.transform, false);
        rt.SetAsFirstSibling();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width < 160f || r.height < TailHeight + 84f) return;

        Contour(mesh, r, 0f, new Color32(Green.r, Green.g, Green.b, 0));
        Contour(mesh, r, 1f, Green);
        Contour(mesh, r, 7f, Green);
        Contour(mesh, r, 8f, Cream);
        int center = mesh.currentVertCount;
        // Pusat kipas di pangkal ekor supaya semua segitiga tetap di dalam kontur.
        mesh.AddVert(new Vector2(r.center.x, r.yMin + TailHeight + 8f), Cream, Vector2.zero);
        for (int i = 0; i < Count; i++)
        {
            int next = (i + 1) % Count;
            for (int ring = 0; ring < 3; ring++)
            {
                int a = ring * Count + i, b = ring * Count + next;
                mesh.AddTriangle(a, b, a + Count);
                mesh.AddTriangle(b, b + Count, a + Count);
            }
            mesh.AddTriangle(center, 3 * Count + i, 3 * Count + next);
        }
    }

    private static void Contour(VertexHelper mesh, Rect r, float inset, Color32 tint)
    {
        float bottom = r.yMin + TailHeight;
        float radius = 42f - inset;
        for (int corner = 0; corner < 4; corner++)
        {
            float cx = corner < 2 ? r.xMin + 42f : r.xMax - 42f;
            float cy = corner == 0 || corner == 3 ? bottom + 42f : r.yMax - 42f;
            for (int i = 0; i <= Steps; i++)
            {
                float angle = (-1f - corner - (float)i / Steps) * Mathf.PI * 0.5f;
                mesh.AddVert(new Vector2(cx + Mathf.Cos(angle) * radius, cy + Mathf.Sin(angle) * radius), tint, Vector2.zero);
            }
        }
        float half = 23f - inset * 0.64f;
        mesh.AddVert(new Vector2(r.center.x + half, bottom + inset), tint, Vector2.zero);
        mesh.AddVert(new Vector2(r.center.x, r.yMin + 2f + inset * 2.15f), tint, Vector2.zero);
        mesh.AddVert(new Vector2(r.center.x - half, bottom + inset), tint, Vector2.zero);
    }
}
