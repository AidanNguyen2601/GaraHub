import 'package:flutter/material.dart';

import '../api.dart';
import '../ui.dart';
import 'shop.dart';
import '../i18n.dart';

const _soft = TextStyle(color: slate);

/// Tiếp nhận xe tại cửa xưởng: gõ biển số, chọn việc, chụp ảnh ngay sau đó.
class IntakePage extends StatefulWidget {
  const IntakePage({super.key, this.first = ''});
  final String first;
  @override
  State<IntakePage> createState() => _IntakePageState();
}

class _IntakePageState extends State<IntakePage> {
  late final plate = TextEditingController(text: widget.first);
  final make = TextEditingController(), model = TextEditingController(), km = TextEditingController(), name = TextEditingController(), phone = TextEditingController(), symptoms = TextEditingController(), condition = TextEditingController(), belongings = TextEditingController();
  late String kind = ApiScope.read(context).branch['cars'] == false ? 'Moto' : 'Car';
  Json? found;
  final picked = <Json>[];
  int fuel = 4;
  DateTime? promised;

  @override
  void initState() {
    super.initState();
    if (widget.first.isNotEmpty) look();
  }

  @override
  void dispose() {
    for (final c in [plate, make, model, km, name, phone, symptoms, condition, belongings]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> look() async {
    if (plate.text.replaceAll(RegExp('[^0-9A-Za-z]'), '').length < 4) return;
    Json? r;
    if (!await attempt(context, () async => r = await ApiScope.read(context).get('/vehicles/by-plate/${Uri.encodeComponent(plate.text.trim())}')) || !mounted) return;
    setState(() {
      found = r;
      final v = r?['vehicle'], c = r?['customer'], a = r?['appointment'];
      if (v != null) {
        kind = v['kind'];
        make.text = v['make'];
        model.text = v['model'];
      } else if (a != null) {
        kind = a['kind'];
        final car = '${a['vehicle']}'.split(' ');
        make.text = car.first;
        model.text = car.skip(1).join(' ');
      }
      name.text = c?['name'] ?? a?['name'] ?? name.text;
      phone.text = c?['phone'] ?? a?['phone'] ?? phone.text;
      if (a != null && symptoms.text.isEmpty) symptoms.text = a['want'];
    });
  }

  /// Giờ hẹn gợi ý: gấp rưỡi thời gian làm, cộng một giờ, bỏ qua lúc đóng cửa.
  DateTime get due {
    if (promised != null) return promised!;
    final b = ApiScope.read(context).branch;
    int h(String k, int d) => int.tryParse('${b[k]}'.split(':').first) ?? d;
    final (open, close) = (h('open', 7), h('close', 17));
    var left = ([for (final o in picked) o['minutes'] as num].fold<num>(0, (a, x) => a + x) * 1.5 + 60).round();
    var t = DateTime.now();
    for (var i = 0; i < 30; i++) {
      final a = DateTime(t.year, t.month, t.day, open, 30), z = DateTime(t.year, t.month, t.day, close, 30), s = t.isBefore(a) ? a : t;
      final room = z.difference(s).inMinutes;
      if (room >= left) {
        final r = s.add(Duration(minutes: left));
        return DateTime(r.year, r.month, r.day, r.hour, (r.minute / 15).ceil() * 15);
      }
      if (room > 0) left -= room;
      t = DateTime(t.year, t.month, t.day + 1);
    }
    return DateTime.now().add(const Duration(days: 1));
  }

  Future<void> choose() async {
    final d = await showDatePicker(context: context, initialDate: due, firstDate: DateTime.now(), lastDate: DateTime.now().add(const Duration(days: 60)));
    if (d == null || !mounted) return;
    final t = await showTimePicker(context: context, initialTime: TimeOfDay.fromDateTime(due));
    if (t != null) setState(() => promised = DateTime(d.year, d.month, d.day, t.hour, t.minute));
  }

  Future<void> save() async {
    if ([plate, make, model, name, phone].any((c) => c.text.trim().isEmpty)) return toast(context, tl('Cần biển số, hãng, dòng xe, tên và điện thoại khách.'));
    await attempt(context, () async {
      final r = await ApiScope.read(context).post('/jobs', {
        'customer': {'name': name.text.trim(), 'phone': phone.text.trim()},
        'vehicle': {'plate': plate.text.trim(), 'kind': kind, 'make': make.text.trim(), 'model': model.text.trim(), 'km': parseMoney(km.text)},
        'promisedAt': due.toUtc().toIso8601String(),
        'symptoms': symptoms.text.trim(),
        'condition': condition.text.trim(),
        'belongings': belongings.text.trim(),
        'fuel': fuel,
        'appointmentId': found?['appointment']?['id'],
        'lines': [for (final o in picked) {'operationId': o['id']}],
      });
      if (!mounted) return;
      final id = r['id'] as int;
      setState(() {
        for (final c in [plate, make, model, km, name, phone, symptoms, condition, belongings]) {
          c.clear();
        }
        picked.clear();
        found = null;
        promised = null;
      });
      await go(context, JobPage(id));
    }, tl('Đã nhận xe. Chụp ảnh xe trước khi đưa vào xưởng.'));
  }

  Widget field(TextEditingController c, String label, {TextInputType? type, int lines = 1, String? suffix}) => Padding(padding: const EdgeInsets.only(bottom: 12), child: TextField(controller: c, keyboardType: type, minLines: lines, maxLines: lines == 1 ? 1 : 5, textCapitalization: TextCapitalization.sentences, decoration: InputDecoration(labelText: label, suffixText: suffix)));

  @override
  Widget build(BuildContext context) {
    final b = ApiScope.of(context).branch, open = found?['open'], old = found?['vehicle'];
    final total = picked.map(fullPrice).fold<num>(0, (a, x) => a + x);
    return Rows(children: [
      TextField(controller: plate, textCapitalization: TextCapitalization.characters, autocorrect: false, style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 24), decoration: InputDecoration(labelText: tl('Biển số'), suffixIcon: IconButton(tooltip: 'Tra xe', onPressed: look, icon: const Icon(Icons.search))), onSubmitted: (_) => look()),
      const SizedBox(height: 10),
      if (open != null)
        Box(color: const Color(0xFFF8DCD9), onTap: open['here'] == true ? () => go(context, JobPage(open['id'] as int)) : null, child: Text(tl('Xe đang có lệnh {0} tại {1} chưa giao.', [open['code'], open['branch']])))
      else if (old != null)
        Box(color: const Color(0xFFD5EBE0), child: Text(tl('Xe quen, lần trước {0} km.', [money(old['km'])]))),
      if (b['cars'] != false && b['motos'] != false) Padding(padding: const EdgeInsets.only(bottom: 12), child: SegmentedButton<String>(showSelectedIcon: false, segments: [ButtonSegment(value: 'Car', label: Text(tl('Ô tô'))), ButtonSegment(value: 'Moto', label: Text(tl('Xe máy')))], selected: {kind}, onSelectionChanged: (v) => setState(() {
        kind = v.first;
        picked.clear();
      }))),
      Row(crossAxisAlignment: CrossAxisAlignment.start, children: [Expanded(child: field(make, tl('Hãng xe'))), const SizedBox(width: 10), Expanded(child: field(model, tl('Dòng xe')))]),
      field(km, tl('Số km hiện tại'), type: TextInputType.number, suffix: 'km'),
      field(name, tl('Tên khách')),
      field(phone, tl('Điện thoại'), type: TextInputType.phone),
      field(symptoms, tl('Khách mô tả'), lines: 2),
      field(condition, tl('Vết xước, hư hỏng có sẵn'), lines: 2),
      field(belongings, tl('Đồ để lại trong xe')),
      Row(children: [Expanded(child: Text(tl('Nhiên liệu {0}/8', [fuel]), style: const TextStyle(fontSize: 16))), Expanded(flex: 2, child: Slider(value: fuel.toDouble(), max: 8, divisions: 8, label: '$fuel/8', onChanged: (v) => setState(() => fuel = v.round())))]),
      Heading(tl('Việc cần làm'), trailing: TextButton(onPressed: () => go(context, _PickOps(kind, picked)).then((_) => setState(() {})), child: Text(tl('Chọn')))),
      for (final o in picked) Line('${o['name']}', dong(fullPrice(o)), note: mins(o['minutes'])),
      if (picked.isEmpty) Text(tl('Có thể thêm sau khi kiểm tra xe'), style: _soft) else Line(tl('Tạm tính'), dong(total), bold: true),
      const SizedBox(height: 10),
      Box(onTap: choose, child: Line(tl('Hẹn giao'), '${due.hour.toString().padLeft(2, '0')}:${due.minute.toString().padLeft(2, '0')} ${dm(due)}', bold: true, note: promised == null ? tl('Gợi ý theo giờ làm, chạm để đổi') : tl('Chạm để đổi'))),
      BusyButton(tl('Nhận xe'), open == null ? save : null),
    ]);
  }
}

class _PickOps extends StatefulWidget {
  const _PickOps(this.kind, this.picked);
  final String kind;
  final List<Json> picked;
  @override
  State<_PickOps> createState() => _PickOpsState();
}

class _PickOpsState extends State<_PickOps> {
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tl('Đã chọn {0} việc', [widget.picked.length])), actions: [TextButton(onPressed: () => Navigator.pop(context), child: const Text('Xong', style: TextStyle(color: Colors.white, fontSize: 16)))]),
        body: OperationList(widget.kind, picked: {for (final o in widget.picked) o['id'] as int}, onPick: (o) => setState(() {
              final had = widget.picked.indexWhere((x) => x['id'] == o['id']);
              had < 0 ? widget.picked.add(o) : widget.picked.removeAt(had);
            })),
      );
}

/// Lịch hẹn bảy ngày tới.
class AppointmentsPage extends StatelessWidget {
  const AppointmentsPage({super.key});
  @override
  Widget build(BuildContext context) {
    final now = DateTime.now(), api = ApiScope.of(context);
    return Loader(
      path: '/appointments?from=${isoDate(now)}&to=${isoDate(now.add(const Duration(days: 6)))}',
      every: const Duration(minutes: 1),
      builder: (context, data, reload) {
        final list = (data as List).where((a) => a['status'] == 'Booked').toList();
        String? day;
        return Rows(empty: tl('Bảy ngày tới chưa có lịch hẹn'), children: [
          for (final a in list) ...[
            if (day != (day = date(a['at']))) Heading(day == date(now) ? tl('Hôm nay') : tl('Ngày {0}', [day])),
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                CarHead('${a['plate']}', a['kind'], '${hm(a['at'])}, ${a['name']}', [a['vehicle'], a['want']].where((x) => '$x'.isNotEmpty).join(', ')),
                Padding(padding: const EdgeInsets.symmetric(vertical: 8), child: Text('${a['phone']}', style: _soft)),
                Row(children: [
                  Expanded(
                      child: BusyButton(tl('Hủy lịch'), () async {
                    if (!await confirm(context, tl('Hủy lịch của {0}?', [a['name']]), tl('Khung giờ này sẽ mở lại cho khách khác.'), tl('Hủy lịch')) || !context.mounted) return;
                    if (await attempt(context, () => api.post('/appointments/${a['id']}/Cancelled'), tl('Đã hủy lịch.'))) await reload();
                  }, quiet: true)),
                  const SizedBox(width: 10),
                  Expanded(
                      child: BusyButton(tl('Nhận xe'), () async {
                    await go(context, Scaffold(appBar: AppBar(title: Text(tl('Tiếp nhận xe'))), body: IntakePage(first: '${a['plate']}')));
                    await reload();
                  })),
                ]),
              ]),
            ),
          ],
        ]);
      },
    );
  }
}
