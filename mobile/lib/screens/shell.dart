import 'package:flutter/material.dart';

import '../api.dart';
import '../ui.dart';
import 'boss.dart';
import 'desk.dart';
import 'login.dart';
import 'owner.dart';
import 'shop.dart';
import 'work.dart';
import '../i18n.dart';

typedef Dest = ({String name, IconData icon, Widget page});

/// Quyền mặc định của từng vai trò (chỉ các quyền dùng cho thanh dưới), khớp Core/Perms.cs ở máy chủ.
/// Mục ngoài danh sách ưu tiên của vai trò chỉ hiện khi quyền đó được cấp thêm, để mặc định app giữ như cũ.
const _roleDefaults = <String, Set<String>>{
  'Technician': {'work.clock'},
  'Foreman': {'dashboard.view', 'shop.assign', 'shop.check', 'shop.crew', 'jobs.add', 'customers.view', 'asks.reply'},
  'Advisor': {'dashboard.view', 'shop.crew', 'jobs.add', 'customers.view', 'asks.reply'},
  'Storekeeper': {'dashboard.view', 'issue.do', 'asks.reply'},
  'Manager': {'dashboard.view', 'shop.assign', 'shop.check', 'shop.crew', 'jobs.add', 'customers.view', 'issue.do', 'asks.reply', 'reports.view'},
  'Cashier': {'dashboard.view', 'customers.view'},
  'Accountant': {'dashboard.view', 'customers.view', 'reports.view'},
};

/// Một mục thanh dưới: quyền cần (có một trong các quyền; rỗng là ai cũng vào) và vai trò được vào khi máy chủ là bản cũ.
typedef _Tab = ({Dest dest, List<String> perms, List<String> legacy});

/// Các mục ở thanh dưới theo quyền. Thứ tự ưu tiên theo vai trò để mỗi người thấy việc chính của mình trước;
/// quyền được cấp thêm thì mục tương ứng nối vào sau. Thanh dưới chứa tối đa 5 mục.
List<Dest> destinations(Api api) {
  if (api.owner) {
    return [
      (name: tl('Đang sửa'), icon: Icons.build_outlined, page: OwnerJobsPage()),
      (name: tl('Xe của tôi'), icon: Icons.directions_car_outlined, page: OwnerCarsPage()),
      (name: tl('Đặt lịch'), icon: Icons.event_outlined, page: OwnerBookPage()),
    ];
  }
  final all = <String, _Tab>{
    'mine': (dest: (name: tl('Của tôi'), icon: Icons.build_outlined, page: WorkPage()), perms: ['work.clock'], legacy: ['Technician']),
    'open': (dest: (name: tl('Có thể nhận'), icon: Icons.playlist_add, page: WorkPage(open: true)), perms: ['work.clock'], legacy: ['Technician']),
    'pay': (dest: (name: tl('Công của tôi'), icon: Icons.payments_outlined, page: PayPage()), perms: ['work.clock'], legacy: ['Technician']),
    'today': (dest: (name: tl('Hôm nay'), icon: Icons.today_outlined, page: TodayPage()), perms: ['dashboard.view'], legacy: ['Manager', 'Accountant', 'Cashier']),
    'board': (dest: (name: tl('Xưởng'), icon: Icons.car_repair, page: BoardPage()), perms: [], legacy: ['Manager', 'Foreman', 'Advisor', 'Accountant', 'Cashier']),
    'free': (dest: (name: tl('Phân việc'), icon: Icons.assignment_ind_outlined, page: FreePage()), perms: ['shop.assign'], legacy: ['Foreman']),
    'check': (dest: (name: tl('Kiểm tra'), icon: Icons.fact_check_outlined, page: CheckPage()), perms: ['shop.check'], legacy: ['Manager', 'Foreman']),
    'crew': (dest: (name: tl('Thợ'), icon: Icons.groups_outlined, page: CrewPage()), perms: ['shop.crew'], legacy: ['Foreman']),
    'intake': (dest: (name: tl('Nhận xe'), icon: Icons.add_circle_outline, page: IntakePage()), perms: ['jobs.add'], legacy: ['Advisor']),
    'appts': (dest: (name: tl('Lịch hẹn'), icon: Icons.event_outlined, page: AppointmentsPage()), perms: ['customers.view'], legacy: ['Advisor']),
    'issue': (dest: (name: tl('Xuất kho'), icon: Icons.inventory_2_outlined, page: IssuePage()), perms: ['issue.do'], legacy: ['Storekeeper']),
    'asks': (dest: (name: tl('Thợ báo'), icon: Icons.notifications_none, page: AsksPage()), perms: ['asks.reply'], legacy: ['Manager', 'Foreman', 'Advisor', 'Storekeeper']),
    'money': (dest: (name: 'Doanh thu', icon: Icons.bar_chart, page: RevenuePage()), perms: ['reports.view'], legacy: ['Manager', 'Accountant']),
  };
  final first = switch (api.role) {
    'Technician' => ['mine', 'open', 'pay'],
    'Foreman' => ['board', 'free', 'check', 'crew', 'asks'],
    'Advisor' => ['board', 'intake', 'appts', 'asks'],
    'Storekeeper' => ['issue', 'asks'],
    'Manager' || 'Admin' => ['today', 'board', 'check', 'asks', 'money'],
    'Accountant' => ['today', 'board', 'money'],
    _ => ['today', 'board'],
  };
  final order = [...first, ...all.keys.where((k) => !first.contains(k))];
  final base = _roleDefaults[api.role] ?? const <String>{};
  bool extra(_Tab t) => api.perms != null && t.perms.isNotEmpty && t.perms.any((p) => !base.contains(p));
  final list = [for (final k in order) if (api.may(all[k]!.perms, legacy: all[k]!.legacy) && (first.contains(k) || extra(all[k]!))) all[k]!.dest];
  // Trùng trang (ba mục của thợ cùng quyền) vẫn giữ; bỏ mục trùng tên.
  final seen = <String>{};
  final out = [for (final d in list) if (seen.add(d.name)) d].take(5).toList();
  return out.isEmpty ? [all['board']!.dest] : out;
}

class Shell extends StatefulWidget {
  const Shell({super.key});
  @override
  State<Shell> createState() => _ShellState();
}

class _ShellState extends State<Shell> {
  int tab = 0;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    final list = destinations(api);
    final i = tab < list.length ? tab : 0;
    return Scaffold(
      appBar: AppBar(
        title: Text(list[i].name),
        actions: [
          PopupMenuButton<String>(
            tooltip: tl('Tài khoản'),
            icon: const Icon(Icons.account_circle_outlined),
            onSelected: (v) => switch (v) {
              'pw' => go(context, const PasswordScreen()),
              'lang' => api.setLang(lang == 'en' ? 'vi' : 'en'),
              'out' => api.logout(),
              _ => api.setBranch(int.parse(v)),
            },
            itemBuilder: (_) => [
              PopupMenuItem(enabled: false, child: Text(api.owner ? '${api.me?['name']}' : '${api.user?['fullName']}\n${roleNames[api.role]}', style: const TextStyle(color: ink))),
              if (!api.owner) ...[
                for (final p in api.branches) CheckedPopupMenuItem(value: '${p['id']}', checked: p['id'] == api.branchId, child: Text('${p['name']}')),
                PopupMenuItem(value: 'pw', child: Text(tl('Đổi mật khẩu'))),
              ],
              PopupMenuItem(value: 'lang', child: Text(lang == 'en' ? 'Tiếng Việt' : 'English')),
              PopupMenuItem(value: 'out', child: Text(tl('Đăng xuất'))),
            ],
          ),
        ],
      ),
      body: list[i].page,
      bottomNavigationBar: NavigationBar(
        selectedIndex: i,
        onDestinationSelected: (v) => setState(() => tab = v),
        destinations: [for (final d in list) NavigationDestination(icon: Icon(d.icon), label: d.name)],
      ),
    );
  }
}
