import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';

import 'api.dart';
import 'i18n.dart';
import 'screens/login.dart';
import 'screens/shell.dart';
import 'ui.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(GaraApp(api: Api()..start()));
}

class GaraApp extends StatelessWidget {
  const GaraApp({super.key, required this.api});
  final Api api;

  ThemeData get _theme {
    const big = Size(64, 52);
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(6));
    const label = TextStyle(fontFamily: 'Barlow', fontSize: 16, fontWeight: FontWeight.w600);
    return ThemeData(
      fontFamily: 'Barlow',
      colorScheme: ColorScheme.fromSeed(seedColor: blue, primary: blue, secondary: blue, error: red, surface: Colors.white),
      scaffoldBackgroundColor: ground,
      appBarTheme: const AppBarTheme(backgroundColor: blue, foregroundColor: Colors.white, titleTextStyle: TextStyle(fontFamily: titleFont, fontSize: 22, fontWeight: FontWeight.w600, color: Colors.white)),
      navigationBarTheme: const NavigationBarThemeData(backgroundColor: Colors.white, indicatorColor: pale),
      inputDecorationTheme: InputDecorationTheme(filled: true, fillColor: Colors.white, border: OutlineInputBorder(borderRadius: BorderRadius.circular(6))),
      filledButtonTheme: FilledButtonThemeData(style: FilledButton.styleFrom(minimumSize: big, shape: shape, textStyle: label)),
      outlinedButtonTheme: OutlinedButtonThemeData(style: OutlinedButton.styleFrom(minimumSize: big, shape: shape, textStyle: label, foregroundColor: blue)),
      snackBarTheme: const SnackBarThemeData(behavior: SnackBarBehavior.floating),
    );
  }

  @override
  Widget build(BuildContext context) => ApiScope(
        api: api,
        child: ListenableBuilder(
          listenable: api,
          builder: (context, _) => MaterialApp(
            title: 'GaraHub',
            debugShowCheckedModeBanner: false,
            theme: _theme,
            locale: Locale(lang),
            supportedLocales: const [Locale('vi'), Locale('en')],
            localizationsDelegates: GlobalMaterialLocalizations.delegates,
            // Đổi ngôn ngữ thì dựng lại toàn bộ để mọi chữ đổi theo.
            home: Gate(key: ValueKey(lang)),
          ),
        ),
      );
}

class Gate extends StatefulWidget {
  const Gate({super.key});
  @override
  State<Gate> createState() => _GateState();
}

class _GateState extends State<Gate> {
  bool _wasIn = false;
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    // Hết phiên khi đang ở màn hình con: đóng hết để quay về đăng nhập.
    if (_wasIn && !api.signedIn) WidgetsBinding.instance.addPostFrameCallback((_) { if (context.mounted) Navigator.of(context).popUntil((r) => r.isFirst); });
    _wasIn = api.signedIn;
    if (!api.ready) return const Scaffold(body: Center(child: CircularProgressIndicator()));
    if (!api.signedIn) return const LoginScreen();
    if (api.user?['mustChangePassword'] == true) return const PasswordScreen(forced: true);
    // Đổi chi nhánh thì dựng lại toàn bộ để tải lại số liệu.
    return Shell(key: ValueKey(api.branchId));
  }
}
