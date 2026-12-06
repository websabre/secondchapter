import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';

// Dates and times in the member's language (audit 5: no hand-built "1/12/2026 10:00").

DateTime? _local(String? iso) => iso == null ? null : DateTime.tryParse(iso)?.toLocal();

/// 0 for today, 1 for yesterday, and so on, by calendar day.
int _daysAgo(DateTime t) {
  final now = DateTime.now();
  return DateTime(now.year, now.month, now.day).difference(DateTime(t.year, t.month, t.day)).inDays;
}

String _clock(BuildContext context, DateTime t) => MaterialLocalizations.of(context)
    .formatTimeOfDay(TimeOfDay.fromDateTime(t), alwaysUse24HourFormat: MediaQuery.of(context).alwaysUse24HourFormat);

/// Chats list: "14:05" today, "Yesterday", otherwise a short date.
String chatTime(BuildContext context, String? iso) {
  final t = _local(iso);
  if (t == null) return '';
  final days = _daysAgo(t);
  if (days == 0) return _clock(context, t);
  if (days == 1) return AppLocalizations.of(context).timeYesterday;
  return MaterialLocalizations.of(context).formatShortMonthDay(t);
}

/// History lines: "Today, 10:05", "Yesterday, 18:30", "1 Dec, 10:00".
String dayAndTime(BuildContext context, String? iso) {
  final t = _local(iso);
  if (t == null) return '';
  final l10n = AppLocalizations.of(context);
  final days = _daysAgo(t);
  final day = days == 0
      ? l10n.timeToday
      : days == 1
          ? l10n.timeYesterday
          : MaterialLocalizations.of(context).formatShortMonthDay(t);
  return l10n.dayAndTime(day, _clock(context, t));
}

/// A plain date, "15 Dec".
String shortDate(BuildContext context, String? iso) {
  final t = _local(iso);
  return t == null ? '' : MaterialLocalizations.of(context).formatShortMonthDay(t);
}

/// A bubble's time: "10:42 AM".
String clockTime(BuildContext context, String? iso) {
  final t = _local(iso);
  return t == null ? '' : _clock(context, t);
}

/// A conversation's day line: "Today", "Yesterday", "1 Dec".
String dayLabel(BuildContext context, String? iso) {
  final t = _local(iso);
  if (t == null) return '';
  final l10n = AppLocalizations.of(context);
  final days = _daysAgo(t);
  if (days == 0) return l10n.timeToday;
  if (days == 1) return l10n.timeYesterday;
  return MaterialLocalizations.of(context).formatShortMonthDay(t);
}

/// The calendar day of an ISO time, in local time, for grouping.
DateTime? localDay(String? iso) {
  final t = _local(iso);
  return t == null ? null : DateTime(t.year, t.month, t.day);
}
