import CoreVideo
import Foundation

/// The values the Vision app's sink client relies on to find and feed this device.
/// Mirrored in ../contract.json for the C# side; the checks in Tests/ fail the build if they drift.
enum VisionCameraContract {
    static let deviceName = "Vision"
    static let deviceUID = UUID(uuidString: "27BE6D1F-1227-4A4B-9CD9-B3324810BAF7")!
    static let sourceStreamUID = UUID(uuidString: "B7867472-E155-4E1B-ACFD-043C3C725928")!
    static let sinkStreamUID = UUID(uuidString: "DA55B9A9-EFD4-4131-B236-8CE6781832DE")!

    static let width: Int32 = 1280
    static let height: Int32 = 720
    static let frameRate: Int32 = 30
    /// Same format the OBS camera extension advertises, so one C# code path serves both targets.
    static let pixelFormat: OSType = kCVPixelFormatType_32BGRA
}
