using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Draws all the telemetry chart's line segments as one mesh, instead of one GameObject per segment.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class TelemetryLines : MaskableGraphic
{
    private readonly List<(Vector2 from, Vector2 to, Color color, float width)> _segments =
        new List<(Vector2, Vector2, Color, float)>();

    public void Clear()
    {
        _segments.Clear();
        SetVerticesDirty();
    }

    /// <summary>Adds a segment. Points are measured from the chart's bottom left corner.</summary>
    public void Add(Vector2 from, Vector2 to, Color color, float width)
    {
        _segments.Add((from, to, color, width));
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 origin = rectTransform.rect.min;
        foreach (var (from, to, segmentColor, width) in _segments)
        {
            Vector2 direction = (to - from).normalized;
            Vector2 side = new Vector2(-direction.y, direction.x) * (width * 0.5f);
            Color32 vertexColor = segmentColor * color;

            int first = vh.currentVertCount;
            vh.AddVert(origin + from - side, vertexColor, Vector2.zero);
            vh.AddVert(origin + from + side, vertexColor, Vector2.zero);
            vh.AddVert(origin + to + side, vertexColor, Vector2.zero);
            vh.AddVert(origin + to - side, vertexColor, Vector2.zero);
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first + 2, first + 3, first);
        }
    }
}
