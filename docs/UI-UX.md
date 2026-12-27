# GaraHub: thiết kế giao diện

## Hai hình ảnh chủ đạo
- **Đường công đoạn**: mỗi đoạn dài theo phút định mức, tô dần theo phút đã làm. Xanh lá là xong, vàng là đang làm, sọc vàng là tạm dừng, sọc đỏ là quá định mức, sọc xanh là chờ kiểm tra. Dùng giống nhau ở bảng xưởng, màn hình treo, lệnh, app và trang chủ xe.
- **Biển số** vẽ theo biển thật: ô tô một dòng, xe máy hai dòng. Người trong xưởng nhận xe bằng biển số trước tên khách.

## Màu và chữ
Nền `#EEF1F4`, chữ `#1D2630`, xanh áo thợ `#2454A6` cho thao tác chính, vàng `#F2A413`, xanh lá `#1E8A5A`, đỏ `#C9352B` chỉ cho trễ và lỗi. Chữ Barlow; tiêu đề, giờ và biển số dùng Barlow Semi Condensed. Trạng thái luôn có chữ đi cùng màu.

## Màn hình
| Nơi dùng | Người dùng | Màn hình đầu tiên |
|---|---|---|
| Web quản lý `/admin` | Quản lý, cố vấn, thu ngân, kế toán | Hôm nay |
| | Quản đốc | Bảng xưởng (theo xe, theo thợ, chưa phân thợ) |
| | Thủ kho | Xuất phụ tùng cho lệnh |
| | Thợ | Việc của tôi |
| Màn hình treo `/admin/tv` | Cả xưởng, khách ngồi chờ | Tự lật trang mỗi 15 giây |
| Trang chủ xe `/` | Khách | Bảng giá, đặt lịch, theo dõi, duyệt báo giá |
| App | Thợ, cố vấn, quản đốc, quản lý, thủ kho, chủ xe | Mỗi vai trò 2 đến 5 mục |

## Nguyên tắc
- Nút của thợ to, một việc chính mỗi thẻ, dùng được khi tay bẩn hoặc đeo găng.
- Thợ và thủ kho không thấy giá, tiền, số điện thoại khách.
- Chủ xe không thấy tên thợ, giá vốn, ghi chú nội bộ.
- Màn hình trống nói rõ việc cần làm tiếp. Thông báo lỗi nói lý do và cách xử lý.
