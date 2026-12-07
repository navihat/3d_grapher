using UnityEngine;

namespace Grapher.Graphing
{
    /// <summary>
    /// Lát cắt vuông góc Ox tại x, nằm trong mặt phẳng YZ: hình vành khăn giữa bán kính trong r và bán kính ngoài R.
    /// r = 0 cho hình tròn đặc (vòng trong co về tâm trên Ox).
    /// </summary>
    public static class CrossSectionGeometry
    {
        // Bố cục đỉnh: vòng trong (segments + 1 đỉnh) rồi vòng ngoài (segments + 1 đỉnh); đỉnh cuối mỗi vòng trùng đỉnh đầu.
        public static int VertexCount(int segments) => 2 * (segments + 1);

        // Mỗi khe giữa hai góc liền nhau là một tứ giác (2 tam giác), ghi cả hai chiều để nhìn được từ hai phía.
        public static int TriangleIndexCount(int segments) => segments * 12;

        /// <summary>Hình tròn đặc bán kính radius.</summary>
        public static void Fill(float x, float radius, int segments, float sweepRadians, Vector3[] vertices, int[] triangles)
        {
            Fill(x, radius, 0f, segments, sweepRadians, vertices, triangles);
        }

        /// <summary>Hình vành khăn: R = outerRadius (đồ thị trên), r = innerRadius (đồ thị dưới), 0 ≤ r ≤ R.</summary>
        public static void Fill(float x, float outerRadius, float innerRadius, int segments, float sweepRadians,
            Vector3[] vertices, int[] triangles)
        {
            var ringSize = segments + 1;
            for (var j = 0; j <= segments; j++)
            {
                var angle = sweepRadians * j / segments;
                var sin = Mathf.Sin(angle);
                var cos = Mathf.Cos(angle);
                vertices[j] = new Vector3(x, innerRadius * sin, innerRadius * cos);
                vertices[ringSize + j] = new Vector3(x, outerRadius * sin, outerRadius * cos);
            }

            var t = 0;
            for (var j = 0; j < segments; j++)
            {
                var inner = j;
                var outer = ringSize + j;
                // Mặt nhìn về -X
                triangles[t++] = inner; triangles[t++] = outer; triangles[t++] = outer + 1;
                triangles[t++] = inner; triangles[t++] = outer + 1; triangles[t++] = inner + 1;
                // Mặt nhìn về +X
                triangles[t++] = inner; triangles[t++] = outer + 1; triangles[t++] = outer;
                triangles[t++] = inner; triangles[t++] = inner + 1; triangles[t++] = outer + 1;
            }
        }
    }
}
