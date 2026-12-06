import Flutter
import UIKit

@main
@objc class AppDelegate: FlutterAppDelegate, FlutterImplicitEngineDelegate {
  private let secureScreen = SecureScreenGuard()

  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  func didInitializeImplicitFlutterEngine(_ engineBridge: FlutterImplicitEngineBridge) {
    GeneratedPluginRegistrant.register(with: engineBridge.pluginRegistry)
    if let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "SecureScreenGuard") {
      secureScreen.attach(to: registrar.messenger())
    }
  }
}

/// The iOS side of lib/services/secure_window.dart (channel "second_chapter/secure").
///
/// Android's FLAG_SECURE has no public iOS equivalent: iOS cannot block a screenshot. While a protected screen
/// (documents, selfies, photos) is open, this does what iOS allows:
/// - covers the app before iOS takes its app-switcher snapshot, so the photo never shows there;
/// - covers the screen while it is being recorded, mirrored or AirPlayed (UIScreen.isCaptured).
/// See docs/ios.md.
final class SecureScreenGuard {
  private var secure = false
  private var cover: UIView?

  func attach(to messenger: FlutterBinaryMessenger) {
    let channel = FlutterMethodChannel(name: "second_chapter/secure", binaryMessenger: messenger)
    channel.setMethodCallHandler { [weak self] call, result in
      guard let self else { return result(nil) }
      guard call.method == "setSecure" else { return result(FlutterMethodNotImplemented) }
      let args = call.arguments as? [String: Any]
      self.secure = (args?["secure"] as? Bool) == true
      self.update(appActive: UIApplication.shared.applicationState == .active)
      result(nil)
    }

    let center = NotificationCenter.default
    center.addObserver(forName: UIApplication.willResignActiveNotification, object: nil, queue: .main) { [weak self] _ in
      self?.update(appActive: false)
    }
    center.addObserver(forName: UIApplication.didBecomeActiveNotification, object: nil, queue: .main) { [weak self] _ in
      self?.update(appActive: true)
    }
    center.addObserver(forName: UIScreen.capturedDidChangeNotification, object: nil, queue: .main) { [weak self] _ in
      self?.update(appActive: UIApplication.shared.applicationState == .active)
    }
  }

  private func update(appActive: Bool) {
    let captured = keyWindow()?.screen.isCaptured ?? false
    if secure && (!appActive || captured) {
      showCover()
    } else {
      hideCover()
    }
  }

  private func keyWindow() -> UIWindow? {
    UIApplication.shared.connectedScenes
      .compactMap { $0 as? UIWindowScene }
      .flatMap { $0.windows }
      .first { $0.isKeyWindow }
  }

  private func showCover() {
    guard cover == nil, let window = keyWindow() else { return }
    // The page colour of the app (token "bg"), with the system blur on top: no text, so nothing to translate.
    let view = UIVisualEffectView(effect: UIBlurEffect(style: .systemThickMaterialLight))
    view.backgroundColor = UIColor(red: 0xFA / 255, green: 0xF7 / 255, blue: 0xF2 / 255, alpha: 1)
    view.frame = window.bounds
    view.autoresizingMask = [.flexibleWidth, .flexibleHeight]
    view.isAccessibilityElement = false
    window.addSubview(view)
    cover = view
  }

  private func hideCover() {
    cover?.removeFromSuperview()
    cover = nil
  }
}
