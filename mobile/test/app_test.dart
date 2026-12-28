import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:garahub/api.dart';
import 'package:garahub/i18n.dart';
import 'package:garahub/main.dart';
import 'package:garahub/screens/shell.dart';
import 'package:garahub/ui.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';

final sent = <http.Request>[];

Map<String, dynamic> step(int id, String name, String status, {int real = 0, List<Object> workers = const []}) => {'id': id, 'seq': id, 'name': name, 'trade': 'Mechanic', 'minutes': 40, 'real': real, 'status': status, 'reason': null, 'needsPhoto': false, 'bay': null, 'bayId': null, 'plannedAt': null, 'doneAt': null, 'note': '', 'redo': 0, 'redoNote': '', 'workers': workers, 'logs': []};
Map<String, dynamic> work(Map<String, dynamic> s, {String? waitFor}) => {'step': s, 'jobId': 4, 'code': 'LS-TD26-00004', 'plate': '51K12345', 'kind': 'Car', 'vehicle': 'Toyota Vios', 'promisedAt': '2026-12-24T09:00:00+00:00', 'line': 'Thay má phanh', 'symptoms': '', 'waitFor': waitFor, 'missingParts': 0};

final ownerJob = {
  'qr': null,
  'files': [],
  'job': {
    'code': 'LS-TD26-00004', 'status': 'Quoted', 'promisedAt': '2026-12-24T09:00:00+00:00', 'feedback': null,
    'vehicle': {'plate': '59X312345', 'kind': 'Moto', 'make': 'Honda', 'model': 'Vision'},
    'branch': {'name': 'Gara Thủ Đức', 'phone': '028 3000 0001'},
    'sums': {'customer': 0, 'paid': 0, 'due': 0},
    'lines': [
      for (final (id, name, total) in [(11, 'Thay nhớt', 128000), (12, 'Thay má phanh', 195000)]) {'id': id, 'name': name, 'state': 'Proposed', 'payer': 'Customer', 'extra': false, 'price': 20000, 'labor': 20000, 'total': total, 'warrantyMonths': 0, 'parts': [], 'steps': []},
    ],
  },
};

/// Máy chủ giả trả lời đủ cho các màn hình cần thử.
http.Client server(String role) => MockClient((r) async {
      sent.add(r);
      Object? body;
      switch ('${r.method} ${r.url.path}') {
        case 'POST /api/auth/login':
          if (jsonDecode(r.body)['password'] != 'dung') return http.Response.bytes(utf8.encode(jsonEncode({'message': 'Sai tên đăng nhập hoặc mật khẩu.'})), 400);
          body = {'token': 'nv'};
        case 'POST /api/public/owner-login':
          body = {'token': 'chu-xe'};
        case 'GET /api/auth/me':
          body = {'user': {'id': 1, 'fullName': 'Nguyễn Văn Long', 'role': role, 'trades': ['Mechanic'], 'mustChangePassword': false}, 'branchId': 2, 'today': '2026-12-25', 'branches': [{'id': 1, 'name': 'Gara Thủ Đức', 'cars': true, 'motos': true, 'open': '07:30:00', 'close': '17:30:00'}, {'id': 2, 'name': 'Gara Tân Bình', 'cars': true, 'motos': false, 'open': '07:30:00', 'close': '17:30:00'}]};
        case 'GET /api/my/steps':
          body = {
            'now': '2026-12-25T01:00:00+00:00', 'inAt': '2026-12-25T00:31:00+00:00', 'open': [],
            'mine': [
              work(step(7, 'Tháo bánh', 'Working', real: 12, workers: [{'userId': 1, 'name': 'Nguyễn Văn Long', 'share': 100, 'running': DateTime.now().toUtc().subtract(const Duration(minutes: 12)).toIso8601String()}])),
              work(step(8, 'Chạy thử phanh', 'Waiting', workers: [{'userId': 1, 'name': 'Nguyễn Văn Long', 'share': 100, 'running': null}]), waitFor: 'Tháo bánh'),
            ],
          };
        case 'GET /api/board':
          body = {'now': '', 'branch': {'name': 'Gara'}, 'jobs': [{'id': 4, 'code': 'LS', 'status': 'Working', 'plate': '51K12345', 'kind': 'Car', 'vehicle': 'Toyota Vios', 'customer': 'Trần An', 'promisedAt': '2026-12-24T09:00:00+00:00', 'eta': null, 'risk': 'Late', 'pending': 0, 'asks': 0, 'missingParts': 1, 'lines': [{'id': 1, 'name': 'Thay má phanh', 'steps': [step(7, 'Tháo bánh', 'Done', real: 38), step(8, 'Chạy thử phanh', 'Waiting')]}]}]};
        case 'GET /api/crew':
          body = [{'id': 1, 'fullName': 'Nguyễn Văn Long', 'trades': ['Mechanic'], 'inAt': null, 'today': 0, 'queue': 0, 'queueMinutes': 0, 'now': null}, {'id': 3, 'fullName': 'Trần Quang Khoa', 'trades': ['Mechanic'], 'inAt': null, 'today': 0, 'queue': 1, 'queueMinutes': 30, 'now': null}];
        case 'GET /api/owner/me':
          body = {'name': 'Trần An', 'phone': '0900000001', 'vehicles': [], 'appointments': [], 'jobs': [{'id': 4, 'code': 'LS', 'status': 'Quoted', 'plate': '59X312345', 'kind': 'Moto', 'vehicle': 'Honda Vision', 'branch': 'Gara Thủ Đức', 'promisedAt': '2026-12-24T09:00:00+00:00', 'pending': 2, 'steps': 0, 'done': 0, 'now': null, 'due': 0}]};
        case 'GET /api/owner/jobs/4':
          body = ownerJob;
        case 'GET /api/files':
          body = [];
        default:
          body = null;
      }
      return http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
    });

Future<Api> open(WidgetTester tester, String role) async {
  sent.clear();
  tester.view.physicalSize = const Size(1080, 5200);
  tester.view.devicePixelRatio = 2.6;
  addTearDown(tester.view.reset);
  FlutterSecureStorage.setMockInitialValues({});
  final api = Api(client: server(role));
  await tester.pumpWidget(GaraApp(api: api));
  await api.start();
  await tester.pump();
  return api;
}

Future<void> settle(WidgetTester tester) async {
  for (var i = 0; i < 8; i++) {
    await tester.pump(const Duration(milliseconds: 120));
  }
}

/// Gỡ màn hình để dừng các bộ hẹn giờ tự tải lại.
Future<void> close(WidgetTester tester) => tester.pumpWidget(const SizedBox());

void main() {
  test('số, giờ, biển số, tìm không dấu', () {
    expect(money(1234567), '1.234.567');
    expect(q(2.5), '2,5');
    expect(short(1250000000), '1,3 tỷ');
    expect(mins(95), '1 giờ 35');
    expect(hm('2026-12-24T16:30:00+00:00'), '23:30');
    expect(dm('2026-12-24T18:00:00+00:00'), '25/12');
    expect(Plate.split('51K12345', 'Car'), ['51K-123.45']);
    expect(Plate.split('59X312345', 'Moto'), ['59-X3', '123.45']);
    expect(Plate.split('NG001', 'Car'), ['NG001']);
    expect(fold('Thay Má Phanh, đĩa'), 'thay ma phanh, dia');
    expect(fold('Ắc quy, dưỡng, tỷ'), 'ac quy, duong, ty');
  });

  test('mọi vai trò có từ 2 đến 5 mục', () {
    for (final r in roleNames.keys) {
      final api = Api(client: server(r))..user = {'role': r};
      expect(destinations(api).length, inInclusiveRange(2, 5), reason: r);
    }
    expect(destinations(Api(client: server(''))..owner = true).length, 3);
  });

  test('thanh dưới theo quyền: mặc định như cũ, cấp thêm thì hiện, bỏ quyền thì ẩn', () {
    List<String> tabs(String role, Set<String>? perms) => destinations(Api(client: server(role))
          ..user = {'role': role}
          ..perms = perms)
        .map((d) => d.name)
        .toList();
    const advisor = {'dashboard.view', 'shop.crew', 'jobs.add', 'jobs.edit', 'customers.view', 'asks.reply', 'data.price'};
    // Quyền mặc định cho kết quả giống hệt máy chủ cũ (theo vai trò).
    expect(tabs('Advisor', advisor), tabs('Advisor', null));
    expect(tabs('Advisor', advisor), ['Xưởng', 'Nhận xe', 'Lịch hẹn', 'Thợ báo']);
    expect(tabs('Technician', {'work.clock', 'work.finish'}), ['Của tôi', 'Có thể nhận', 'Công của tôi']);
    // Bỏ quyền nhận xe: mất mục Nhận xe.
    expect(tabs('Advisor', advisor.difference({'jobs.add'})), isNot(contains('Nhận xe')));
    // Cấp thêm cho thợ quyền kiểm tra cuối: có mục Kiểm tra, không có Xưởng.
    expect(tabs('Technician', {'work.clock', 'shop.check'}), ['Của tôi', 'Có thể nhận', 'Công của tôi', 'Kiểm tra']);
    // Thu ngân được cấp xuất kho.
    expect(tabs('Cashier', {'dashboard.view', 'customers.view', 'issue.do'}), ['Hôm nay', 'Xưởng', 'Xuất kho']);
    // Quản trị chuỗi luôn đủ quyền.
    expect(tabs('Admin', {}), ['Hôm nay', 'Xưởng', 'Kiểm tra', 'Thợ báo', 'Doanh thu']);
  });

  testWidgets('thợ đăng nhập, thấy đồng hồ chạy, tạm dừng có lý do, gửi kèm chi nhánh', (tester) async {
    await open(tester, 'Technician');
    await tester.enterText(find.byKey(const Key('a')), 'tho1');
    await tester.enterText(find.byKey(const Key('b')), 'sai');
    await tester.tap(find.text('Đăng nhập'));
    await settle(tester);
    expect(find.text('Sai tên đăng nhập hoặc mật khẩu.'), findsOneWidget);
    await tester.enterText(find.byKey(const Key('b')), 'dung');
    await tester.tap(find.text('Đăng nhập'));
    await settle(tester);
    expect(find.text('51K-123.45'), findsNWidgets(2));
    expect(find.textContaining(RegExp(r'^0:12:\d\d$')), findsOneWidget);
    expect(find.text('Chờ xong tháo bánh'), findsOneWidget);
    await tester.tap(find.text('Tạm dừng'));
    await settle(tester);
    await tester.tap(find.text('Chờ phụ tùng'));
    await settle(tester);
    final r = sent.firstWhere((r) => r.url.path == '/api/steps/7/pause');
    expect(r.url.queryParameters['reason'], 'Parts');
    expect(r.headers['Authorization'], 'Bearer nv');
    expect(r.headers['X-Branch'], '2');
    await close(tester);
  });

  testWidgets('quản đốc phân hai thợ thì chia công đủ 100%', (tester) async {
    final api = await open(tester, 'Foreman');
    await api.login('may:8220', 'quandoc', 'dung');
    await settle(tester);
    expect(api.server, 'http://may:8220');
    expect(find.text('trễ hẹn'), findsOneWidget);
    await tester.tap(find.text('Phân việc'));
    await settle(tester);
    await tester.tap(find.text('Phân thợ'));
    await settle(tester);
    await tester.tap(find.text('Nguyễn Văn Long'));
    await tester.pump();
    await tester.tap(find.text('Trần Quang Khoa'));
    await tester.pump();
    await tester.tap(find.text('Lưu phân việc'));
    await settle(tester);
    final body = jsonDecode(sent.firstWhere((r) => r.url.path == '/api/steps/8/assign').body);
    expect((body['workers'] as List).map((w) => w['share']).toList(), [50, 50]);
    await close(tester);
  });

  testWidgets('chủ xe duyệt một phần báo giá', (tester) async {
    final api = await open(tester, '');
    await tester.tap(find.text('Chủ xe'));
    await tester.pump();
    await tester.enterText(find.byKey(const Key('a')), '0900000001');
    await tester.enterText(find.byKey(const Key('b')), 'abc234');
    await tester.tap(find.text('Xem xe của tôi'));
    await settle(tester);
    expect(jsonDecode(sent.firstWhere((r) => r.url.path.endsWith('owner-login')).body)['code'], 'ABC234');
    expect(api.owner, isTrue);
    await tester.tap(find.text('2 mục chờ bạn duyệt'));
    await settle(tester);
    expect(find.text('323.000 đ'), findsOneWidget);
    await tester.tap(find.text('Thay má phanh'));
    await tester.pump();
    await tester.tap(find.text('Đồng ý 1 mục'));
    await settle(tester);
    final r = sent.firstWhere((r) => r.url.path == '/api/owner/jobs/4/decide');
    expect(jsonDecode(r.body), {'yes': [11], 'no': [12]});
    expect(r.headers.containsKey('X-Branch'), isFalse);
    await close(tester);
  });

  test('dịch câu, điền chỗ trống, thiếu bản dịch thì giữ tiếng Việt', () {
    addTearDown(() => lang = 'vi');
    expect(tl('Đăng nhập'), 'Đăng nhập');
    lang = 'en';
    expect(tl('Đăng nhập'), 'Sign in');
    expect(tl('{0} mục chờ duyệt', [3]), '3 items awaiting approval');
    expect(tl('Câu chưa có bản dịch'), 'Câu chưa có bản dịch');
    expect(q(1234567.5), '1,234,567.5');
    expect(roleNames['Technician'], 'Technician');
    lang = 'vi';
    expect(q(1234567.5), '1.234.567,5');
    expect(roleNames['Technician'], 'Thợ sửa chữa');
  });

  testWidgets('đổi sang tiếng Anh ở màn hình đăng nhập, lưu lại và gửi kèm ngôn ngữ', (tester) async {
    addTearDown(() => lang = 'vi');
    final api = await open(tester, 'Technician');
    expect(find.text('Đăng nhập'), findsWidgets);
    await tester.tap(find.byKey(const Key('lang')));
    await tester.pumpAndSettle();
    expect(lang, 'en');
    expect(find.text('Sign in'), findsWidgets);
    expect(api.headers['Accept-Language'], 'en');
    // Khởi động lại: đọc ngôn ngữ đã lưu.
    lang = 'vi';
    await api.start();
    expect(lang, 'en');
  });
}
