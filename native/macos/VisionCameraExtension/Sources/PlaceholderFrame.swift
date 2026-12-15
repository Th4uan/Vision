import CoreMedia
import CoreText
import CoreVideo
import Foundation

/// The frame shown while the Vision app is not writing to the sink. It never changes,
/// so it is rendered once and the same pixel buffer is wrapped for every tick.
struct PlaceholderFrame {
    private let pixelBuffer: CVPixelBuffer
    private let formatDescription: CMVideoFormatDescription

    init?(formatDescription: CMVideoFormatDescription) {
        let dimensions = formatDescription.dimensions
        let attributes: [CFString: Any] = [
            kCVPixelBufferIOSurfacePropertiesKey: [CFString: Any](),
            kCVPixelBufferCGBitmapContextCompatibilityKey: true,
        ]
        var buffer: CVPixelBuffer?
        let status = CVPixelBufferCreate(
            kCFAllocatorDefault, Int(dimensions.width), Int(dimensions.height),
            formatDescription.mediaSubType.rawValue, attributes as CFDictionary, &buffer)
        guard status == kCVReturnSuccess, let buffer, Self.draw(into: buffer) else { return nil }
        self.pixelBuffer = buffer
        self.formatDescription = formatDescription
    }

    func sampleBuffer(presentationTime: CMTime) -> CMSampleBuffer? {
        var timing = CMSampleTimingInfo(
            duration: .invalid, presentationTimeStamp: presentationTime, decodeTimeStamp: .invalid)
        var sampleBuffer: CMSampleBuffer?
        let status = CMSampleBufferCreateReadyWithImageBuffer(
            allocator: kCFAllocatorDefault, imageBuffer: pixelBuffer,
            formatDescription: formatDescription, sampleTiming: &timing, sampleBufferOut: &sampleBuffer)
        return status == noErr ? sampleBuffer : nil
    }

    private static func draw(into buffer: CVPixelBuffer) -> Bool {
        CVPixelBufferLockBaseAddress(buffer, [])
        defer { CVPixelBufferUnlockBaseAddress(buffer, []) }

        let width = CVPixelBufferGetWidth(buffer)
        let height = CVPixelBufferGetHeight(buffer)
        // BGRA in memory is 32-bit little-endian with alpha first.
        guard let context = CGContext(
            data: CVPixelBufferGetBaseAddress(buffer), width: width, height: height,
            bitsPerComponent: 8, bytesPerRow: CVPixelBufferGetBytesPerRow(buffer),
            space: CGColorSpaceCreateDeviceRGB(),
            bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
        else { return false }

        context.setFillColor(CGColor(red: 0.08, green: 0.09, blue: 0.11, alpha: 1))
        context.fill(CGRect(x: 0, y: 0, width: width, height: height))

        let center = CGPoint(x: CGFloat(width) / 2, y: CGFloat(height) / 2)
        drawCentered("Vision", size: 96, opacity: 1, baseline: center.y + 10, centerX: center.x, in: context)
        drawCentered(
            "Waiting for the Vision app…", size: 32, opacity: 0.6, baseline: center.y - 60, centerX: center.x,
            in: context)
        return true
    }

    private static func drawCentered(
        _ text: String, size: CGFloat, opacity: CGFloat, baseline: CGFloat, centerX: CGFloat,
        in context: CGContext
    ) {
        let attributes: [NSAttributedString.Key: Any] = [
            NSAttributedString.Key(kCTFontAttributeName as String): CTFontCreateUIFontForLanguage(
                .system, size, nil) as Any,
            NSAttributedString.Key(kCTForegroundColorAttributeName as String): CGColor(gray: 1, alpha: opacity),
        ]
        let line = CTLineCreateWithAttributedString(NSAttributedString(string: text, attributes: attributes))
        let lineWidth = CTLineGetTypographicBounds(line, nil, nil, nil)
        context.textPosition = CGPoint(x: centerX - lineWidth / 2, y: baseline)
        CTLineDraw(line, context)
    }
}
