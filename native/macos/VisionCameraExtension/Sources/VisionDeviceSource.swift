import CoreMediaIO
import Foundation
import IOKit.audio
import os.log

/// The "Vision" camera. Frames the Vision app writes into the sink stream are forwarded to
/// the source stream that Zoom, FaceTime, browsers, etc. read; the placeholder fills the gaps.
final class VisionDeviceSource: NSObject, CMIOExtensionDeviceSource {
    private(set) var device: CMIOExtensionDevice!
    private var source: VisionStream!
    private var sink: VisionStream!

    private let placeholder: PlaceholderFrame
    private let frameInterval: Double
    /// Serializes all router and timer state; CoreMediaIO calls in on queues of its own.
    private let queue = DispatchQueue(label: "io.github.th4uan.vision.camera-extension.device", qos: .userInteractive)
    private var router = FrameRouter()
    private var placeholderTimer: DispatchSourceTimer?
    private var consumeTimer: DispatchSourceTimer?

    init(formatDescription: CMVideoFormatDescription) {
        guard let placeholder = PlaceholderFrame(formatDescription: formatDescription) else {
            fatalError("Unable to render the placeholder frame")
        }
        self.placeholder = placeholder
        frameInterval = 1 / Double(VisionCameraContract.frameRate)
        super.init()

        device = CMIOExtensionDevice(
            localizedName: VisionCameraContract.deviceName, deviceID: VisionCameraContract.deviceUID,
            legacyDeviceID: nil, source: self)

        let frameDuration = CMTime(value: 1, timescale: VisionCameraContract.frameRate)
        let format = CMIOExtensionStreamFormat(
            formatDescription: formatDescription, maxFrameDuration: frameDuration,
            minFrameDuration: frameDuration, validFrameDurations: nil)

        source = VisionStream(
            localizedName: "Vision", streamID: VisionCameraContract.sourceStreamUID, direction: .source,
            format: format,
            onStart: { [unowned self] _ in queue.sync { sourceStarted() } },
            onStop: { [unowned self] in queue.sync { sourceStopped() } })
        sink = VisionStream(
            localizedName: "Vision Sink", streamID: VisionCameraContract.sinkStreamUID, direction: .sink,
            format: format,
            onStart: { [unowned self] client in queue.sync { sinkStarted(client: client) } },
            onStop: { [unowned self] in queue.sync { sinkStopped() } })

        // Order matters: OBS-style sink clients take the second stream of the device as the sink.
        do {
            try device.addStream(source.stream)
            try device.addStream(sink.stream)
        } catch {
            fatalError("Failed to add streams: \(error.localizedDescription)")
        }
    }

    var availableProperties: Set<CMIOExtensionProperty> {
        [.deviceTransportType, .deviceModel]
    }

    func deviceProperties(forProperties properties: Set<CMIOExtensionProperty>) throws
        -> CMIOExtensionDeviceProperties
    {
        let deviceProperties = CMIOExtensionDeviceProperties(dictionary: [:])
        if properties.contains(.deviceTransportType) {
            deviceProperties.transportType = kIOAudioDeviceTransportTypeVirtual
        }
        if properties.contains(.deviceModel) {
            deviceProperties.model = "Vision Virtual Camera"
        }
        return deviceProperties
    }

    func setDeviceProperties(_ deviceProperties: CMIOExtensionDeviceProperties) throws {}

    // MARK: - Stream lifecycle (on `queue`)

    private func sourceStarted() {
        router.sourceStarted()
        if placeholderTimer == nil {
            placeholderTimer = makeTimer(interval: frameInterval) { [unowned self] in sendPlaceholderIfDue() }
        }
    }

    private func sourceStopped() {
        router.sourceStopped()
        if !router.isSourceActive {
            placeholderTimer?.cancel()
            placeholderTimer = nil
        }
    }

    private func sinkStarted(client: CMIOExtensionClient?) {
        guard let client else {
            os_log(.error, "Sink stream started without an authorized client")
            return
        }
        router.sinkStarted()
        consumeTimer?.cancel()
        // CoreMediaIO has no "buffer available" callback for sinks, so poll; three polls per
        // frame keep the added latency well under one frame (same approach as OBS).
        consumeTimer = makeTimer(interval: frameInterval / 3) { [unowned self] in consumeSinkBuffer(from: client) }
    }

    private func sinkStopped() {
        router.sinkStopped()
        if !router.isSinkActive {
            consumeTimer?.cancel()
            consumeTimer = nil
        }
    }

    // MARK: - Frames (on `queue`)

    private func sendPlaceholderIfDue() {
        let now = CMClockGetTime(CMClockGetHostTimeClock())
        guard router.isPlaceholderDue(at: now.nanoseconds),
            let sampleBuffer = placeholder.sampleBuffer(presentationTime: now)
        else { return }
        source.stream.send(sampleBuffer, discontinuity: [], hostTimeInNanoseconds: now.nanoseconds)
    }

    private func consumeSinkBuffer(from client: CMIOExtensionClient) {
        sink.stream.consumeSampleBuffer(from: client) { [weak self] sampleBuffer, sequenceNumber, _, _, _ in
            guard let self, let sampleBuffer else { return }
            queue.async { self.forward(sampleBuffer, sequenceNumber: sequenceNumber) }
        }
    }

    private func forward(_ sampleBuffer: CMSampleBuffer, sequenceNumber: UInt64) {
        let now = CMClockGetTime(CMClockGetHostTimeClock()).nanoseconds
        if router.sinkFrameReceived(at: now) {
            source.stream.send(
                sampleBuffer, discontinuity: [],
                hostTimeInNanoseconds: sampleBuffer.presentationTimeStamp.nanoseconds)
        }
        // Tells the writer the buffer was used so its queue drains even when nobody is reading.
        sink.stream.notifyScheduledOutputChanged(
            CMIOExtensionScheduledOutput(sequenceNumber: sequenceNumber, hostTimeInNanoseconds: now))
    }

    private func makeTimer(interval: Double, handler: @escaping () -> Void) -> DispatchSourceTimer {
        let timer = DispatchSource.makeTimerSource(flags: .strict, queue: queue)
        timer.schedule(deadline: .now(), repeating: interval, leeway: .milliseconds(1))
        timer.setEventHandler(handler: handler)
        timer.resume()
        return timer
    }
}

extension CMTime {
    fileprivate var nanoseconds: UInt64 {
        UInt64(clamping: CMTimeConvertScale(self, timescale: 1_000_000_000, method: .default).value)
    }
}
