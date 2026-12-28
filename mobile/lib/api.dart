import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/http.dart' as http;
import 'package:open_filex/open_filex.dart';
import 'package:path_provider/path_provider.dart';
import 'i18n.dart';

typedef Json = Map<String, dynamic>;

class ApiException implements Exception {
  final String message;

  final int? status;
  ApiException(this.message, [this.status]);
  @override
  String toString() => message;
}

/// Phiên đăng nhập và mọi lời gọi máy chủ.
class Api extends ChangeNotifier {
  Api({http.Client? client, FlutterSecureStorage? storage})
      : _http = client ?? http.Client(),
        _storage = storage ?? const FlutterSecureStorage();

  final http.Client _http;
  final FlutterSecureStorage _storage;

  /// Máy ảo Android truy cập máy tính qua 10.0.2.2; điện thoại thật dùng địa chỉ máy chủ.
  String server = 'http://10.0.2.2:8220';
  String? token;

  /// Nhân viên đang đăng nhập; null khi là chủ xe.
  Json? user;

  /// Chủ xe đang đăng nhập cùng xe và lệnh của họ; null khi là nhân viên.
  Json? me;
  bool owner = false;
  List<dynamic> branches = [];
  int? branchId;
  bool ready = false;

  bool get signedIn => user != null || me != null;
  Json get branch => branches.firstWhere((p) => p['id'] == branchId, orElse: () => <String, dynamic>{});

  String get role => user?['role'] ?? '';
  /// Quyền máy chủ trả về ở /auth/me; null khi máy chủ là bản cũ chưa có phân quyền theo nhóm.
  Set<String>? perms;

  /// Có ít nhất một trong các quyền ("tính năng.thao tác"). Quản trị chuỗi luôn có.
  /// Máy chủ bản cũ không gửi quyền: dùng vai trò như trước qua [legacy].
  bool may(List<String> any, {List<String> legacy = const []}) {
    if (role == 'Admin') return true;
    final p = perms;
    if (p == null) return legacy.contains(role);
    return any.isEmpty || any.any(p.contains);
  }

  Future<void> start() async {
    try {
      server = await _storage.read(key: 'server') ?? server;
      token = await _storage.read(key: 'token');
      owner = await _storage.read(key: 'mode') == 'owner';
      branchId = int.tryParse(await _storage.read(key: 'branch') ?? '');
      lang = await _storage.read(key: 'lang') == 'en' ? 'en' : 'vi';
      if (token != null) await loadMe();
    } catch (_) {
      // Không đọc được phiên cũ hoặc mất mạng: về màn hình đăng nhập.
      user = null;
    }
    ready = true;
    notifyListeners();
  }

  void _aim(String address) {
    var s = address.trim();
    if (!s.startsWith('http')) s = 'http://$s';
    server = s.replaceAll(RegExp(r'/+$'), '');
    branchId = null;
    token = null;
  }

  Future<void> login(String address, String name, String password) async {
    _aim(address);
    final r = await post('/auth/login', {'userName': name, 'password': password});
    await _enter(r['token'], false);
  }

  /// Chủ xe vào bằng số điện thoại và mã khách in trên phiếu tiếp nhận.
  Future<void> ownerLogin(String address, String phone, String code) async {
    _aim(address);
    final r = await post('/public/owner-login', {'phone': phone, 'code': code});
    await _enter(r['token'], true);
  }

  Future<void> _enter(String t, bool asOwner) async {
    owner = asOwner;
    await _keep(t);
    await _storage.write(key: 'mode', value: asOwner ? 'owner' : 'staff');
    await _storage.write(key: 'server', value: server);
    await loadMe();
  }

  Future<void> setBranch(int id) async {
    branchId = id;
    await _storage.write(key: 'branch', value: '$id');
    await loadMe();
  }

  Future<void> changePassword(String current, String next) async {
    final r = await post('/auth/change-password', {'current': current, 'new': next});
    await _keep(r['token']);
    await loadMe();
  }

  Future<void> _keep(String t) async {
    token = t;
    await _storage.write(key: 'token', value: t);
  }

  Future<void> loadMe() async {
    if (owner) {
      me = await get('/owner/me');
    } else {
      final r = await get('/auth/me');
      branches = r['branches'];
      branchId = r['branchId'];
      user = r['user'];
      perms = r['perms'] is List ? {for (final x in r['perms'] as List) '$x'} : null;
      // Ngôn ngữ theo tài khoản (cùng tùy chọn với web): máy chủ có thì dùng, chưa có thì gửi ngôn ngữ đang dùng lên.
      _prefs = r['prefs'] is Map ? Map<String, dynamic>.from(r['prefs'] as Map) : {};
      final want = _prefs['lang'];
      if ((want == 'vi' || want == 'en') && want != lang) {
        lang = want as String;
        await _storage.write(key: 'lang', value: lang);
      } else if (want == null && lang != 'vi') {
        _savePrefs();
      }
    }
    notifyListeners();
  }

  Future<void> logout() async {
    token = null;
    user = null;
    perms = null;
    me = null;
    notifyListeners();
    await _storage.delete(key: 'token');
  }

  Map<String, String> get headers => {'Accept-Language': lang, if (token != null) 'Authorization': 'Bearer $token', if (!owner && branchId != null) 'X-Branch': '$branchId'};

  /// Tùy chọn của tài khoản trên máy chủ (giao diện web, ngôn ngữ...); app chỉ đổi phần ngôn ngữ.
  Map<String, dynamic> _prefs = {};
  void _savePrefs() => put('/auth/prefs', {..._prefs, 'lang': lang}).catchError((_) => null);

  /// Đổi ngôn ngữ: lưu trên máy, nhân viên thì lưu cả vào tài khoản; dựng lại toàn bộ giao diện.
  Future<void> setLang(String l) async {
    if (l == lang) return;
    lang = l;
    await _storage.write(key: 'lang', value: l);
    if (user != null) { _prefs['lang'] = l; _savePrefs(); }
    notifyListeners();
  }

  Future<dynamic> get(String path) => _send('GET', path);
  Future<dynamic> post(String path, [Object? body]) => _send('POST', path, body);
  Future<dynamic> delete(String path) => _send('DELETE', path);
  Future<dynamic> put(String path, Object body) => _send('PUT', path, body);

  Future<dynamic> _send(String method, String path, [Object? body]) => _guard(() async {
        final req = http.Request(method, Uri.parse('$server/api$path'))..headers.addAll(headers);
        if (body != null) {
          req.headers['Content-Type'] = 'application/json';
          req.body = jsonEncode(body);
        }
        return _http.send(req);
      });

  Future<void> upload(String owner, String filePath) => _guard(() async {
        final req = http.MultipartRequest('POST', Uri.parse('$server/api/files?owner=$owner'))..headers.addAll(headers);
        req.files.add(await http.MultipartFile.fromPath('file', filePath));
        return _http.send(req);
      });

  /// Địa chỉ ảnh; chủ xe chỉ lấy được ảnh của lệnh mình.
  String photoUrl(Object id, [Object? job]) => job == null ? '$server/api/files/$id' : '$server/api/owner/jobs/$job/files/$id';

  Future<void> openFile(Json f, [Object? job]) async {
    final http.Response res;
    try {
      res = await _http.get(Uri.parse(photoUrl(f['id'], job)), headers: headers);
    } catch (_) {
      throw ApiException(tl('Không kết nối được máy chủ.'));
    }
    if (res.statusCode != 200) throw ApiException(tl('Không tải được tệp.'));
    final dir = await getTemporaryDirectory();
    final name = (f['name'] as String).replaceAll(RegExp(r'[\\/:*?"<>|]'), '_');
    final file = File('${dir.path}/$name');
    await file.writeAsBytes(res.bodyBytes);
    final r = await OpenFilex.open(file.path);
    if (r.type != ResultType.done) throw ApiException(tl('Điện thoại chưa có ứng dụng mở loại tệp này.'));
  }

  Future<dynamic> _guard(Future<http.StreamedResponse> Function() call) async {
    final http.Response res;
    final sent = token;
    try {
      res = await http.Response.fromStream(await call().timeout(const Duration(seconds: 60)));
    } catch (_) {
      throw ApiException(tl('Không kết nối được máy chủ.'));
    }
    final text = utf8.decode(res.bodyBytes);
    dynamic data;
    try {
      data = text.isEmpty ? null : jsonDecode(text);
    } catch (_) {
      throw ApiException(tl('Địa chỉ máy chủ chưa đúng.'));
    }
    if (res.statusCode < 300) return data;
    if (res.statusCode == 401 && sent != null && sent == token) await logout();
    throw ApiException(data is Map && data['message'] != null
        ? data['message']
        : res.statusCode == 401
            ? tl('Phiên đăng nhập đã hết hạn.')
            : tl('Có lỗi xảy ra, vui lòng thử lại.'), res.statusCode);
  }
}
