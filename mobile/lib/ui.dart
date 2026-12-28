import 'dart:async';

import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';

import 'api.dart';
import 'i18n.dart';

const ink = Color(0xFF1D2630), blue = Color(0xFF2454A6), pale = Color(0xFFDCE6F3), amber = Color(0xFFF2A413), green = Color(0xFF1E8A5A), red = Color(0xFFC9352B), slate = Color(0xFF586675), line = Color(0xFFD3DAE1), ground = Color(0xFFEEF1F4);
const titleFont = 'BarlowSemi';

/// Cho mọi màn hình truy cập [Api] và tự vẽ lại khi phiên thay đổi.
class ApiScope extends InheritedNotifier<Api> {
  const ApiScope({super.key, required Api api, required super.child}) : super(notifier: api);
  static Api of(BuildContext c) => c.dependOnInheritedWidgetOfExactType<ApiScope>()!.notifier!;
  static Api read(BuildContext c) => c.getInheritedWidgetOfExactType<ApiScope>()!.notifier!;
}

// ---------- Ngày, số ----------
String _2(int n) => n.toString().padLeft(2, '0');
String isoDate(DateTime d) => '${d.year}-${_2(d.month)}-${_2(d.day)}';

/// Mốc giờ có múi giờ được đổi sang giờ Việt Nam, vì mọi giờ hẹn là giờ tại gara.
DateTime at(Object? v) {
  final d = DateTime.parse(v as String);
  return d.isUtc ? d.add(const Duration(hours: 7)) : d;
}

String dm(Object? v) {
  final d = v is DateTime ? v : at(v);
  return '${_2(d.day)}/${_2(d.month)}';
}

String date(Object? v) => v == null ? '' : '${dm(v)}/${(v is DateTime ? v : at(v)).year}';
String hm(Object? v) {
  final d = at(v);
  return '${_2(d.hour)}:${_2(d.minute)}';
}

String ago(Object? v) {
  final m = DateTime.now().difference(DateTime.parse(v as String)).inMinutes;
  return m < 60 ? tl('{0} phút', [m < 0 ? 0 : m]) : m < 1440 ? tl('{0} giờ {1} phút', [m ~/ 60, m % 60]) : tl('{0} ngày', [m ~/ 1440]);
}

/// 1.234,5 (tiếng Việt) hoặc 1,234.5 (tiếng Anh); tối đa ba số lẻ.
String q(Object? v) {
  if (v == null) return '';
  final n = ((v as num) * 1000).round() / 1000;
  final parts = n.abs().toString().split('.');
  final whole = parts[0].replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => lang == 'en' ? ',' : '.');
  final dec = parts.length > 1 && parts[1] != '0' ? '${lang == 'en' ? '.' : ','}${parts[1]}' : '';
  return '${n < 0 ? '-' : ''}$whole$dec';
}

String money(Object? v) => q((v as num? ?? 0).round());
String dong(Object? v) => tl('{0} đ', [money(v)]);

/// Số tiền gọn cho ô tổng: 1,2 tỷ, 45 tr.
String short(num v) => v.abs() >= 1e9 ? tl('{0} tỷ', [q((v / 1e8).round() / 10)]) : v.abs() >= 1e6 ? '${q((v / 1e5).round() / 10)} tr' : money(v);

/// Đọc số tiền người dùng gõ, bỏ mọi dấu phân nhóm.
num parseMoney(String s) => num.tryParse(s.replaceAll(RegExp(r'[^\d]'), '')) ?? 0;

// ---------- Nhãn ----------
Map<String, String> get roleNames => {'Admin': tl('Quản trị chuỗi'), 'Manager': tl('Quản lý'), 'Foreman': tl('Quản đốc'), 'Advisor': tl('Cố vấn dịch vụ'), 'Technician': tl('Thợ sửa chữa'), 'Storekeeper': tl('Thủ kho'), 'Cashier': tl('Thu ngân'), 'Accountant': tl('Kế toán')};
Map<String, String> get jobNames => {'Received': tl('Mới nhận'), 'Quoted': tl('Chờ khách duyệt'), 'Working': tl('Đang sửa'), 'Checking': tl('Chờ kiểm tra cuối'), 'Ready': tl('Chờ giao'), 'Delivered': tl('Đã giao'), 'Cancelled': tl('Đã hủy')};

/// Trạng thái viết cho chủ xe đọc.
Map<String, String> get ownerNames => {'Received': tl('Gara đã nhận xe'), 'Quoted': tl('Chờ bạn duyệt giá'), 'Working': tl('Đang sửa'), 'Checking': tl('Đang kiểm tra lần cuối'), 'Ready': tl('Xong, mời bạn tới lấy xe'), 'Delivered': tl('Đã giao xe'), 'Cancelled': tl('Đã hủy')};
Map<String, String> get stepNames => {'Waiting': tl('Chưa làm'), 'Working': tl('Đang làm'), 'Paused': tl('Tạm dừng'), 'Check': tl('Chờ kiểm tra'), 'Done': 'Xong'};
Map<String, String> get pauseNames => {'Parts': tl('Chờ phụ tùng'), 'Customer': tl('Chờ khách'), 'Bay': tl('Chờ khoang'), 'Break': tl('Nghỉ'), 'Switch': tl('Chuyển việc'), 'Done': tl('Báo xong'), 'Closing': tl('Hết ca')};
Map<String, String> get tradeNames => {'Mechanic': tl('Máy gầm'), 'Electric': tl('Điện lạnh'), 'Tire': tl('Lốp'), 'Body': tl('Đồng'), 'Paint': tl('Sơn'), 'Care': tl('Chăm sóc xe')};
Map<String, String> get lineNames => {'Proposed': tl('Chờ duyệt'), 'Approved': tl('Đã duyệt'), 'Declined': tl('Từ chối')};
Map<String, String> get payerNames => {'Customer': tl('Khách trả'), 'Insurer': tl('Bảo hiểm trả'), 'Warranty': tl('Bảo hành')};
Map<String, String> get schemeNames => {'Piece': tl('Khoán theo công đoạn'), 'Hours': tl('Giờ công định mức'), 'Percent': tl('Phần trăm tiền công'), 'Salary': tl('Lương tháng')};

/// 95 phút thành 1 giờ 35.
String mins(Object? v) {
  final m = (v as num? ?? 0).round();
  return m < 60 ? tl('{0} phút', [m]) : tl('{0} giờ{1}', [m ~/ 60, m % 60 == 0 ? '' : ' ${m % 60}']);
}

/// Trong hôm nay chỉ ghi giờ.
String when(Object? v) => v == null ? '' : date(v) == date(DateTime.now()) ? hm(v) : '${hm(v)} ${dm(v)}';
String low(Object? v) => '$v'.isEmpty ? '' : '$v'[0].toLowerCase() + '$v'.substring(1);

/// Màu nền và chữ của nhãn trạng thái; luôn đi cùng chữ.
(Color, Color) tint(String s) => switch (s) {
      'Quoted' || 'Proposed' || 'Paused' || 'Checking' || 'Check' || 'Open' => (const Color(0xFFFDE8BE), const Color(0xFF573A00)),
      'Working' || 'Approved' || 'Booked' => (pale, const Color(0xFF1A3F80)),
      'Done' || 'Ready' || 'Arrived' => (const Color(0xFFD5EBE0), const Color(0xFF0F5535)),
      'Late' || 'NoShow' => (const Color(0xFFF8DCD9), const Color(0xFF8D1F17)),
      _ => (const Color(0xFFE6EAEE), const Color(0xFF48545F)),
    };

class Tag extends StatelessWidget {
  const Tag(this.text, this.state, {super.key});
  final String text, state;
  @override
  Widget build(BuildContext context) {
    final (bg, fg) = tint(state);
    return Container(padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 4), decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(4)), child: Text(text, style: TextStyle(color: fg, fontSize: 13, fontWeight: FontWeight.w600)));
  }
}

// ---------- Thao tác ----------
void toast(BuildContext c, String text) => ScaffoldMessenger.of(c)
  ..hideCurrentSnackBar()
  ..showSnackBar(SnackBar(content: Text(text)));

/// Chạy một thao tác, báo kết quả; trả về true nếu thành công.
Future<bool> attempt(BuildContext c, Future<void> Function() action, [String? ok]) async {
  try {
    await action();
    if (ok != null && c.mounted) toast(c, ok);
    return true;
  } on ApiException catch (e) {
    if (c.mounted) toast(c, e.message);
    return false;
  }
}

Future<bool> confirm(BuildContext c, String title, String text, String action) async =>
    await showDialog<bool>(
      context: c,
      builder: (d) => AlertDialog(title: Text(title), content: Text(text), actions: [
        TextButton(onPressed: () => Navigator.pop(d, false), child: Text(tl('Quay lại'))),
        TextButton(onPressed: () => Navigator.pop(d, true), child: Text(action, style: const TextStyle(fontWeight: FontWeight.w700))),
      ]),
    ) ??
    false;

/// Hỏi một dòng chữ; null khi quay lại.
Future<String?> ask(BuildContext c, String title, String label, String action, {bool money = false, String first = ''}) async {
  final text = TextEditingController(text: first);
  final r = await showDialog<String>(
    context: c,
    builder: (d) => AlertDialog(title: Text(title), content: TextField(controller: text, autofocus: true, keyboardType: money ? TextInputType.number : TextInputType.text, decoration: InputDecoration(labelText: label, suffixText: money ? tl('đ') : null)), actions: [
      TextButton(onPressed: () => Navigator.pop(d), child: Text(tl('Quay lại'))),
      TextButton(onPressed: () => Navigator.pop(d, text.text.trim()), child: Text(action, style: const TextStyle(fontWeight: FontWeight.w700))),
    ]),
  );
  return r;
}

Future<T?> go<T>(BuildContext c, Widget page) => Navigator.push<T>(c, MaterialPageRoute(builder: (_) => page));

// ---------- Tải dữ liệu ----------
/// Tải dữ liệu, hiển thị chờ và lỗi, kéo để làm mới. Đổi [path] thì tải lại.
class Loader extends StatefulWidget {
  const Loader({super.key, required this.path, required this.builder, this.every});
  final String path;

  /// Tự tải lại sau mỗi khoảng này.
  final Duration? every;
  final Widget Function(BuildContext context, dynamic data, Future<void> Function() reload) builder;
  @override
  State<Loader> createState() => _LoaderState();
}

class _LoaderState extends State<Loader> {
  dynamic data;
  String? error;
  bool loaded = false;
  Timer? timer;

  @override
  void initState() {
    super.initState();
    load();
    if (widget.every != null) timer = Timer.periodic(widget.every!, (_) => load());
  }

  @override
  void dispose() {
    timer?.cancel();
    super.dispose();
  }

  @override
  void didUpdateWidget(Loader old) {
    super.didUpdateWidget(old);
    if (old.path != widget.path) {
      loaded = false;
      data = null;
      load();
    }
  }

  Future<void> load() async {
    final path = widget.path;
    try {
      final d = await ApiScope.read(context).get(path);
      if (mounted && path == widget.path) {
        setState(() {
          data = d;
          error = null;
          loaded = true;
        });
      }
    } on ApiException catch (e) {
      if (mounted && path == widget.path) {
        setState(() {
          error = e.message;
          loaded = true;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!loaded) return const Center(child: Padding(padding: EdgeInsets.all(32), child: CircularProgressIndicator()));
    if (error != null && data == null) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(mainAxisSize: MainAxisSize.min, children: [Text(error!, textAlign: TextAlign.center), const SizedBox(height: 12), OutlinedButton(onPressed: load, child: Text(tl('Tải lại')))]),
        ),
      );
    }
    final body = RefreshIndicator(onRefresh: load, child: widget.builder(context, data, load));
    if (error == null) return body;
    // Mất mạng: vẫn cho xem số liệu cũ nhưng nói rõ.
    return Column(children: [
      Container(width: double.infinity, color: red, padding: const EdgeInsets.all(10), child: Text('$error ${tl('Đang hiện số liệu cũ.')}', style: const TextStyle(color: Colors.white))),
      Expanded(child: body),
    ]);
  }
}

// ---------- Khối giao diện ----------
/// Danh sách cuộn được, có dòng chữ khi trống.
class Rows extends StatelessWidget {
  const Rows({super.key, required this.children, this.empty = ''});
  final List<Widget> children;
  final String empty;
  @override
  Widget build(BuildContext context) => ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(14, 14, 14, 96),
        children: children.isEmpty ? [Padding(padding: const EdgeInsets.all(40), child: Text(empty, textAlign: TextAlign.center, style: const TextStyle(color: slate, fontSize: 16)))] : children,
      );
}

/// Khung trắng viền mảnh dùng chung.
class Box extends StatelessWidget {
  const Box({super.key, required this.child, this.onTap, this.color, this.border, this.padding = const EdgeInsets.all(14)});
  final Widget child;
  final VoidCallback? onTap;
  final Color? color, border;
  final EdgeInsets padding;
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 10),
        child: Material(
          color: color ?? Colors.white,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(5), side: BorderSide(color: border ?? line, width: border == null ? 1 : 2)),
          clipBehavior: Clip.antiAlias,
          child: InkWell(onTap: onTap, child: Padding(padding: padding, child: child)),
        ),
      );
}

class Heading extends StatelessWidget {
  const Heading(this.text, {super.key, this.trailing});
  final String text;
  final Widget? trailing;
  @override
  Widget build(BuildContext context) => Padding(padding: const EdgeInsets.fromLTRB(2, 12, 2, 8), child: Row(children: [Expanded(child: Text(text, style: const TextStyle(fontFamily: titleFont, fontSize: 19, fontWeight: FontWeight.w600, color: ink))), if (trailing != null) trailing!]));
}

/// Một dòng nhãn và giá trị, giá trị canh phải.
class Line extends StatelessWidget {
  const Line(this.label, this.value, {super.key, this.bold = false, this.note = '', this.color});
  final String label, value, note;
  final bool bold;
  final Color? color;
  @override
  Widget build(BuildContext context) {
    final style = TextStyle(fontSize: bold ? 17 : 15, fontWeight: bold ? FontWeight.w700 : FontWeight.w400, color: color);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 5),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(label, style: style), if (note.isNotEmpty) Text(note, style: const TextStyle(color: slate, fontSize: 13))])),
        const SizedBox(width: 12),
        Flexible(child: Text(value, textAlign: TextAlign.right, style: style.copyWith(fontFeatures: const [FontFeature.tabularFigures()]))),
      ]),
    );
  }
}

/// Ô số lớn kèm chú thích.
class Figure extends StatelessWidget {
  const Figure(this.value, this.label, {super.key, this.color = ink});
  final String value, label;
  final Color color;
  @override
  Widget build(BuildContext context) => Box(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [FittedBox(child: Text(value, style: TextStyle(fontFamily: titleFont, fontSize: 29, fontWeight: FontWeight.w600, color: color))), Text(label, style: const TextStyle(color: slate, fontSize: 13.5))]));
}

/// Các ô xếp hai cột.
class Pairs extends StatelessWidget {
  const Pairs(this.children, {super.key});
  final List<Widget> children;
  @override
  Widget build(BuildContext context) => Column(children: [
        for (var i = 0; i < children.length; i += 2)
          IntrinsicHeight(child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [Expanded(child: children[i]), const SizedBox(width: 10), Expanded(child: i + 1 < children.length ? children[i + 1] : const SizedBox())])),
      ]);
}

/// Nút tăng giảm số lượng.
class Stepper2 extends StatelessWidget {
  const Stepper2(this.value, this.onChanged, {super.key, this.min = 0, this.max = 99});
  final int value, min, max;
  final ValueChanged<int> onChanged;
  @override
  Widget build(BuildContext context) => Row(mainAxisSize: MainAxisSize.min, children: [
        IconButton.outlined(tooltip: tl('Bớt'), onPressed: value > min ? () => onChanged(value - 1) : null, icon: const Icon(Icons.remove)),
        SizedBox(width: 38, child: Text('$value', textAlign: TextAlign.center, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700))),
        IconButton.outlined(tooltip: tl('Thêm'), onPressed: value < max ? () => onChanged(value + 1) : null, icon: const Icon(Icons.add)),
      ]);
}

/// Nút tự khóa khi đang xử lý để không gửi hai lần.
class BusyButton extends StatefulWidget {
  const BusyButton(this.label, this.onPressed, {super.key, this.quiet = false});
  final String label;
  final Future<void> Function()? onPressed;
  final bool quiet;
  @override
  State<BusyButton> createState() => _BusyButtonState();
}

class _BusyButtonState extends State<BusyButton> {
  bool busy = false;
  Future<void> _run() async {
    setState(() => busy = true);
    try {
      await widget.onPressed!();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final on = busy || widget.onPressed == null ? null : _run;
    final child = busy ? const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2)) : Text(widget.label, textAlign: TextAlign.center);
    return widget.quiet ? OutlinedButton(onPressed: on, child: child) : FilledButton(onPressed: on, child: child);
  }
}

/// Ảnh của một đối tượng (job:1, step:2, ask:3); chụp thêm nếu được phép.
class Attachments extends StatefulWidget {
  const Attachments(this.owner, {super.key, this.canAdd = true, this.label, this.onAdded});
  final String owner;
  /// Chữ trên nút chụp; mặc định "Chụp ảnh".
  final String? label;
  final bool canAdd;
  final VoidCallback? onAdded;
  @override
  State<Attachments> createState() => _AttachmentsState();
}

class _AttachmentsState extends State<Attachments> {
  List<dynamic> files = [];
  bool busy = false;
  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    try {
      final r = await ApiScope.read(context).get('/files?owner=${widget.owner}');
      if (mounted) setState(() => files = r as List? ?? []);
    } on ApiException {
      // Phần phụ, không chặn màn hình chính.
    }
  }

  Future<void> shoot() async {
    final x = await ImagePicker().pickImage(source: ImageSource.camera, maxWidth: 1600, imageQuality: 85);
    if (x == null || !mounted) return;
    setState(() => busy = true);
    final ok = await attempt(context, () => ApiScope.read(context).upload(widget.owner, x.path), tl('Đã thêm ảnh.'));
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) {
      await load();
      widget.onAdded?.call();
    }
  }

  @override
  Widget build(BuildContext context) => Wrap(spacing: 8, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
        for (final f in files) Shot(f),
        if (widget.canAdd) OutlinedButton.icon(onPressed: busy ? null : shoot, icon: const Icon(Icons.photo_camera_outlined), label: Text(busy ? tl('Đang gửi ảnh') : widget.label ?? tl('Chụp ảnh'))),
      ]);
}

/// Ảnh nhỏ, chạm để mở to. [job] là lệnh của chủ xe đang xem.
class Shot extends StatelessWidget {
  const Shot(this.file, {super.key, this.job});
  final dynamic file;
  final Object? job;
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Semantics(
      button: true,
      label: tl('Mở ảnh'),
      child: InkWell(
        onTap: () => attempt(context, () => api.openFile({'id': file['id'], 'name': file['name'] ?? 'anh.jpg'}, job)),
        child: ClipRRect(
          borderRadius: BorderRadius.circular(4),
          child: Image.network(api.photoUrl(file['id'], job), headers: api.headers, width: 104, height: 78, fit: BoxFit.cover, cacheWidth: 320, errorBuilder: (_, _, _) => const SizedBox(width: 104, height: 78, child: ColoredBox(color: line, child: Icon(Icons.image_outlined, color: slate)))),
        ),
      ),
    );
  }
}

// ---------- Biển số, đường công đoạn ----------
/// Biển số vẽ theo biển thật: ô tô một dòng, xe máy hai dòng.
class Plate extends StatelessWidget {
  const Plate(this.value, this.kind, {super.key, this.size = 18});
  final String value;
  final Object? kind;
  final double size;

  static List<String> split(String v, Object? kind) {
    String dot(String n) => n.length == 5 ? '${n.substring(0, 3)}.${n.substring(3)}' : n;
    final m = (kind == 'Moto' ? RegExp(r'^(\d\d)([A-Z][A-Z0-9])(\d{4,5})$') : RegExp(r'^(\d\d[A-Z]{1,2})(\d{4,5})$')).firstMatch(v);
    if (m == null) return [v];
    return kind == 'Moto' ? ['${m[1]}-${m[2]}', dot(m[3]!)] : ['${m[1]}-${dot(m[2]!)}'];
  }

  @override
  Widget build(BuildContext context) => Semantics(
        label: tl('Biển số {0}', [value]),
        excludeSemantics: true,
        child: Container(
          padding: EdgeInsets.symmetric(horizontal: size * .45, vertical: 2),
          decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(4), border: Border.all(color: ink, width: 1.5)),
          child: Column(mainAxisSize: MainAxisSize.min, children: [for (final t in split(value, kind)) Text(t, style: TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: size, height: 1.15, color: ink))]),
        ),
      );
}

/// Đường công đoạn: mỗi đoạn dài theo phút định mức, tô dần theo phút đã làm.
class Track extends StatelessWidget {
  const Track(this.steps, {super.key, this.height = 18});
  final List<dynamic> steps;
  final double height;
  @override
  Widget build(BuildContext context) => Semantics(
        label: tl('Xong {0} trên {1} công đoạn', [steps.where((s) => s['status'] == 'Done').length, steps.length]),
        child: SizedBox(
          height: height,
          child: Row(children: [
            for (final (i, s) in steps.indexed) ...[
              if (i > 0) const SizedBox(width: 2),
              Expanded(flex: ((s['minutes'] as num?)?.round() ?? 10).clamp(8, 600), child: ClipRRect(borderRadius: BorderRadius.circular(2), child: CustomPaint(painter: _Seg('${s['status']}', (s['real'] as num? ?? 0) / ((s['minutes'] as num?) ?? 1).clamp(1, 9999)), child: const SizedBox.expand()))),
            ],
          ]),
        ),
      );
}

class _Seg extends CustomPainter {
  _Seg(this.status, this.done);
  final String status;
  final double done;
  @override
  void paint(Canvas c, Size z) {
    final all = Offset.zero & z;
    void stripes(Color a, Color b) {
      c.drawRect(all, Paint()..color = b);
      final p = Paint()
        ..color = a
        ..strokeWidth = 4;
      for (var x = -z.height; x < z.width; x += 9) {
        c.drawLine(Offset(x, z.height), Offset(x + z.height, 0), p);
      }
    }

    switch (status) {
      case 'Done':
        c.drawRect(all, Paint()..color = green);
      case 'Check':
        stripes(green, const Color(0xFF8CC5AA));
      case 'Paused':
        stripes(const Color(0xFFEAC26B), const Color(0xFFFBEBC8));
      case 'Working' when done > 1:
        stripes(red, const Color(0xFFE98C85));
      case 'Working':
        c.drawRect(all, Paint()..color = const Color(0xFFFBE3B4));
        c.drawRect(Rect.fromLTWH(0, 0, z.width * done, z.height), Paint()..color = amber);
        c.drawRect(Rect.fromLTWH((z.width * done - 1.5).clamp(0, z.width - 3), 0, 3, z.height), Paint()..color = ink);
      default:
        c.drawRect(all, Paint()..color = const Color(0xFFDBE1E7));
    }
  }

  @override
  bool shouldRepaint(_Seg old) => old.status != status || old.done != done;
}

/// Xe ở đầu mỗi thẻ: biển số, dòng xe, phần bên phải.
class CarHead extends StatelessWidget {
  const CarHead(this.plate, this.kind, this.title, this.note, {super.key, this.trailing});
  final String plate, title, note;
  final Object? kind;
  final Widget? trailing;
  @override
  Widget build(BuildContext context) => Row(children: [
        // Cỡ chữ hệ thống lớn thì hai đầu tự thu nhỏ, không đẩy tràn thẻ.
        ConstrainedBox(constraints: const BoxConstraints(maxWidth: 130), child: FittedBox(fit: BoxFit.scaleDown, child: Plate(plate, kind))),
        const SizedBox(width: 12),
        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(title, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 16)), if (note.isNotEmpty) Text(note, style: const TextStyle(color: slate, fontSize: 14))])),
        if (trailing != null) Padding(padding: const EdgeInsets.only(left: 8), child: ConstrainedBox(constraints: const BoxConstraints(maxWidth: 120), child: FittedBox(fit: BoxFit.scaleDown, child: trailing))),
      ]);
}

/// Chọn một dòng trong danh sách dài, có ô tìm.
Future<dynamic> pickFrom(BuildContext c, String title, List<dynamic> list, String Function(dynamic) name, [String Function(dynamic)? note]) => showModalBottomSheet<dynamic>(
      context: c,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => _Picker(title, list, name, note),
    );

class _Picker extends StatefulWidget {
  const _Picker(this.title, this.list, this.name, this.note);
  final String title;
  final List<dynamic> list;
  final String Function(dynamic) name;
  final String Function(dynamic)? note;
  @override
  State<_Picker> createState() => _PickerState();
}

class _PickerState extends State<_Picker> {
  String find = '';
  @override
  Widget build(BuildContext context) {
    final list = widget.list.where((x) => fold(widget.name(x)).contains(fold(find))).toList();
    return SizedBox(
      height: MediaQuery.sizeOf(context).height * .8,
      child: Padding(
        padding: EdgeInsets.fromLTRB(14, 14, 14, MediaQuery.viewInsetsOf(context).bottom),
        child: Column(children: [
          Heading(widget.title),
          if (widget.list.length > 8) TextField(autocorrect: false, decoration: InputDecoration(prefixIcon: Icon(Icons.search), hintText: tl('Tìm')), onChanged: (v) => setState(() => find = v)),
          Expanded(child: ListView(children: [for (final x in list) ListTile(contentPadding: const EdgeInsets.symmetric(horizontal: 4), title: Text(widget.name(x)), subtitle: widget.note == null ? null : Text(widget.note!(x)), onTap: () => Navigator.pop(context, x))])),
        ]),
      ),
    );
  }
}

/// Bỏ dấu tiếng Việt để tìm kiếm.
String fold(String s) {
  final from = 'àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđ', to = 'aaaaaaaaaaaaaaaaaeeeeeeeeeeeiiiiiooooooooooooooooouuuuuuuuuuuyyyyyd';
  return s.toLowerCase().split('').map((c) => from.contains(c) ? to[from.indexOf(c)] : c).join();
}
