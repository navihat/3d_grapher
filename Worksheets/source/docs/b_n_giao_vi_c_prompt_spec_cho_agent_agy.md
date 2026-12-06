# AGENT HANDOFF BRIEF (AGY): HỆ THỐNG SINH MARKER VUFORIA AR (A1.5) & PHIẾU HỌC TẬP TOÁN 12 TỰ ĐỘNG

> **Hướng dẫn sử dụng:** Copy toàn bộ nội dung tệp này cùng 2 tệp đính kèm (`exercises.json`, `generate_markers_a15.py`) vào workspace cho Agent AGY thực thi.

---

## 1. Bối cảnh & Mục tiêu dự án
Xây dựng một pipeline tự động hóa hoàn toàn theo mô hình **Single Source of Truth** (từ tệp `exercises.json`) phục vụ đề tài ứng dụng AR (Unity + Vuforia) dạy học chủ đề **Thể tích khối tròn xoay quanh trục $Ox$ (Toán 12)** theo chu trình sư phạm **POE (Predict – Observe – Explain)**.

Từ một lần chạy lệnh, hệ thống phải xuất đồng bộ 3 đầu ra khớp nhau chính xác từng milimet:
1. **Ảnh Target PNG (300 DPI)** nạp trực tiếp lên Vuforia Target Manager (mục tiêu đạt **4–5 sao**).
2. **Phiếu học tập PDF khổ A4 dọc** (tỉ lệ vật lý 1:1 cho vùng quét AR ở nửa trên, nội dung POE và thước đo kiểm chuẩn in `5.0 cm` ở nửa dưới).
3. **Tệp hiệu chuẩn `unity/manifest.json` + Script Editor C#** giúp Unity tự động khớp hệ trục `GraphRoot` ($1\text{ đơn vị} = 1\text{ cm}$) với gốc tọa độ $O$ trên giấy mà không cần căn chỉnh thủ công từng bài.

---

## 2. Quy cách thẩm mỹ & Ràng buộc kỹ thuật BẮT BUỘC (Non-Negotiable)

### 2.1. Phong cách Marker lai **A1.5** (Đã chốt thiết kế)
* **CHỈ giữ 4 cụm góc**, vùng đồ thị ở giữa để trắng tinh khôi, thông thoáng.
* **Thành phần mỗi góc (22 × 22 mm):**
  1. **Khung chữ L đường chỉ đôi có khấc giật cấp (từ mẫu A1):** nét ngoài dày `0.9 mm` (`#222222`), nét trong song song mảnh `0.45 mm` (`#222222`), khoảng cách tâm hai nét `2.1 mm` (khe hở thực $> 1.2\text{ mm}$), có khấc bậc thang sắc cạnh tạo cụm đỉnh $90^\circ$.
  2. **3 đa giác vi mô trong lòng góc (từ mẫu A3):** tam giác vuông / hình thoi kích thước `3.5–4.2 mm` màu đen than (`#1E1E1E`), xoay hướng độc nhất theo mã bài.
* **TUYỆT ĐỐI KHÔNG ĐƯỢC THÊM:**
  * KHÔNG thêm vạch chia thước kẻ (ruler ticks).
  * KHÔNG thêm mảng đen đặc kiểu QR code.
  * KHÔNG thêm khung viền chỉ mờ nối liền 4 góc.
  * KHÔNG thêm thanh mã vạch dưới đáy hay vòng tròn tâm ngắm dày đè lên gốc $O(0,0)$.

### 2.2. Chuẩn vật lý & Vuforia Target Manager
* **Kích thước vùng Target:** `180 × 135 mm` (tỉ lệ 4:3, khai báo `Width = 0.18` mét trên Vuforia).
* **Độ phân giải PNG:** Chính xác `2126 × 1594 px` (`300 DPI`), hệ màu **RGB 24-bit (không kênh alpha)**, nền `#FFFFFF`, dung lượng `< 2.25 MB`.
* **Lề an toàn (Safety Margin):** `15 mm` trắng tuyệt đối đều 4 phía ($15/180 = 8.3\% > 8\%$ ngưỡng cắt rìa của Vuforia).
* **Định danh & Chống xoay ngược:** Mã hóa 16-bit chia đều 4 góc (4 bit/góc) đảm bảo **bất đối xứng quay** ($90^\circ, 180^\circ, 270^\circ$) và **khoảng cách Hamming $\ge 5$ bit** giữa mọi cặp phiếu.
* **Tỉ lệ hệ trục $Oxy$:** `1 đơn vị = 10 mm (1 cm)` khớp với `localScale = (0.01, 0.01, 0.01)` của `GraphRoot` trong Unity.

---

## 3. Cấu trúc mã nguồn mục tiêu
Yêu cầu AGY tổ chức repository theo cấu trúc sạch, tách mô-đun từ prototype `generate_markers_a15.py`:

```text
ar-math-marker-pipeline/
├── config/
│   └── exercises.json                 # Nguồn dữ liệu 5 bài WS-01..WS-05 (dễ mở rộng WS-20)
├── src/
│   ├── __init__.py
│   ├── schemas.py                     # Kiểm tra dữ liệu đầu vào (Pydantic)
│   ├── codebook.py                    # Sinh mã 16-bit Hamming >= 5 & bất đối xứng quay
│   ├── corner_a15.py                  # Dựng hình học 4 góc A1.5
│   ├── graph_plotter.py               # Vẽ hàm số SymPy, miền (H), né va chạm nhãn, tính gốc O
│   ├── exporter.py                    # Xuất PNG 300 DPI, SVG, PDF A4 đơn/gộp, unity manifest
│   ├── qa_validator.py                # Kiểm định OpenCV (FAST, lề 15mm, ORB cross-similarity)
│   └── cli.py                         # Điểm chạy CLI (python -m src.cli build --config ...)
├── unity/
│   └── Editor/
│       └── WorksheetManifestImporter.cs  # Script Unity Editor đọc manifest.json & sinh GraphRoot
├── tests/
│   └── test_pipeline.py               # Unit test cho codebook, tọa độ Unity, lề trắng, kích thước PNG
├── out/                               # Thư mục đầu ra (gitignore)
│   ├── targets/                       # WS-01.png, WS-01.svg ...
│   ├── worksheets/                    # WS-01_A4.pdf ... + All_Worksheets_A4.pdf
│   ├── unity/manifest.json
│   └── qa_report.json
├── requirements.txt
└── README.md
```

---

## 4. Kế hoạch thực thi theo từng giai đoạn (Tasks for AGY)

### Giai đoạn 1: Khởi chạy Prototype & Xác minh đầu ra
1. Tạo môi trường ảo Python (`venv`), cài đặt các thư viện: `numpy`, `sympy`, `matplotlib`, `pillow`, `opencv-python`, `pydantic`, `pytest`.
2. Chạy thử ngay script khởi đầu `generate_markers_a15.py` với `exercises.json`.
3. Kiểm tra bằng mắt 5 ảnh trong `out/targets/` và tệp `out/worksheets/All_Worksheets_A4.pdf`:
   * Xác nhận 4 góc đúng phong cách A1.5 (đường chỉ đôi có khấc + 3 đa giác vi mô, không có thước kẻ).
   * Xác nhận tiếng Việt hiển thị đầy đủ dấu, không vỡ font, không đè chữ giữa nhãn $y = f(x)$, miền $(H)$ và hệ trục.
   * Xác nhận `out/qa_report.json` báo `all_passed: true`, độ tương đồng chéo `ORB < 15%`.

### Giai đoạn 2: Tái cấu trúc mô-đun & Bổ sung Validation
1. Tách `generate_markers_a15.py` thành các mô-đun trong thư mục `src/` như kiến trúc ở Mục 3.
2. Viết `src/schemas.py` bằng **Pydantic v2** để bắt lỗi sớm:
   * Chặn `domain[0] >= domain[1]`.
   * Chặn trùng `ws_id`.
   * Kiểm tra biểu thức `expr` hợp lệ với `SymPy` và nằm trọn trong vùng lõi `[x_axis_range, y_axis_range]` không chạm vào 4 cụm góc A1.5.
3. Cải tiến thuật toán né va chạm nhãn trong `graph_plotter.py` cho các hàm nghịch biến hoặc hàm có 2 nhánh đối xứng (như `WS-05`).
4. Viết bộ `pytest` kiểm tra tự động:
   * Mọi mã 16-bit đều bất đối xứng khi xoay và cách nhau $\ge 5$ bit.
   * Ảnh PNG đầu ra đúng `2126 × 1594 px`, mode `RGB`, dung lượng `< 2.25 MB`.
   * Lề trắng `15 mm` bốn phía không có pixel `< 250`.
   * Công thức quy đổi `originOffsetMeters` chính xác sai số $< 0.0005\text{ m}$.

### Giai đoạn 3: Tích hợp Unity Auto-Calibration
1. Viết script `unity/Editor/WorksheetManifestImporter.cs` cho Unity (hỗ trợ Vuforia Engine):
   * Đọc tệp `out/unity/manifest.json`.
   * Tự động tạo/cập nhật `ScriptableObject` (`WorksheetData.asset`) cho từng bài `WS-01..WS-05`.
   * Cung cấp hàm tiện ích gắn `GraphRoot` làm con của `ImageTarget`, tự động gán `localPosition = new Vector3(originOffset.x, 0f, originOffset.z)` và `localScale = Vector3.one * unitScaleMeters`.
   * Ghi chú bật **Device Pose Observer (Extended Tracking)** trong cấu hình Vuforia để mô hình 3D không bị trôi khi học sinh đưa điện thoại sát giấy ($20\text{ cm}$).

### Giai đoạn 4: Vòng lặp tinh chỉnh theo điểm sao Vuforia (Iterative Tuning)
* Sau khi người dùng nạp 5 ảnh `out/targets/*.png` lên Vuforia Target Manager và phản hồi số sao thực tế:
  * Nếu phiếu nào đạt **< 4 sao**: giữ nguyên phong cách A1.5, chỉ điều chỉnh tham số trong `global_config` (tăng nhẹ kích thước đa giác lên `4.2 mm`, thêm 1 khấc phụ trên cạnh dài, hoặc tăng nhẹ độ đậm nét phụ lên `0.55 mm`) rồi xuất lại và chạy QA cho đến khi toàn bộ đạt **4–5 sao**.

---

## 5. Tiêu chí nghiệm thu (Definition of Done)
AGY chỉ báo hoàn thành khi thỏa mãn toàn bộ checklist sau:
- [ ] Chạy một lệnh duy nhất (`python -m src.cli build`) sinh đủ 5 ảnh PNG, 5 SVG, 5 PDF đơn + 1 PDF gộp A4 và `unity/manifest.json`.
- [ ] `pytest` vượt qua 100% test cases.
- [ ] `qa_report.json` đạt `all_passed: true` (lề trắng 15 mm sạch, mọi góc đều đạt mật độ góc FAST tối thiểu, tương đồng chéo ORB thấp).
- [ ] File `README.md` hướng dẫn đầy đủ cách cài đặt, cách thêm bài tập mới `WS-06`, cách in A4 chuẩn `Actual Size (100%)` và cách kiểm chứng bằng thước `5.0 cm` ở chân trang.