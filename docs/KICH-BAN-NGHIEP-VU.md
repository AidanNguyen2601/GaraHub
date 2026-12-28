# GaraHub: kịch bản nghiệp vụ

Tài liệu mô tả các tình huống nghiệp vụ chính, người thực hiện, điều kiện, các bước và kết quả mong đợi. Dùng để đào tạo, nghiệm thu và kiểm thử. Tên vai trò và quyền theo nhóm quyền mặc định; quản trị có thể đổi ở **Quản lý → Phân quyền**.

Ký hiệu vai trò: QL quản lý, QĐ quản đốc, CV cố vấn dịch vụ, T thợ, K thủ kho, TN thu ngân, KT kế toán, AD quản trị chuỗi.

---

## A. Tiếp nhận và sửa chữa

### A1. Nhận xe, lập lệnh sửa chữa
- **Người làm:** CV (quyền *Lệnh sửa chữa: nhận xe, tạo lệnh*).
- **Điều kiện:** xe chưa có lệnh nào đang mở (hệ thống chặn hai lệnh mở cho một xe).
- **Các bước:**
  1. **Tiếp nhận → Lệnh sửa chữa → Tiếp nhận xe**, hoặc bấm **Nhận xe** từ một lịch hẹn.
  2. Nhập biển số. Xe cũ thì hệ thống tự điền khách và xe.
  3. Ghi số km, nhiên liệu, *Tình trạng khi nhận*, đồ để lại trong xe, giờ hẹn giao (có nút **Dùng giờ gợi ý**).
  4. Chọn việc cần làm từ bảng giá công việc. Xe bảo hiểm thì chọn công ty bảo hiểm và mức miễn thường.
  5. **Mở lệnh**. In **phiếu tiếp nhận** cho khách ký.
- **Kết quả:** lệnh ở trạng thái *Mới nhận* và có mã lệnh theo chi nhánh.

### A2. Báo giá và khách duyệt
- **Người làm:** CV, QĐ, QL (*Lệnh sửa chữa: sửa lệnh, báo giá, ghi khách duyệt*).
- **Các bước:**
  1. Trong lệnh, **Thêm hạng mục** (chọn từ bảng giá hoặc tự ghi) và thêm phụ tùng.
  2. **Gửi báo giá**. Lệnh chuyển sang *Chờ khách duyệt*.
  3. Khách duyệt từng mục qua đường dẫn riêng (**Chép đường dẫn cho khách**) hoặc trong app. Cố vấn cũng có thể **Ghi khách trả lời** thay khách.
- **Quy tắc:**
  - Cố vấn giảm giá không được vượt *Cố vấn được giảm tối đa* của chi nhánh, và không được bán dưới giá niêm yết. Vượt mức thì cần người có quyền *Duyệt vượt mức: giá bán*.
  - Chỉ mục đã duyệt mới sinh công đoạn cho xưởng.
- **Kết quả:** lệnh chuyển sang *Đang sửa* khi có mục được duyệt.

### A3. Phân thợ
- **Người làm:** QĐ, QL (*Bảng xưởng: phân thợ, xếp khoang*).
- **Các bước:** **Xưởng → Bảng xưởng → Chưa phân thợ**, chọn công đoạn rồi chọn **Phân thợ**. Chọn một hoặc nhiều thợ (tổng phần chia đủ 100%), chọn khoang và giờ dự kiến.
- **Cách khác:** thợ tự nhận việc thuộc tổ của mình ở **Việc của tôi**.
- **Ngoại lệ:** thợ không thuộc chi nhánh đang chọn thì không phân được.

### A4. Thợ bấm giờ
- **Người làm:** T (*Việc của tôi: nhận việc, bấm giờ*).
- **Các bước:**
  1. Đầu ca bấm **Vào ca**.
  2. Bấm bắt đầu ở thẻ công đoạn. Mỗi thợ chỉ chạy được **một** đồng hồ trên toàn chuỗi.
  3. Phải dừng giữa chừng thì bấm **Tạm dừng** và chọn lý do: chờ phụ tùng, chờ khách, chờ khoang, nghỉ, chuyển việc.
  4. Làm xong bấm **Xong**. Cuối ca bấm **Ra ca**.
- **Quy tắc:** giờ nghỉ trưa nằm trọn trong một lượt thì được trừ ra. Quên tắt đồng hồ thì hệ thống tự dừng ở giờ đóng cửa (sau 30 phút) và đánh dấu để quản đốc sửa.

### A5. Phát sinh trong lúc sửa
- **Người làm:** T báo, CV xử lý.
- **Các bước:**
  1. Thợ chọn **Xin phụ tùng, báo hư hỏng**, kèm ảnh.
  2. Yêu cầu hiện ở **Xưởng → Thợ yêu cầu**. Người có quyền *Thợ yêu cầu: trả lời* bấm **Thêm vào lệnh để báo giá** hoặc **Từ chối yêu cầu**.
  3. Khách duyệt hạng mục mới rồi xưởng mới làm.

### A6. Kiểm tra cuối
- **Người làm:** QĐ, QL (*Kiểm tra cuối: kiểm tra, cho làm lại*).
- **Các bước:** **Xưởng → Kiểm tra**, mở xe rồi chọn **Đạt, chờ giao** hoặc **Chưa đạt**. Chưa đạt thì chọn công đoạn cần làm lại.
- **Kết quả:**
  - Đạt: công của thợ được ghi theo cách tính của từng thợ, và lệnh chuyển sang *Chờ giao*.
  - Làm lại: giờ làm lại vẫn được ghi nhưng không cộng thêm công.

### A7. Thu tiền, giao xe
- **Người làm:** TN, KT, QL thu tiền (*Lệnh sửa chữa: thu tiền*). CV, TN, QL giao xe (*Lệnh sửa chữa: giao xe*).
- **Các bước:**
  1. Trong lệnh bấm **Thu tiền**, chọn hình thức (tiền mặt, chuyển khoản qua VietQR, thẻ, ví điện tử, ghi nợ công ty).
  2. Thu đủ thì bấm **Giao xe** và hẹn lần bảo dưỡng tới.
- **Kết quả:** hệ thống lập hóa đơn theo thuế suất hiệu lực của ngày giao. Lệnh bảo hiểm tách hai hóa đơn: khách trả mức miễn thường và các mục của mình, bảo hiểm trả phần còn lại và ghi vào sổ nợ.

### A8. Hủy lệnh
- **Người làm:** CV, QL (*Lệnh sửa chữa: hủy lệnh*). Phải ghi lý do.

---

## B. Phụ tùng và kho

### B1. Xuất phụ tùng cho lệnh
- **Người làm:** K, QL (*Xuất cho lệnh: xuất, nhận trả*).
- **Các bước:** vào **Phụ tùng → Xuất cho lệnh**, chọn kho và số lượng rồi xuất. Phụ tùng thừa thì **Trả kho**.
- **Quy tắc:** kho không được âm (CSDL chặn).

### B2. Mua hàng
- **Người làm:**
  - K, QL lập đơn (*Mua hàng: lập đơn, nhận hàng, đóng đơn*).
  - QL duyệt đơn (*Mua hàng: duyệt đơn*).
- **Các bước:**
  1. **Lập đơn mua**.
  2. Đơn từ *Đơn mua cần duyệt từ* trở lên thì chờ duyệt, trừ khi người lập có quyền *Duyệt vượt mức: mua hàng*.
  3. **Nhập kho** khi hàng về. Hàng về đủ hoặc không đặt thêm thì **Kết thúc đơn**.

### B3. Chuyển kho, xuất dùng, kiểm kê
- **Người làm:** K, QL (*Tồn kho: chuyển kho, xuất dùng, kiểm kê*).
- **Kết quả:** mọi biến động ghi vào **Sổ kho**. Kiểm kê ghi chênh lệch.

---

## C. Tiền và công

### C1. Thu chi, hủy phiếu
- Xem phiếu thu, sổ quỹ ở **Tiền và công → Thu chi, hóa đơn**.
- Hủy phiếu phải ghi lý do. Hủy phiếu của ngày trước cần quyền *Duyệt vượt mức: phiếu thu*.

### C2. Công nợ công ty, bảo hiểm
- **Người làm:** KT, QL (*Sổ nợ công ty: xem, thu nợ*).
- **Các bước:** **Bảo hiểm, công ty → Sổ nợ → Thu nợ**.
- **Quy tắc:** hạn mức nợ tính chung mọi chi nhánh.

### C3. Công thợ cuối tháng
- **Người làm:**
  - QĐ, QL sửa giờ, chấm công hộ (*Giờ công, chấm công: sửa giờ*). Sửa giờ phải ghi lý do, và giờ đã ghi công thì không sửa được.
  - KT, QL thêm **Thưởng, phạt** rồi **Chốt tháng** (*Công thợ: thưởng phạt, chốt bảng công*).
- **Kết quả:** bảng công đã chốt không đổi được nữa.

---

## D. Quản lý

### D1. Phân quyền
- **Nhóm quyền:** mỗi vai trò có sẵn một nhóm, quyền mặc định giống cách phân quyền cũ.
  - AD (*Nhóm quyền: thêm, sửa, xóa*) thêm nhóm mới, **Nhân bản** nhóm, hoặc bật tắt từng thao tác của từng tính năng.
  - Nhóm tạo sẵn không xóa được. Nhóm đang gán cho người dùng thì phải bỏ gán trước khi xóa.
- **Theo người dùng:** QL, AD (*Người dùng: gán nhóm quyền*) gán nhiều nhóm cho một người, cấp thêm hoặc bỏ riêng từng quyền. Bấm vào ô quyền để đổi qua các trạng thái *có từ nhóm → bỏ riêng*, hoặc *chưa có → cấp thêm riêng*.
- **Vùng dữ liệu:**
  - Chi nhánh được giao: đặt ở Thiết lập, Nhân viên.
  - *Danh sách lệnh gồm lệnh của mọi cố vấn*: bỏ quyền này thì người đó chỉ thấy lệnh mình nhận.
  - *Thấy giá, tiền, số điện thoại khách trong lệnh*.
  - *Thấy giá vốn, công thợ*.
  - *Thấy doanh thu ở trang Hôm nay*.
- **Quy tắc an toàn:**
  - Không ai cấp được cho người khác quyền mà bản thân không có.
  - Không tự đổi quyền của mình được.
  - Quản trị chuỗi luôn có mọi quyền.
  - Thay đổi có hiệu lực ngay, không cần đăng nhập lại.

### D2. Báo cáo chuẩn
QL, KT xem ở **Quản lý → Báo cáo chuẩn**. Danh sách báo cáo xem ở mục *Danh sách báo cáo* trong [HUONG-DAN-SU-DUNG.md](HUONG-DAN-SU-DUNG.md).

### D3. Báo cáo động
- **Người soạn:** AD (*Báo cáo động: tạo, sửa dataset*). Mặc định chỉ quản trị có quyền này vì người soạn viết SQL trực tiếp.
- **Các bước soạn:**
  1. **Thêm báo cáo**, viết câu SELECT (SQL của PostgreSQL), khai tham số (ngày, số, chữ), rồi **Chạy thử**.
  2. Đặt tên hiển thị và định dạng cho từng cột, chọn biểu đồ (cột, đường, tròn, một con số).
  3. Chọn nhóm quyền được xem rồi lưu.
- **Người xem:** QL, KT (*Báo cáo động: xem, chạy*). Chọn báo cáo, đổi tham số, **Xem báo cáo**, **Xuất Excel**.
- **An toàn:**
  - Truy vấn chạy chỉ đọc, tối đa 15 giây và 5.000 dòng.
  - Truy vấn chạy dưới vai trò CSDL riêng, không đọc được mật khẩu, mã khách, đường dẫn bí mật của lệnh và cấu hình hệ thống.
  - Tham số `@branch` luôn là chi nhánh đang chọn, nên báo cáo lọc theo chi nhánh của người xem.

### D4. Dashboard
- **Ai dùng:** mọi người có quyền trang Hôm nay hoặc báo cáo động.
- **Các bước:**
  1. **Sửa bố cục**, rồi **Thêm widget**: một chỉ số, dòng xe, xe hẹn giao, lịch hẹn, chỉ số dịch vụ, báo cáo động, ghi chú.
  2. Kéo để đổi chỗ, phóng to hoặc thu nhỏ, và cài đặt từng widget.
  3. **Lưu bố cục**.
- **Dashboard dùng chung:** cần quyền *Dashboard: tạo, sửa dùng chung*. Người khác chỉ xem được.
- **Quy tắc:** widget mà người xem không có quyền thì hiện "Bạn chưa có quyền xem nội dung này", không lộ dữ liệu.

### D5. Giao diện
- **Ai dùng:** mỗi người tự chỉnh ở menu tài khoản → **Giao diện**.
- **Chỉnh được:** vị trí menu (trái, phải, trên, dưới), chế độ sáng, tối hoặc theo máy, màu chủ đạo, font, cỡ chữ, mật độ, bo góc.
- **Lưu ý:** cài đặt lưu theo tài khoản, đăng nhập máy khác vẫn giữ.

---

### D6. Nhật ký thao tác
- **Người xem:** QL, KT (*Nhật ký thao tác: xem*).
- **Hệ thống tự ghi:**
  - Mọi thao tác nghiệp vụ, kèm nhóm thao tác, mã đối tượng (mã lệnh, mã phiếu, tên đăng nhập) và IP.
  - Đăng nhập thành công, sai tên, sai mật khẩu, bị khóa 15 phút, đổi mật khẩu.
  - Khi sửa danh mục, tài khoản, nhóm quyền hay báo cáo động: ghi từng trường thay đổi, giá trị cũ → mới.
- **Kịch bản kiểm soát:** lọc nhóm *Tài khoản, phân quyền* để xem ai đã cấp quyền gì cho ai. Lọc *Đăng nhập* để xem các lần đăng nhập sai bất thường, ví dụ tên `administrator` từ một IP lạ.

### D7. Ngôn ngữ
- Mỗi người chọn Tiếng Việt hoặc English ở Giao diện. Lựa chọn lưu theo tài khoản: đăng nhập máy khác vẫn đúng ngôn ngữ.
- Thông báo lỗi từ máy chủ theo ngôn ngữ đã chọn, ví dụ "Wrong username or password.".
- App điện thoại cũng có tiếng Anh, đổi ở màn hình đăng nhập hoặc menu tài khoản; nhân viên dùng chung lựa chọn với web.
- Dữ liệu người dùng nhập (tên khách, ghi chú, tên báo cáo) giữ nguyên như khi nhập.

### D8. Dữ liệu mẫu để đào tạo
Bật `DEMO_PASSWORD` khi tạo CSDL lần đầu. Đăng nhập lần lượt các tài khoản sau để thấy cùng dữ liệu dưới các góc nhìn khác nhau:

| Tài khoản | Thấy gì |
|---|---|
| `quanly` | Đủ quyền quản lý, dashboard riêng "Của tôi" |
| `covan` | Nhận xe, báo giá |
| `covantap` | Cố vấn thực tập: chỉ thấy lệnh mình nhận, không hủy lệnh được |
| `covan2` | Như cố vấn nhưng bị bỏ riêng quyền hủy lệnh |
| `tho1` | Thợ được cấp thêm quyền kiểm tra cuối: app có thêm mục Kiểm tra |
| `quandoc` | Nhóm Trưởng xưởng: thêm báo cáo, sửa dashboard dùng chung, giao diện menu trên |
| `kiemsoat` | Chỉ xem mọi thứ, giao diện tiếng Anh |
| `ketoan` | Nền tối, 100 dòng mỗi trang |
| `kho` | Menu dưới, chữ to, dashboard kho riêng |

## E. Ma trận kiểm thử nhanh

| # | Tình huống | Kết quả mong đợi |
|---|---|---|
| 1 | Thợ mở **Báo cáo chuẩn** bằng đường dẫn | Bị chuyển về trang đầu; API trả 403 |
| 2 | Gán thêm nhóm "Xem báo cáo" cho thợ | Thợ xem được ngay, không cần đăng nhập lại |
| 3 | Bỏ riêng quyền báo cáo của thợ dù nhóm có | Bị chặn lại |
| 4 | Quản lý cấp cho thợ quyền *Nhóm quyền: sửa* | Báo "Không cấp được quyền mà bạn không có" |
| 5 | Bỏ *Danh sách lệnh gồm lệnh của mọi cố vấn* của một cố vấn | Danh sách lệnh chỉ còn lệnh người đó nhận |
| 6 | Báo cáo động `SELECT "PasswordHash" FROM "Users"` | Báo "Báo cáo không được đọc dữ liệu này" |
| 7 | Báo cáo động có hai câu lệnh hoặc DELETE | Bị từ chối, dữ liệu không đổi |
| 8 | Báo cáo động `SELECT pg_sleep(20)` | Dừng sau 15 giây kèm thông báo |
| 9 | Đổi số dòng mỗi trang thành 100 ở một bảng | Mọi bảng dùng 100 dòng; vẫn giữ khi đăng nhập máy khác |
| 10 | Ẩn, kéo đổi chỗ, đổi độ rộng cột | Giữ theo từng bảng; **Về mặc định** trả lại như cũ |
| 11 | Ctrl + B; Alt + [ ; Alt + ] | Thu nhỏ hoặc mở rộng menu; thu gọn hoặc mở rộng mọi nhóm |
| 12 | Cố vấn tạo dashboard dùng chung | Bị từ chối; dashboard riêng thì được |
| 13 | Đăng nhập sai mật khẩu, rồi xem Nhật ký thao tác, nhóm Đăng nhập | Có dòng "Đăng nhập sai mật khẩu" kèm tên đăng nhập và IP |
| 14 | Sửa giá một công việc, rồi xem nhật ký | Dòng "Sửa công việc"; bấm ⊕ thấy Price: cũ → mới |
| 15 | Chọn English ở Giao diện, đăng nhập máy khác | Giao diện tiếng Anh; thông báo lỗi tiếng Anh |
| 16 | Đăng nhập `covantap`, mở Lệnh sửa chữa | Chỉ thấy lệnh do `covantap` nhận |
