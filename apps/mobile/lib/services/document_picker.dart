import 'dart:io';
import 'dart:typed_data';

import 'package:file_picker/file_picker.dart' as fp;
import 'package:image_picker/image_picker.dart';
import 'package:path_provider/path_provider.dart';

class PickedFile {
  PickedFile(this.bytes, this.contentType);

  final Uint8List bytes;
  final String contentType;
}

/// Camera, gallery or PDF. Behind an interface so screens can be tested without a device.
abstract class DocumentPicker {
  Future<PickedFile?> camera({bool selfie = false});
  Future<PickedFile?> gallery();
  Future<PickedFile?> pdf();

  /// Deletes every copy the pickers left in the app's cache. A picked file is used from memory only, so its copy is
  /// never needed again (security rule: verification documents are deleted). Runs after each pick, and on app start,
  /// sign-out and account deletion for anything left by a pick that was interrupted.
  Future<void> clearCopies();
}

final _uuid = RegExp(r'^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}', caseSensitive: false);

/// Removes what image_picker (Android) leaves in [cache]: `scaled_*` files, `<uuid>/` folders holding gallery copies,
/// and `<uuid>…` camera files. Everything else, such as `share_plus/`, is left alone.
Future<int> sweepImagePickerCopies(Directory cache) async {
  if (!await cache.exists()) return 0;
  var removed = 0;
  await for (final e in cache.list(followLinks: false)) {
    final name = e.uri.pathSegments.where((s) => s.isNotEmpty).last;
    final isCopy = e is File && (name.startsWith('scaled_') || name.startsWith('image_picker') || _uuid.hasMatch(name));
    final isCopyFolder = e is Directory && _uuid.hasMatch(name) && name.length == 36;
    if (!isCopy && !isCopyFolder) continue;
    try {
      await e.delete(recursive: true);
      removed++;
    } on FileSystemException {
      // best effort: tried again at the next pick, start or sign-out
    }
  }
  return removed;
}

class DeviceDocumentPicker implements DocumentPicker {
  final _images = ImagePicker();

  @override
  Future<PickedFile?> camera({bool selfie = false}) => _image(ImageSource.camera, selfie: selfie);

  @override
  Future<PickedFile?> gallery() => _image(ImageSource.gallery);

  Future<PickedFile?> _image(ImageSource source, {bool selfie = false}) async {
    final x = await _images.pickImage(
      source: source,
      preferredCameraDevice: selfie ? CameraDevice.front : CameraDevice.rear,
      maxWidth: 2400, // readable for a reviewer, well under the 10 MB limit
      imageQuality: 85,
    );
    if (x == null) {
      await clearCopies();
      return null;
    }
    final bytes = await x.readAsBytes();
    await clearCopies();
    final png = bytes.length > 4 && bytes[0] == 0x89 && bytes[1] == 0x50;
    return PickedFile(bytes, png ? 'image/png' : 'image/jpeg');
  }

  @override
  Future<PickedFile?> pdf() async {
    final files = await fp.FilePicker.pickFiles(type: fp.FileType.custom, allowedExtensions: const ['pdf']);
    final bytes = files.isEmpty ? null : await files.first.readAsBytes();
    await clearCopies();
    return bytes == null ? null : PickedFile(bytes, 'application/pdf');
  }

  @override
  Future<void> clearCopies() async {
    try {
      await fp.FilePicker.clearTemporaryFiles();
    } on Object {
      // best effort, as below
    }
    try {
      await sweepImagePickerCopies(await getTemporaryDirectory());
    } on Object {
      // best effort: the cache is private to the app, and the next pick, start or sign-out tries again
    }
  }
}

class FakeDocumentPicker implements DocumentPicker {
  static final Uint8List pdfBytes = Uint8List.fromList('%PDF-1.4 test'.codeUnits);
  static final Uint8List pngBytes = Uint8List.fromList([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1]);

  int picks = 0;
  int clears = 0;

  /// What the camera and gallery return; tests may swap in a real picture.
  Uint8List photo = pngBytes;

  @override
  Future<PickedFile?> camera({bool selfie = false}) async {
    picks++;
    return PickedFile(photo, 'image/png');
  }

  @override
  Future<PickedFile?> gallery() => camera();

  @override
  Future<PickedFile?> pdf() async {
    picks++;
    return PickedFile(pdfBytes, 'application/pdf');
  }

  @override
  Future<void> clearCopies() async => clears++;
}
