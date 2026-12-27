import 'package:flutter/material.dart';

import '../ui.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  late bool owner = ApiScope.read(context).owner;
  late final server = TextEditingController(text: ApiScope.read(context).server);
  final a = TextEditingController(), b = TextEditingController();

  Future<void> enter() async {
    final api = ApiScope.read(context);
    if (a.text.trim().isEmpty || b.text.isEmpty) {
      toast(context, owner ? 'Nhập số điện thoại và mã khách.' : 'Nhập tên đăng nhập và mật khẩu.');
      return;
    }
    await attempt(context, () => owner ? api.ownerLogin(server.text, a.text.trim(), b.text.trim().toUpperCase()) : api.login(server.text, a.text.trim(), b.text));
  }

  void change(bool g) => setState(() {
        owner = g;
        a.clear();
        b.clear();
      });

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: blue,
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(20),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 440),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Row(children: [
                  const Expanded(child: Text('GaraHub', style: TextStyle(fontFamily: titleFont, fontSize: 36, fontWeight: FontWeight.w600, color: Colors.white))),
                ]),
                const SizedBox(height: 16),
                Box(
                  padding: const EdgeInsets.all(18),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    SegmentedButton<bool>(segments: const [ButtonSegment(value: false, label: Text('Nhân viên')), ButtonSegment(value: true, label: Text('Chủ xe'))], selected: {owner}, showSelectedIcon: false, onSelectionChanged: (v) => change(v.first)),
                    const SizedBox(height: 18),
                    TextField(key: const Key('a'), controller: a, keyboardType: owner ? TextInputType.phone : null, autocorrect: false, decoration: InputDecoration(labelText: owner ? 'Số điện thoại' : 'Tên đăng nhập')),
                    const SizedBox(height: 12),
                    TextField(key: const Key('b'), controller: b, obscureText: !owner, textCapitalization: owner ? TextCapitalization.characters : TextCapitalization.none, onSubmitted: (_) => enter(), decoration: InputDecoration(labelText: owner ? 'Mã khách' : 'Mật khẩu', helperText: owner ? 'In trên phiếu tiếp nhận xe' : null)),
                    const SizedBox(height: 16),
                    BusyButton(owner ? 'Xem xe của tôi' : 'Đăng nhập', enter),
                    ExpansionTile(tilePadding: EdgeInsets.zero, shape: const Border(), title: const Text('Địa chỉ máy chủ', style: TextStyle(fontSize: 14, color: slate)), children: [Padding(padding: const EdgeInsets.only(top: 8, bottom: 4), child: TextField(controller: server, keyboardType: TextInputType.url, autocorrect: false, decoration: const InputDecoration(labelText: 'Địa chỉ')))]),
                  ]),
                ),
              ]),
            ),
          ),
        ),
      ),
    );
  }
}

class PasswordScreen extends StatefulWidget {
  const PasswordScreen({super.key, this.forced = false});
  final bool forced;
  @override
  State<PasswordScreen> createState() => _PasswordScreenState();
}

class _PasswordScreenState extends State<PasswordScreen> {
  final now = TextEditingController(), next = TextEditingController(), again = TextEditingController();

  Future<void> save() async {
    if (next.text.length < 8) return toast(context, 'Mật khẩu mới cần ít nhất 8 ký tự.');
    if (next.text != again.text) return toast(context, 'Hai lần nhập chưa giống nhau.');
    if (await attempt(context, () => ApiScope.read(context).changePassword(now.text, next.text), 'Đã đổi mật khẩu.') && mounted && !widget.forced) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Đổi mật khẩu'), actions: [if (widget.forced) TextButton(onPressed: ApiScope.read(context).logout, child: const Text('Đăng xuất', style: TextStyle(color: Colors.white)))]),
        body: Rows(children: [
          if (widget.forced) const Padding(padding: EdgeInsets.only(bottom: 12), child: Text('Tài khoản mới cấp cần đổi mật khẩu trước khi dùng.')),
          for (final (label, c) in [('Mật khẩu hiện tại', now), ('Mật khẩu mới', next), ('Nhập lại mật khẩu mới', again)]) Padding(padding: const EdgeInsets.only(bottom: 12), child: TextField(controller: c, obscureText: true, decoration: InputDecoration(labelText: label))),
          BusyButton('Đổi mật khẩu', save),
        ]),
      );
}
