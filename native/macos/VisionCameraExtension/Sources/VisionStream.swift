import CoreMediaIO
import Foundation

/// One stream of the Vision device. The device owns two: a source that camera apps read,
/// and a sink the Vision app writes into. Start/stop are reported to the owning device.
final class VisionStream: NSObject, CMIOExtensionStreamSource {
    private(set) var stream: CMIOExtensionStream!
    private let format: CMIOExtensionStreamFormat
    private let onStart: (CMIOExtensionClient?) -> Void
    private let onStop: () -> Void
    /// The client sink buffers are consumed from; only meaningful for the sink.
    private var authorizedClient: CMIOExtensionClient?

    init(
        localizedName: String, streamID: UUID, direction: CMIOExtensionStream.Direction,
        format: CMIOExtensionStreamFormat,
        onStart: @escaping (CMIOExtensionClient?) -> Void, onStop: @escaping () -> Void
    ) {
        self.format = format
        self.onStart = onStart
        self.onStop = onStop
        super.init()
        stream = CMIOExtensionStream(
            localizedName: localizedName, streamID: streamID, direction: direction, clockType: .hostTime,
            source: self)
    }

    var formats: [CMIOExtensionStreamFormat] { [format] }

    var availableProperties: Set<CMIOExtensionProperty> {
        var properties: Set<CMIOExtensionProperty> = [.streamActiveFormatIndex, .streamFrameDuration]
        if stream.direction == .sink {
            properties.formUnion([.streamSinkBufferQueueSize, .streamSinkBuffersRequiredForStartup])
        }
        return properties
    }

    func streamProperties(forProperties properties: Set<CMIOExtensionProperty>) throws
        -> CMIOExtensionStreamProperties
    {
        let streamProperties = CMIOExtensionStreamProperties(dictionary: [:])
        if properties.contains(.streamActiveFormatIndex) {
            streamProperties.activeFormatIndex = 0
        }
        if properties.contains(.streamFrameDuration) {
            streamProperties.frameDuration = format.minFrameDuration
        }
        // A one-deep sink queue keeps latency at a single frame; the writer drops rather than lags.
        if properties.contains(.streamSinkBufferQueueSize) {
            streamProperties.sinkBufferQueueSize = 1
        }
        if properties.contains(.streamSinkBuffersRequiredForStartup) {
            streamProperties.sinkBuffersRequiredForStartup = 1
        }
        return streamProperties
    }

    /// There is a single format and a fixed frame rate, so there is nothing a client can change.
    func setStreamProperties(_ streamProperties: CMIOExtensionStreamProperties) throws {}

    func authorizedToStartStream(for client: CMIOExtensionClient) -> Bool {
        authorizedClient = client
        return true
    }

    func startStream() throws {
        onStart(authorizedClient)
    }

    func stopStream() throws {
        onStop()
    }
}
