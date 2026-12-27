import 'package:flutter/material.dart';

import '../ui.dart';
import 'shop.dart';

/// Tình hình trong ngày của chi nhánh.
class TodayPage extends StatelessWidget {
  const TodayPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/dashboard',
        every: const Duration(seconds: 30),
        builder: (context, d, reload) {
          final n = d['count'], w = d['waiting'];
          final todo = [(w['quotes'], 'xe chờ báo giá, chờ duyệt'), (d['unassigned'], 'công đoạn chưa phân thợ'), (w['checks'], 'mục chờ kiểm tra'), (w['asks'], 'yêu cầu của thợ'), (w['issue'], 'phụ tùng chờ xuất'), (w['purchases'], 'đơn mua chờ duyệt')].where((x) => (x.$1 as num) > 0).toList();
          return Rows(children: [
            if (d['revenue'] != null) Pairs([Figure(short(d['revenue'] as num), 'doanh thu hôm nay'), Figure(short(d['collected'] as num), 'đã thu hôm nay')]),
            Pairs([Figure('${d['late']}', 'xe trễ hẹn', color: d['late'] > 0 ? red : ink), Figure('${d['running']}', 'công đoạn đang chạy'), Figure('${d['received']}', 'xe nhận trong ngày'), Figure('${d['delivered']}', 'xe giao trong ngày')]),
            Box(child: Column(children: [for (final k in ['Received', 'Quoted', 'Working', 'Checking', 'Ready']) Line(jobNames[k]!, '${n[k]}')])),
            if (todo.isNotEmpty) const Heading('Cần xử lý'),
            for (final (count, text) in todo) Padding(padding: const EdgeInsets.symmetric(vertical: 4), child: Text('$count $text', style: const TextStyle(fontSize: 16))),
            if ((d['due'] as List).isNotEmpty) const Heading('Hẹn giao hôm nay và trễ'),
            for (final j in d['due'])
              Box(
                onTap: () async {
                  await go(context, JobPage(j['id'] as int));
                  await reload();
                },
                child: CarHead('${j['plate']}', j['kind'], '${j['vehicle']}', '${j['customer']}, ${low(jobNames[j['status']])}', trailing: Text(when(j['promisedAt']), style: TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 18, color: j['risk'] == 'Late' ? red : ink))),
              ),
          ]);
        },
      );
}

class RevenuePage extends StatefulWidget {
  const RevenuePage({super.key});
  @override
  State<RevenuePage> createState() => _RevenuePageState();
}

class _RevenuePageState extends State<RevenuePage> {
  int days = 7;
  @override
  Widget build(BuildContext context) {
    final now = DateTime.now(), qs = 'from=${isoDate(now.subtract(Duration(days: days - 1)))}&to=${isoDate(now)}';
    return Column(children: [
      Padding(padding: const EdgeInsets.fromLTRB(14, 12, 14, 0), child: SegmentedButton<int>(showSelectedIcon: false, segments: const [ButtonSegment(value: 1, label: Text('Hôm nay')), ButtonSegment(value: 7, label: Text('7 ngày')), ButtonSegment(value: 30, label: Text('30 ngày'))], selected: {days}, onSelectionChanged: (v) => setState(() => days = v.first))),
      Expanded(
        child: Loader(
          path: '/reports/chain?$qs',
          builder: (context, data, _) => Rows(children: [
            for (final b in data)
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('${b['name']}', style: const TextStyle(fontFamily: titleFont, fontWeight: FontWeight.w600, fontSize: 20)),
                  Line('Doanh thu trước thuế', dong(b['net']), bold: true),
                  Line('Lãi gộp', dong(b['margin'])),
                  Line('Xe đã giao', '${b['jobs']}'),
                  Line('Xong đúng hẹn', '${q(b['service']['onTimePercent'])}%'),
                  Line('Năng suất thợ', '${q(b['efficiency'])}%', note: 'giờ định mức chia giờ bấm máy'),
                  Line('Tỷ lệ có việc', '${q(b['utilization'])}%', note: 'giờ bấm máy chia giờ có mặt'),
                  if (b['service']['reviews'] > 0) Line('Khách chấm', '${q(b['service']['score'])}/5'),
                ]),
              ),
          ]),
        ),
      ),
    ]);
  }
}
