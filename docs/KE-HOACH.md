# GaraHub: kế hoạch

## Mục tiêu
Nền tảng theo dõi sửa chữa ô tô, xe máy theo từng công đoạn, nhân công và thời gian, cho chuỗi nhiều chi nhánh. Ba câu hỏi phải trả lời được bất cứ lúc nào: xe đang làm tới đâu, ai đang làm, có kịp giờ hẹn không.

## Quy trình một lệnh sửa chữa
Mới nhận → Chờ khách duyệt → Đang sửa → Chờ kiểm tra cuối → Chờ giao → Đã giao.

1. Cố vấn nhận xe: biển số, khách, tình trạng, việc cần làm, giờ hẹn.
2. Gửi báo giá. Khách duyệt từng mục trên đường dẫn riêng, trong app, hoặc cố vấn ghi hộ.
3. Mục được duyệt mới sinh công đoạn. Quản đốc phân thợ, hoặc thợ tự nhận việc của tổ mình.
4. Thợ bấm giờ từng công đoạn. Kho xuất phụ tùng theo lệnh.
5. Phát sinh: thợ báo kèm ảnh, cố vấn thêm mục, khách duyệt rồi mới làm.
6. Quản đốc kiểm tra cuối. Đạt thì ghi công thợ; chưa đạt thì công đoạn quay lại xưởng.
7. Thu đủ tiền thì giao xe, lập hóa đơn, hẹn lần bảo dưỡng tới.

## Quy tắc bấm giờ
- Mỗi thợ một đồng hồ trên toàn chuỗi (CSDL chặn bằng chỉ mục duy nhất).
- Công đoạn trong một hạng mục làm lần lượt, trừ công đoạn đánh dấu song song.
- Tạm dừng phải chọn lý do: chờ phụ tùng, chờ khách, chờ khoang, nghỉ, chuyển việc. Báo cáo "Xe nằm chờ" lấy từ đây.
- Giờ nghỉ trưa nằm trọn trong một lượt thì được trừ ra. Làm ngoài giờ vẫn tính.
- Quên tắt: hệ thống dừng ở giờ đóng cửa (sau 30 phút dọn dẹp) và đánh dấu để quản đốc sửa.
- Quản đốc sửa giờ phải ghi lý do; công đã ghi nhận thì không sửa được giờ.

## Công thợ
Lương cơ bản cộng phần biến đổi theo cách tính của từng thợ:

| Cách tính | Tiền một công đoạn |
|---|---|
| Khoán theo công đoạn | Đơn giá khoán × phần tham gia |
| Giờ công định mức | Giờ định mức × phần tham gia × đơn giá giờ |
| Phần trăm tiền công | Tiền công trước thuế, chia theo phút định mức × phần tham gia × phần trăm |
| Lương tháng | Không có phần biến đổi, vẫn theo dõi giờ |

Công ghi khi xe qua kiểm tra cuối. Làm lại có ghi giờ nhưng không thêm công. Cuối tháng chốt bảng công, sau đó không đổi được nữa.

- Năng suất = giờ định mức chia giờ bấm máy của việc đã xong.
- Tỷ lệ có việc = giờ bấm máy chia giờ có mặt.

## Tiền
- Giá đã gồm thuế GTGT; hóa đơn tách trước thuế và thuế theo ngày giao xe.
- Thuế suất nhập theo ngày hiệu lực: 8% đến 31/12/2026, 10% từ 01/01/2027. **Cần kế toán xác nhận trước khi dùng thật.**
- Lệnh bảo hiểm tách hai hóa đơn: khách trả mức miễn thường và các mục của mình, bảo hiểm trả phần còn lại và ghi vào sổ nợ.
- Hạn mức nợ của công ty tính chung mọi chi nhánh.

## Kiến trúc
ASP.NET Core 10 Web API, EF Core 10, PostgreSQL 18, React 19 với Ant Design 6, Flutter, Docker Compose. Mọi thao tác ghi đi qua `Ops.Run`: một giao dịch, khóa theo chi nhánh. API kiểm tra quyền bằng `Need("tính năng.thao tác")`; danh mục quyền ở `Core/Perms.cs`. Dữ liệu theo chi nhánh lọc tự động; khách, xe, bảng giá, phụ tùng, đối tác dùng chung toàn chuỗi.

## Chưa nằm trong bản này
Hóa đơn điện tử, cổng thanh toán thẻ và ví (hiện dùng mã VietQR, gara tự xác nhận tiền về), SMS, Zalo, thông báo đẩy, đọc máy chẩn đoán OBD, tra phụ tùng theo số khung, nối hệ thống của hãng bảo hiểm.
