using UnityEngine;
using UnityEngine.UI;

/// <summary>Scalable, editable folder icon drawn as UI geometry without a baked-in background.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class IntroFolderIconGraphic : MaskableGraphic
{
    [SerializeField] private Color folderColor = new Color32(33, 190, 211, 255);
    [SerializeField] private Color paperColor = new Color32(220, 251, 255, 255);
    public Color FolderColor { get => folderColor; set { folderColor = value; SetVerticesDirty(); } }
    public Color PaperColor { get => paperColor; set { paperColor = value; SetVerticesDirty(); } }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        float x0 = r.xMin, x1 = r.xMin + r.width * .12f, x2 = r.xMin + r.width * .40f;
        float x3 = r.xMax, y0 = r.yMin, y1 = r.yMin + r.height * .18f, y2 = r.yMin + r.height * .68f, y3 = r.yMax;
        AddQuad(vh, new Vector2(x0, y0), new Vector2(x3, y0), new Vector2(x3, y2), new Vector2(x0, y2), folderColor);
        AddQuad(vh, new Vector2(x0, y2), new Vector2(x2, y2), new Vector2(x2, y3), new Vector2(x0, y3), folderColor);
        AddQuad(vh, new Vector2(x1, y1), new Vector2(x3 - r.width * .05f, y1), new Vector2(x3 - r.width * .05f, y3 - r.height * .08f), new Vector2(x1, y3 - r.height * .08f), paperColor);
        AddQuad(vh, new Vector2(x0, y0), new Vector2(x3, y0), new Vector2(x3, y2 + r.height * .06f), new Vector2(x0, y2 + r.height * .06f), folderColor);
    }

    private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        int index = vh.currentVertCount;
        UIVertex vertex = UIVertex.simpleVert; vertex.color = color;
        vertex.position = a; vh.AddVert(vertex); vertex.position = b; vh.AddVert(vertex);
        vertex.position = c; vh.AddVert(vertex); vertex.position = d; vh.AddVert(vertex);
        vh.AddTriangle(index, index + 1, index + 2); vh.AddTriangle(index, index + 2, index + 3);
    }
}
