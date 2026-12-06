# Hệ thống Sinh Marker Vuforia AR (A1.5) & Phiếu Học Tập Toán 12 Tự Động

Pipeline **Single Source of Truth** từ [`config/exercises.json`](config/exercises.json) phục vụ dạy học chủ đề **Thể tích khối tròn xoay quanh trục $Ox$ (Toán 12)** theo chu trình sư phạm **POE (Predict – Observe – Explain)** trên **Unity + Vuforia Engine**.

Một lệnh build xuất đồng bộ 3 đầu ra khớp nhau chính xác từng milimet:
1. **Ảnh Target PNG (300 DPI, `2126 × 1594 px`, RGB 24-bit)** & vector **SVG** chuẩn bị nạp trực tiếp lên **Vuforia Target Manager** (`Width = 0.18 m`).
2. **Phiếu học tập PDF khổ A4 dọc (`210 × 297 mm`)** tỉ lệ vật lý 1:1 kèm vùng POE và thước đo kiểm chuẩn `5.0 cm`.
3. **Tệp hiệu chuẩn [`out/unity/manifest.json`](out/unity/manifest.json)** + Script Unity [`WorksheetData.cs`](unity/Runtime/WorksheetData.cs) và [`WorksheetManifestImporter.cs`](unity/Editor/WorksheetManifestImporter.cs) tự động căn chỉnh `GraphRoot` (`1 đơn vị = 1 cm`).

---

## 1. Cấu trúc thư mục

```text
.
├── config/
│   └── exercises.json                 # Nguồn dữ liệu bài tập WS-01..WS-05 (mở rộng dễ dàng WS-20)
├── src/
│   ├── __init__.py
│   ├── schemas.py                     # Kiểm tra đầu vào bằng Pydantic v2 & SymPy
│   ├── codebook.py                    # Mã hóa 16-bit (Hamming >= 5, bất đối xứng quay)
│   ├── corner_a15.py                  # Dựng hình học 4 cụm góc phong cách A1.5
│   ├── graph_plotter.py               # Vẽ hàm số, (tùy chọn miền (H)), né va chạm nhãn & tính gốc O
│   ├── exporter.py                    # Xuất PNG 300 DPI, SVG, PDF A4 đơn/gộp & manifest.json
│   ├── spec_sheet.py                  # Sinh bản vẽ thông số kỹ thuật CAD WS-00 (SVG, PNG, PDF A4)
│   ├── qa_validator.py                # Kiểm định lề 15 mm, FAST corner & ORB cross-similarity
│   └── cli.py                         # Điểm chạy CLI (python -m src.cli build)
├── unity/
│   ├── Runtime/
│   │   └── WorksheetData.cs           # ScriptableObject & helper gắn GraphRoot vào ImageTarget
│   └── Editor/
│       └── WorksheetManifestImporter.cs # Editor Tool đọc manifest.json & sinh WorksheetData.asset
├── tests/
│   └── test_pipeline.py               # Bộ kiểm thử tự động pytest
├── requirements.txt
└── README.md
```

---

## 2. Cài đặt môi trường Python

Khuyến nghị Python **3.11** hoặc **3.12**:

### Windows (PowerShell)
```powershell
python -m venv .venv
.\.venv\Scripts\Activate.ps1
pip install --upgrade pip
pip install -r requirements.txt
```

### macOS / Linux
```bash
python3 -m venv .venv
source .venv/bin/activate
pip install --upgrade pip
pip install -r requirements.txt
```

---

## 3. Chạy Pipeline & Kiểm thử (Build + Test)

### Sinh toàn bộ target, PDF và manifest
```bash
python -m src.cli build
```
Hoặc chỉ định đường dẫn tùy chỉnh:
```bash
python -m src.cli build --config config/exercises.json --out out
```

Đầu ra sau khi chạy thành công:
- `out/targets/WS-01.png` ... `WS-05.png` (300 DPI, `2126 × 1594 px`, RGB 24-bit, `< 2.25 MB`, lề trắng `15 mm` sạch; mặc định ẩn miền `(H)` khi `show_region_h: false` trong `global_config`)
- `out/targets/WS-01.svg` ... `WS-05.svg`
- `out/spec/WS-00.svg`, `out/spec/WS-00.png` (300 DPI RGB), `out/spec/WS-00_A4.pdf` (bản vẽ thông số kỹ thuật vật lý kiểu CAD & bảng tọa độ gốc `O`, tách riêng khỏi `targets/`, `manifest.json` và QA)
- `out/worksheets/WS-01_A4.pdf` ... `WS-05_A4.pdf` + `out/worksheets/All_Worksheets_A4.pdf`
- `out/unity/manifest.json`
- `out/qa_report.json` (kiểm tra lề `15 mm`, FAST keypoint >= 30 ở cả 4 góc, độ tương đồng chéo ORB < 15%)

### Chạy kiểm thử tự động
```bash
pytest -v
```

---

## 4. Hướng dẫn thêm bài tập mới (ví dụ `WS-06`)

Mở [`config/exercises.json`](config/exercises.json) và thêm một phần tử vào mảng `"exercises"`:

```json
{
  "ws_id": "WS-06",
  "index": 6,
  "sheet_label": "Phiếu số 06/06",
  "title": "THỂ TÍCH KHỐI TRÒN XOAY QUANH TRỤC Ox",
  "math": {
    "expr": "exp(0.3*x)",
    "label_latex": "$y = e^{0.3x}$",
    "domain_text": "$x \\in [0, 3]$",
    "domain": [0.0, 3.0],
    "x_axis_range": [-0.5, 4.2],
    "y_axis_range": [-0.5, 3.2],
    "x_ticks": [1, 2, 3, 4],
    "y_ticks": [1, 2, 3],
    "special_x_labels": {},
    "volume_formula_latex": "$V = \\pi \\int_{0}^{3} (e^{0.3x})^2\\,dx$",
    "step_hint_latex": "$V = \\pi \\cdot \\left[\\frac{e^{0.6x}}{0.6}\\right]_{0}^{3}$",
    "exact_volume": 26.440007
  },
  "poe_content": {
    "predict_prompt": "Dự đoán hình dáng phần loe của khối tròn xoay khi quay (H) quanh trục Ox:",
    "observe_checks": [
      "Bề mặt loe có mở rộng theo cấp số mũ khi x tăng từ 0 đến 3 không?",
      "Kiểm tra bán kính đáy nhỏ (x = 0) và đáy lớn (x = 3) trên mô hình 3D:"
    ]
  }
}
```

### Các ràng buộc Pydantic v2 kiểm tra tự động khi chạy `build`
- `ws_id` và `index` không được trùng lặp.
- `domain[0] < domain[1]` và nằm trọn trong `x_axis_range`.
- Biểu thức `expr` hợp lệ với SymPy (biến duy nhất `x`), trả về giá trị thực hữu hạn trong miền `domain` và nằm gọn trong `y_axis_range`.
- Vùng đồ thị `[x_axis_range, y_axis_range]` nằm trong vùng lõi an toàn, không chạm vào lề trắng `15 mm` và không đè lên 4 cụm góc A1.5.

---

## 5. Hướng dẫn in ấn A4 chuẩn 1:1 & Kiểm chuẩn thước `5.0 cm`

Để mô hình 3D AR trong Unity (`localScale = 0.01`, `Width = 0.18 m`) khớp chính xác từng milimet với hệ trục trên giấy:
1. Mở `out/worksheets/All_Worksheets_A4.pdf` bằng Adobe Acrobat Reader, Chrome, Edge hoặc Preview.
2. Khổ giấy: **A4 Portrait (210 × 297 mm)**.
3. Trong hộp thoại in, **BẮT BUỘC** chọn tỉ lệ:
   - **Actual Size** / **100%** / **Custom Scale: 100%**.
   - **TUYỆT ĐỐI KHÔNG** chọn *Fit to Page*, *Shrink to Printable Area* hay *Scale to Fit*.
4. Sau khi in, đặt thước kẻ thật lên thanh đo kiểm chuẩn **5.0 cm** ở góc dưới bên trái mỗi phiếu:
   - Độ dài thực tế từ vạch `0` đến vạch `5` phải đúng **5.0 cm** (sai số chấp nhận `±0.2 mm`).
   - Nếu bị lệch (ví dụ còn `4.8 cm`), kiểm tra lại cài đặt *Actual Size (100%)* của trình điều khiển máy in.

---

## 6. Tích hợp Vuforia Target Manager & Unity Editor

### A. Nạp Marker lên Vuforia Target Manager
1. Tạo **Device Database** mới trên Vuforia Developer Portal.
2. Upload từng ảnh trong `out/targets/WS-01.png` ... `WS-05.png` dưới dạng **Single Image** với **`Width = 0.18`** (mét, tương ứng `180 mm`).
3. Kiểm tra Star Rating mục tiêu **4–5 sao**:
   - Nếu phiếu nào đạt **< 4 sao**, giữ nguyên phong cách A1.5 và tinh chỉnh nhẹ các tham số trong `"global_config"` của `config/exercises.json`:
     - Tăng nhẹ `"polygon_size_mm"` từ `3.8` lên `4.2`.
     - Tăng nhẹ `"inner_stroke_mm"` từ `0.45` lên `0.55`.
     - Bật `"extra_long_arm_notch": true` để thêm 1 khấc phụ trên cạnh dài.
   - Chạy lại `python -m src.cli build` và kiểm định lại `out/qa_report.json`.

### B. Tự động hiệu chuẩn trong Unity
1. Sao chép thư mục `unity/Runtime/` và `unity/Editor/` vào `Assets/ARMath/` trong project Unity.
2. Trong Unity Editor, mở menu **`Tools > AR Math > Quick Import Default Manifest`** (hoặc **`Import Worksheet Manifest...`**) để đọc `out/unity/manifest.json` và tự động tạo/cập nhật `Assets/ARMath/WorksheetData/WS-0x_WorksheetData.asset`.
3. Gắn `GraphRoot` làm con của `ImageTarget` bằng `WorksheetManifestImporter.AttachAndCalibrateInEditor(...)` hoặc component `WorksheetGraphRootAnchor`:
   - `localPosition = new Vector3(originOffset.x, 0f, originOffset.z)`
   - `localScale = Vector3.one * unitScaleMeters` (`0.01`, tức `1 đơn vị = 1 cm`).
4. **Quan trọng (Chống trôi khi soi gần ~20 cm):** Mở `Window > Vuforia Configuration` và bật **Device Pose Observer (Extended Tracking)** để khi học sinh đưa camera lại gần đồ thị và một phần cụm góc A1.5 ra khỏi khung hình, khối tròn xoay 3D vẫn bám chặt vào mặt giấy.
