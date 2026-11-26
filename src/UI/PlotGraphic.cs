using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HeadMetrics.UI
{
    internal sealed class PlotGraphic : MaskableGraphic
    {
        private readonly List<Quad> _quads = new List<Quad>();

        internal Vector2 Size => rectTransform.rect.size;

        internal void Box(float x, float y, float width, float height, Color32 color)
        {
            _quads.Add(new Quad(new Vector2(x, y), new Vector2(x, y + height),
                new Vector2(x + width, y + height), new Vector2(x + width, y), color));
        }

        internal void Line(Vector2 start, Vector2 end, float thickness, Color32 color)
        {
            var direction = end - start;
            if (direction.sqrMagnitude < 0.00001f)
                return;

            var perpendicular = new Vector2(-direction.y, direction.x).normalized * (thickness * 0.5f);
            _quads.Add(new Quad(start - perpendicular, start + perpendicular,
                end + perpendicular, end - perpendicular, color));
        }

        internal void Diamond(Vector2 center, float radius, Color32 color)
        {
            _quads.Add(new Quad(center + Vector2.left * radius, center + Vector2.up * radius,
                center + Vector2.right * radius, center + Vector2.down * radius, color));
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            foreach (var quad in _quads)
            {
                var first = vertices.currentVertCount;
                vertices.AddVert(quad.A, quad.Color, Vector2.zero);
                vertices.AddVert(quad.B, quad.Color, Vector2.zero);
                vertices.AddVert(quad.C, quad.Color, Vector2.zero);
                vertices.AddVert(quad.D, quad.Color, Vector2.zero);
                vertices.AddTriangle(first, first + 1, first + 2);
                vertices.AddTriangle(first, first + 2, first + 3);
            }
        }

        private readonly struct Quad
        {
            internal Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
            {
                A = a;
                B = b;
                C = c;
                D = d;
                Color = color;
            }

            internal readonly Vector2 A;
            internal readonly Vector2 B;
            internal readonly Vector2 C;
            internal readonly Vector2 D;
            internal readonly Color32 Color;
        }
    }
}
