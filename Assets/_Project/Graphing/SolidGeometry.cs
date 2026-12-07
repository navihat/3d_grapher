using UnityEngine;

namespace Grapher.Graphing
{
    /// <summary>
    /// Lưới khối tròn xoay quanh Ox sinh bởi miền giữa đồ thị trên (bán kính ngoài R = |f(x)|) và đồ thị dưới
    /// (bán kính trong r = |g(x)|): mặt ngoài, mặt trong (lõi rỗng) và hai nắp hình vành khăn ở x = a và x = b.
    /// Không có đồ thị dưới thì r = 0: không có mặt trong, nắp là hình tròn đặc.
    /// Quy ước toạ độ giống CurveGeometry: Ox là trục X của GraphRoot nằm trên mặt giấy (Y = 0), góc 0 nằm trên giấy
    /// phía +Z (trùng đường cong), góc tăng thì vòng lên +Y.
    /// Số đỉnh và số chỉ số tam giác cố định theo (số mẫu, số đoạn) để cập nhật không cấp phát bộ nhớ.
    /// </summary>
    public static class SolidGeometry
    {
        // Bố cục đỉnh, mỗi vòng (segments + 1) đỉnh (đỉnh cuối trùng đỉnh đầu, để làm đường nối):
        // [vòng ngoài 0 .. n-1], [vòng trong 0 .. n-1], nắp trái (vòng trong + vòng ngoài), nắp phải (vòng trong + vòng ngoài).
        // Nắp có đỉnh riêng để pháp tuyến phẳng.
        // Bố cục tam giác: mặt ngoài, mặt trong, nắp trái, nắp phải.

        public static int VertexCount(int sampleCount, int segments)
        {
            return (2 * sampleCount + 4) * (segments + 1);
        }

        public static int TriangleIndexCount(int sampleCount, int segments)
        {
            return sampleCount * segments * 12;
        }

        /// <summary>Khối đặc quay đồ thị samples quanh Ox.</summary>
        public static void Fill(Vector2[] samples, int segments, float sweepRadians, Vector3[] vertices, int[] triangles)
        {
            Fill(samples, null, segments, sweepRadians, vertices, triangles);
        }

        /// <summary>
        /// Ghi đỉnh và chỉ số tam giác. outer là mẫu đồ thị trên, inner là mẫu đồ thị dưới cùng hoành độ
        /// (null = không có lõi rỗng). Dải giữa hai mẫu có mẫu NaN/∞ bị bỏ (tam giác suy biến 0, 0, 0).
        /// </summary>
        public static void Fill(Vector2[] outer, Vector2[] inner, int segments, float sweepRadians,
            Vector3[] vertices, int[] triangles)
        {
            var ringSize = segments + 1;
            var sampleCount = outer.Length;
            var innerStart = sampleCount * ringSize;

            for (var i = 0; i < sampleCount; i++)
            {
                WriteRing(vertices, i * ringSize, outer[i].x, outer[i].y, segments, sweepRadians);
                WriteRing(vertices, innerStart + i * ringSize, outer[i].x, inner != null ? inner[i].y : 0f,
                    segments, sweepRadians);
            }

            var t = 0;
            for (var i = 0; i < sampleCount - 1; i++)
            {
                var valid = IsValid(outer, inner, i) && IsValid(outer, inner, i + 1);
                for (var j = 0; j < segments; j++)
                {
                    var a = i * ringSize + j;
                    t = valid ? WriteQuad(triangles, t, a, a + ringSize, a + 1, a + ringSize + 1) : WriteDegenerate(triangles, t, 6);
                }
            }

            for (var i = 0; i < sampleCount - 1; i++)
            {
                // Mặt trong chỉ có khi có đồ thị dưới; pháp tuyến hướng vào trục (đổi chiều so với mặt ngoài).
                var valid = inner != null && IsValid(outer, inner, i) && IsValid(outer, inner, i + 1);
                for (var j = 0; j < segments; j++)
                {
                    var a = innerStart + i * ringSize + j;
                    t = valid ? WriteQuad(triangles, t, a, a + 1, a + ringSize, a + ringSize + 1) : WriteDegenerate(triangles, t, 6);
                }
            }

            var leftCap = 2 * sampleCount * ringSize;
            var rightCap = leftCap + 2 * ringSize;
            t = WriteCap(vertices, triangles, t, leftCap, outer, inner, 0, segments, sweepRadians, false);
            WriteCap(vertices, triangles, t, rightCap, outer, inner, sampleCount - 1, segments, sweepRadians, true);
        }

        private static void WriteRing(Vector3[] vertices, int start, float x, float value, int segments, float sweepRadians)
        {
            var radius = IsFinite(value) ? Mathf.Abs(value) : 0f;
            for (var j = 0; j <= segments; j++)
            {
                var angle = sweepRadians * j / segments;
                vertices[start + j] = new Vector3(x, radius * Mathf.Sin(angle), radius * Mathf.Cos(angle));
            }
        }

        // Pháp tuyến hướng ra ngoài: Unity lấy pháp tuyến = Cross(b - a, c - a).
        private static int WriteQuad(int[] triangles, int t, int a, int nextSample, int nextAngle, int both)
        {
            triangles[t] = a;
            triangles[t + 1] = nextSample;
            triangles[t + 2] = nextAngle;
            triangles[t + 3] = nextSample;
            triangles[t + 4] = both;
            triangles[t + 5] = nextAngle;
            return t + 6;
        }

        // Nắp hình vành khăn tại mẫu index: vòng trong ở start, vòng ngoài ở start + segments + 1.
        // Không có đồ thị dưới thì vòng trong co về tâm và nắp thành hình tròn đặc.
        private static int WriteCap(Vector3[] vertices, int[] triangles, int t, int start, Vector2[] outer,
            Vector2[] inner, int index, int segments, float sweepRadians, bool facesPositiveX)
        {
            var ringSize = segments + 1;
            var x = outer[index].x;
            WriteRing(vertices, start, x, inner != null ? inner[index].y : 0f, segments, sweepRadians);
            WriteRing(vertices, start + ringSize, x, outer[index].y, segments, sweepRadians);

            if (!IsValid(outer, inner, index))
            {
                return WriteDegenerate(triangles, t, segments * 6);
            }

            for (var j = 0; j < segments; j++)
            {
                var innerVertex = start + j;
                var outerVertex = start + ringSize + j;
                // (trong j, ngoài j, ngoài j+1) nhìn về -X; nắp phải đảo chiều để nhìn về +X.
                triangles[t] = innerVertex;
                triangles[t + 1] = facesPositiveX ? outerVertex + 1 : outerVertex;
                triangles[t + 2] = facesPositiveX ? outerVertex : outerVertex + 1;
                triangles[t + 3] = innerVertex;
                triangles[t + 4] = facesPositiveX ? innerVertex + 1 : outerVertex + 1;
                triangles[t + 5] = facesPositiveX ? outerVertex + 1 : innerVertex + 1;
                t += 6;
            }
            return t;
        }

        private static int WriteDegenerate(int[] triangles, int t, int count)
        {
            for (var k = 0; k < count; k++)
            {
                triangles[t + k] = 0;
            }
            return t + count;
        }

        private static bool IsValid(Vector2[] outer, Vector2[] inner, int index)
        {
            return IsFinite(outer[index].y) && (inner == null || IsFinite(inner[index].y));
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
