import Foundation
import SystemExtensions

/// Activates or deactivates the camera extension embedded in this app at
/// Contents/Library/SystemExtensions/. macOS only accepts these requests from the containing app.
final class ExtensionRequestDelegate: NSObject, OSSystemExtensionRequestDelegate {
    func request(
        _ request: OSSystemExtensionRequest,
        actionForReplacingExtension existing: OSSystemExtensionProperties,
        withExtension ext: OSSystemExtensionProperties
    ) -> OSSystemExtensionRequest.ReplacementAction {
        print("Replacing installed version \(existing.bundleShortVersion) (\(existing.bundleVersion)) "
            + "with \(ext.bundleShortVersion) (\(ext.bundleVersion)).")
        return .replace
    }

    func requestNeedsUserApproval(_ request: OSSystemExtensionRequest) {
        print("Waiting for approval in System Settings > General > Login Items & Extensions > Camera Extensions.")
    }

    func request(_ request: OSSystemExtensionRequest, didFinishWithResult result: OSSystemExtensionRequest.Result) {
        switch result {
        case .completed:
            print("Done.")
            exit(0)
        case .willCompleteAfterReboot:
            print("Done; takes effect after a reboot.")
            exit(0)
        @unknown default:
            print("Finished with unknown result \(result.rawValue).")
            exit(1)
        }
    }

    func request(_ request: OSSystemExtensionRequest, didFailWithError error: Error) {
        let code = (error as NSError).code
        if code == OSSystemExtensionError.unsupportedParentBundleLocation.rawValue {
            print("Failed: move this app to /Applications first (or enable system extension developer mode).")
        } else {
            print("Failed: \(error.localizedDescription) (OSSystemExtensionError \(code))")
        }
        exit(1)
    }
}

let usage = "usage: VisionCameraInstaller --install | --uninstall"
let arguments = CommandLine.arguments.dropFirst()
guard arguments.count == 1, let action = arguments.first, ["--install", "--uninstall"].contains(action) else {
    print(usage)
    exit(2)
}
guard let extensionIdentifier = Bundle.main.object(forInfoDictionaryKey: "VisionCameraExtensionIdentifier") as? String
else {
    print("Missing VisionCameraExtensionIdentifier in Info.plist; run this from the built app bundle.")
    exit(1)
}

let request =
    action == "--install"
    ? OSSystemExtensionRequest.activationRequest(forExtensionWithIdentifier: extensionIdentifier, queue: .main)
    : OSSystemExtensionRequest.deactivationRequest(forExtensionWithIdentifier: extensionIdentifier, queue: .main)
let delegate = ExtensionRequestDelegate()
request.delegate = delegate
OSSystemExtensionManager.shared.submitRequest(request)
dispatchMain()
