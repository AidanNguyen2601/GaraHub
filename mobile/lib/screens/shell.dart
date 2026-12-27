import 'package:flutter/material.dart';

import '../api.dart';
import '../ui.dart';
import 'boss.dart';
import 'desk.dart';
import 'login.dart';
import 'owner.dart';
import 'shop.dart';
import 'work.dart';

typedef Dest = ({String name, IconData icon, Widget page});

/// Các mục ở thanh dưới theo vai trò; mỗi người chỉ thấy việc của mình.
List<Dest> destinations(Api api) {
  if (api.owner) {
    return const [
      (name: 'Đang sửa', icon: Icons.build_outlined, page: OwnerJobsPage()),
      (name: 'Xe của tôi', icon: Icons.directions_car_outlined, page: OwnerCarsPage()),
      (name: 'Đặt lịch', icon: Icons.event_outlined, page: OwnerBookPage()),
    ];
  }
  const Dest board = (name: 'Xưởng', icon: Icons.car_repair, page: BoardPage());
  const Dest today = (name: 'Hôm nay', icon: Icons.today_outlined, page: TodayPage());
  const Dest asks = (name: 'Thợ báo', icon: Icons.notifications_none, page: AsksPage());
  const Dest check = (name: 'Kiểm tra', icon: Icons.fact_check_outlined, page: CheckPage());
  const Dest money = (name: 'Doanh thu', icon: Icons.bar_chart, page: RevenuePage());
  return switch (api.role) {
    'Technician' => const [(name: 'Của tôi', icon: Icons.build_outlined, page: WorkPage()), (name: 'Có thể nhận', icon: Icons.playlist_add, page: WorkPage(open: true)), (name: 'Công của tôi', icon: Icons.payments_outlined, page: PayPage())],
    'Foreman' => const [board, (name: 'Phân việc', icon: Icons.assignment_ind_outlined, page: FreePage()), check, (name: 'Thợ', icon: Icons.groups_outlined, page: CrewPage()), asks],
    'Advisor' => const [board, (name: 'Nhận xe', icon: Icons.add_circle_outline, page: IntakePage()), (name: 'Lịch hẹn', icon: Icons.event_outlined, page: AppointmentsPage()), asks],
    'Storekeeper' => const [(name: 'Xuất kho', icon: Icons.inventory_2_outlined, page: IssuePage()), asks],
    'Manager' || 'Admin' => const [today, board, check, asks, money],
    'Accountant' => const [today, board, money],
    _ => const [today, board],
  };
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
            tooltip: 'Tài khoản',
            icon: const Icon(Icons.account_circle_outlined),
            onSelected: (v) => switch (v) {
              'pw' => go(context, const PasswordScreen()),
              'out' => api.logout(),
              _ => api.setBranch(int.parse(v)),
            },
            itemBuilder: (_) => [
              PopupMenuItem(enabled: false, child: Text(api.owner ? '${api.me?['name']}' : '${api.user?['fullName']}\n${roleNames[api.role]}', style: const TextStyle(color: ink))),
              if (!api.owner) ...[
                for (final p in api.branches) CheckedPopupMenuItem(value: '${p['id']}', checked: p['id'] == api.branchId, child: Text('${p['name']}')),
                const PopupMenuItem(value: 'pw', child: Text('Đổi mật khẩu')),
              ],
              const PopupMenuItem(value: 'out', child: Text('Đăng xuất')),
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
