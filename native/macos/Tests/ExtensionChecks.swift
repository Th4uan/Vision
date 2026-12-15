import CoreVideo
import Foundation

/// Plain checks (no XCTest with Command Line Tools) for the extension's pure logic and for
/// contract.json matching VisionCameraContract. Usage: ExtensionChecks <path to contract.json>
@main
enum ExtensionChecks {
    nonisolated(unsafe) static var failures = 0

    static func expect(_ condition: Bool, _ description: String, line: Int = #line) {
        if !condition {
            failures += 1
            print("FAIL (line \(line)): \(description)")
        }
    }

    static func main() throws {
        guard CommandLine.arguments.count == 2 else {
            print("usage: ExtensionChecks <contract.json>")
            exit(2)
        }
        checkPlaceholderWithoutSink()
        checkForwardingAndStaleSink()
        checkCountsNeverGoNegative()
        try checkContract(at: URL(fileURLWithPath: CommandLine.arguments[1]))

        if failures > 0 {
            print("\(failures) check(s) failed")
            exit(1)
        }
        print("All extension checks passed")
    }

    static func checkPlaceholderWithoutSink() {
        var router = FrameRouter()
        expect(!router.isPlaceholderDue(at: 0), "no placeholder while nobody reads")
        router.sourceStarted()
        expect(router.isPlaceholderDue(at: 0), "placeholder once a reader starts and no sink is connected")
        router.sinkStarted()
        expect(router.isPlaceholderDue(at: 0), "placeholder until the sink delivers its first frame")
        router.sourceStopped()
        expect(!router.isPlaceholderDue(at: 0), "no placeholder after the last reader stops")
    }

    static func checkForwardingAndStaleSink() {
        let stale = FrameRouter.sinkStaleAfterNanoseconds
        var router = FrameRouter()
        router.sinkStarted()
        expect(!router.sinkFrameReceived(at: 100), "sink frames are dropped while nobody reads")

        router.sourceStarted()
        expect(router.sinkFrameReceived(at: 1_000), "sink frames are forwarded once a reader starts")
        expect(!router.isPlaceholderDue(at: 1_000 + stale - 1), "no placeholder while the sink is fresh")
        expect(router.isPlaceholderDue(at: 1_000 + stale), "placeholder once the sink goes stale")

        _ = router.sinkFrameReceived(at: 1_000 + stale)
        expect(!router.isPlaceholderDue(at: 1_000 + stale), "a new sink frame clears the stale state")

        router.sinkStopped()
        expect(router.isPlaceholderDue(at: 1_000 + stale), "placeholder right after the sink stops")
    }

    static func checkCountsNeverGoNegative() {
        var router = FrameRouter()
        router.sourceStarted()
        router.sourceStarted()
        router.sourceStopped()
        expect(router.sourceClientCount == 1 && router.isSourceActive, "one of two readers still active")
        router.sourceStopped()
        router.sourceStopped()
        router.sinkStopped()
        expect(router.sourceClientCount == 0 && router.sinkClientCount == 0, "unbalanced stops clamp at zero")
    }

    struct Contract: Decodable {
        let deviceName: String
        let deviceUID: UUID
        let sourceStreamUID: UUID
        let sinkStreamUID: UUID
        let sourceStreamIndex: Int
        let sinkStreamIndex: Int
        let width: Int32
        let height: Int32
        let frameRate: Int32
        let pixelFormat: String
        let pixelFormatCode: UInt32
    }

    static func checkContract(at url: URL) throws {
        let contract = try JSONDecoder().decode(Contract.self, from: Data(contentsOf: url))
        let fourCC = withUnsafeBytes(of: VisionCameraContract.pixelFormat.bigEndian) { String(decoding: $0, as: UTF8.self) }

        expect(contract.deviceName == VisionCameraContract.deviceName, "deviceName matches")
        expect(contract.deviceUID == VisionCameraContract.deviceUID, "deviceUID matches")
        expect(contract.sourceStreamUID == VisionCameraContract.sourceStreamUID, "sourceStreamUID matches")
        expect(contract.sinkStreamUID == VisionCameraContract.sinkStreamUID, "sinkStreamUID matches")
        expect(contract.sourceStreamIndex == 0 && contract.sinkStreamIndex == 1, "streams are added source, then sink")
        expect(contract.width == VisionCameraContract.width, "width matches")
        expect(contract.height == VisionCameraContract.height, "height matches")
        expect(contract.frameRate == VisionCameraContract.frameRate, "frameRate matches")
        expect(contract.pixelFormat == fourCC, "pixelFormat FourCC matches (\(fourCC))")
        expect(contract.pixelFormatCode == VisionCameraContract.pixelFormat, "pixelFormatCode matches")
    }
}
