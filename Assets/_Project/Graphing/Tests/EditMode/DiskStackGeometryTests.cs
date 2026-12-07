using NUnit.Framework;
using UnityEngine;

namespace Grapher.Graphing.Tests
{
    public class DiskStackGeometryTests
    {
        private const int Segments = 8;
        private const int MaximumDisks = 32;

        [Test]
        public void Fill_MidpointRadii_PlacesFourDisksAcrossInterval()
        {
            var vertices = new Vector3[DiskStackGeometry.VertexCount(MaximumDisks, Segments)];
            var triangles = new int[DiskStackGeometry.TriangleIndexCount(MaximumDisks, Segments)];
            var radii = new[] { 1f, 2f, 3f, 4f };

            DiskStackGeometry.Fill(0f, 4f, radii, 4, MaximumDisks, Segments, 2f * Mathf.PI, vertices, triangles);

            var stride = 2 * (Segments + 1) + 2;
            Assert.AreEqual(0f, vertices[0].x);
            Assert.AreEqual(1f, vertices[Segments + 1].x);
            Assert.AreEqual(1f, new Vector2(vertices[0].y, vertices[0].z).magnitude, 1e-4f);
            Assert.AreEqual(2f, vertices[2 * stride].x);
            Assert.AreEqual(3f, vertices[2 * stride + Segments + 1].x);
            Assert.AreEqual(4f, new Vector2(vertices[3 * stride].y, vertices[3 * stride].z).magnitude, 1e-4f);
        }

        [Test]
        public void Fill_UnusedDisks_HaveDegenerateTriangles()
        {
            var vertices = new Vector3[DiskStackGeometry.VertexCount(MaximumDisks, Segments)];
            var triangles = new int[DiskStackGeometry.TriangleIndexCount(MaximumDisks, Segments)];

            DiskStackGeometry.Fill(0f, 1f, new[] { 1f, 1f, 1f, 1f }, 4, MaximumDisks, Segments,
                2f * Mathf.PI, vertices, triangles);

            var firstUnusedTriangle = 4 * Segments * 12;
            for (var i = firstUnusedTriangle; i < triangles.Length; i++)
            {
                Assert.AreEqual(0, triangles[i]);
            }
        }

        [Test]
        public void CrossSection_FullCircle_HasRequestedRadiusAndDoubleSidedTriangles()
        {
            var vertices = new Vector3[CrossSectionGeometry.VertexCount(Segments)];
            var triangles = new int[CrossSectionGeometry.TriangleIndexCount(Segments)];

            CrossSectionGeometry.Fill(2f, 3f, Segments, 2f * Mathf.PI, vertices, triangles);

            Assert.AreEqual(new Vector3(2f, 0f, 0f), vertices[0]);
            Assert.AreEqual(3f, new Vector2(vertices[1].y, vertices[1].z).magnitude, 1e-4f);
            Assert.AreEqual(Segments * 6, triangles.Length);
            foreach (var index in triangles)
            {
                Assert.That(index, Is.InRange(0, vertices.Length - 1));
            }
        }
    }
}
