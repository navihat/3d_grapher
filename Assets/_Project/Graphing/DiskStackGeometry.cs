using UnityEngine;

namespace Grapher.Graphing
{
    /// <summary>Hình học thuần cho chồng các hình trụ mỏng (quy tắc trung điểm).</summary>
    public static class DiskStackGeometry
    {
        public static int VertexCount(int maximumDisks, int segments)
        {
            return maximumDisks * (2 * (segments + 1) + 2);
        }

        public static int TriangleIndexCount(int maximumDisks, int segments)
        {
            return maximumDisks * segments * 12;
        }

        /// <summary>
        /// Ghi tối đa maximumDisks đĩa. Các đĩa chưa dùng được thay bằng tam giác suy biến
        /// để mesh giữ nguyên kích thước khi kéo thanh trượt.
        /// </summary>
        public static void Fill(float a, float b, float[] radii, int diskCount, int maximumDisks, int segments,
            float sweepRadians, Vector3[] vertices, int[] triangles)
        {
            var vertexStride = 2 * (segments + 1) + 2;
            var triangleStride = segments * 12;
            var width = (b - a) / diskCount;

            for (var disk = 0; disk < maximumDisks; disk++)
            {
                var vertexStart = disk * vertexStride;
                var triangleStart = disk * triangleStride;
                if (disk < diskCount && IsFinite(radii[disk]))
                {
                    WriteDisk(vertices, triangles, vertexStart, triangleStart, a + disk * width,
                        a + (disk + 1) * width, Mathf.Abs(radii[disk]), segments, sweepRadians);
                }
                else
                {
                    WriteDegenerate(vertices, triangles, vertexStart, triangleStart, vertexStride, triangleStride);
                }
            }
        }

        private static void WriteDisk(Vector3[] vertices, int[] triangles, int vertexStart, int triangleStart,
            float left, float right, float radius, int segments, float sweepRadians)
        {
            var ringSize = segments + 1;
            var leftCenter = vertexStart + 2 * ringSize;
            var rightCenter = leftCenter + 1;
            vertices[leftCenter] = new Vector3(left, 0f, 0f);
            vertices[rightCenter] = new Vector3(right, 0f, 0f);

            for (var j = 0; j <= segments; j++)
            {
                var angle = sweepRadians * j / segments;
                var y = radius * Mathf.Sin(angle);
                var z = radius * Mathf.Cos(angle);
                vertices[vertexStart + j] = new Vector3(left, y, z);
                vertices[vertexStart + ringSize + j] = new Vector3(right, y, z);
            }

            var t = triangleStart;
            for (var j = 0; j < segments; j++)
            {
                var leftCurrent = vertexStart + j;
                var leftNext = leftCurrent + 1;
                var rightCurrent = vertexStart + ringSize + j;
                var rightNext = rightCurrent + 1;
                triangles[t++] = leftCurrent; triangles[t++] = rightCurrent; triangles[t++] = leftNext;
                triangles[t++] = rightCurrent; triangles[t++] = rightNext; triangles[t++] = leftNext;
                triangles[t++] = leftCenter; triangles[t++] = leftNext; triangles[t++] = leftCurrent;
                triangles[t++] = rightCenter; triangles[t++] = rightCurrent; triangles[t++] = rightNext;
            }
        }

        private static void WriteDegenerate(Vector3[] vertices, int[] triangles, int vertexStart, int triangleStart,
            int vertexCount, int triangleCount)
        {
            for (var i = 0; i < vertexCount; i++) vertices[vertexStart + i] = Vector3.zero;
            for (var i = 0; i < triangleCount; i++) triangles[triangleStart + i] = 0;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
