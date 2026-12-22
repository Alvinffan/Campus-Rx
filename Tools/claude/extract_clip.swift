// Usage: swift Tools/claude/extract_clip.swift <video> <out dir> <start sec> <duration sec> [cropTop cropBottom]
// Cuts a stretch of a screen recording into 1920x1080 JPG frames at 30 fps (f_0000.jpg…), the same layout as the
// TrailerRecorder folders, so compose_promo.swift can use it. cropTop / cropBottom are pixel rows of the source
// (from the top) that bound the game view; the crop is centred horizontally to 16:9.
import AVFoundation
import AppKit

let a = CommandLine.arguments
guard a.count >= 5 else { print("usage: extract_clip <video> <out dir> <start> <duration> [cropTop cropBottom]"); exit(1) }
let asset = AVURLAsset(url: URL(fileURLWithPath: a[1]))
let outDir = URL(fileURLWithPath: a[2])
let start = Double(a[3])!, duration = Double(a[4])!
try? FileManager.default.removeItem(at: outDir)
try FileManager.default.createDirectory(at: outDir, withIntermediateDirectories: true)

guard let track = asset.tracks(withMediaType: .video).first else { print("no video track"); exit(1) }
let srcW = Int(track.naturalSize.width), srcH = Int(track.naturalSize.height)
let top = a.count > 6 ? Int(a[5])! : 0, bottom = a.count > 6 ? Int(a[6])! : srcH
var cropH = bottom - top, cropW = Int(Double(cropH) * 16.0 / 9.0)
if cropW > srcW { cropW = srcW; cropH = Int(Double(cropW) * 9.0 / 16.0) }
let crop = CGRect(x: (srcW - cropW) / 2, y: top + (bottom - top - cropH) / 2, width: cropW, height: cropH)

let reader = try AVAssetReader(asset: asset)
reader.timeRange = CMTimeRange(start: CMTime(seconds: max(0, start - 0.5), preferredTimescale: 600),
                               duration: CMTime(seconds: duration + 1.0, preferredTimescale: 600))
let output = AVAssetReaderTrackOutput(track: track, outputSettings: [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA])
reader.add(output)
reader.startReading()

let ciContext = CIContext()
let fps = 30.0, total = Int(duration * fps)
var written = 0
var last: CGImage?
func write(_ img: CGImage, _ i: Int) {
    let ctx = CGContext(data: nil, width: 1920, height: 1080, bitsPerComponent: 8, bytesPerRow: 0, space: CGColorSpaceCreateDeviceRGB(),
                        bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue)!
    ctx.interpolationQuality = .high
    ctx.draw(img, in: CGRect(x: 0, y: 0, width: 1920, height: 1080))
    let rep = NSBitmapImageRep(cgImage: ctx.makeImage()!)
    try! rep.representation(using: .jpeg, properties: [.compressionFactor: 0.92])!
        .write(to: outDir.appendingPathComponent(String(format: "f_%04d.jpg", i)))
}
// Each output frame i (time start + i/30) shows the latest source frame at or before that time.
while written < total, let sample = output.copyNextSampleBuffer() {
    autoreleasepool {
        let t = CMTimeGetSeconds(CMSampleBufferGetPresentationTimeStamp(sample))
        guard let buf = CMSampleBufferGetImageBuffer(sample) else { return }
        // CoreImage has a bottom-left origin: flip the crop's y.
        let ci = CIImage(cvPixelBuffer: buf)
        let rect = CGRect(x: crop.minX, y: CGFloat(srcH) - crop.maxY, width: crop.width, height: crop.height)
        guard let img = ciContext.createCGImage(ci, from: rect) else { return }
        while written < total && start + Double(written) / fps < t {
            if let prev = last { write(prev, written) } else { write(img, written) }
            written += 1
        }
        last = img
    }
}
while written < total, let prev = last { write(prev, written); written += 1 }
print("OK \(outDir.lastPathComponent): \(written) frames, crop \(Int(crop.width))x\(Int(crop.height)) from \(srcW)x\(srcH)")
