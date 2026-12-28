import 'en.dart';

/// Ngôn ngữ giao diện: 'vi' (gốc) hoặc 'en'. Api đặt khi khởi động và khi người dùng đổi.
String lang = 'vi';

/// Dịch một câu. Câu tiếng Việt là khóa; {0}, {1} là chỗ điền giá trị trong [args].
/// Chưa có bản dịch thì giữ tiếng Việt, để không bao giờ hiện chuỗi trống.
String tl(String vi, [List<Object?> args = const []]) {
  var s = lang == 'en' ? (en[vi] ?? vi) : vi;
  for (var i = 0; i < args.length; i++) {
    s = s.replaceAll('{$i}', '${args[i] ?? ''}');
  }
  return s;
}

/// Dịch nội dung máy chủ gửi về (tên vai trò...) nếu có trong từ điển.
String tr(String? vi) => vi == null || vi.isEmpty ? '' : tl(vi);

/// Định dạng số, ngày theo ngôn ngữ.
String get numLocale => lang == 'en' ? 'en_US' : 'vi_VN';

const langs = [('vi', 'Tiếng Việt'), ('en', 'English')];
