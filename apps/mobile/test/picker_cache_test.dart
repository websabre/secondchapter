import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:second_chapter/services/document_picker.dart';

// Security rule: verification documents are deleted. The pickers copy what the member chooses into the app's cache;
// these copies must go. The layout below is what image_picker 0.8.13 leaves on Android.
void main() {
  late Directory cache;
  setUp(() => cache = Directory.systemTemp.createTempSync('cache'));
  tearDown(() => cache.deleteSync(recursive: true));

  File put(String path) => File('${cache.path}/$path')
    ..createSync(recursive: true)
    ..writeAsStringSync('x');

  test('removes the gallery copy folder, scaled copies and camera files', () async {
    final copies = [
      put('8d75d7ec-77da-4284-aaf6-2c068247d42b/decree.jpg'), // gallery copy
      put('scaled_decree.jpg'),
      put('a698bfaf-f440-41a1-ba81-f441f61a4bb15855954073085331785.jpg'), // camera temp file
      put('scaled_a698bfaf-f440-41a1-ba81-f441f61a4bb15855954073085331785.jpg'),
      put('image_picker_3F2A.jpg'),
    ];
    final removed = await sweepImagePickerCopies(cache);
    expect(removed, 5);
    for (final f in copies) {
      expect(f.existsSync(), isFalse, reason: f.path);
    }
    expect(Directory('${cache.path}/8d75d7ec-77da-4284-aaf6-2c068247d42b').existsSync(), isFalse);
  });

  test("leaves everything else in the cache alone", () async {
    final kept = [
      put('share_plus/second-chapter-data.json'), // deleted by the export screen when the member leaves it
      put('notes.txt'),
      put('not-a-uuid/photo.jpg'),
    ];
    expect(await sweepImagePickerCopies(cache), 0);
    for (final f in kept) {
      expect(f.existsSync(), isTrue, reason: f.path);
    }
  });

  test('a missing cache folder is not an error', () async {
    expect(await sweepImagePickerCopies(Directory('${cache.path}/gone')), 0);
  });
}
