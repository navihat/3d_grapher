using UnityEngine;

namespace Grapher.Graphing
{
    /// <summary>Hình tròn lát cắt vuông góc Ox, nằm trong mặt phẳng YZ.</summary>
    public static class CrossSectionGeometry
    {
        public static int VertexCount(int segments) => segments + 2;
        public static int TriangleIndexCount(int segments) => segments * 6;

        public static void Fill(float x, float radius, int segments, float sweepRadians, Vector3[] vertices, int[] triangles)
        {
            vertices[0] = new Vector3(x, 0f, 0f);
            for (var j = 0; j <= segments; j++)
            {
                var angle = sweepRadians * j / segments;
                vertices[j + 1] = new Vector3(x, radius * Mathf.Sin(angle), radius * Mathf.Cos(angle));
            }

            var t = 0;
            for (var j = 0; j < segments; j++)
            {
                triangles[t++] = 0; triangles[t++] = j + 1; triangles[t++] = j + 2;
                triangles[t++] = 0; triangles[t++] = j + 2; triangles[t++] = j + 1;
            }
        }
    }
}
