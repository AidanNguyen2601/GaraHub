import 'dart:async';

import 'package:flutter/material.dart';

import '../ui.dart';
import '../i18n.dart';

const _bold = TextStyle(fontWeight: FontWeight.w600, fontSize: 17);
const _soft = TextStyle(color: slate);

/// Việc của thợ. [open] là các công đoạn chưa ai nhận thuộc tổ của mình.
class WorkPage extends StatelessWidget {
  const WorkPage({super.key, this.open = false});
  final bool open;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Loader(
      path: '/my/steps',
      every: const Duration(seconds: 20),
      builder: (context, data, reload) {
        final mine = data['mine'] as List, list = (open ? data['open'] : mine) as List;
        String? run(dynamic w) => [for (final x in w['step']['workers']) if (x['userId'] == api.user?['id']) x['running']].firstOrNull;
        final busy = mine.any((w) => run(w) != null);
        Future<void> shift(String path, String ok) async {
          if (await attempt(context, () => api.post(path), ok)) await reload();
        }

        return Rows(empty: open ? tl('Không còn việc nào thuộc tổ của bạn') : tl('Chưa có việc được giao. Xem mục Có thể nhận.'), children: [
          if (!open)
            Box(
              child: Row(children: [
                Expanded(child: Text(data['inAt'] == null ? tl('Bạn chưa vào ca') : tl('Vào ca lúc {0}', [when(data['inAt'])]), style: const TextStyle(fontWeight: FontWeight.w600))),
                data['inAt'] == null
                    ? FilledButton(onPressed: () => shift('/my/in', tl('Đã vào ca.')), child: Text(tl('Vào ca')))
                    : OutlinedButton(
                        onPressed: () async {
                          if (!busy || await confirm(context, 'Ra ca?', tl('Đồng hồ đang chạy sẽ dừng lại.'), 'Ra ca')) await shift('/my/out', tl('Đã ra ca.'));
                        },
                        child: const Text('Ra ca')),
              ]),
            ),
          for (final w in list) WorkCard(w, running: run(w), busy: busy, reload: reload, key: ValueKey(w['step']['id'])),
        ]);
      },
    );
  }
}

class WorkCard extends StatelessWidget {
  const WorkCard(this.w, {super.key, required this.running, required this.busy, required this.reload});
  final dynamic w;

  /// Lúc bắt đầu của đồng hồ đang chạy; null là không chạy.
  final String? running;
  final bool busy;
  final Future<void> Function() reload;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context), x = w['step'], id = x['id'], status = '${x['status']}';
    final free = (x['workers'] as List).isEmpty;
    Future<void> act(String path, String ok, [Object? body]) async {
      if (await attempt(context, () => api.post(path, body), ok)) await reload();
    }

    Future<void> start() async {
      if (busy && !await confirm(context, tl('Chuyển sang việc này?'), tl('Đồng hồ của việc đang làm sẽ dừng lại.'), tl('Chuyển việc'))) return;
      await act('/steps/$id/start${busy ? '?switching=true' : ''}', tl('Đã bắt đầu {0}.', [low(x['name'])]));
    }

    Future<void> pause() async {
      final r = await showModalBottomSheet<String>(
        context: context,
        builder: (c) => SafeArea(
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            Padding(padding: EdgeInsets.all(14), child: Heading(tl('Vì sao tạm dừng?'))),
            for (final k in ['Parts', 'Customer', 'Bay', 'Break', 'Switch']) ListTile(title: Text(pauseNames[k]!, style: const TextStyle(fontSize: 17)), onTap: () => Navigator.pop(c, k)),
          ]),
        ),
      );
      if (r != null && context.mounted) await act('/steps/$id/pause?reason=$r', tl('Đã dừng đồng hồ.'));
    }

    Future<void> finish() async {
      final note = await ask(context, tl('Báo xong'), tl('Ghi chú cho quản đốc (không bắt buộc)'), tl('Báo xong'));
      if (note != null && context.mounted) await act('/steps/$id/finish', tl('Đã báo xong.'), {'reason': note});
    }

    return Box(
      border: running == null ? null : amber,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        CarHead('${w['plate']}', w['kind'], '${w['vehicle']}', tl('hẹn giao {0}', [when(w['promisedAt'])]), trailing: Tag(stepNames[status]!, status)),
        const SizedBox(height: 10),
        Text('${x['name']}', style: _bold),
        Text(['${w['line']}', if (x['bay'] != null) '${x['bay']}'].join(', '), style: _soft),
        if (x['redoNote'] != '') Padding(padding: const EdgeInsets.only(top: 6), child: Text(tl('Làm lại: {0}', [x['redoNote']]), style: const TextStyle(color: red, fontWeight: FontWeight.w600))),
        if (x['reason'] != null && running == null) Text(pauseNames[x['reason']] ?? '', style: _soft),
        if (w['waitFor'] != null) Text(tl('Chờ xong {0}', [low(w['waitFor'])]), style: _soft),
        if (w['missingParts'] > 0) Text(tl('Còn {0} phụ tùng chưa lấy từ kho', [w['missingParts']]), style: _soft),
        if (running != null) Padding(padding: const EdgeInsets.only(top: 6), child: Clock2(running!)),
        const SizedBox(height: 6),
        Track([x], height: 12),
        const SizedBox(height: 4),
        Text(tl('Đã làm {0} trên định mức {1}', [mins(x['real']), mins(x['minutes'])]), style: _soft),
        const SizedBox(height: 10),
        if (running != null) ...[
          Attachments('step:$id', label: x['needsPhoto'] == true ? tl('Chụp ảnh (bắt buộc)') : tl('Chụp ảnh')),
          const SizedBox(height: 10),
          Row(children: [Expanded(child: BusyButton(tl('Tạm dừng'), pause, quiet: true)), const SizedBox(width: 10), Expanded(child: BusyButton('Xong', finish))]),
          TextButton(onPressed: () => go(context, AskPage(id as int, '${w['plate']}, ${low(x['name'])}')), child: Text(tl('Xin phụ tùng, báo hư hỏng'))),
        ] else if (status == 'Check')
          Text(tl('Đang chờ quản đốc kiểm tra'), style: _soft)
        else ...[
          SizedBox(width: double.infinity, child: BusyButton(free ? tl('Nhận và bắt đầu') : status == 'Paused' ? tl('Làm tiếp') : tl('Bắt đầu'), w['waitFor'] == null ? start : null)),
          if (status == 'Paused' && !free) TextButton(onPressed: finish, child: Text(tl('Đã xong từ trước'))),
        ],
      ]),
    );
  }
}

/// Đồng hồ chạy từng giây kể từ lúc bấm bắt đầu.
class Clock2 extends StatefulWidget {
  const Clock2(this.from, {super.key});
  final String from;
  @override
  State<Clock2> createState() => _Clock2State();
}

class _Clock2State extends State<Clock2> {
  late final Timer timer;
  @override
  void initState() {
    super.initState();
    timer = Timer.periodic(const Duration(seconds: 1), (_) => setState(() {}));
  }

  @override
  void dispose() {
    timer.cancel();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final d = DateTime.now().difference(DateTime.parse(widget.from)), s = d.isNegative ? 0 : d.inSeconds;
    String two(int n) => n.toString().padLeft(2, '0');
    return Text('${s ~/ 3600}:${two(s ~/ 60 % 60)}:${two(s % 60)}', style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 42, height: 1, fontFeatures: [FontFeature.tabularFigures()]));
  }
}

/// Thợ xin phụ tùng hoặc báo hư hỏng phát sinh, kèm ảnh.
class AskPage extends StatefulWidget {
  const AskPage(this.stepId, this.title, {super.key});
  final int stepId;
  final String title;
  @override
  State<AskPage> createState() => _AskPageState();
}

class _AskPageState extends State<AskPage> {
  bool part = true;
  dynamic item;
  int n = 1;
  int? saved;
  final text = TextEditingController();

  Future<void> choose() async {
    dynamic list;
    if (!await attempt(context, () async => list = await ApiScope.read(context).get('/stock-items')) || !mounted) return;
    final x = await pickFrom(context, tl('Chọn phụ tùng'), (list as List).where((x) => x['isActive'] == true).toList(), (x) => '${x['name']}', (x) => ['${x['unit']}', if (x['fits'] != '') '${x['fits']}'].join(', '));
    if (x != null) setState(() => item = x);
  }

  Future<void> send() async {
    if (part ? item == null && text.text.trim().isEmpty : text.text.trim().isEmpty) return toast(context, part ? tl('Chọn phụ tùng hoặc ghi tên.') : tl('Ghi hư hỏng gì, ở đâu.'));
    await attempt(context, () async {
      final r = await ApiScope.read(context).post('/steps/${widget.stepId}/asks', {'kind': part ? 'Part' : 'Extra', 'itemId': part ? (item?['id']) : null, 'qty': part ? n : 0, 'text': text.text.trim()});
      if (mounted) setState(() => saved = r['id']);
    }, tl('Đã gửi quản đốc và cố vấn.'));
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(widget.title)),
        body: Rows(
            children: saved != null
                ? [
                    Heading(tl('Đã gửi. Chụp thêm ảnh nếu có')),
                    Attachments('ask:$saved'),
                    const SizedBox(height: 20),
                    FilledButton(onPressed: () => Navigator.pop(context), child: Text(tl('Quay lại công việc'))),
                  ]
                : [
                    SegmentedButton<bool>(showSelectedIcon: false, segments: [ButtonSegment(value: true, label: Text(tl('Xin phụ tùng'))), ButtonSegment(value: false, label: Text(tl('Báo hư hỏng')))], selected: {part}, onSelectionChanged: (v) => setState(() => part = v.first)),
                    const SizedBox(height: 14),
                    if (part) ...[
                      OutlinedButton(onPressed: choose, child: Text(item == null ? tl('Chọn phụ tùng') : '${item['name']} (${item['unit']})')),
                      const SizedBox(height: 14),
                      Row(children: [Expanded(child: Text(tl('Số lượng'), style: TextStyle(fontSize: 16))), Stepper2(n, (v) => setState(() => n = v), min: 1)]),
                      const SizedBox(height: 14),
                    ],
                    TextField(controller: text, minLines: 3, maxLines: 6, decoration: InputDecoration(labelText: part ? tl('Ghi chú, hoặc tên nếu không có trong danh sách') : tl('Hư hỏng gì, ở đâu, nên làm gì'), alignLabelWithHint: true)),
                    const SizedBox(height: 16),
                    BusyButton(tl('Gửi'), send),
                  ]),
      );
}

/// Công của thợ trong tháng; phần chưa qua kiểm tra cuối chưa tính.
class PayPage extends StatefulWidget {
  const PayPage({super.key});
  @override
  State<PayPage> createState() => _PayPageState();
}

class _PayPageState extends State<PayPage> {
  DateTime month = DateTime(DateTime.now().year, DateTime.now().month);

  @override
  Widget build(BuildContext context) => Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(14, 10, 14, 0),
          child: Row(children: [
            IconButton(tooltip: tl('Tháng trước'), onPressed: () => setState(() => month = DateTime(month.year, month.month - 1)), icon: const Icon(Icons.chevron_left)),
            Expanded(child: Text(tl('Tháng {0}/{1}', [month.month, month.year]), textAlign: TextAlign.center, style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 20))),
            IconButton(tooltip: tl('Tháng sau'), onPressed: month.year == DateTime.now().year && month.month == DateTime.now().month ? null : () => setState(() => month = DateTime(month.year, month.month + 1)), icon: const Icon(Icons.chevron_right)),
          ]),
        ),
        Expanded(
          child: Loader(
            path: '/my/pay?month=${isoDate(month)}',
            builder: (context, p, _) {
              final s = p['total'], list = p['earnings'] as List;
              return Rows(children: [
                if (s != null)
                  Box(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(p['closed'] == true ? tl('Đã chốt') : tl('Tạm tính'), style: _soft),
                      Text(dong(s['total']), style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 34)),
                      const Divider(),
                      Line(tl('Lương cơ bản'), dong(s['base'])),
                      Line(schemeNames[s['scheme']] ?? '', dong(s['variable']), note: tl('{0} công đoạn, {1} định mức', [s['steps'], mins(s['stdMinutes'])])),
                      if (s['adjust'] != 0) Line(tl('Thưởng, phạt'), dong(s['adjust'])),
                      Line(tl('Ngày công'), '${s['days']}'),
                    ]),
                  ),
                if (p['pending'] > 0) Padding(padding: const EdgeInsets.all(6), child: Text(tl('{0} công đoạn đã xong, chờ xe qua kiểm tra cuối mới tính công.', [p['pending']]), style: _soft)),
                if (list.isNotEmpty) Heading(tl('Từng công đoạn')),
                for (final e in list)
                  Box(
                    child: Row(children: [
                      Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${e['step']}', style: const TextStyle(fontWeight: FontWeight.w600)), Text('${Plate.split('${e['plate']}', e['kind']).join(' ')}, ${dm(e['date'])}, ${mins(e['realMinutes'])}/${mins(e['stdMinutes'])}${e['share'] == 100 ? '' : tl(', phần {0}%', [q(e['share'])])}', style: _soft)])),
                      Text(dong(e['amount']), style: const TextStyle(fontWeight: FontWeight.w600)),
                    ]),
                  ),
              ]);
            },
          ),
        ),
      ]);
}
