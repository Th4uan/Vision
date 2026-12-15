/// Bookkeeping for who is streaming and what the source stream should show.
/// Free of CoreMediaIO so the rules can be checked without an activated extension.
struct FrameRouter {
    /// A sink that stops delivering for this long counts as gone, so readers see the
    /// placeholder instead of a frozen last frame (e.g. the Vision app hung or crashed).
    static let sinkStaleAfterNanoseconds: UInt64 = 500_000_000

    /// Started source streams: apps such as Zoom or FaceTime reading the camera.
    private(set) var sourceClientCount = 0
    /// Started sink streams: the Vision app writing frames.
    private(set) var sinkClientCount = 0
    private var lastSinkFrameAt: UInt64?

    var isSourceActive: Bool { sourceClientCount > 0 }
    var isSinkActive: Bool { sinkClientCount > 0 }

    mutating func sourceStarted() {
        sourceClientCount += 1
    }

    mutating func sourceStopped() {
        sourceClientCount = max(0, sourceClientCount - 1)
    }

    mutating func sinkStarted() {
        sinkClientCount += 1
    }

    mutating func sinkStopped() {
        sinkClientCount = max(0, sinkClientCount - 1)
        if !isSinkActive {
            lastSinkFrameAt = nil
        }
    }

    /// Records a frame taken from the sink and returns whether to forward it to the source stream.
    mutating func sinkFrameReceived(at now: UInt64) -> Bool {
        lastSinkFrameAt = now
        return isSourceActive
    }

    /// Whether the placeholder frame should be sent on the frame tick at `now`.
    func isPlaceholderDue(at now: UInt64) -> Bool {
        guard isSourceActive else { return false }
        guard isSinkActive, let lastSinkFrameAt else { return true }
        return now >= lastSinkFrameAt + Self.sinkStaleAfterNanoseconds
    }
}
