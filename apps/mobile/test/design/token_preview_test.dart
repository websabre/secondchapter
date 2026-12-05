// Renders the two candidate token sets side by side as PNGs for the owner's pick (UI redesign, step 2).
// Writes files only when asked:  RENDER_PREVIEWS=1 flutter test test/design/token_preview_test.dart
// Output: docs/ui/tokens/*.png. Sample people and numbers only; copy marked "needs native review" in Telugu.
import 'dart:io';
import 'dart:ui' as ui;

import 'package:flutter/rendering.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'token_candidates.dart';

const _phone = Size(412, 915); // a common mid-range Android screen, in dp
const _out = '../../docs/ui/tokens';

Future<void> _loadFonts() async {
  Future<void> family(String name, List<String> files) async {
    final loader = FontLoader(name);
    for (final f in files) {
      loader.addFont(Future.value(ByteData.sublistView(File(f).readAsBytesSync())));
    }
    await loader.load();
  }

  await family('NotoSans', ['assets/fonts/NotoSans-Regular.ttf', 'assets/fonts/NotoSans-SemiBold.ttf']);
  await family('NotoSansTelugu', ['assets/fonts/NotoSansTelugu-Regular.ttf', 'assets/fonts/NotoSansTelugu-SemiBold.ttf']);
  final flutterRoot = Platform.environment['FLUTTER_ROOT'] ?? '/opt/homebrew/share/flutter';
  await family('MaterialIcons', ['$flutterRoot/bin/cache/artifacts/material_fonts/MaterialIcons-Regular.otf']);
}

// ---------------------------------------------------------------- copy (en / te)

class _Copy {
  const _Copy(this.te);
  final bool te;
  String t(String en, String teText) => te ? teText : en;
}

// ---------------------------------------------------------------- shared pieces

Widget _verifiedBadge(TokenCandidate k, _Copy c, {bool compact = false}) => Semantics(
      button: true,
      label: c.t('Marital status verified. Tap for details.', 'వైవాహిక స్థితి ధృవీకరించబడింది. వివరాల కోసం తాకండి.'),
      child: Container(
        padding: EdgeInsets.symmetric(horizontal: 12, vertical: compact ? 4 : 8),
        decoration: BoxDecoration(color: k.accentContainer, borderRadius: BorderRadius.circular(k.radiusChip)),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Icon(Icons.verified_outlined, color: k.accent, size: 22),
          const SizedBox(width: 8),
          Flexible(
            child: Text(c.t('Marital status verified', 'వైవాహిక స్థితి ధృవీకరించబడింది'),
                style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600, color: k.onAccentContainer, height: 1.4)),
          ),
          const SizedBox(width: 4),
          Icon(Icons.info_outline, color: k.onAccentContainer, size: 20),
        ]),
      ),
    );

Widget _chip(TokenCandidate k, IconData icon, String text) => Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      decoration: BoxDecoration(color: k.muted, borderRadius: BorderRadius.circular(k.radiusChip)),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        Icon(icon, size: 20, color: k.inkMuted),
        const SizedBox(width: 6),
        Flexible(child: Text(text, style: TextStyle(fontSize: 16, color: k.ink, height: 1.4))),
      ]),
    );

Widget _fact(TokenCandidate k, String label, String value) => Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        SizedBox(width: 136, child: Text(label, style: TextStyle(fontSize: 16, color: k.inkMuted, height: 1.5))),
        Expanded(child: Text(value, style: TextStyle(fontSize: 18, color: k.ink, height: 1.5))),
      ]),
    );

PreferredSizeWidget _topBar(TokenCandidate k, _Copy c, String title, {bool back = false, List<Widget>? actions}) => AppBar(
      automaticallyImplyLeading: false,
      leading: back ? const BackButton() : null,
      titleSpacing: back ? 0 : 20,
      title: Text(title),
      actions: actions ??
          [
            TextButton.icon(
              onPressed: () {},
              icon: Badge(label: const Text('2'), backgroundColor: k.accent, child: const Icon(Icons.notifications_none)),
              label: Text(c.t('Updates', 'అప్‌డేట్‌లు')),
            ),
            const SizedBox(width: 8),
          ],
    );

Widget _bottomBar(_Copy c, int selected) => NavigationBar(
      selectedIndex: selected,
      labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
      destinations: [
        NavigationDestination(icon: const Icon(Icons.explore_outlined), label: c.t('Suggestions', 'సూచనలు')),
        NavigationDestination(icon: const Icon(Icons.inbox_outlined), label: c.t('Requests', 'అభ్యర్థనలు')),
        NavigationDestination(icon: const Icon(Icons.chat_bubble_outline), label: c.t('Chats', 'చాట్‌లు')),
        NavigationDestination(icon: const Icon(Icons.person_outline), label: c.t('Me', 'నేను')),
      ],
    );

// ---------------------------------------------------------------- screen 1: a suggestion card

Widget _suggestionScreen(TokenCandidate k, _Copy c) => Builder(builder: (context) {
      final text = Theme.of(context).textTheme;
      return Scaffold(
        appBar: _topBar(k, c, c.t('Suggestions', 'సూచనలు')),
        bottomNavigationBar: _bottomBar(c, 0),
        body: ListView(padding: const EdgeInsets.fromLTRB(20, 4, 20, 24), children: [
          Row(children: [
            Expanded(child: Text(c.t('Hyderabad · ages 38 to 58', 'హైదరాబాద్ · వయసు 38 నుండి 58'), style: text.bodyMedium)),
            SizedBox(
              height: 48,
              child: OutlinedButton.icon(
                style: OutlinedButton.styleFrom(minimumSize: const Size(48, 48)),
                onPressed: () {},
                icon: const Icon(Icons.tune),
                label: Text(c.t('Filters', 'ఫిల్టర్లు')),
              ),
            ),
          ]),
          const SizedBox(height: 16),
          Container(
            decoration: k.card(),
            clipBehavior: Clip.antiAlias,
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Container(
                height: 104,
                color: k.muted,
                padding: const EdgeInsets.symmetric(horizontal: 20),
                child: Row(children: [
                  Icon(Icons.lock_outline, color: k.inkMuted, size: 28),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Text(c.t('Photos open after you both say yes', 'మీరిద్దరూ అంగీకరించాక ఫోటోలు కనిపిస్తాయి'),
                        style: text.bodyMedium),
                  ),
                ]),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(20, 16, 20, 12),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(c.t('Lakshmi, 46', 'లక్ష్మి, 46'), style: text.headlineSmall),
                  Text(c.t('Hyderabad', 'హైదరాబాద్'), style: text.bodyLarge!.copyWith(color: k.inkMuted)),
                  const SizedBox(height: 12),
                  _verifiedBadge(k, c),
                  const SizedBox(height: 8),
                  Wrap(spacing: 8, runSpacing: 8, children: [
                    _chip(k, Icons.schedule, c.t('Active today', 'ఈరోజు చురుకుగా ఉన్నారు')),
                    _chip(k, Icons.forum_outlined, c.t('Usually replies (80%)', 'సాధారణంగా జవాబిస్తారు (80%)')),
                  ]),
                  const SizedBox(height: 16),
                  Text(
                    c.t('"Retired teacher. Morning walks, Carnatic music and my garden."',
                        '"విశ్రాంత ఉపాధ్యాయురాలు. ఉదయం నడక, కర్ణాటక సంగీతం, నా తోట."'),
                    style: text.bodyLarge!.copyWith(fontStyle: FontStyle.italic),
                  ),
                  const SizedBox(height: 12),
                  _fact(k, c.t('Children', 'పిల్లలు'), c.t('1, lives with her', '1, ఆమెతో ఉంటారు')),
                  _fact(k, c.t('Will move', 'ఊరు మారడం'), c.t('Within the state', 'రాష్ట్రంలోనే')),
                  const SizedBox(height: 8),
                  FilledButton(onPressed: () {}, child: Text(c.t('Interested', 'ఆసక్తి ఉంది'))),
                  const SizedBox(height: 12),
                  OutlinedButton(onPressed: () {}, child: Text(c.t('Not now', 'ఇప్పుడు కాదు'))),
                  const SizedBox(height: 4),
                  Center(
                    child: Text(c.t('Not now hides Lakshmi for 3 months.', '"ఇప్పుడు కాదు" అంటే లక్ష్మి 3 నెలలు కనిపించరు.'),
                        style: text.bodyMedium, textAlign: TextAlign.center),
                  ),
                  Center(
                    child: TextButton.icon(onPressed: () {}, icon: const Icon(Icons.flag_outlined), label: Text(c.t('Report', 'ఫిర్యాదు చేయండి'))),
                  ),
                ]),
              ),
            ]),
          ),
        ]),
      );
    });

// ---------------------------------------------------------------- screen 2: a match and the Reveal Ladder

Widget _matchScreen(TokenCandidate k, _Copy c) => Builder(builder: (context) {
      final text = Theme.of(context).textTheme;
      Widget rung(int n, String title, String status, {required String state, Widget? action, bool last = false}) {
        final open = state == 'open', next = state == 'next';
        final dot = Container(
          width: 40,
          height: 40,
          decoration: BoxDecoration(
            shape: BoxShape.circle,
            color: open ? k.primary : (next ? k.primaryContainer : k.muted),
            border: next ? Border.all(color: k.primary, width: 2) : null,
          ),
          alignment: Alignment.center,
          child: open
              ? const Icon(Icons.check, color: Colors.white, size: 22)
              : state == 'locked'
                  ? Icon(Icons.lock_outline, color: k.inkMuted, size: 20)
                  : Text('$n', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w600, color: k.onPrimaryContainer)),
        );
        return IntrinsicHeight(
          child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Column(children: [
              dot,
              if (!last) Expanded(child: Container(width: 2, color: open ? k.primary : k.divider)),
            ]),
            const SizedBox(width: 16),
            Expanded(
              child: Padding(
                padding: const EdgeInsets.only(bottom: 20),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text(title, style: text.titleMedium),
                  Text(status, style: text.bodyMedium),
                  if (action != null) ...[const SizedBox(height: 12), action],
                ]),
              ),
            ),
          ]),
        );
      }

      return Scaffold(
        appBar: _topBar(k, c, c.t('Ravi', 'రవి'), back: true, actions: [
          TextButton.icon(onPressed: () {}, icon: const Icon(Icons.shield_outlined), label: Text(c.t('Safety', 'భద్రత'))),
          const SizedBox(width: 8),
        ]),
        body: ListView(padding: const EdgeInsets.fromLTRB(20, 4, 20, 24), children: [
          Container(
            decoration: k.card(),
            padding: const EdgeInsets.all(16),
            child: Row(children: [
              ClipRRect(
                borderRadius: BorderRadius.circular(k.radiusCard - 4),
                child: Container(
                  width: 88,
                  height: 104,
                  decoration: const BoxDecoration(
                    gradient: LinearGradient(begin: Alignment.topLeft, end: Alignment.bottomRight, colors: [Color(0xFFB9A58F), Color(0xFF7F8C86)]),
                  ),
                  alignment: Alignment.bottomCenter,
                  padding: const EdgeInsets.only(bottom: 6),
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                    decoration: BoxDecoration(color: const Color(0xCC000000), borderRadius: BorderRadius.circular(6)),
                    child: Text(c.t('Blurred', 'అస్పష్టం'), style: const TextStyle(color: Colors.white, fontSize: 16)),
                  ),
                ),
              ),
              const SizedBox(width: 16),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(c.t('Ravi, 49', 'రవి, 49'), style: text.titleLarge),
                  Text(c.t('Hyderabad · active today', 'హైదరాబాద్ · ఈరోజు చురుకుగా'), style: text.bodyMedium),
                  const SizedBox(height: 8),
                  _verifiedBadge(k, c, compact: true),
                ]),
              ),
            ]),
          ),
          const SizedBox(height: 12),
          OutlinedButton.icon(onPressed: () {}, icon: const Icon(Icons.chat_bubble_outline), label: Text(c.t('Open chat (always free)', 'చాట్ తెరవండి (ఎప్పుడూ ఉచితం)'))),
          const SizedBox(height: 24),
          Text(c.t('What you share with each other', 'మీరు ఒకరితో ఒకరు పంచుకునేవి'), style: text.titleLarge),
          const SizedBox(height: 4),
          Text(c.t('Each step opens only when you both agree. You can stop sharing at any time.',
              'మీరిద్దరూ అంగీకరిస్తేనే ప్రతి మెట్టు తెరుచుకుంటుంది. ఎప్పుడైనా ఆపవచ్చు.'), style: text.bodyMedium),
          const SizedBox(height: 20),
          rung(1, c.t('Blurred photo', 'అస్పష్ట ఫోటో'), c.t('Open. You both agreed.', 'తెరిచి ఉంది. మీరిద్దరూ అంగీకరించారు.'), state: 'open'),
          rung(2, c.t('Clear photo', 'స్పష్టమైన ఫోటో'), c.t('Ravi would like to share clear photos.', 'రవి స్పష్టమైన ఫోటోలు పంచుకోవాలనుకుంటున్నారు.'),
              state: 'next', action: FilledButton(onPressed: () {}, child: Text(c.t('Agree and share mine', 'అంగీకరించి నావి పంచుకోండి')))),
          rung(3, c.t('Family name and phone', 'ఇంటి పేరు, ఫోన్'), c.t('Opens after clear photos.', 'స్పష్టమైన ఫోటోల తర్వాత.'), state: 'locked'),
          rung(4, c.t('Full Chapter Card', 'పూర్తి Chapter Card'), c.t('Opens after phone numbers.', 'ఫోన్ నంబర్ల తర్వాత.'), state: 'locked', last: true),
        ]),
      );
    });

// ---------------------------------------------------------------- screen 3: Plus

Widget _planScreen(TokenCandidate k, _Copy c) => Builder(builder: (context) {
      final text = Theme.of(context).textTheme;
      Widget plan(String name, String price, String note, bool selected) => Container(
            margin: const EdgeInsets.only(bottom: 12),
            padding: const EdgeInsets.all(16),
            decoration: k.card().copyWith(border: Border.all(color: selected ? k.primary : k.divider, width: selected ? 2 : 1)),
            child: Row(children: [
              Icon(selected ? Icons.radio_button_checked : Icons.radio_button_unchecked, color: selected ? k.primary : k.inkMuted, size: 28),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(name, style: text.titleMedium),
                  Text(price, style: text.bodyLarge),
                  Text(note, style: text.bodyMedium),
                ]),
              ),
            ]),
          );
      Widget tick(String s, {bool free = false}) => Padding(
            padding: const EdgeInsets.only(bottom: 6),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Icon(free ? Icons.check : Icons.add, color: free ? k.inkMuted : k.primary, size: 24),
              const SizedBox(width: 12),
              Expanded(child: Text(s, style: text.bodyLarge)),
            ]),
          );
      return Scaffold(
        appBar: _topBar(k, c, 'Plus', back: true, actions: const []),
        bottomNavigationBar: SafeArea(
          child: Container(
            decoration: BoxDecoration(color: k.surface, border: Border(top: BorderSide(color: k.divider))),
            padding: const EdgeInsets.fromLTRB(20, 12, 20, 12),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              FilledButton(onPressed: () {}, child: const Text('Continue · ₹399 a month')),
              const SizedBox(height: 4),
              Text('You choose how to pay on the next screen.', style: text.bodyMedium),
            ]),
          ),
        ),
        body: ListView(padding: const EdgeInsets.fromLTRB(20, 4, 20, 16), children: [
          Container(
            padding: const EdgeInsets.all(16),
            decoration: BoxDecoration(color: k.primaryContainer, borderRadius: BorderRadius.circular(k.radiusCard)),
            child: Row(children: [
              Text('214', style: text.headlineSmall!.copyWith(color: k.onPrimaryContainer)),
              const SizedBox(width: 12),
              Expanded(
                child: Text('verified, active people match your filters today',
                    style: text.bodyLarge!.copyWith(color: k.onPrimaryContainer)),
              ),
            ]),
          ),
          const SizedBox(height: 20),
          Text('Choose a plan', style: text.titleLarge),
          const SizedBox(height: 4),
          Text('Prices include GST. Nothing is added at payment.', style: text.bodyMedium),
          const SizedBox(height: 12),
          plan('Plus monthly', '₹399 a month', 'Renews every 30 days until you stop it', true),
          plan('Plus week', '₹99 for 7 days', 'Does not renew', false),
          const SizedBox(height: 8),
          Text('What Plus adds', style: text.titleMedium),
          const SizedBox(height: 8),
          tick('25 suggestions a day instead of 10'),
          tick('Reply guarantee: no reply from 3 people in 14 days, one more period free'),
          const SizedBox(height: 12),
          Text('Always free', style: text.titleMedium),
          const SizedBox(height: 8),
          tick('Chat with every match', free: true),
          tick('Likes, requests and sharing steps', free: true),
          const SizedBox(height: 12),
          Container(
            padding: const EdgeInsets.all(16),
            decoration: BoxDecoration(color: k.muted, borderRadius: BorderRadius.circular(k.radiusCard)),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Icon(Icons.info_outline, color: k.inkMuted),
              const SizedBox(width: 12),
              Expanded(
                child: Text('Stop renewal any time with one tap. We remind you 3 days before each renewal.', style: text.bodyLarge),
              ),
            ]),
          ),
        ]),
      );
    });

// ---------------------------------------------------------------- rendering

Widget _sheet(String caption, Widget Function(TokenCandidate, _Copy) screen, _Copy copy) {
  Widget phone(TokenCandidate k) => Column(children: [
        SizedBox(
          height: 48,
          child: Text(k.name, style: const TextStyle(fontFamily: 'NotoSans', fontSize: 22, fontWeight: FontWeight.w600, color: Color(0xFF222222))),
        ),
        Container(
          width: _phone.width,
          height: _phone.height,
          decoration: BoxDecoration(border: Border.all(color: const Color(0xFF999999)), borderRadius: BorderRadius.circular(24)),
          clipBehavior: Clip.antiAlias,
          child: Theme(data: k.theme(), child: screen(k, copy)),
        ),
      ]);
  return Container(
    color: Colors.white,
    padding: const EdgeInsets.all(24),
    child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
      Text(caption, style: const TextStyle(fontFamily: 'NotoSans', fontSize: 16, color: Color(0xFF555555))),
      const SizedBox(height: 12),
      Row(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
        phone(candidateA),
        const SizedBox(width: 40),
        phone(candidateB),
      ]),
    ]),
  );
}

void main() {
  final render = Platform.environment['RENDER_PREVIEWS'] == '1';

  final sheets = <String, (String, Widget Function(TokenCandidate, _Copy), _Copy)>{
    '1-suggestion-card-en': ('Suggestions tab: one suggestion (English, 100% text)', _suggestionScreen, const _Copy(false)),
    '2-match-reveal-ladder-en': ('A match and the Reveal Ladder (English, 100% text)', _matchScreen, const _Copy(false)),
    '3-plus-plan-en': ('Plus plan screen, after the pilot (English, 100% text)', _planScreen, const _Copy(false)),
    '4-suggestion-card-te': ('Suggestions tab in Telugu (100% text; Telugu needs native review)', _suggestionScreen, const _Copy(true)),
  };

  for (final entry in sheets.entries) {
    testWidgets('token preview ${entry.key}', (tester) async {
      if (!render) {
        markTestSkipped('set RENDER_PREVIEWS=1 to render');
        return;
      }
      await tester.runAsync(_loadFonts);
      const size = Size(24 + 412 + 40 + 412 + 24, 24 + 28 + 12 + 48 + 915 + 24);
      tester.view.physicalSize = size;
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final key = GlobalKey();
      final (caption, screen, copy) = entry.value;
      await tester.pumpWidget(MaterialApp(
        debugShowCheckedModeBanner: false,
        home: Material(color: Colors.white, child: Align(alignment: Alignment.topLeft, child: RepaintBoundary(key: key, child: _sheet(caption, screen, copy)))),
      ));
      await tester.pumpAndSettle();
      await tester.runAsync(() async {
        final boundary = key.currentContext!.findRenderObject()! as RenderRepaintBoundary;
        final image = await boundary.toImage(pixelRatio: 2);
        final bytes = await image.toByteData(format: ui.ImageByteFormat.png);
        Directory(_out).createSync(recursive: true);
        File('$_out/${entry.key}.png').writeAsBytesSync(bytes!.buffer.asUint8List());
      });
    });
  }
}
