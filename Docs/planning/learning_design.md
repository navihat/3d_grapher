# Bộ bài POE – Diện tích hình phẳng và thể tích khối tròn xoay quanh Ox

**Ngày thực hiện:** 02/12/2026 · **Người thực hiện:** Hùng

Sprint 3 · Hùng · Bản điều chỉnh 3 dạng bài · Căn cứ: SGK Toán 12 tập 2 (Kết nối tri thức), Bài 13: mục 1a (diện tích hình phẳng giới hạn bởi một đồ thị, trục hoành, $x = a$, $x = b$), mục 1b (diện tích hình phẳng giới hạn bởi hai đồ thị, $x = a$, $x = b$) và mục 2b (thể tích khối tròn xoay).

File này bao gồm mục tiêu học tập và 3 bài tập theo hướng POE

## Mục tiêu học tập

Mục tiêu bám theo phần "Kiến thức, kĩ năng" của Bài 13 (dùng tích phân tính diện tích hình phẳng và thể tích vật thể) cùng các công thức trọng tâm: $S = \int_a^b |f(x)|\,dx$, $S = \int_a^b |f(x) - g(x)|\,dx$ và $V = \pi \int_a^b f^2(x)\,dx$ (mở rộng sang khối tròn xoay có lõi rỗng $V = \pi \int_a^b \left[f^2(x) - g^2(x)\right]\,dx$ khi $f(x) \ge g(x) \ge 0$). Bộ bài gồm 3 bài đại diện cho 3 dạng toán; mỗi mục tiêu gắn với các bài đo tương ứng.

| Mục tiêu | Nội dung | Bằng chứng đạt | Bài đo |
| :--- | :--- | :--- | :--- |
| MT1 | Xác định miền phẳng giới hạn bởi một đồ thị $y = f(x)$ với trục $Ox$ hoặc bởi hai đồ thị $y = f(x)$, $y = g(x)$ trên $[a; b]$; tìm giao điểm trong $[a; b]$ để xét dấu $f(x)$ hoặc $f(x) - g(x)$ | Nêu đúng cận $a, b$, vị trí tương đối giữa đồ thị với $Ox$ (hoặc giữa hai đồ thị) và nghiệm cắt nhau trên $[a; b]$ | 1, 3 |
| MT2 | Lập và tính đúng diện tích hình phẳng $S = \int_a^b \lvert f(x) \rvert\,dx$ (tách đoạn tại nghiệm khi $f$ đổi dấu) và $S = \int_a^b \lvert f(x) - g(x) \rvert\,dx$; phân biệt $S$ với tích phân không có dấu giá trị tuyệt đối | Tính đúng $S$; giải thích được vì sao phải giữ dấu giá trị tuyệt đối khi hàm số đổi dấu | 1, 3 |
| MT3 | Mô tả khối tròn xoay tạo thành khi quay miền phẳng quanh trục $Ox$ (khối đặc hoặc khối có lõi rỗng bên trong); dự đoán hoặc so sánh thể tích | Dự đoán đúng hình dạng khối, cấu trúc đặc/rỗng hoặc kết quả so sánh, kèm lý do | 2, 3 |
| MT4 | Xác định mặt cắt vuông góc với $Ox$ (hình tròn bán kính $f(x)$ hoặc hình vành khăn bán kính ngoài $f(x)$, bán kính trong $g(x)$); lập và tính đúng thể tích $V$ | Nêu đúng bán kính mặt cắt, diện tích mặt cắt $S(x)$ và tính đúng $V$ | 2, 3 |
| MT5 | Phát hiện và giải thích bản chất hình học đằng sau các lỗi sai thường gặp (bỏ dấu giá trị tuyệt đối, quên bình phương bán kính, hoặc viết nhầm $\pi(f - g)^2$ thay vì $\pi(f^2 - g^2)$) | Chỉ ra đúng lỗi sai trong công thức tích phân, giải thích bằng hình học/mặt cắt và sửa lại đúng | 1, 2, 3 |

**Tiêu chí đạt chung:** Đúng ít nhất 4/5 câu trong bài kiểm tra đánh giá sau hoạt động (mỗi câu ứng với một mục tiêu), trong đó bắt buộc đạt MT2 và MT4. Việc quan sát mô hình AR đóng vai trò hỗ trợ trực quan, không thay thế cho lập luận giải thích và tính toán tích phân.

## Cách dùng

Mỗi bài đi theo bốn bước: **Dự đoán (Predict)** $\rightarrow$ **Quan sát (Observe)** $\rightarrow$ **Giải thích (Explain)** $\rightarrow$ **Lập tích phân và nộp đáp số**. Mỗi bài có 3 câu dự đoán trắc nghiệm; học sinh nộp xong phần dự đoán thì ứng dụng mới mở khóa mô hình AR và không hiển thị đáp án trước khi học sinh nộp lời giải.

| Bài | Dạng bài | Hàm, cận | Nguồn SGK | Mục tiêu | Đáp án |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | Diện tích (1 đồ thị và trục $Ox$) | $y = \sin x$, $[0; 2\pi]$ | Ví dụ 2 (H.4.14) | MT1, MT2, MT5 | $S = 4$ ($\int_0^{2\pi} \sin x\,dx = 0$) |
| 2 | Thể tích khối tròn xoay (1 đồ thị và trục $Ox$) | $y = 2x - x^2$, $[0; 2]$ | Bài tập 4.17 | MT3, MT4, MT5 | $V = \frac{16\pi}{15}$ |
| 3 | Cả diện tích và thể tích (giới hạn bởi 2 đồ thị) | $y = \sqrt{x}$, $y = x^2$, $[0; 1]$ | Bài tập 4.15d | MT1, MT2, MT3, MT4, MT5 | $S = \frac{1}{3}$; $V = \frac{3\pi}{10}$ |

---

## Bài 1 – Diện tích hình phẳng giới hạn bởi một đồ thị và trục Ox (SGK Ví dụ 2)

**Đề bài.** Cho hình phẳng giới hạn bởi đồ thị hàm số $y = \sin x$, trục hoành và hai đường thẳng $x = 0$, $x = 2\pi$. Một bạn học sinh tính $\int_0^{2\pi} \sin x\,dx = -\cos x \Big|_0^{2\pi} = 0$ và kết luận diện tích hình phẳng bằng $0$. Yêu cầu: dự đoán và giải thích, rồi lập tích phân tính diện tích $S$ đúng.

**Dự đoán (trước khi xem AR).**

1. Kết luận $S = 0$ của bạn học sinh:
   * A. Đúng, vì tích phân bằng $0$ thì diện tích hình phẳng bằng $0$
   * B. Sai, vì hình phẳng vẫn có phần diện tích nằm dưới trục hoành nên $S > 0$
   * C. Chưa đủ cơ sở để kết luận vì hàm $\sin x$ tuần hoàn
2. Gọi $S_1$ là diện tích phần miền phía trên trục hoành. Diện tích $S$ của cả miền gấp mấy lần $S_1$?
   * A. $0$ lần
   * B. $1/2$ lần
   * C. $1$ lần
   * D. $2$ lần
3. Lý do nào giải thích đúng nhất vì sao tích phân bằng $0$ nhưng diện tích khác $0$?
   * A. Hai phần miền đối xứng qua điểm $(\pi; 0)$ nên tích phân trên hai đoạn trái dấu và triệt tiêu nhau, còn diện tích luôn cộng giá trị dương của cả hai phần.
   * B. Phần miền phía dưới trục hoành nằm ở nửa mặt phẳng âm nên không được tính vào diện tích hình phẳng.
   * C. Công thức tích phân chỉ áp dụng đúng cho nửa chu kỳ $[0; \pi]$, không áp dụng được trên cả đoạn $[0; 2\pi]$.
   * D. Phần miền phía trên trục hoành rộng hơn nên bù trừ làm tích phân trên cả đoạn bằng $0$.

**Quan sát (AR).** Ứng dụng tô hai phần miền bằng hai màu khác nhau. Học sinh kéo thanh chọn $x$ để quan sát điểm đồ thị cắt trục hoành tại $x = \pi$ và so sánh độ cao hai phần tại các điểm đối xứng qua $x = \pi$ (ví dụ $x = \frac{\pi}{2}$ và $x = \frac{3\pi}{2}$).

**Giải thích.**

* *Từ quan sát AR:* Đồ thị cắt trục hoành tại điểm nào trên $(0; 2\pi)$? Trên đoạn $[\pi; 2\pi]$, đồ thị nằm phía trên hay phía dưới trục hoành, nên tích phân $\int_\pi^{2\pi} \sin x\,dx$ mang dấu gì?
* *Kết luận:* Nếu diện tích phần phía trên trục hoành là $2$, thì tích phân của phần phía dưới bằng bao nhiêu? Từ đó giải thích vì sao tổng $\int_0^{2\pi} \sin x\,dx = 0$ nhưng diện tích thực tế lại khác $0$ (và kiểm tra lại dự đoán ban đầu của em).

**Lập tích phân.** Tách $S = \int_0^{2\pi} |\sin x|\,dx$ thành hai tích phân bỏ được dấu giá trị tuyệt đối và tính $S$.

**Đáp án Dự đoán.** 1. B; 2. D; 3. A.

**Đáp án.** **B (Sai)**; $S$ gấp $2$ lần $S_1$. Đồ thị cắt trục hoành tại $x = \pi$; trên $[0; \pi]$ thì $\sin x \ge 0$ (nằm trên $Ox$), trên $[\pi; 2\pi]$ thì $\sin x \le 0$ (nằm dưới $Ox$) nên tích phân trên $[\pi; 2\pi]$ mang dấu âm. Hai phần đối xứng nhau nên tích phân lần lượt là $2$ và $-2$, cộng lại triệt tiêu bằng $0$. Khi tính diện tích phải lấy giá trị tuyệt đối:

$$S = \int_0^{2\pi} |\sin x|\,dx = \int_0^\pi \sin x\,dx + \int_\pi^{2\pi} (-\sin x)\,dx = 2 + 2 = \mathbf{4}$$

**Rubric Explain.**

* *Đúng:* Nêu được tích phân trên $[\pi; 2\pi]$ mang dấu âm ($-2$) nên cộng với phần trên ($+2$) bị triệt tiêu thành $0$, còn diện tích phải cộng hai phần dương ($2 + 2 = 4$).
* *Một phần:* Nêu được phần dưới trục hoành mang dấu âm nhưng chưa giải thích rõ sự triệt tiêu giữa hai phần bằng nhau.
* *Sai:* Vẫn kết luận $S = 0$ hoặc cho rằng phần dưới trục hoành không có diện tích.

---

## Bài 2 – Thể tích khối tròn xoay quanh trục Ox (SGK Bài tập 4.17)

**Đề bài.** Cho hình phẳng giới hạn bởi parabol $y = 2x - x^2$, trục hoành và hai đường thẳng $x = 0$, $x = 2$. Quay hình phẳng này quanh trục $Ox$. Yêu cầu: dự đoán hình dạng khối và thể tích so với hình trụ, tìm lỗi sai trong lời giải dưới đây, rồi giải lại cho đúng. Một bạn học sinh viết lời giải:

$$V = \pi \int_0^2 (2x - x^2)\,dx = \left.\pi\left(x^2 - \frac{x^3}{3}\right)\right|_0^2 = \frac{4\pi}{3}$$

**Dự đoán (trước khi xem AR).**

1. Khối tạo thành có hình dạng nào?
   * A. Hình nón
   * B. Khối thắt lại ở giữa, như chiếc đồng hồ cát
   * C. Hình trụ
   * D. Khối phình to ở giữa, thuôn nhọn dần về hai đầu
2. So với hình trụ có bán kính đáy $R = 1$, chiều cao $h = 2$ (thể tích $2\pi$), thể tích khối này khoảng bao nhiêu?
   * A. Gần bằng $2\pi$
   * B. Khoảng $3/4$ thể tích hình trụ
   * C. Khoảng $1/2$ thể tích hình trụ
   * D. Chưa đến $1/4$ thể tích hình trụ
3. Lý do nào giải thích đúng nhất vì sao thể tích khối nhỏ hơn thể tích hình trụ?
   * A. Bán kính mặt cắt của khối nhỏ hơn $1$ tại hầu hết mọi điểm trên $[0; 2]$ và chỉ đạt bằng $1$ tại đúng $x = 1$.
   * B. Chiều dài của khối tròn xoay dọc theo trục $Ox$ ngắn hơn chiều cao của hình trụ.
   * C. Đường sinh của khối là đường cong parabol nên diện tích xung quanh luôn nhỏ hơn hình trụ.
   * D. Mặt cắt của khối tròn xoay thay đổi hình dạng từ hình tròn sang hình elip ở hai đầu.

**Quan sát (AR).** Ứng dụng hiển thị khối tròn xoay và hình trụ bán kính $1$, chiều dài $2$ dạng khung mờ bao quanh để đối chiếu. Học sinh chọn mặt cắt vuông góc với $Ox$ tại $x = 0{,}5$; $1$; $1{,}5$ và đọc bán kính.

**Giải thích.**

* *Từ quan sát AR:* Khi cắt khối bằng mặt phẳng vuông góc với trục $Ox$ tại hoành độ $x$, mặt cắt là hình gì và có bán kính $R(x)$ bằng bao nhiêu? Khi đó diện tích mặt cắt $S(x)$ tính theo công thức nào?
* *Kết luận:* So sánh công thức diện tích mặt cắt $S(x)$ em vừa viết với biểu thức bên trong dấu tích phân ở lời giải của bạn học sinh: bạn đã làm thiếu thao tác gì và kết quả $\frac{4\pi}{3}$ thực chất là $\pi$ nhân với đại lượng nào?

**Lập tích phân.** Viết lại tích phân đúng và tính thể tích $V$.

**Đáp án Dự đoán.** 1. D; 2. C; 3. A.

**Đáp án.**

* *Nhận dạng & so sánh:* Khối phình ở giữa (bán kính lớn nhất $f(1) = 1$) và thuôn về hai đầu; thể tích khoảng một nửa thể tích hình trụ vì $f(x) \le 1$ trên $[0; 2]$.
* *Chỉ ra lỗi sai:* Mặt cắt vuông góc với $Ox$ tại $x$ là hình tròn bán kính $R(x) = f(x) = 2x - x^2$, nên diện tích mặt cắt là $S(x) = \pi R^2(x) = \pi(2x - x^2)^2$. Bạn học sinh viết $\pi \int_0^2 (2x - x^2)\,dx$ là **quên bình phương bán kính** (thực chất bạn đã tính $\pi$ nhân với diện tích hình phẳng $S = \frac{4}{3}$, chứ không phải thể tích).
* *Tính đúng:*

$$V = \pi \int_0^2 (2x - x^2)^2\,dx = \pi \int_0^2 (4x^2 - 4x^3 + x^4)\,dx = \pi\left(\frac{32}{3} - 16 + \frac{32}{5}\right) = \mathbf{\frac{16\pi}{15}} \approx 3{,}35 \text{ (khoảng } 53\% \text{ của } 2\pi\text{)}$$

**Rubric Explain.**

* *Đúng:* Nêu được mặt cắt là hình tròn bán kính $f(x)$ nên diện tích mặt cắt phải là $\pi f^2(x)$, từ đó chỉ ra bạn học sinh bị thiếu bình phương.
* *Một phần:* Chỉ ra được lỗi "thiếu bình phương" nhưng chưa giải thích được nguồn gốc bình phương đến từ công thức diện tích hình tròn $\pi R^2$.
* *Sai:* Không phát hiện được lỗi sai trong công thức của bạn học sinh.

---

## Bài 3 – Diện tích và thể tích của hình phẳng giới hạn bởi hai đồ thị (SGK Bài tập 4.15d)

**Đề bài.** Cho hình phẳng $(H)$ giới hạn bởi đồ thị hai hàm số $y = \sqrt{x}$, $y = x^2$ và hai đường thẳng $x = 0$, $x = 1$. Khi tính thể tích khối tròn xoay sinh ra do quay $(H)$ quanh trục $Ox$, một bạn học sinh viết công thức $V = \pi \int_0^1 (\sqrt{x} - x^2)^2\,dx$. Yêu cầu: dự đoán cấu tạo khối và nhận xét công thức của bạn, giải thích qua quan sát AR, rồi lập tích phân tính cả diện tích $S$ của $(H)$ và thể tích $V$ của khối tròn xoay.

**Dự đoán (trước khi xem AR).**

1. Khi quay hình phẳng $(H)$ quanh trục $Ox$, khối tròn xoay tạo thành có đặc điểm nào?
   * A. Là một khối đặc hoàn toàn từ trục $Ox$ ra đến mặt ngoài.
   * B. Là một khối có vỏ ngoài cong lồi và có lõi rỗng dạng phễu khoét sâu ở bên trong dọc theo trục $Ox$.
   * C. Gồm hai khối nón đặc tách rời nhau ở hai đầu $x = 0$ và $x = 1$.
   * D. Là một khối trụ rỗng có thành dày không đổi từ $x = 0$ đến $x = 1$.
2. Công thức $V = \pi \int_0^1 (\sqrt{x} - x^2)^2\,dx$ của bạn học sinh so với thể tích thật của khối tròn xoay sẽ như thế nào?
   * A. Bằng đúng thể tích thật, vì chiều cao của dải phẳng là $\sqrt{x} - x^2$ nên quay quanh $Ox$ tạo bán kính $\sqrt{x} - x^2$.
   * B. Lớn hơn thể tích thật, vì lấy hiệu rồi bình phương làm tăng giá trị biểu thức.
   * C. Nhỏ hơn thể tích thật, vì diện tích mặt cắt hình vành khăn $\pi(R^2 - r^2)$ lớn hơn diện tích hình tròn $\pi(R - r)^2$ khi $R > r > 0$.
   * D. Bằng $0$, vì hai đồ thị cắt nhau tại $x = 0$ và $x = 1$.
3. Lý do nào giải thích đúng nhất cách xác định diện tích mặt cắt $S(x)$ của khối tròn xoay này tại hoành độ $x \in (0; 1)$?
   * A. Mặt cắt vuông góc với $Ox$ là hình tròn đặc có bán kính bằng khoảng cách giữa hai đồ thị: $R(x) = \sqrt{x} - x^2$.
   * B. Mặt cắt vuông góc với $Ox$ là hình vành khăn giới hạn bởi đường tròn ngoài bán kính $R = \sqrt{x}$ và đường tròn trong bán kính $r = x^2$, nên $S(x) = \pi R^2 - \pi r^2$.
   * C. Mặt cắt vuông góc với $Ox$ là hình vành khăn giới hạn bởi đường tròn ngoài bán kính $R = x^2$ và đường tròn trong bán kính $r = \sqrt{x}$, nên $S(x) = \pi R^2 - \pi r^2$.
   * D. Mặt cắt vuông góc với $Ox$ là hình chữ nhật có chiều rộng $\sqrt{x} - x^2$ và chiều dài $2\pi$.

**Quan sát (AR).**

* *Bước 1 (Miền 2D):* Ứng dụng hiển thị miền phẳng $(H)$ giới hạn bởi đường cong trên $y = \sqrt{x}$ (màu xanh) và đường cong dưới $y = x^2$ (màu cam) trên $[0; 1]$. Học sinh kéo thanh trượt $x$ để quan sát đoạn thẳng đứng nối hai đồ thị có độ dài $h(x) = \sqrt{x} - x^2$.
* *Bước 2 (Khối 3D & mặt cắt):* Học sinh bật chế độ quay $(H)$ quanh trục $Ox$ và cắt khối tại $x = 0{,}25$. Ứng dụng hiển thị mặt cắt hình **vành khăn** màu nổi bật (lõi giữa trống rỗng), đồng thời đặt cạnh đó một hình tròn đặc màu mờ có bán kính $R - r = \sqrt{0{,}25} - (0{,}25)^2 = 0{,}4375$ để so sánh trực tiếp độ rộng hai phần diện tích.

**Giải thích.**

* *Từ quan sát AR:* Trên khoảng $(0; 1)$, đồ thị nào nằm phía trên? Tại $x = 0{,}25$, bán kính ngoài $R$, bán kính trong $r$ của mặt cắt hình vành khăn bằng bao nhiêu, và diện tích mặt cắt hình vành khăn lớn hơn hay nhỏ hơn diện tích hình tròn bán kính $R - r$?
* *Kết luận:* Viết biểu thức tổng quát diện tích mặt cắt $S(x)$ tại hoành độ $x \in [0; 1]$ và giải thích vì sao bạn học sinh viết $\pi(\sqrt{x} - x^2)^2$ là sai (đối chiếu với dự đoán câu 2 của em).

**Lập tích phân.**

1. Lập tích phân và tính diện tích hình phẳng $S$ của miền $(H)$.
2. Lập tích phân và tính thể tích $V$ của khối tròn xoay tạo thành khi quay $(H)$ quanh trục $Ox$.

**Đáp án Dự đoán.** 1. B; 2. C; 3. B.

**Đáp án.**

* *Nhận dạng & giải thích lỗi sai:* Trên $[0; 1]$, $\sqrt{x} \ge x^2 \ge 0$ (đồ thị $y = \sqrt{x}$ nằm trên $y = x^2$). Khi quay quanh $Ox$, khối tạo thành có lõi rỗng hình phễu bên trong. Tại $x = 0{,}25$, mặt cắt là hình vành khăn có bán kính ngoài $R = 0{,}5$, bán kính trong $r = 0{,}0625$, diện tích mặt cắt là $\pi(0{,}5^2 - 0{,}0625^2) \approx 0{,}246\pi$, lớn hơn diện tích hình tròn bán kính $R - r = 0{,}4375$ là $\pi(0{,}4375)^2 \approx 0{,}191\pi$. Bạn học sinh nhầm rằng quay đoạn thẳng độ dài $R - r$ quanh $Ox$ sẽ tạo ra hình tròn bán kính $R - r$, trong khi thực tế thể tích khối rỗng bằng hiệu thể tích khối ngoài và khối lõi trong: $S(x) = \pi R^2(x) - \pi r^2(x) = \pi\left[(\sqrt{x})^2 - (x^2)^2\right] = \pi(x - x^4)$.
* *Tính diện tích $S$:*

$$S = \int_0^1 \left|\sqrt{x} - x^2\right|\,dx = \int_0^1 \left(\sqrt{x} - x^2\right)\,dx = \left.\left(\frac{2}{3}x\sqrt{x} - \frac{x^3}{3}\right)\right|_0^1 = \frac{2}{3} - \frac{1}{3} = \mathbf{\frac{1}{3}}$$

* *Tính thể tích $V$:*

$$V = \pi \int_0^1 \left[(\sqrt{x})^2 - (x^2)^2\right]\,dx = \pi \int_0^1 (x - x^4)\,dx = \left.\pi\left(\frac{x^2}{2} - \frac{x^5}{5}\right)\right|_0^1 = \pi\left(\frac{1}{2} - \frac{1}{5}\right) = \mathbf{\frac{3\pi}{10}}$$

**Rubric Explain.**

* *Đúng:* Nêu được đồ thị $y = \sqrt{x}$ nằm trên $y = x^2$, mặt cắt vuông góc với $Ox$ là hình vành khăn có diện tích $\pi R^2 - \pi r^2 = \pi(x - x^4)$, từ đó giải thích được công thức $\pi(R - r)^2$ của bạn học sinh là sai (tính thiếu phần diện tích).
* *Một phần:* Chỉ ra được khối có lõi rỗng hoặc công thức đúng phải là $\pi(f^2 - g^2)$ nhưng chưa giải thích được qua diện tích mặt cắt hình vành khăn.
* *Sai:* Cho rằng công thức $\pi(\sqrt{x} - x^2)^2$ của bạn học sinh là đúng hoặc nhầm thứ tự hàm trên – hàm dưới.