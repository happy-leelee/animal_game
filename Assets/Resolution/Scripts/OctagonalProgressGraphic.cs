using UnityEngine;
using UnityEngine.UI;

/// <summary>Draws a clean, clipped-corner bar layer so each progress layer remains an independent UI element.</summary>
public sealed class OctagonalProgressGraphic : MaskableGraphic
{
    [SerializeField, Range(0f, .45f)] private float cornerCut = .28f;
    [SerializeField] private Color rightColor = Color.white;

    public Color RightColor { get => rightColor; set { rightColor = value; SetVerticesDirty(); } }
    public float CornerCut { get => cornerCut; set { cornerCut = Mathf.Clamp(value, 0f, .45f); SetVerticesDirty(); } }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        float cut = Mathf.Min(r.height * cornerCut, r.width * .24f);
        Vector2[] points =
        {
            new Vector2(r.xMin, r.yMin + cut),
            new Vector2(r.xMin + cut, r.yMin),
            new Vector2(r.xMax - cut, r.yMin),
            new Vector2(r.xMax, r.yMin + cut),
            new Vector2(r.xMax, r.yMax - cut),
            new Vector2(r.xMax - cut, r.yMax),
            new Vector2(r.xMin + cut, r.yMax),
            new Vector2(r.xMin, r.yMax - cut)
        };

        for (int i = 0; i < points.Length; i++)
        {
            float t = r.width > 0f ? Mathf.InverseLerp(r.xMin, r.xMax, points[i].x) : 0f;
            Color vertexColor = Color.Lerp(color, rightColor, t);
            vh.AddVert(points[i], vertexColor, Vector2.zero);
        }
        for (int i = 1; i < 7; i++) vh.AddTriangle(0, i, i + 1);
    }
}
