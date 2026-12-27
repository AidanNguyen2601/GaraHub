import 'package:flutter/material.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../ui.dart';

const _soft = TextStyle(color: slate);

/// Xe đang ở gara và lịch đã đặt.
class OwnerJobsPage extends StatelessWidget {
  const OwnerJobsPage({super.key});
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Loader(
      path: '/owner/me',
      every: const Duration(seconds: 30),
      builder: (context, m, reload) {
        final jobs = m['jobs'] as List, books = m['appointments'] as List;
        return Rows(empty: 'Bạn không có xe nào đang sửa. Đặt lịch khi xe cần bảo dưỡng.', children: [
          if (jobs.isNotEmpty) const Heading('Đang ở gara'),
          for (final j in jobs)
            Box(
              border: j['pending'] > 0 ? amber : null,
              onTap: () async {
                await go(context, OwnerJobPage(j['id'] as int));
                await reload();
              },
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                CarHead('${j['plate']}', j['kind'], j['pending'] > 0 ? '${j['pending']} mục chờ bạn duyệt' : ownerNames[j['status']]!, '${j['vehicle']}, ${j['branch']}', trailing: const Icon(Icons.chevron_right)),
                const SizedBox(height: 8),
                Text([if (j['now'] != null) '${j['now']}', if (j['steps'] > 0) 'xong ${j['done']}/${j['steps']} công đoạn', 'hẹn giao ${when(j['promisedAt'])}'].join(', '), style: _soft),
              ]),
            ),
          if (books.isNotEmpty) const Heading('Lịch đã đặt'),
          for (final a in books)
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                CarHead('${a['plate']}', a['kind'], '${hm(a['at'])} ngày ${dm(a['at'])}', '${a['branch']}, mã ${a['code']}'),
                Align(
                    alignment: Alignment.centerRight,
                    child: TextButton(
                        onPressed: () async {
                          if (!await confirm(context, 'Hủy lịch hẹn?', 'Gara sẽ nhường chỗ này cho khách khác.', 'Hủy lịch') || !context.mounted) return;
                          if (await attempt(context, () => api.post('/owner/appointments/${a['id']}/cancel'), 'Đã hủy lịch.')) await reload();
                        },
                        child: const Text('Hủy lịch'))),
              ]),
            ),
        ]);
      },
    );
  }
}

/// Một lần sửa: duyệt báo giá, tiến độ, ảnh, trả tiền, đánh giá.
class OwnerJobPage extends StatefulWidget {
  const OwnerJobPage(this.id, {super.key});
  final int id;
  @override
  State<OwnerJobPage> createState() => _OwnerJobPageState();
}

class _OwnerJobPageState extends State<OwnerJobPage> {
  final no = <int>{};
  int score = 0;
  final comment = TextEditingController();

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('Theo dõi sửa xe')),
      body: Loader(
        path: '/owner/jobs/${widget.id}',
        every: const Duration(seconds: 20),
        builder: (context, data, reload) {
          final j = data['job'], v = j['vehicle'], s = j['sums'], qr = data['qr'], lines = j['lines'] as List;
          final wait = lines.where((l) => l['state'] == 'Proposed' && l['payer'] == 'Customer').toList(), yes = wait.where((l) => !no.contains(l['id'])).toList();
          final going = lines.where((l) => l['state'] == 'Approved').toList();
          Future<void> send(String path, Object body, String ok) async {
            if (await attempt(context, () => api.post('/owner/jobs/${widget.id}/$path', body), ok)) await reload();
          }

          return Rows(children: [
            Row(children: [
              Plate('${v['plate']}', v['kind'], size: 26),
              const SizedBox(width: 14),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(wait.isNotEmpty && j['status'] != 'Quoted' ? 'Có mục mới chờ bạn duyệt' : ownerNames[j['status']]!, style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 21)), Text('${v['make']} ${v['model']}, ${j['branch']['name']}', style: _soft), if (['Received', 'Quoted', 'Working', 'Checking'].contains(j['status'])) Text('Hẹn giao ${when(j['promisedAt'])}')])),
            ]),
            const SizedBox(height: 14),
            if (wait.isNotEmpty)
              Box(
                border: amber,
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  const Heading('Báo giá chờ bạn duyệt'),
                  for (final l in wait)
                    CheckboxListTile(
                      contentPadding: EdgeInsets.zero,
                      controlAffinity: ListTileControlAffinity.leading,
                      value: !no.contains(l['id']),
                      onChanged: (x) => setState(() => x == true ? no.remove(l['id']) : no.add(l['id'] as int)),
                      title: Row(children: [Expanded(child: Text('${l['name']}', style: const TextStyle(fontWeight: FontWeight.w600))), Text(dong(l['total']))]),
                      subtitle: Text([if (l['extra'] == true) 'phát hiện thêm trong lúc sửa', if (l['price'] > 0) 'tiền công ${dong(l['labor'])}', for (final p in l['parts']) '${q(p['qty'])} ${p['unit']} ${low(p['name'])} ${dong(p['amount'])}', if (l['warrantyMonths'] > 0) 'bảo hành ${l['warrantyMonths']} tháng'].join(', ')),
                    ),
                  Line('Bạn đồng ý', dong(yes.fold<num>(0, (a, l) => a + (l['total'] as num))), bold: true, note: 'Đã gồm thuế. Mục bỏ chọn được ghi là không làm.'),
                  const SizedBox(height: 10),
                  BusyButton(yes.isEmpty ? 'Không làm mục nào' : 'Đồng ý ${yes.length} mục', () => send('decide', {'yes': [for (final l in yes) l['id']], 'no': no.toList()}, 'Đã gửi cho gara.')),
                ]),
              ),
            if (j['status'] == 'Ready' && s['due'] > 0)
              Box(
                child: Column(children: [
                  Line('Còn phải trả', dong(s['due']), bold: true),
                  if (qr != null) ...[
                    const SizedBox(height: 8),
                    QrImageView(data: '${qr['qr']}', size: 210),
                    Text('Quét bằng app ngân hàng. Nội dung ${qr['content']}', textAlign: TextAlign.center),
                  ],
                  const Text('Gara xác nhận khi tiền về, hoặc bạn trả tại quầy.', textAlign: TextAlign.center, style: _soft),
                ]),
              ),
            for (final l in going)
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [Expanded(child: Text('${l['name']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 17))), Text(l['payer'] == 'Warranty' ? 'Bảo hành' : l['payer'] == 'Insurer' ? 'Bảo hiểm trả' : dong(l['total']))]),
                  if ((l['steps'] as List).isNotEmpty) Padding(padding: const EdgeInsets.symmetric(vertical: 10), child: Track(l['steps'])),
                  for (final x in l['steps']) Padding(padding: const EdgeInsets.symmetric(vertical: 3), child: Row(children: [Expanded(child: Text('${x['name']}')), Text(x['status'] == 'Done' && x['doneAt'] != null ? 'xong ${when(x['doneAt'])}' : x['status'] == 'Waiting' ? 'khoảng ${mins(x['minutes'])}' : low(stepNames[x['status']]), style: _soft)])),
                ]),
              ),
            if (going.isNotEmpty) Box(child: Column(children: [Line('Bạn trả', dong(s['customer']), bold: true), if (s['paid'] != 0) Line('Đã trả', dong(s['paid']))])),
            if ((data['files'] as List).isNotEmpty) ...[const Heading('Ảnh từ xưởng'), Wrap(spacing: 8, runSpacing: 8, children: [for (final f in data['files']) Shot(f, job: widget.id)])],
            if (j['status'] == 'Delivered')
              j['feedback'] != null
                  ? Box(child: Text('Bạn đã chấm ${j['feedback']['score']}/5. ${j['feedback']['comment']}${j['feedback']['reply'] == '' ? '' : '\nGara trả lời: ${j['feedback']['reply']}'}'))
                  : Box(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                        const Heading('Lần sửa này thế nào?'),
                        Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [for (var i = 1; i <= 5; i++) IconButton(tooltip: '$i sao', iconSize: 38, onPressed: () => setState(() => score = i), icon: Icon(i <= score ? Icons.star : Icons.star_border, color: amber))]),
                        TextField(controller: comment, minLines: 2, maxLines: 4, decoration: const InputDecoration(labelText: 'Nhận xét')),
                        const SizedBox(height: 10),
                        BusyButton('Gửi đánh giá', score == 0 ? null : () => send('feedback', {'score': score, 'comment': comment.text.trim()}, 'Cảm ơn bạn.')),
                      ]),
                    ),
            Padding(padding: const EdgeInsets.all(6), child: Text('Cần hỏi thêm, gọi ${j['branch']['name']}: ${j['branch']['phone']}', style: _soft)),
          ]);
        },
      ),
    );
  }
}

class OwnerCarsPage extends StatelessWidget {
  const OwnerCarsPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/owner/me',
        builder: (context, m, _) => Rows(empty: 'Chưa có xe nào', children: [
          for (final v in m['vehicles'])
            Box(
              onTap: () => go(context, OwnerCarPage(v['id'] as int, '${v['make']} ${v['model']}')),
              child: CarHead('${v['plate']}', v['kind'], '${v['make']} ${v['model']}', [if (v['nextDate'] != null) 'bảo dưỡng tới ${date(v['nextDate'])}', if (v['inspectionDue'] != null) 'đăng kiểm đến ${date(v['inspectionDue'])}'].join('\n'), trailing: const Icon(Icons.chevron_right)),
            ),
        ]),
      );
}

class OwnerCarPage extends StatelessWidget {
  const OwnerCarPage(this.id, this.title, {super.key});
  final int id;
  final String title;
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(title)),
        body: Loader(
          path: '/owner/vehicles/$id',
          builder: (context, v, _) => Rows(children: [
            Align(alignment: Alignment.centerLeft, child: Plate('${v['plate']}', v['kind'], size: 26)),
            const SizedBox(height: 12),
            Box(child: Column(children: [Line('Số km lần cuối', money(v['km'])), if (v['nextDate'] != null) Line('Bảo dưỡng tới', date(v['nextDate']), note: v['nextKm'] == null ? '' : 'hoặc khi đạt ${money(v['nextKm'])} km'), if (v['inspectionDue'] != null) Line('Hạn đăng kiểm', date(v['inspectionDue']))])),
            if ((v['warranties'] as List).isNotEmpty) ...[const Heading('Còn bảo hành'), Box(child: Column(children: [for (final w in v['warranties']) Line('${w['name']}', 'đến ${date(w['until'])}')]))],
            const Heading('Các lần sửa'),
            for (final j in v['jobs'])
              Box(
                onTap: () => go(context, OwnerJobPage(j['id'] as int)),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [Expanded(child: Text('${date(j['receivedAt'])}, ${money(j['km'])} km', style: const TextStyle(fontWeight: FontWeight.w600))), Text(dong(j['total']))]),
                  Text([for (final l in j['lines']) l['name']].join(', '), style: _soft),
                ]),
              ),
          ]),
        ),
      );
}

/// Chủ xe tự đặt lịch theo khung giờ còn chỗ.
class OwnerBookPage extends StatefulWidget {
  const OwnerBookPage({super.key});
  @override
  State<OwnerBookPage> createState() => _OwnerBookPageState();
}

class _OwnerBookPageState extends State<OwnerBookPage> {
  int? carId;
  String? code, slot;
  DateTime day = DateTime.now();
  final want = TextEditingController();
  int turn = 0;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Loader(
      path: '/public/branches',
      builder: (context, data, _) {
        final cars = (api.me?['vehicles'] ?? []) as List;
        if (cars.isEmpty) return const Rows(empty: 'Chưa có xe nào trong tài khoản', children: []);
        final car = cars.firstWhere((v) => v['id'] == carId, orElse: () => cars.first);
        final places = (data as List).where((b) => car['kind'] == 'Car' ? b['cars'] == true : b['motos'] == true).toList();
        if (places.isEmpty) return const Rows(empty: 'Chưa có chi nhánh nào nhận loại xe này', children: []);
        final b = places.firstWhere((x) => x['code'] == code, orElse: () => places.first);
        return Rows(children: [
          const Heading('Xe nào'),
          for (final v in cars) Box(color: v['id'] == car['id'] ? pale : null, onTap: () => setState(() {
            carId = v['id'];
            slot = null;
          }), child: CarHead('${v['plate']}', v['kind'], '${v['make']} ${v['model']}', '')),
          const Heading('Chi nhánh'),
          for (final x in places) Box(color: x['code'] == b['code'] ? pale : null, onTap: () => setState(() {
            code = x['code'];
            slot = null;
          }), child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${x['name']}', style: const TextStyle(fontWeight: FontWeight.w600)), Text('${x['address']}, ${x['city']}', style: _soft)])),
          Heading('Giờ đến ngày ${dm(day)}', trailing: TextButton(
              onPressed: () async {
                final d = await showDatePicker(context: context, initialDate: day, firstDate: DateTime.now(), lastDate: DateTime.now().add(const Duration(days: 60)));
                if (d != null) {
                  setState(() {
                    day = d;
                    slot = null;
                  });
                }
              },
              child: const Text('Đổi ngày'))),
          SizedBox(
            height: 190,
            child: Loader(
              key: ValueKey(turn),
              path: '/public/branches/${b['code']}/slots?date=${isoDate(day)}',
              builder: (context, slots, _) => SingleChildScrollView(
                physics: const AlwaysScrollableScrollPhysics(),
                child: (slots as List).isEmpty
                    ? const Text('Hết giờ nhận xe trong ngày này. Chọn ngày khác.', style: _soft)
                    : Wrap(spacing: 8, runSpacing: 8, children: [for (final s in slots) ChoiceChip(label: Text(hm(s['at'])), selected: slot == s['at'], onSelected: s['left'] > 0 ? (_) => setState(() => slot = s['at']) : null)]),
              ),
            ),
          ),
          TextField(controller: want, minLines: 2, maxLines: 4, decoration: const InputDecoration(labelText: 'Xe cần làm gì')),
          const SizedBox(height: 14),
          BusyButton(
              'Đặt lịch',
              slot == null
                  ? null
                  : () async {
                      final ok = await attempt(context, () => api.post('/owner/appointments', {'branchId': b['id'], 'vehicleId': car['id'], 'at': slot, 'want': want.text.trim()}), 'Đã giữ chỗ ${hm(slot)} ngày ${dm(slot)}.');
                      if (ok && mounted) {
                        setState(() {
                          slot = null;
                          turn++;
                          want.clear();
                        });
                      }
                    }),
        ]);
      },
    );
  }
}
