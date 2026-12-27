using UnityEngine;
using UnityEngine.UI;

// Ikon vektor kecil agar tidak bergantung pada glyph emoji di font TMP.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class RakuHudIcon : MaskableGraphic
{
    public enum Symbol { Back, Leaf, Camera, Chat, Frame, Sound, Muted }
    public Symbol symbol;
    private Vector2 _origin;
    private float _unit;

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        _unit = Mathf.Min(rect.width, rect.height) / 48f;
        _origin = rect.center - Vector2.one * 24f * _unit;
        switch (symbol)
        {
            case Symbol.Back:
                Line(mesh, 6, 24, 43, 24, 5);
                Line(mesh, 6, 24, 21, 39, 5);
                Line(mesh, 6, 24, 21, 9, 5);
                break;
            case Symbol.Leaf:
                Arc(mesh, 37, 12, 28, 180, 78, 4);
                Arc(mesh, 13, 37, 28, -101, 12, 4);
                Line(mesh, 5, 5, 29, 29, 4);
                break;
            case Symbol.Chat:
                Line(mesh, 5, 39, 43, 39);
                Line(mesh, 5, 39, 5, 13);
                Line(mesh, 43, 39, 43, 13);
                Line(mesh, 5, 13, 12, 13);
                Line(mesh, 12, 13, 12, 5);
                Line(mesh, 12, 5, 23, 13);
                Line(mesh, 23, 13, 43, 13);
                Line(mesh, 16, 26, 32, 26);
                break;
            case Symbol.Camera:
                Line(mesh, 4, 7, 44, 7);
                Line(mesh, 4, 7, 4, 34);
                Line(mesh, 44, 7, 44, 34);
                Line(mesh, 4, 34, 14, 34);
                Line(mesh, 34, 34, 44, 34);
                Line(mesh, 14, 34, 18, 40);
                Line(mesh, 34, 34, 30, 40);
                Line(mesh, 18, 40, 30, 40);
                Arc(mesh, 24, 21, 8, 0, 360, 3.5f);
                break;
            case Symbol.Sound:
            case Symbol.Muted:
                Line(mesh, 4, 17, 4, 31);
                Line(mesh, 4, 17, 12, 17);
                Line(mesh, 4, 31, 12, 31);
                Line(mesh, 12, 31, 23, 40);
                Line(mesh, 12, 17, 23, 8);
                Line(mesh, 23, 8, 23, 40);
                if (symbol == Symbol.Sound)
                {
                    Arc(mesh, 23, 24, 10, -45, 45, 3.5f);
                    Arc(mesh, 23, 24, 19, -47, 47, 3.5f);
                }
                else
                {
                    Line(mesh, 32, 18, 43, 30);
                    Line(mesh, 32, 30, 43, 18);
                }
                break;
            case Symbol.Frame:
                for (int i = 0; i < 4; i++)
                {
                    int x = i < 2 ? 1 : 47, y = i % 2 == 0 ? 1 : 47;
                    Line(mesh, x, y, x == 1 ? 6 : 42, y, 0.45f);
                    Line(mesh, x, y, x, y == 1 ? 6 : 42, 0.45f);
                }
                break;
        }
    }

    private void Arc(VertexHelper mesh, float cx, float cy, float radius, float from, float to, float width)
    {
        float x = 0, y = 0;
        for (int i = 0; i <= 24; i++)
        {
            float a = Mathf.Lerp(from, to, i / 24f) * Mathf.Deg2Rad;
            float nx = cx + radius * Mathf.Cos(a), ny = cy + radius * Mathf.Sin(a);
            if (i > 0) Line(mesh, x, y, nx, ny, width);
            x = nx;
            y = ny;
        }
    }

    private void Line(VertexHelper mesh, float x, float y, float x2, float y2, float width = 4)
    {
        Vector2 a = _origin + new Vector2(x, y) * _unit;
        Vector2 b = _origin + new Vector2(x2, y2) * _unit;
        Vector2 d = (b - a).normalized * (width * _unit * 0.5f);
        Vector2 n = new Vector2(-d.y, d.x);
        int start = mesh.currentVertCount;
        mesh.AddVert(a - d + n, color, Vector2.zero);
        mesh.AddVert(b + d + n, color, Vector2.zero);
        mesh.AddVert(b + d - n, color, Vector2.zero);
        mesh.AddVert(a - d - n, color, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start + 2, start + 3, start);
    }
}
