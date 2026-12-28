# GaraHub

Theo dõi sửa chữa ô tô, xe máy theo công đoạn, nhân công và thời gian, cho chuỗi nhiều chi nhánh. Có web quản lý, màn hình treo xưởng, trang cho chủ xe và app Flutter.

## Chạy
Cần Docker Desktop. Bấm đúp `ChayDocker.bat`. Lần đầu tệp này tự tạo `.env` với mật khẩu ngẫu nhiên, chọn cổng còn trống từ 8220, build và tạo dữ liệu mẫu 21 ngày (thêm vài phút).

- Trang chủ xe: http://localhost:8220
- Quản lý: http://localhost:8220/admin
- Màn hình treo xưởng: http://localhost:8220/admin/tv

Chạy lại tệp này để cập nhật bản mới; CSDL được sao lưu vào `backups` trước.

## Tài khoản
Mật khẩu nằm trong `.env`: `ADMIN_PASSWORD` cho `admin`, `DEMO_PASSWORD` cho các tài khoản mẫu.

| Vai trò | Tài khoản | Chi nhánh |
|---|---|---|
| Quản trị chuỗi | admin | Tất cả |
| Quản lý | quanly | Tất cả |
| Quản đốc | quandoc, quandoc2, quandoc3 | Thủ Đức, Tân Bình, Biên Hòa |
| Cố vấn dịch vụ | covan, covan2, covan3 | Thủ Đức, Tân Bình, Biên Hòa |
| Thợ | tho1 đến tho5 | Thủ Đức |
| Thợ | tho6, tho7, tho8 | Tân Bình (đồng, sơn) |
| Thợ | tho9, tho10 | Biên Hòa (xe máy) |
| Thủ kho, thu ngân, kế toán | kho, thungan, ketoan | Tất cả |
| Cố vấn thực tập (chỉ thấy lệnh mình nhận) | covantap | Thủ Đức |
| Kiểm soát nội bộ (chỉ xem, giao diện tiếng Anh) | kiemsoat | Tất cả |
| Chủ xe | số điện thoại và mã khách (trang Khách và xe) | |

## App
`mobile\BuildApp.bat` chuẩn bị, kiểm tra và build APK vào `mobile\build\app\outputs\flutter-apk\app-release.apk`. Điện thoại thật cần máy chủ mở ra mạng nội bộ: đặt `WEB_BIND=0.0.0.0` trong `.env`, chạy lại `ChayDocker.bat`, cho cổng qua tường lửa Windows, rồi nhập `http://<IP máy>:8220` ở mục Địa chỉ máy chủ trên màn hình đăng nhập.

## Dùng thật
1. Xóa giá trị `DEMO_PASSWORD` trước khi tạo CSDL lần đầu để không có dữ liệu mẫu. Nếu đã tạo dữ liệu mẫu thì dùng CSDL mới.
2. Đặt web sau HTTPS, bỏ `usesCleartextTraffic` trong `mobile/setup.ps1`.
3. Nhờ kế toán xác nhận thuế suất ở Thiết lập, Thuế suất.
4. Điền tài khoản ngân hàng của từng chi nhánh để có mã VietQR.

## Kiểm thử
`dotnet test tests/Gara.Tests` cần PostgreSQL; đặt `TEST_PG="Host=...;Username=...;Password=..."`. Mỗi lần chạy dùng CSDL riêng rồi xóa.

## Thư mục
- `src/Gara.Api`: máy chủ. `Core` là nghiệp vụ (`Jobs` lệnh và tiền, `Work` bấm giờ và công thợ, `Stock` kho), `Modules` là API.
- `web`: web quản lý (`src/admin`) và trang chủ xe (`src/site`).
- `mobile`: app Flutter.
- `docs`: kế hoạch, thiết kế, [kịch bản nghiệp vụ](docs/KICH-BAN-NGHIEP-VU.md), [hướng dẫn sử dụng](docs/HUONG-DAN-SU-DUNG.md).

## Phân quyền, báo cáo động, dashboard
- Quyền theo nhóm quyền (tính năng × thao tác), cộng hoặc bỏ riêng từng người, vùng dữ liệu theo chi nhánh và phạm vi lệnh. Lần chạy đầu sau khi cập nhật, mỗi vai trò có một nhóm tạo sẵn với quyền như cũ. Sửa ở Quản lý, Phân quyền.
- Báo cáo động chạy câu SELECT của PostgreSQL dưới vai trò CSDL chỉ đọc `gara_report`, do hệ thống tự tạo khi khởi động. Tài khoản CSDL cần quyền tạo vai trò (mặc định trong Docker đã có); thiếu quyền thì báo cáo động tắt, phần còn lại vẫn chạy.
- Giao diện (vị trí menu, màu, font, chế độ tối), cột bảng, số dòng mỗi trang lưu theo tài khoản.


## Dữ liệu mẫu
Khi `DEMO_PASSWORD` có giá trị, lần tạo CSDL đầu tiên sẽ có dữ liệu cho mọi tính năng, để dễ hiểu nghiệp vụ:
- **Sửa xe:** 21 ngày lệnh sửa chữa ở ba chi nhánh, đủ trạng thái (mới nhận, chờ duyệt, đang sửa, chờ kiểm tra, chờ giao, đã giao, đã hủy), xe bảo hiểm, xe công ty ghi nợ, phát sinh, làm lại.
- **Tiền và công:** phiếu thu, đặt cọc, phiếu đã hủy, thu nợ công ty và bảo hiểm, thưởng phạt thợ.
- **Kho:** nhập hàng, xuất cho lệnh, xuất dùng, hủy hàng, kiểm kê, đơn mua chờ duyệt.
- **Khách:** lịch hẹn (sắp tới, khách không đến, đã hủy), gọi nhắc bảo dưỡng, đánh giá đã trả lời và chưa trả lời, yêu cầu của thợ (nhận, từ chối, đang chờ).
- **Phân quyền:** ba nhóm mẫu (Cố vấn thực tập, Kiểm soát nội bộ, Trưởng xưởng). `tho1` được cấp thêm quyền kiểm tra cuối, `covan2` bị bỏ quyền hủy lệnh.
- **Dashboard:** hai dashboard dùng chung (Điều hành xưởng, Doanh thu và tiền), dashboard riêng của `quanly` và `kho`.
- **Giao diện riêng:** `ketoan` dùng nền tối, `quandoc` dùng menu trên, `kho` dùng menu dưới chữ to, `kiemsoat` dùng tiếng Anh.
- **Nhật ký:** mọi thao tác trên, kèm lịch sử đăng nhập và vài lần đăng nhập sai.

## Ngôn ngữ
Web quản lý, trang chủ xe và app có tiếng Việt và tiếng Anh. Chọn ở menu tài khoản → Giao diện, ở màn hình đăng nhập, hoặc ở cuối trang chủ xe. Ngôn ngữ lưu theo tài khoản. Thông báo lỗi từ máy chủ cũng theo ngôn ngữ đã chọn.
- Thêm câu mới trên web: viết `tl('Câu tiếng Việt')`, rồi thêm bản dịch vào `web/src/en.ts`.
- Thêm thông báo lỗi mới ở máy chủ: thêm bản dịch vào `src/Gara.Api/Core/I18n.English.json`.
- Câu chưa có bản dịch thì hiện tiếng Việt.
- App Flutter cũng có tiếng Anh: đổi ở màn hình đăng nhập (nút English/Tiếng Việt) hoặc menu tài khoản. Nhân viên thì ngôn ngữ dùng chung với web, theo tài khoản. Thêm câu mới trong app: viết `tl('Câu tiếng Việt')`, rồi thêm bản dịch vào `mobile/lib/en.dart`.
## Ví PayHub
Chủ xe bấm "Trả bằng ví PayHub" ở trang theo dõi khi xe đã sửa xong. Hệ thống lập phiếu thu loại ví điện tử. App chủ xe chưa có nút này, dùng trang web. Khoản không ghi nhận được (đơn đã hủy, đã trả đủ) được hoàn tự động về ví của khách. Nhân viên hoàn tiền hoặc hủy phiếu ở đây thì cần hoàn riêng trên cổng shop của PayHub.

Bật bằng `NoiHeThong.bat` trong thư mục PayHub. Muốn tắt: xóa các dòng `PAYHUB_` trong `.env` rồi chạy lại `ChayDocker.bat`. Tiền vào PayHub nằm ở tài khoản shop của hệ thống này tới khi quyết toán về ngân hàng.
