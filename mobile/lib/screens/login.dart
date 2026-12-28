import 'package:flutter/material.dart';

import '../ui.dart';
import '../i18n.dart';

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
      toast(context, owner ? tl('Nhập số điện thoại và mã khách.') : tl('Nhập tên đăng nhập và mật khẩu.'));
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
                  TextButton(key: const Key('lang'), onPressed: () => ApiScope.read(context).setLang(lang == 'en' ? 'vi' : 'en'), child: Text(lang == 'en' ? 'Tiếng Việt' : 'English', style: const TextStyle(color: Colors.white, fontSize: 16))),
                ]),
                const SizedBox(height: 16),
                Box(
                  padding: const EdgeInsets.all(18),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    SegmentedButton<bool>(segments: [ButtonSegment(value: false, label: Text(tl('Nhân viên'))), ButtonSegment(value: true, label: Text(tl('Chủ xe')))], selected: {owner}, showSelectedIcon: false, onSelectionChanged: (v) => change(v.first)),
                    const SizedBox(height: 18),
                    TextField(key: const Key('a'), controller: a, keyboardType: owner ? TextInputType.phone : null, autocorrect: false, decoration: InputDecoration(labelText: owner ? tl('Số điện thoại') : tl('Tên đăng nhập'))),
                    const SizedBox(height: 12),
                    TextField(key: const Key('b'), controller: b, obscureText: !owner, textCapitalization: owner ? TextCapitalization.characters : TextCapitalization.none, onSubmitted: (_) => enter(), decoration: InputDecoration(labelText: owner ? tl('Mã khách') : tl('Mật khẩu'), helperText: owner ? tl('In trên phiếu tiếp nhận xe') : null)),
                    const SizedBox(height: 16),
                    BusyButton(owner ? tl('Xem xe của tôi') : tl('Đăng nhập'), enter),
                    ExpansionTile(tilePadding: EdgeInsets.zero, shape: const Border(), title: Text(tl('Địa chỉ máy chủ'), style: TextStyle(fontSize: 14, color: slate)), children: [Padding(padding: const EdgeInsets.only(top: 8, bottom: 4), child: TextField(controller: server, keyboardType: TextInputType.url, autocorrect: false, decoration: InputDecoration(labelText: tl('Địa chỉ'))))]),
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
    if (next.text.length < 8) return toast(context, tl('Mật khẩu mới cần ít nhất 8 ký tự.'));
    if (next.text != again.text) return toast(context, tl('Hai lần nhập chưa giống nhau.'));
    if (await attempt(context, () => ApiScope.read(context).changePassword(now.text, next.text), tl('Đã đổi mật khẩu.')) && mounted && !widget.forced) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tl('Đổi mật khẩu')), actions: [if (widget.forced) TextButton(onPressed: ApiScope.read(context).logout, child: Text(tl('Đăng xuất'), style: TextStyle(color: Colors.white)))]),
        body: Rows(children: [
          if (widget.forced) Padding(padding: EdgeInsets.only(bottom: 12), child: Text(tl('Tài khoản mới cấp cần đổi mật khẩu trước khi dùng.'))),
          for (final (label, c) in [(tl('Mật khẩu hiện tại'), now), (tl('Mật khẩu mới'), next), (tl('Nhập lại mật khẩu mới'), again)]) Padding(padding: const EdgeInsets.only(bottom: 12), child: TextField(controller: c, obscureText: true, decoration: InputDecoration(labelText: label))),
          BusyButton(tl('Đổi mật khẩu'), save),
        ]),
      );
}
