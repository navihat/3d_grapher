using NUnit.Framework;
using UnityEngine;

namespace Grapher.Graphing.Tests
{
    // S5-07: GraphRenderer gọi DomainValidator trước khi vẽ. Hàm có tiệm cận hoặc ra ngoài tập xác định
    // trên [a; b] trả lỗi tiếng Việt và không thay hàm đang vẽ.
    // Chỉ thử nhánh báo lỗi: nhánh này trả về trước khi dựng mesh, nên không cần Awake (EditMode không gọi Awake).
    public class GraphRendererTests
    {
        private GameObject _gameObject;
        private GraphRenderer _renderer;

        [SetUp]
        public void SetUp()
        {
            _gameObject = new GameObject("GraphRendererTest");
            _renderer = _gameObject.AddComponent<GraphRenderer>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void Draw_AsymptoteInsideRange_ReturnsVietnameseError()
        {
            var error = _renderer.Draw("1/x", -1f, 1f, null);

            Assert.AreEqual("Hàm số không xác định tại x = 0 thuộc đoạn [-1; 1].", error);
        }

        [Test]
        public void Draw_TanAcrossHalfPi_ReturnsVietnameseError()
        {
            // Không mẫu nào trúng π/2, nhưng vẫn phải báo lỗi thay vì vẽ gai
            var error = _renderer.Draw("tan x", 0f, 2f, null);

            Assert.AreEqual("Hàm số không liên tục gần x = 1,57 thuộc đoạn [0; 2] (có tiệm cận đứng hoặc bước nhảy).",
                error);
        }

        [Test]
        public void Draw_OutsideDomain_ReturnsVietnameseError()
        {
            var error = _renderer.Draw("sqrt(x)", -1f, 4f, null);

            Assert.AreEqual("Hàm số không xác định tại x = -1 thuộc đoạn [-1; 4].", error);
        }

        [Test]
        public void Draw_InvalidFunction_DoesNotReplaceCurrentFunction()
        {
            _renderer.Draw("1/x", -1f, 1f, null);

            Assert.AreEqual("Chưa có hàm số để vẽ.", _renderer.UpdateRange(1f, 2f));
        }

        // S5-06: hai đồ thị
        [Test]
        public void DrawTwo_CurvesCrossInsideRange_ReturnsErrorAndKeepsNoFunction()
        {
            var error = _renderer.Draw("sqrt(x)", "x²", 0f, 2f, null);

            StringAssert.StartsWith("Đồ thị dưới nằm cao hơn đồ thị trên", error);
            Assert.AreEqual("Chưa có hàm số để vẽ.", _renderer.UpdateRange(0f, 1f));
        }

        [Test]
        public void DrawTwo_LowerSyntaxError_NamesLowerCurve()
        {
            StringAssert.StartsWith("Đồ thị dưới: ", _renderer.Draw("sqrt(x)", "x +", 0f, 1f, null));
        }

        [TestCase(2f, 2f)]
        [TestCase(4f, 0f)]
        public void Draw_LowerBoundNotLessThanUpper_ReturnsError(float a, float b)
        {
            Assert.AreEqual("Cận dưới a phải nhỏ hơn cận trên b.", _renderer.Draw("sqrt(x)", a, b, null));
        }
    }
}
