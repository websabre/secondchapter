import 'dart:typed_data';

import 'package:file_picker/file_picker.dart' as fp;
import 'package:image_picker/image_picker.dart';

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
    if (x == null) return null;
    final bytes = await x.readAsBytes();
    final png = bytes.length > 4 && bytes[0] == 0x89 && bytes[1] == 0x50;
    return PickedFile(bytes, png ? 'image/png' : 'image/jpeg');
  }

  @override
  Future<PickedFile?> pdf() async {
    final files = await fp.FilePicker.pickFiles(type: fp.FileType.custom, allowedExtensions: const ['pdf']);
    if (files.isEmpty) return null;
    return PickedFile(await files.first.readAsBytes(), 'application/pdf');
  }
}

class FakeDocumentPicker implements DocumentPicker {
  static final Uint8List pdfBytes = Uint8List.fromList('%PDF-1.4 test'.codeUnits);
  static final Uint8List pngBytes = Uint8List.fromList([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1]);

  int picks = 0;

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
}
