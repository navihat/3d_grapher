{
  "global_config": {
    "target_width_mm": 180.0,
    "target_height_mm": 135.0,
    "dpi": 300,
    "safety_margin_mm": 15.0,
    "unit_scale_mm": 10.0,
    "corner_style": "A1.5",
    "corner_arm_mm": 22.0,
    "main_stroke_mm": 0.9,
    "inner_stroke_mm": 0.45,
    "stroke_center_gap_mm": 2.1,
    "step_depth_mm": 1.8,
    "polygon_size_mm": 3.8,
    "colors": {
      "background": "#FFFFFF",
      "corner_line": "#222222",
      "corner_poly": "#1E1E1E",
      "axis": "#1F1F1F",
      "curve": "#111111",
      "hatch": "#BFBFBF",
      "text": "#1A1A1A",
      "muted": "#555555"
    }
  },
  "exercises": [
    {
      "ws_id": "WS-01",
      "index": 1,
      "sheet_label": "Phiếu số 01/05",
      "title": "THỂ TÍCH KHỐI TRÒN XOAY QUANH TRỤC Ox",
      "math": {
        "expr": "sqrt(x)",
        "label_latex": "$y = \\sqrt{x}$",
        "domain_text": "$x \\in [0, 4]$",
        "domain": [0.0, 4.0],
        "x_axis_range": [-0.5, 5.2],
        "y_axis_range": [-0.5, 3.2],
        "x_ticks": [1, 2, 3, 4, 5],
        "y_ticks": [1, 2, 3],
        "special_x_labels": {},
        "volume_formula_latex": "$V = \\pi \\int_{0}^{4} (\\sqrt{x})^2\\,dx = \\pi \\int_{0}^{4} x\\,dx$",
        "step_hint_latex": "$V = \\pi \\cdot \\left[\\frac{x^2}{2}\\right]_{0}^{4}$",
        "exact_volume": 25.132741
      },
      "poe_content": {
        "predict_prompt": "Mô tả hình dạng và dự đoán vật thể thực tế tương đồng (vd: chảo paraboloid) khi quay (H) quanh trục Ox:",
        "observe_checks": [
          "Khối tròn xoay thực tế có đúng như dự đoán không? Mô tả bề mặt cong:",
          "Quan sát rõ các lát cắt đĩa mỏng bán kính R = f(x) xếp chồng dọc theo trục Ox?"
        ]
      }
    },
    {
      "ws_id": "WS-02",
      "index": 2,
      "sheet_label": "Phiếu số 02/05",
      "title": "THỂ TÍCH KHỐI TRÒN XOAY QUANH TRỤC Ox",
      "math": {
        "expr": "2*sin(x)",
        "label_latex": "$y = 2\\sin(x)$",
        "domain_text": "$x \\in [0, \\pi]$",
        "domain": [0.0, 3.141592653589793],
        "x_axis_range": [-0.5, 4.2],
        "y_axis_range": [-0.5, 3.0],
        "x_ticks": [1, 2, 3.141592653589793, 4],
        "y_ticks": [1, 2],
        "special_x_labels": {
          "3.141592653589793": "$\\pi$"
        },
        "volume_formula_latex": "$V = \\pi \\int_{0}^{\\pi} (2\\sin x)^2\\,dx = 4\\pi \\int_{0}^{\\pi} \\sin^2 x\\,dx$",
        "step_hint_latex": "$V = 2\\pi \\int_{0}^{\\pi} (1 - \\cos 2x)\\,dx$",
        "exact_volume": 19.739209
      },
      "poe_content": {
        "predict_prompt": "Mô tả hình dạng và dự đoán vật thể thực tế tương đồng (vd: bình gốm, quả bóng bầu dục) khi quay (H) quanh Ox:",
        "observe_checks": [
          "Đường kính lớn nhất của khối tròn xoay nằm tại vị trí x bằng bao nhiêu?",
          "Quan sát sự thay đổi bán kính đĩa mỏng R = 2sin(x) từ x = 0 đến x = π:"
        ]
      }
    },
    {
      "ws_id": "WS-03",
      "index": 3,
      "sheet_label": "Phiếu số 03/05",
      "title": "THỂ TÍCH KHỐI TRÒN XOAY QUANH TRỤC Ox",
      "math": {
        "expr": "0.5*x + 1",
        "label_latex": "$y = 0.5x + 1$",
        "domain_text": "$x \\in [0, 4]$",
        "domain": [0.0, 4.0],
        "x_axis_range": [-0.5, 5.2],
        "y_axis_range": [-0.5, 3.8],
        "x_ticks": [1, 2, 3, 4, 5],
        "y_ticks": [1, 2, 3],
        "special_x_labels": {},
        "volume_formula_latex": "$V = \\pi \\int_{0}^{4} (0.5x + 1)^2\\,dx$",
        "step_hint_latex": "$V = \\pi \\int_{0}^{4} (0.25x^2 + x + 1)\\,dx$",
        "exact_volume": 54.454273
      },
      "poe_content": {
        "predict_prompt": "Dự đoán hình khối quen thuộc (vd: ly thủy tinh, hình nón cụt) tạo thành khi quay hình thang (H) quanh Ox:",
        "observe_checks": [
          "So sánh thể tích tính bằng tích phân với công thức hình nón cụt đã học ở Hình học không gian:",
          "Kiểm tra bán kính hai đáy tại x = 0 và x = 4 trên mô hình 3D AR:"
        ]
      }
    },
    {
      "ws_id": "WS-04",
      "index": 4,
      "sheet_label": "Phiếu số 04/05",
      "title": "THỂ TÍCH KHỐI TRÒN XOAY QUANH TRỤC Ox",
      "math": {
        "expr": "0.25*x**2",
        "label_latex": "$y = 0.25x^2$",
        "domain_text": "$x \\in [0, 4]$",
        "domain": [0.0, 4.0],
        "x_axis_range": [-0.5, 5.2],
        "y_axis_range": [-0.5, 4.6],
        "x_ticks": [1, 2, 3, 4, 5],
        "y_ticks": [1, 2, 3, 4],
        "special_x_labels": {},
        "volume_formula_latex": "$V = \\pi \\int_{0}^{4} (0.25x^2)^2\\,dx = \\frac{\\pi}{16} \\int_{0}^{4} x^4\\,dx$",
        "step_hint_latex": "$V = \\frac{\\pi}{16} \\cdot \\left[\\frac{x^5}{5}\\right]_{0}^{4}$",
        "exact_volume": 40.212386
      },
      "poe_content": {
        "predict_prompt": "Dự đoán hình dạng bề mặt lõm (vd: phễu rót cong, loa kèn) tạo thành khi quay miền (H) quanh trục Ox:",
        "observe_checks": [
          "So sánh độ cong mặt ngoài của WS-04 với WS-01 khi quan sát trực diện trên AR:",
          "Quan sát tốc độ tăng bán kính đĩa tròn khi x tiến gần đến 4:"
        ]
      }
    },
    {
      "ws_id": "WS-05",
      "index": 5,
      "sheet_label": "Phiếu số 05/05",
      "title": "THỂ TÍCH KHỐI TRÒN XOAY QUANH TRỤC Ox",
      "math": {
        "expr": "sqrt(4 - x**2)",
        "label_latex": "$y = \\sqrt{4 - x^2}$",
        "domain_text": "$x \\in [-2, 2]$",
        "domain": [-2.0, 2.0],
        "x_axis_range": [-3.0, 3.0],
        "y_axis_range": [-0.5, 3.0],
        "x_ticks": [-2, -1, 1, 2],
        "y_ticks": [1, 2],
        "special_x_labels": {},
        "volume_formula_latex": "$V = \\pi \\int_{-2}^{2} (\\sqrt{4 - x^2})^2\\,dx = \\pi \\int_{-2}^{2} (4 - x^2)\\,dx$",
        "step_hint_latex": "$V = \\pi \\cdot \\left[4x - \\frac{x^3}{3}\\right]_{-2}^{2}$",
        "exact_volume": 33.510322
      },
      "poe_content": {
        "predict_prompt": "Dự đoán hình khối tạo thành (vd: khối cầu, mái vòm đối xứng) khi quay nửa hình tròn (H) quanh trục Ox:",
        "observe_checks": [
          "Mô hình 3D AR có khớp với công thức thể tích khối cầu V = (4/3)πR³ (R = 2) không?",
          "Quan sát tính đối xứng của các đĩa cắt qua mặt phẳng x = 0:"
        ]
      }
    }
  ]
}