import 'package:flutter/material.dart';

import '../api.dart';
import '../ui.dart';
import '../i18n.dart';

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
          return Rows(empty: tl('Không có xe nào trong xưởng'), children: [
            if (all.isNotEmpty)
              Padding(
                padding: const EdgeInsets.only(bottom: 10),
                child: SegmentedButton<bool>(showSelectedIcon: false, segments: [ButtonSegment(value: false, label: Text(tl('Trong xưởng ({0})', [all.length]))), ButtonSegment(value: true, label: Text(tl('Trễ, dễ trễ ({0})', [hot.length])))], selected: {late}, onSelectionChanged: (v) => setState(() => late = v.first)),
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
            trailing: Column(crossAxisAlignment: CrossAxisAlignment.end, children: [Text(when(j['promisedAt']), style: TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 18, color: late ? red : ink)), Text(late ? tl('trễ hẹn') : j['risk'] == 'Risk' ? tl('dễ trễ') : tl('hẹn giao'), style: const TextStyle(color: slate, fontSize: 13))])),
        const SizedBox(height: 10),
        if (steps.isNotEmpty) Track(steps),
        const SizedBox(height: 6),
        if (j['status'] != 'Working') Text(jobNames[j['status']]!, style: const TextStyle(fontWeight: FontWeight.w600)),
        for (final s in run) Text('${s['name']}, ${names(s)}'),
        if (run.isEmpty && stop.isNotEmpty) Text('${stop.first['name']}, ${low(pauseNames[stop.first['reason']] ?? '')}'),
        if (free + j['pending'] + j['missingParts'] + j['asks'] > 0) Text([if (free > 0) tl('{0} công đoạn chưa phân thợ', [free]), if (j['pending'] > 0) tl('{0} mục chờ duyệt', [j['pending']]), if (j['missingParts'] > 0) tl('{0} phụ tùng chưa xuất', [j['missingParts']]), if (j['asks'] > 0) tl('{0} yêu cầu của thợ', [j['asks']])].join(', '), style: _soft),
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
      appBar: AppBar(title: Text(tl('Lệnh sửa chữa'))),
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
            Text(tl('{0}{1}. Hẹn giao {2}{3}', [c['name'], c['phone'] == '' ? '' : ', ${c['phone']}', when(j['promisedAt']), j['risk'] == 'Late' ? tl(', đã trễ') : j['risk'] == 'Risk' ? tl(', dễ trễ') : '']), style: TextStyle(color: j['risk'] == 'Late' ? red : ink)),
            if (j['symptoms'] != '') Text(tl('Khách nói: {0}', [j['symptoms']]), style: _soft),
            const SizedBox(height: 12),
            if (desk && live && unsent.isNotEmpty) ...[BusyButton(tl('Gửi báo giá cho khách'), () => act('/jobs/$id/quote', tl('Khách xem được báo giá trong app và đường dẫn riêng.'))), const SizedBox(height: 10)],
            if (desk && live && wait.isNotEmpty) ...[BusyButton(tl('Ghi khách trả lời'), () => open(DecidePage(j)), quiet: true), const SizedBox(height: 10)],
            for (final l in j['lines'])
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(crossAxisAlignment: CrossAxisAlignment.start, children: [Expanded(child: Text('${l['name']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 17))), if (s != null) Text(dong(l['total']), style: const TextStyle(fontWeight: FontWeight.w600))]),
                  const SizedBox(height: 6),
                  Wrap(spacing: 6, runSpacing: 6, children: [Tag(l['state'] == 'Proposed' && l['stateAt'] == null ? tl('Chưa gửi khách') : lineNames[l['state']]!, '${l['state']}'), if (l['payer'] != 'Customer') Tag(payerNames[l['payer']]!, 'Working'), if (l['extra'] == true) Tag(tl('Phát sinh'), 'Open')]),
                  for (final p in l['parts']) Padding(padding: const EdgeInsets.only(top: 6), child: Text('${q(p['qty'])} ${p['unit']} ${low(p['name'])}${l['state'] == 'Approved' && p['issued'] < p['qty'] ? tl(', chưa xuất kho') : ''}', style: _soft)),
                  if ((l['steps'] as List).isNotEmpty) Padding(padding: const EdgeInsets.symmetric(vertical: 10), child: Track(l['steps'])),
                  for (final x in l['steps'])
                    InkWell(
                      onTap: () => open(StepPage(id, x['id'] as int)),
                      child: Padding(
                        padding: const EdgeInsets.symmetric(vertical: 8),
                        child: Row(children: [
                          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${x['name']}'), Text(names(x).isEmpty ? tl('chưa phân thợ') : names(x), style: _soft)])),
                          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [Tag(stepNames[x['status']]!, '${x['status']}'), const SizedBox(height: 3), Text(tl('{0}/{1} phút', [x['real'], x['minutes']]), style: TextStyle(color: x['real'] > x['minutes'] ? red : slate))]),
                        ]),
                      ),
                    ),
                ]),
              ),
            if (desk && live) BusyButton(tl('Thêm hạng mục'), () => open(AddLinePage(id, '${v['kind']}')), quiet: true),
            Heading(tl('Ảnh xe')),
            Attachments('job:$id', canAdd: live, label: tl('Chụp xe')),
            if (s != null) ...[
              Heading(tl('Tiền')),
              Box(child: Column(children: [Line(tl('Tiền công'), dong(s['labor'])), Line(tl('Phụ tùng'), dong(s['parts'])), if (s['insurer'] > 0) Line(tl('Bảo hiểm trả'), dong(s['insurer'])), if (s['paid'] != 0) Line(tl('Khách đã trả'), dong(s['paid'])), Line(tl('Còn phải thu'), dong(s['due']), bold: true), if (s['proposed'] > 0) Line(tl('Đang chờ duyệt'), dong(s['proposed']))])),
            ],
            if (lead && j['status'] == 'Checking') BusyButton(tl('Kiểm tra cuối'), () => open(FinalCheckPage(j))),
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
      appBar: AppBar(title: Text(tl('Công đoạn'))),
      body: Loader(
        path: '/jobs/$jobId',
        builder: (context, j, reload) {
          final x = stepsOf(j).firstWhere((s) => s['id'] == stepId, orElse: () => null);
          if (x == null) return Rows(empty: tl('Công đoạn không còn trong lệnh'), children: []);
          final lead = api.may(['shop.check'], legacy: _lead), assign = api.may(['shop.assign'], legacy: _lead), live = ['Working', 'Checking'].contains(j['status']);
          Future<void> act(String path, String ok, Object body) async {
            if (await attempt(context, () => api.post(path, body), ok)) await reload();
          }

          return Rows(children: [
            Text('${x['name']}', style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 24)),
            const SizedBox(height: 8),
            Wrap(spacing: 6, children: [Tag(stepNames[x['status']]!, '${x['status']}'), if (x['reason'] != null) Tag(pauseNames[x['reason']]!, 'Paused'), if (x['redo'] > 0) Tag(tl('Làm lại lần {0}', [x['redo']]), 'Late')]),
            if (x['redoNote'] != '') Padding(padding: const EdgeInsets.only(top: 8), child: Text(tl('Cần làm lại: {0}', [x['redoNote']]), style: const TextStyle(color: red))),
            const SizedBox(height: 12),
            Box(child: Column(children: [Line('Xe', '${j['vehicle']['plate']}'), Line(tl('Tổ'), tradeNames[x['trade']]!), Line(tl('Định mức'), mins(x['minutes'])), Line(tl('Đã làm'), mins(x['real']), color: x['real'] > x['minutes'] ? red : null), if (x['bay'] != null) Line('Khoang', '${x['bay']}'), for (final w in x['workers']) Line(tl('Thợ'), '${w['name']}${w['share'] == 100 ? '' : ', ${q(w['share'])}%'}'), if (x['note'] != '') Line(tl('Ghi chú của thợ'), '${x['note']}')])),
            if (lead && x['status'] == 'Check') ...[
              Row(children: [
                Expanded(
                    child: BusyButton(tl('Làm lại'), () async {
                  final note = await ask(context, tl('Trả lại thợ'), tl('Chỗ cần làm lại'), tl('Trả lại'));
                  if (note != null && note.isNotEmpty && context.mounted) await act('/steps/$stepId/check', tl('Đã trả lại thợ.'), {'pass': false, 'note': note});
                }, quiet: true)),
                const SizedBox(width: 10),
                Expanded(child: BusyButton(tl('Đạt'), () => act('/steps/$stepId/check', tl('Đã đạt.'), {'pass': true}))),
              ]),
              const SizedBox(height: 10),
            ],
            if (assign && live && x['status'] != 'Done')
              BusyButton((x['workers'] as List).isEmpty ? tl('Phân thợ') : tl('Đổi thợ'), () async {
                if (await go(context, AssignPage(x)) == true) await reload();
              }, quiet: true),
            if ((x['logs'] as List).isNotEmpty) Heading(tl('Giờ công')),
            for (final l in x['logs']) Line('${l['name']}', l['endedAt'] == null ? tl('đang chạy') : mins(l['minutes']), note: '${when(l['startedAt'])}${l['endedAt'] == null ? '' : tl(' đến {0}', [when(l['endedAt'])])}${l['rework'] == true ? tl(', làm lại') : ''}${l['auto'] == true ? tl(', tự dừng vì quên tắt') : ''}'),
            Heading(tl('Ảnh công đoạn')),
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
    final ok = await attempt(context, () => ApiScope.read(context).post('/steps/${widget.step['id']}/assign', {'workers': workers, 'bayId': widget.step['bayId'], 'plannedAt': widget.step['plannedAt']}), tl('Đã phân việc.'));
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
            return Rows(empty: tl('Chi nhánh chưa có thợ'), children: [
              Text(tl('Tổ {0}, định mức {1}. Chọn hai thợ trở lên thì chia công đều.', [low(tradeNames[trade]), mins(widget.step['minutes'])]), style: _soft),
              const SizedBox(height: 10),
              for (final c in list)
                Box(
                  padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                  child: CheckboxListTile(
                    contentPadding: const EdgeInsets.symmetric(horizontal: 6),
                    value: picked.contains(c['id']),
                    onChanged: (v) => setState(() => v == true ? picked.add(c['id'] as int) : picked.remove(c['id'])),
                    title: Text('${c['fullName']}', style: const TextStyle(fontWeight: FontWeight.w600)),
                    subtitle: Text(tl('{0}, còn {1} việc{2}', [c['now'] != null ? tl('Đang làm {0}', [low(c['now']['name'])]) : c['inAt'] != null ? tl('Đang rảnh') : tl('Chưa vào ca'), mins(c['queueMinutes']), (c['trades'] as List).contains(trade) ? '' : tl(', khác tổ')])),
                  ),
                ),
              BusyButton(tl('Lưu phân việc'), save),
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
        builder: (context, b, reload) => Rows(empty: tl('Mọi công đoạn đã có người làm'), children: [
          for (final j in b['jobs'])
            if (j['status'] == 'Working')
              for (final x in stepsOf(j))
                if (x['status'] != 'Done' && (x['workers'] as List).isEmpty)
                  Box(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      CarHead('${j['plate']}', j['kind'], '${x['name']}', tl('Tổ {0}, {1}, hẹn giao {2}', [low(tradeNames[x['trade']]), mins(x['minutes']), when(j['promisedAt'])])),
                      const SizedBox(height: 10),
                      BusyButton(tl('Phân thợ'), () async {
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

          return Rows(empty: tl('Chưa có xe hay công đoạn nào chờ kiểm tra'), children: [
            if (end.isNotEmpty) Heading(tl('Kiểm tra cuối trước khi giao')),
            for (final j in end) CarCard(j, reload: reload, footer: Padding(padding: const EdgeInsets.only(top: 10), child: SizedBox(width: double.infinity, child: BusyButton(tl('Kiểm tra'), () => open(FinalCheckPage(j)))))),
            if (mid.isNotEmpty) Heading(tl('Công đoạn chờ xác nhận')),
            for (final (j, x) in mid) Box(onTap: () => open(StepPage(j['id'] as int, x['id'] as int)), child: CarHead('${j['plate']}', j['kind'], '${x['name']}', tl('{0}, làm {1} trên {2}', [names(x), mins(x['real']), mins(x['minutes'])]), trailing: const Icon(Icons.chevron_right))),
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
    if (!pass && (redo.isEmpty || note.text.trim().isEmpty)) return toast(context, tl('Chọn công đoạn và ghi chỗ cần làm lại.'));
    if (await attempt(context, () => ApiScope.read(context).post('/jobs/${widget.job['id']}/check', {'pass': pass, 'note': note.text.trim(), 'steps': redo.toList()}), pass ? tl('Xe đạt, chuyển sang chờ giao.') : tl('Đã trả về xưởng.')) && mounted) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tl('Kiểm tra cuối'))),
        body: Rows(children: [
          Text(tl('Chạy thử xe, so với phiếu tiếp nhận. Có chỗ chưa ổn thì đánh dấu công đoạn cần làm lại.')),
          const SizedBox(height: 10),
          for (final x in stepsOf(widget.job)) CheckboxListTile(contentPadding: EdgeInsets.zero, value: redo.contains(x['id']), onChanged: (v) => setState(() => v == true ? redo.add(x['id'] as int) : redo.remove(x['id'])), title: Text('${x['name']}'), subtitle: Text(names(x))),
          if (redo.isNotEmpty) Padding(padding: const EdgeInsets.symmetric(vertical: 12), child: TextField(controller: note, minLines: 2, maxLines: 4, decoration: InputDecoration(labelText: tl('Chỗ cần làm lại')))),
          const SizedBox(height: 12),
          redo.isEmpty ? BusyButton(tl('Đạt, chờ giao'), () => send(true)) : BusyButton(tl('Trả về xưởng'), () => send(false)),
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
      builder: (context, data, reload) => Rows(empty: tl('Không có yêu cầu nào chờ trả lời'), children: [
        for (final a in data)
          Box(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              CarHead('${a['plate']}', a['vehicleKind'], a['kind'] == 'Part' ? 'Xin ${q(a['qty'])} ${a['unit'] ?? ''} ${low(a['item'] ?? a['text'])}' : '${a['text']}', '${a['user']}, ${when(a['at'])}, ${low(a['step'])}'),
              if (a['photos'] > 0) Padding(padding: const EdgeInsets.only(top: 10), child: Attachments('ask:${a['id']}', canAdd: false)),
              const SizedBox(height: 10),
              Row(children: [
                Expanded(
                    child: BusyButton(tl('Từ chối'), () async {
                  final why = await ask(context, tl('Từ chối yêu cầu'), tl('Lý do, thợ sẽ đọc được'), tl('Từ chối'));
                  if (why == null || why.isEmpty || !context.mounted) return;
                  if (await attempt(context, () => api.post('/asks/${a['id']}', {'accept': false, 'reply': why}), tl('Đã từ chối.'))) await reload();
                }, quiet: true)),
                const SizedBox(width: 10),
                Expanded(
                    child: BusyButton(tl('Đã xử lý'), () async {
                  if (await attempt(context, () => api.post('/asks/${a['id']}', {'accept': true}), tl('Đã ghi nhận.'))) await reload();
                })),
              ]),
              if (api.may(['jobs.edit'], legacy: _desk)) TextButton(onPressed: () => go(context, JobPage(a['jobId'] as int)), child: Text(tl('Mở lệnh để báo giá thêm'))),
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
        builder: (context, data, _) => Rows(empty: tl('Chi nhánh chưa có thợ'), children: [
          for (final c in data)
            Box(
              onTap: c['now'] == null ? null : () => go(context, JobPage(c['now']['jobId'] as int)),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [Expanded(child: Text('${c['fullName']}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 17))), Tag(c['now'] != null ? tl('Đang làm') : c['inAt'] != null ? tl('Đang rảnh') : tl('Chưa vào ca'), c['now'] != null ? 'Working' : c['inAt'] != null ? 'Done' : '')]),
                Text((c['trades'] as List).map((x) => tradeNames[x]).join(', '), style: _soft),
                if (c['now'] != null) Padding(padding: const EdgeInsets.only(top: 8), child: CarHead('${c['now']['plate']}', c['now']['kind'], '${c['now']['name']}', tl('từ {0}', [when(c['now']['startedAt'])]))),
                const SizedBox(height: 6),
                Text(tl('Hôm nay bấm {0}, còn {1} việc ({2})', [mins(c['today']), c['queue'], mins(c['queueMinutes'])]), style: _soft),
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
        return Rows(empty: tl('Không có phụ tùng nào chờ xuất'), children: [
          for (final rows in jobs.values)
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                CarHead('${rows.first['plate']}', rows.first['kind'], '${rows.first['code']}', tl('hẹn giao {0}', [when(rows.first['promisedAt'])])),
                const SizedBox(height: 6),
                for (final r in rows) Line('${r['item']}', '${q(r['need'])} ${r['unit']}', note: tl('tồn {0}', [q(r['stock'])]), color: r['stock'] < r['need'] ? red : null),
                const SizedBox(height: 8),
                BusyButton(
                    tl('Xuất kho'),
                    rows.every((r) => r['stock'] < r['need'])
                        ? null
                        : () async {
                            if (await attempt(context, () async {
                              final whs = await api.get('/warehouses');
                              await api.post('/jobs/${rows.first['jobId']}/issue', {'warehouseId': whs[0]['id'], 'lines': [for (final r in rows) if (r['stock'] >= r['need']) {'itemId': r['id'], 'qty': r['need']}]});
                            }, tl('Đã xuất kho.'))) {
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
    if (await attempt(context, () => ApiScope.read(context).post('/jobs/${widget.job['id']}/decide', body), tl('Đã ghi nhận.')) && mounted) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tl('Khách trả lời báo giá'))),
        body: Rows(children: [
          Text(tl('Đánh dấu hạng mục khách đồng ý. Mục bỏ trống được ghi là từ chối.')),
          for (final l in wait) CheckboxListTile(contentPadding: EdgeInsets.zero, value: yes.contains(l['id']), onChanged: (v) => setState(() => v == true ? yes.add(l['id'] as int) : yes.remove(l['id'])), title: Text('${l['name']}'), subtitle: Text(dong(l['total']))),
          Line(tl('Khách đồng ý'), dong([for (final l in wait) if (yes.contains(l['id'])) l['total'] as num].fold<num>(0, (a, b) => a + b)), bold: true),
          const SizedBox(height: 12),
          TextField(controller: by, decoration: InputDecoration(labelText: tl('Ai xác nhận'), hintText: tl('Chị Hà, qua điện thoại'))),
          const SizedBox(height: 16),
          BusyButton(tl('Ghi nhận'), save),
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
        appBar: AppBar(title: Text(tl('Thêm hạng mục'))),
        body: OperationList(kind, onPick: (o) async {
          if (await attempt(context, () => ApiScope.read(context).post('/jobs/$jobId/lines', {'operationId': o['id']}), tl('Đã thêm. Gửi báo giá để khách duyệt.')) && context.mounted) Navigator.pop(context);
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
        Padding(padding: const EdgeInsets.fromLTRB(14, 12, 14, 0), child: TextField(autocorrect: false, decoration: InputDecoration(prefixIcon: Icon(Icons.search), hintText: tl('Tìm công việc')), onChanged: (v) => setState(() => find = v))),
        Expanded(
          child: Loader(
            path: '/operations',
            builder: (context, data, _) => Rows(empty: tl('Không có công việc nào khớp'), children: [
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
