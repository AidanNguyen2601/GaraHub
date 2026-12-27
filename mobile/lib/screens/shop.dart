import 'package:flutter/material.dart';

import '../api.dart';
import '../ui.dart';

const _soft = TextStyle(color: slate);
const _lead = ['Manager', 'Foreman'], _desk = ['Manager', 'Foreman', 'Advisor'];
List<dynamic> stepsOf(dynamic j) => [for (final l in j['lines']) ...l['steps']];
String names(dynamic step) => (step['workers'] as List).map((w) => w['name']).join(', ');

/// Bảng xưởng: mỗi xe một thẻ với đường công đoạn.
class BoardPage extends StatefulWidget {
  const BoardPage({super.key});
  @override
  State<BoardPage> createState() => _BoardPageState();
}

class _BoardPageState extends State<BoardPage> {
  bool late = false;
  @override
  Widget build(BuildContext context) => Loader(
        path: '/board',
        every: const Duration(seconds: 20),
        builder: (context, b, reload) {
          final all = b['jobs'] as List, hot = all.where((j) => j['risk'] != 'Ok').toList();
          return Rows(empty: 'Không có xe nào trong xưởng', children: [
            if (all.isNotEmpty)
              Padding(
                padding: const EdgeInsets.only(bottom: 10),
                child: SegmentedButton<bool>(showSelectedIcon: false, segments: [ButtonSegment(value: false, label: Text('Trong xưởng (${all.length})')), ButtonSegment(value: true, label: Text('Trễ, dễ trễ (${hot.length})'))], selected: {late}, onSelectionChanged: (v) => setState(() => late = v.first)),
              ),
            for (final j in late ? hot : all) CarCard(j, reload: reload),
          ]);
        },
      );
}

class CarCard extends StatelessWidget {
  const CarCard(this.j, {super.key, required this.reload, this.footer});
  final dynamic j;
  final Future<void> Function() reload;
  final Widget? footer;
  @override
  Widget build(BuildContext context) {
    final steps = stepsOf(j), run = steps.where((s) => s['status'] == 'Working').toList(), stop = steps.where((s) => s['status'] == 'Paused').toList(), free = steps.where((s) => s['status'] == 'Waiting' && (s['workers'] as List).isEmpty).length;
    final late = j['risk'] == 'Late';
    return Box(
      border: late ? red : j['risk'] == 'Risk' ? amber : null,
      onTap: () async {
        await go(context, JobPage(j['id'] as int));
        await reload();
      },
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        CarHead('${j['plate']}', j['kind'], '${j['vehicle']}', '${j['customer']}',
            trailing: Column(crossAxisAlignment: CrossAxisAlignment.end, children: [Text(when(j['promisedAt']), style: TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 18, color: late ? red : ink)), Text(late ? 'trễ hẹn' : j['risk'] == 'Risk' ? 'dễ trễ' : 'hẹn giao', style: const TextStyle(color: slate, fontSize: 13))])),
        const SizedBox(height: 10),
        if (steps.isNotEmpty) Track(steps),
        const SizedBox(height: 6),
        if (j['status'] != 'Working') Text(jobNames[j['status']]!, style: const TextStyle(fontWeight: FontWeight.w600)),
        for (final s in run) Text('${s['name']}, ${names(s)}'),
        if (run.isEmpty && stop.isNotEmpty) Text('${stop.first['name']}, ${low(pauseNames[stop.first['reason']] ?? '')}'),
        if (free + j['pending'] + j['missingParts'] + j['asks'] > 0) Text([if (free > 0) '$free công đoạn chưa phân thợ', if (j['pending'] > 0) '${j['pending']} mục chờ duyệt', if (j['missingParts'] > 0) '${j['missingParts']} phụ tùng chưa xuất', if (j['asks'] > 0) '${j['asks']} yêu cầu của thợ'].join(', '), style: _soft),
        if (footer != null) footer!,
      ]),
    );
  }
}

/// Lệnh sửa chữa: hạng mục, công đoạn, tiền, ảnh; việc làm được tùy vai trò.
class JobPage extends StatelessWidget {
  const JobPage(this.id, {super.key});
  final int id;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('Lệnh sửa chữa')),
      body: Loader(
        path: '/jobs/$id',
        every: const Duration(seconds: 25),
        builder: (context, j, reload) {
          final desk = api.may(['jobs.edit'], legacy: _desk), lead = api.may(['shop.check'], legacy: _lead), live = !['Delivered', 'Cancelled'].contains(j['status']), s = j['sums'], v = j['vehicle'], c = j['customer'];
          final wait = (j['lines'] as List).where((l) => l['state'] == 'Proposed').toList(), unsent = wait.where((l) => l['stateAt'] == null).toList();
          Future<void> act(String path, String ok, [Object? body]) async {
            if (await attempt(context, () => api.post(path, body), ok)) await reload();
          }

          Future<void> open(Widget page) async {
            await go(context, page);
            await reload();
          }

          return Rows(children: [
            Row(children: [
              Plate('${v['plate']}', v['kind'], size: 26),
              const SizedBox(width: 14),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${v['make']} ${v['model']}', style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 21)), Text('${j['code']}', style: _soft), const SizedBox(height: 4), Tag(jobNames[j['status']]!, '${j['status']}')])),
            ]),
            const SizedBox(height: 10),
            Text('${c['name']}${c['phone'] == '' ? '' : ', ${c['phone']}'}. Hẹn giao ${when(j['promisedAt'])}${j['risk'] == 'Late' ? ', đã trễ' : j['risk'] == 'Risk' ? ', dễ trễ' : ''}', style: TextStyle(color: j['risk'] == 'Late' ? red : ink)),
            if (j['symptoms'] != '') Text('Khách nói: ${j['symptoms']}', style: _soft),
            const SizedBox(height: 12),
            if (desk && live && unsent.isNotEmpty) ...[BusyButton('Gửi báo giá cho khách', () => act('/jobs/$id/quote', 'Khách xem được báo giá trong app và đường dẫn riêng.')), const SizedBox(height: 10)],
            if (desk && live && wait.isNotEmpty) ...[BusyButton('Ghi khách trả lời', () => open(DecidePage(j)), quiet: true), const SizedBox(height: 10)],
            for (final l in j['lines'])
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(crossAxisAlignment: CrossAxisAlignment.start, children: [Expanded(child: Text('${l['name']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 17))), if (s != null) Text(dong(l['total']), style: const TextStyle(fontWeight: FontWeight.w600))]),
                  const SizedBox(height: 6),
                  Wrap(spacing: 6, runSpacing: 6, children: [Tag(l['state'] == 'Proposed' && l['stateAt'] == null ? 'Chưa gửi khách' : lineNames[l['state']]!, '${l['state']}'), if (l['payer'] != 'Customer') Tag(payerNames[l['payer']]!, 'Working'), if (l['extra'] == true) const Tag('Phát sinh', 'Open')]),
                  for (final p in l['parts']) Padding(padding: const EdgeInsets.only(top: 6), child: Text('${q(p['qty'])} ${p['unit']} ${low(p['name'])}${l['state'] == 'Approved' && p['issued'] < p['qty'] ? ', chưa xuất kho' : ''}', style: _soft)),
                  if ((l['steps'] as List).isNotEmpty) Padding(padding: const EdgeInsets.symmetric(vertical: 10), child: Track(l['steps'])),
                  for (final x in l['steps'])
                    InkWell(
                      onTap: () => open(StepPage(id, x['id'] as int)),
                      child: Padding(
                        padding: const EdgeInsets.symmetric(vertical: 8),
                        child: Row(children: [
                          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${x['name']}'), Text(names(x).isEmpty ? 'chưa phân thợ' : names(x), style: _soft)])),
                          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [Tag(stepNames[x['status']]!, '${x['status']}'), const SizedBox(height: 3), Text('${x['real']}/${x['minutes']} phút', style: TextStyle(color: x['real'] > x['minutes'] ? red : slate))]),
                        ]),
                      ),
                    ),
                ]),
              ),
            if (desk && live) BusyButton('Thêm hạng mục', () => open(AddLinePage(id, '${v['kind']}')), quiet: true),
            const Heading('Ảnh xe'),
            Attachments('job:$id', canAdd: live, label: 'Chụp xe'),
            if (s != null) ...[
              const Heading('Tiền'),
              Box(child: Column(children: [Line('Tiền công', dong(s['labor'])), Line('Phụ tùng', dong(s['parts'])), if (s['insurer'] > 0) Line('Bảo hiểm trả', dong(s['insurer'])), if (s['paid'] != 0) Line('Khách đã trả', dong(s['paid'])), Line('Còn phải thu', dong(s['due']), bold: true), if (s['proposed'] > 0) Line('Đang chờ duyệt', dong(s['proposed']))])),
            ],
            if (lead && j['status'] == 'Checking') BusyButton('Kiểm tra cuối', () => open(FinalCheckPage(j))),
          ]);
        },
      ),
    );
  }
}

/// Một công đoạn: phân thợ, kiểm tra, giờ công, ảnh.
class StepPage extends StatelessWidget {
  const StepPage(this.jobId, this.stepId, {super.key});
  final int jobId, stepId;
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('Công đoạn')),
      body: Loader(
        path: '/jobs/$jobId',
        builder: (context, j, reload) {
          final x = stepsOf(j).firstWhere((s) => s['id'] == stepId, orElse: () => null);
          if (x == null) return const Rows(empty: 'Công đoạn không còn trong lệnh', children: []);
          final lead = api.may(['shop.check'], legacy: _lead), assign = api.may(['shop.assign'], legacy: _lead), live = ['Working', 'Checking'].contains(j['status']);
          Future<void> act(String path, String ok, Object body) async {
            if (await attempt(context, () => api.post(path, body), ok)) await reload();
          }

          return Rows(children: [
            Text('${x['name']}', style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 24)),
            const SizedBox(height: 8),
            Wrap(spacing: 6, children: [Tag(stepNames[x['status']]!, '${x['status']}'), if (x['reason'] != null) Tag(pauseNames[x['reason']]!, 'Paused'), if (x['redo'] > 0) Tag('Làm lại lần ${x['redo']}', 'Late')]),
            if (x['redoNote'] != '') Padding(padding: const EdgeInsets.only(top: 8), child: Text('Cần làm lại: ${x['redoNote']}', style: const TextStyle(color: red))),
            const SizedBox(height: 12),
            Box(child: Column(children: [Line('Xe', '${j['vehicle']['plate']}'), Line('Tổ', tradeNames[x['trade']]!), Line('Định mức', mins(x['minutes'])), Line('Đã làm', mins(x['real']), color: x['real'] > x['minutes'] ? red : null), if (x['bay'] != null) Line('Khoang', '${x['bay']}'), for (final w in x['workers']) Line('Thợ', '${w['name']}${w['share'] == 100 ? '' : ', ${q(w['share'])}%'}'), if (x['note'] != '') Line('Ghi chú của thợ', '${x['note']}')])),
            if (lead && x['status'] == 'Check') ...[
              Row(children: [
                Expanded(
                    child: BusyButton('Làm lại', () async {
                  final note = await ask(context, 'Trả lại thợ', 'Chỗ cần làm lại', 'Trả lại');
                  if (note != null && note.isNotEmpty && context.mounted) await act('/steps/$stepId/check', 'Đã trả lại thợ.', {'pass': false, 'note': note});
                }, quiet: true)),
                const SizedBox(width: 10),
                Expanded(child: BusyButton('Đạt', () => act('/steps/$stepId/check', 'Đã đạt.', {'pass': true}))),
              ]),
              const SizedBox(height: 10),
            ],
            if (assign && live && x['status'] != 'Done')
              BusyButton((x['workers'] as List).isEmpty ? 'Phân thợ' : 'Đổi thợ', () async {
                if (await go(context, AssignPage(x)) == true) await reload();
              }, quiet: true),
            if ((x['logs'] as List).isNotEmpty) const Heading('Giờ công'),
            for (final l in x['logs']) Line('${l['name']}', l['endedAt'] == null ? 'đang chạy' : mins(l['minutes']), note: '${when(l['startedAt'])}${l['endedAt'] == null ? '' : ' đến ${when(l['endedAt'])}'}${l['rework'] == true ? ', làm lại' : ''}${l['auto'] == true ? ', tự dừng vì quên tắt' : ''}'),
            const Heading('Ảnh công đoạn'),
            Attachments('step:$stepId', canAdd: live),
          ]);
        },
      ),
    );
  }
}

/// Chọn thợ cho một công đoạn; nhiều thợ thì chia công đều nhau.
class AssignPage extends StatefulWidget {
  const AssignPage(this.step, {super.key});
  final dynamic step;
  @override
  State<AssignPage> createState() => _AssignPageState();
}

class _AssignPageState extends State<AssignPage> {
  late final picked = <int>{for (final w in widget.step['workers']) w['userId'] as int};

  Future<void> save() async {
    final n = picked.length, share = n == 0 ? 0 : 100 ~/ n, old = widget.step['workers'] as List;
    // Giữ nguyên tỷ lệ đã chia nếu không đổi người.
    final same = old.length == n && old.every((w) => picked.contains(w['userId']));
    final workers = same ? [for (final w in old) {'userId': w['userId'], 'share': w['share']}] : [for (final (i, u) in picked.indexed) {'userId': u, 'share': i == 0 ? 100 - share * (n - 1) : share}];
    final ok = await attempt(context, () => ApiScope.read(context).post('/steps/${widget.step['id']}/assign', {'workers': workers, 'bayId': widget.step['bayId'], 'plannedAt': widget.step['plannedAt']}), 'Đã phân việc.');
    if (ok && mounted) Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text('${widget.step['name']}')),
        body: Loader(
          path: '/crew',
          builder: (context, data, _) {
            final trade = widget.step['trade'];
            final list = [...data as List]..sort((a, b) {
                final x = (b['trades'] as List).contains(trade) ? 1 : 0, y = (a['trades'] as List).contains(trade) ? 1 : 0;
                return x != y ? x - y : (a['queueMinutes'] as num).compareTo(b['queueMinutes'] as num);
              });
            return Rows(empty: 'Chi nhánh chưa có thợ', children: [
              Text('Tổ ${low(tradeNames[trade])}, định mức ${mins(widget.step['minutes'])}. Chọn hai thợ trở lên thì chia công đều.', style: _soft),
              const SizedBox(height: 10),
              for (final c in list)
                Box(
                  padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                  child: CheckboxListTile(
                    contentPadding: const EdgeInsets.symmetric(horizontal: 6),
                    value: picked.contains(c['id']),
                    onChanged: (v) => setState(() => v == true ? picked.add(c['id'] as int) : picked.remove(c['id'])),
                    title: Text('${c['fullName']}', style: const TextStyle(fontWeight: FontWeight.w600)),
                    subtitle: Text('${c['now'] != null ? 'Đang làm ${low(c['now']['name'])}' : c['inAt'] != null ? 'Đang rảnh' : 'Chưa vào ca'}, còn ${mins(c['queueMinutes'])} việc${(c['trades'] as List).contains(trade) ? '' : ', khác tổ'}'),
                  ),
                ),
              BusyButton('Lưu phân việc', save),
            ]);
          },
        ),
      );
}

/// Công đoạn chưa có người làm.
class FreePage extends StatelessWidget {
  const FreePage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/board',
        every: const Duration(seconds: 20),
        builder: (context, b, reload) => Rows(empty: 'Mọi công đoạn đã có người làm', children: [
          for (final j in b['jobs'])
            if (j['status'] == 'Working')
              for (final x in stepsOf(j))
                if (x['status'] != 'Done' && (x['workers'] as List).isEmpty)
                  Box(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      CarHead('${j['plate']}', j['kind'], '${x['name']}', 'Tổ ${low(tradeNames[x['trade']])}, ${mins(x['minutes'])}, hẹn giao ${when(j['promisedAt'])}'),
                      const SizedBox(height: 10),
                      BusyButton('Phân thợ', () async {
                        if (await go(context, AssignPage(x)) == true) await reload();
                      }, quiet: true),
                    ]),
                  ),
        ]),
      );
}

/// Xe chờ kiểm tra cuối và công đoạn chờ xác nhận.
class CheckPage extends StatelessWidget {
  const CheckPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/board',
        every: const Duration(seconds: 20),
        builder: (context, b, reload) {
          final end = (b['jobs'] as List).where((j) => j['status'] == 'Checking').toList();
          final mid = [for (final j in b['jobs']) for (final x in stepsOf(j)) if (x['status'] == 'Check') (j, x)];
          Future<void> open(Widget page) async {
            await go(context, page);
            await reload();
          }

          return Rows(empty: 'Chưa có xe hay công đoạn nào chờ kiểm tra', children: [
            if (end.isNotEmpty) const Heading('Kiểm tra cuối trước khi giao'),
            for (final j in end) CarCard(j, reload: reload, footer: Padding(padding: const EdgeInsets.only(top: 10), child: SizedBox(width: double.infinity, child: BusyButton('Kiểm tra', () => open(FinalCheckPage(j)))))),
            if (mid.isNotEmpty) const Heading('Công đoạn chờ xác nhận'),
            for (final (j, x) in mid) Box(onTap: () => open(StepPage(j['id'] as int, x['id'] as int)), child: CarHead('${j['plate']}', j['kind'], '${x['name']}', '${names(x)}, làm ${mins(x['real'])} trên ${mins(x['minutes'])}', trailing: const Icon(Icons.chevron_right))),
          ]);
        },
      );
}

class FinalCheckPage extends StatefulWidget {
  const FinalCheckPage(this.job, {super.key});
  final dynamic job;
  @override
  State<FinalCheckPage> createState() => _FinalCheckPageState();
}

class _FinalCheckPageState extends State<FinalCheckPage> {
  final redo = <int>{};
  final note = TextEditingController();

  Future<void> send(bool pass) async {
    if (!pass && (redo.isEmpty || note.text.trim().isEmpty)) return toast(context, 'Chọn công đoạn và ghi chỗ cần làm lại.');
    if (await attempt(context, () => ApiScope.read(context).post('/jobs/${widget.job['id']}/check', {'pass': pass, 'note': note.text.trim(), 'steps': redo.toList()}), pass ? 'Xe đạt, chuyển sang chờ giao.' : 'Đã trả về xưởng.') && mounted) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Kiểm tra cuối')),
        body: Rows(children: [
          const Text('Chạy thử xe, so với phiếu tiếp nhận. Có chỗ chưa ổn thì đánh dấu công đoạn cần làm lại.'),
          const SizedBox(height: 10),
          for (final x in stepsOf(widget.job)) CheckboxListTile(contentPadding: EdgeInsets.zero, value: redo.contains(x['id']), onChanged: (v) => setState(() => v == true ? redo.add(x['id'] as int) : redo.remove(x['id'])), title: Text('${x['name']}'), subtitle: Text(names(x))),
          if (redo.isNotEmpty) Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: TextField(controller: note, minLines: 2, maxLines: 4, decoration: const InputDecoration(labelText: 'Chỗ cần làm lại'))),
          const SizedBox(height: 12),
          redo.isEmpty ? BusyButton('Đạt, chờ giao', () => send(true)) : BusyButton('Trả về xưởng', () => send(false)),
        ]),
      );
}

/// Thợ xin phụ tùng, báo hư hỏng.
class AsksPage extends StatelessWidget {
  const AsksPage({super.key});
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Loader(
      path: '/asks?open=true',
      every: const Duration(seconds: 20),
      builder: (context, data, reload) => Rows(empty: 'Không có yêu cầu nào chờ trả lời', children: [
        for (final a in data)
          Box(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              CarHead('${a['plate']}', a['vehicleKind'], a['kind'] == 'Part' ? 'Xin ${q(a['qty'])} ${a['unit'] ?? ''} ${low(a['item'] ?? a['text'])}' : '${a['text']}', '${a['user']}, ${when(a['at'])}, ${low(a['step'])}'),
              if (a['photos'] > 0) Padding(padding: const EdgeInsets.only(top: 10), child: Attachments('ask:${a['id']}', canAdd: false)),
              const SizedBox(height: 10),
              Row(children: [
                Expanded(
                    child: BusyButton('Từ chối', () async {
                  final why = await ask(context, 'Từ chối yêu cầu', 'Lý do, thợ sẽ đọc được', 'Từ chối');
                  if (why == null || why.isEmpty || !context.mounted) return;
                  if (await attempt(context, () => api.post('/asks/${a['id']}', {'accept': false, 'reply': why}), 'Đã từ chối.')) await reload();
                }, quiet: true)),
                const SizedBox(width: 10),
                Expanded(
                    child: BusyButton('Đã xử lý', () async {
                  if (await attempt(context, () => api.post('/asks/${a['id']}', {'accept': true}), 'Đã ghi nhận.')) await reload();
                })),
              ]),
              if (api.may(['jobs.edit'], legacy: _desk)) TextButton(onPressed: () => go(context, JobPage(a['jobId'] as int)), child: const Text('Mở lệnh để báo giá thêm')),
            ]),
          ),
      ]),
    );
  }
}

/// Thợ đang làm gì, còn bao nhiêu việc.
class CrewPage extends StatelessWidget {
  const CrewPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/crew',
        every: const Duration(seconds: 20),
        builder: (context, data, _) => Rows(empty: 'Chi nhánh chưa có thợ', children: [
          for (final c in data)
            Box(
              onTap: c['now'] == null ? null : () => go(context, JobPage(c['now']['jobId'] as int)),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [Expanded(child: Text('${c['fullName']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 17))), Tag(c['now'] != null ? 'Đang làm' : c['inAt'] != null ? 'Đang rảnh' : 'Chưa vào ca', c['now'] != null ? 'Working' : c['inAt'] != null ? 'Done' : '')]),
                Text((c['trades'] as List).map((x) => tradeNames[x]).join(', '), style: _soft),
                if (c['now'] != null) Padding(padding: const EdgeInsets.only(top: 8), child: CarHead('${c['now']['plate']}', c['now']['kind'], '${c['now']['name']}', 'từ ${when(c['now']['startedAt'])}')),
                const SizedBox(height: 6),
                Text('Hôm nay bấm ${mins(c['today'])}, còn ${c['queue']} việc (${mins(c['queueMinutes'])})', style: _soft),
              ]),
            ),
        ]),
      );
}

/// Phụ tùng khách đã duyệt, chờ kho xuất.
class IssuePage extends StatelessWidget {
  const IssuePage({super.key});
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Loader(
      path: '/to-issue',
      every: const Duration(seconds: 20),
      builder: (context, data, reload) {
        final jobs = <int, List<dynamic>>{};
        for (final r in data) {
          (jobs[r['jobId'] as int] ??= []).add(r);
        }
        return Rows(empty: 'Không có phụ tùng nào chờ xuất', children: [
          for (final rows in jobs.values)
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                CarHead('${rows.first['plate']}', rows.first['kind'], '${rows.first['code']}', 'hẹn giao ${when(rows.first['promisedAt'])}'),
                const SizedBox(height: 6),
                for (final r in rows) Line('${r['item']}', '${q(r['need'])} ${r['unit']}', note: 'tồn ${q(r['stock'])}', color: r['stock'] < r['need'] ? red : null),
                const SizedBox(height: 8),
                BusyButton(
                    'Xuất kho',
                    rows.every((r) => r['stock'] < r['need'])
                        ? null
                        : () async {
                            if (await attempt(context, () async {
                              final whs = await api.get('/warehouses');
                              await api.post('/jobs/${rows.first['jobId']}/issue', {'warehouseId': whs[0]['id'], 'lines': [for (final r in rows) if (r['stock'] >= r['need']) {'itemId': r['id'], 'qty': r['need']}]});
                            }, 'Đã xuất kho.')) {
                              await reload();
                            }
                          }),
              ]),
            ),
        ]);
      },
    );
  }
}

/// Ghi câu trả lời của khách cho từng hạng mục.
class DecidePage extends StatefulWidget {
  const DecidePage(this.job, {super.key});
  final dynamic job;
  @override
  State<DecidePage> createState() => _DecidePageState();
}

class _DecidePageState extends State<DecidePage> {
  late final wait = (widget.job['lines'] as List).where((l) => l['state'] == 'Proposed').toList();
  late final yes = <int>{for (final l in wait) l['id'] as int};
  final by = TextEditingController();

  Future<void> save() async {
    final body = {'yes': yes.toList(), 'no': [for (final l in wait) if (!yes.contains(l['id'])) l['id']], 'by': by.text.trim()};
    if (await attempt(context, () => ApiScope.read(context).post('/jobs/${widget.job['id']}/decide', body), 'Đã ghi nhận.') && mounted) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Khách trả lời báo giá')),
        body: Rows(children: [
          const Text('Đánh dấu hạng mục khách đồng ý. Mục bỏ trống được ghi là từ chối.'),
          for (final l in wait) CheckboxListTile(contentPadding: EdgeInsets.zero, value: yes.contains(l['id']), onChanged: (v) => setState(() => v == true ? yes.add(l['id'] as int) : yes.remove(l['id'])), title: Text('${l['name']}'), subtitle: Text(dong(l['total']))),
          Line('Khách đồng ý', dong([for (final l in wait) if (yes.contains(l['id'])) l['total'] as num].fold<num>(0, (a, b) => a + b)), bold: true),
          const SizedBox(height: 12),
          TextField(controller: by, decoration: const InputDecoration(labelText: 'Ai xác nhận', hintText: 'Chị Hà, qua điện thoại')),
          const SizedBox(height: 16),
          BusyButton('Ghi nhận', save),
        ]),
      );
}

/// Thêm một công việc từ bảng giá.
class AddLinePage extends StatelessWidget {
  const AddLinePage(this.jobId, this.kind, {super.key});
  final int jobId;
  final String kind;
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Thêm hạng mục')),
        body: OperationList(kind, onPick: (o) async {
          if (await attempt(context, () => ApiScope.read(context).post('/jobs/$jobId/lines', {'operationId': o['id']}), 'Đã thêm. Gửi báo giá để khách duyệt.') && context.mounted) Navigator.pop(context);
        }),
      );
}

num fullPrice(dynamic o) => (o['price'] as num) + [for (final p in o['parts']) (p['qty'] as num) * (p['price'] as num)].fold<num>(0, (a, b) => a + b);

class OperationList extends StatefulWidget {
  const OperationList(this.kind, {super.key, required this.onPick, this.picked = const {}});
  final String kind;
  final Set<int> picked;
  final void Function(Json) onPick;
  @override
  State<OperationList> createState() => _OperationListState();
}

class _OperationListState extends State<OperationList> {
  String find = '';
  @override
  Widget build(BuildContext context) => Column(children: [
        Padding(padding: const EdgeInsets.fromLTRB(14, 12, 14, 0), child: TextField(autocorrect: false, decoration: const InputDecoration(prefixIcon: Icon(Icons.search), hintText: 'Tìm công việc'), onChanged: (v) => setState(() => find = v))),
        Expanded(
          child: Loader(
            path: '/operations',
            builder: (context, data, _) => Rows(empty: 'Không có công việc nào khớp', children: [
              for (final o in data)
                if (o['isActive'] == true && (o['kind'] == null || o['kind'] == widget.kind) && fold('${o['name']}').contains(fold(find)))
                  Box(
                    color: widget.picked.contains(o['id']) ? pale : null,
                    onTap: () => widget.onPick(o as Json),
                    child: Row(children: [
                      Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${o['name']}', style: const TextStyle(fontWeight: FontWeight.w600)), Text('${tradeNames[o['trade']]}, ${mins(o['minutes'])}', style: _soft)])),
                      Text(dong(fullPrice(o)), style: const TextStyle(fontWeight: FontWeight.w600)),
                    ]),
                  ),
            ]),
          ),
        ),
      ]);
}
