import 'package:material_ui/material_ui.dart';

import '../../api/status_api.dart';
import '../../l10n/gen/app_localizations.dart';

/// M0 hello screen: proves localisation, the large-text theme and the app-to-API path end to end.
/// One task per screen: read the welcome, see whether the server answered, optionally switch language.
class HelloScreen extends StatefulWidget {
  const HelloScreen({super.key, required this.statusApi, required this.onSwitchLanguage});

  final StatusApi statusApi;
  final VoidCallback onSwitchLanguage;

  @override
  State<HelloScreen> createState() => _HelloScreenState();
}

class _HelloScreenState extends State<HelloScreen> {
  late Future<ServerStatus?> _status;

  @override
  void initState() {
    super.initState();
    _status = widget.statusApi.fetch();
  }

  void _retry() {
    final next = widget.statusApi.fetch();
    setState(() {
      _status = next;
    });
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);

    return Scaffold(
      appBar: AppBar(
        title: Text(l10n.appTitle),
        actions: [
          Padding(
            padding: const EdgeInsets.only(right: 8),
            child: Semantics(
              button: true,
              label: l10n.switchLanguageHint,
              excludeSemantics: true,
              child: TextButton(
                key: const Key('switch-language'),
                onPressed: widget.onSwitchLanguage,
                child: Text(l10n.switchLanguage, style: theme.textTheme.labelLarge),
              ),
            ),
          ),
        ],
      ),
      body: SafeArea(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Semantics(
                header: true,
                child: Text(l10n.helloTitle, style: theme.textTheme.headlineMedium),
              ),
              const SizedBox(height: 12),
              Text(l10n.helloBody, style: theme.textTheme.bodyLarge),
              const SizedBox(height: 32),
              FutureBuilder<ServerStatus?>(
                future: _status,
                builder: (context, snapshot) {
                  if (snapshot.connectionState != ConnectionState.done) {
                    return Semantics(
                      liveRegion: true,
                      child: Row(
                        children: [
                          const SizedBox.square(dimension: 24, child: CircularProgressIndicator(strokeWidth: 3)),
                          const SizedBox(width: 16),
                          Expanded(child: Text(l10n.serverChecking, style: theme.textTheme.bodyMedium)),
                        ],
                      ),
                    );
                  }

                  final status = snapshot.data;
                  if (status == null) {
                    return Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Semantics(
                          liveRegion: true,
                          child: Text(
                            l10n.serverUnreachable,
                            key: const Key('server-unreachable'),
                            style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.error),
                          ),
                        ),
                        const SizedBox(height: 16),
                        FilledButton(
                          key: const Key('retry'),
                          onPressed: _retry,
                          child: Text(l10n.tryAgain),
                        ),
                      ],
                    );
                  }

                  return Semantics(
                    liveRegion: true,
                    child: Row(
                      children: [
                        Icon(Icons.check_circle, color: theme.colorScheme.primary, size: 28, semanticLabel: ''),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Text(
                            l10n.serverConnected(status.environment),
                            key: const Key('server-connected'),
                            style: theme.textTheme.bodyMedium,
                          ),
                        ),
                      ],
                    ),
                  );
                },
              ),
            ],
          ),
        ),
      ),
    );
  }
}
