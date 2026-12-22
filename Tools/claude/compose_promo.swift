// Usage: swift Tools/claude/compose_promo.swift <frames root> <edit list> <out.mp4>
// Cuts the TrailerRecorder frame folders into one promo video (1080p30 H.264, no audio): crossfades between shots,
// the game title over the opening shot, a bilingual caption per shot (lower left) and a closing title card.
// The edit list format is described at the top of Tools/claude/promo_edit.txt.
import AVFoundation
import AppKit
import ImageIO

let args = CommandLine.arguments
guard args.count >= 4 else { print("usage: compose_promo <frames root> <edit list> <out.mp4>"); exit(1) }
let root = URL(fileURLWithPath: args[1])
let out = URL(fileURLWithPath: args[3])
let W = 1920, H = 1080, fps: Int32 = 30
let fade = 15            // crossfade frames
let capFade = 12         // caption fade frames
let titleFrames = 135    // title over the first shot
let endFrames = 105      // closing card

struct Shot { var dir: String; var start: Int; var count: Int; var zh: String; var en: String; var offset = 0 }
var shots: [Shot] = []
var withTitle = false, withEnd = false
for raw in try String(contentsOfFile: args[2], encoding: .utf8).split(separator: "\n") {
    let line = raw.trimmingCharacters(in: .whitespaces)
    if line.isEmpty || line.hasPrefix("#") { continue }
    if line == "title" { withTitle = true; continue }
    if line == "end" { withEnd = true; continue }
    let f = line.split(separator: "|", omittingEmptySubsequences: false).map(String.init)
    guard f.count >= 3, let s = Int(f[1]), let c = Int(f[2]) else { print("bad line: \(line)"); exit(1) }
    shots.append(Shot(dir: f[0], start: s, count: c, zh: f.count > 3 ? f[3] : "", en: f.count > 4 ? f[4] : ""))
}
guard !shots.isEmpty else { print("no shots"); exit(1) }
var cursor = 0
for i in shots.indices { shots[i].offset = cursor; cursor += shots[i].count - fade }
let videoEnd = cursor + fade
let total = videoEnd + (withEnd ? endFrames - fade : 0)

func frameURL(_ s: Shot, _ local: Int) -> URL {
    let n = min(max(s.start + local, 0), s.start + s.count - 1)
    return root.appendingPathComponent(s.dir).appendingPathComponent(String(format: "f_%04d.jpg", n))
}
func loadImage(_ url: URL) -> CGImage? {
    guard let src = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
    return CGImageSourceCreateImageAtIndex(src, 0, nil)
}
func ramp(_ x: Int, _ len: Int) -> CGFloat { CGFloat(min(max(Double(x) / Double(len), 0), 1)) }
func smooth(_ a: CGFloat) -> CGFloat { a * a * (3 - 2 * a) }

let shadow = NSShadow()
shadow.shadowColor = NSColor(white: 0, alpha: 0.75)
shadow.shadowBlurRadius = 10
shadow.shadowOffset = NSSize(width: 0, height: -2)
func font(_ size: CGFloat, bold: Bool) -> NSFont {
    NSFont(name: bold ? "PingFangSC-Semibold" : "PingFangSC-Regular", size: size) ?? (bold ? .boldSystemFont(ofSize: size) : .systemFont(ofSize: size))
}
func text(_ s: String, _ size: CGFloat, bold: Bool, alpha: CGFloat, color: NSColor = .white, kern: CGFloat = 0) -> NSAttributedString {
    NSAttributedString(string: s, attributes: [.font: font(size, bold: bold), .foregroundColor: color.withAlphaComponent(alpha),
                                               .shadow: shadow, .kern: kern])
}
func drawCentered(_ a: NSAttributedString, y: CGFloat) {
    let sz = a.size()
    a.draw(at: NSPoint(x: (CGFloat(W) - sz.width) / 2, y: y))
}
let accent = NSColor(red: 1.0, green: 0.55, blue: 0.72, alpha: 1)

try? FileManager.default.removeItem(at: out)
let writer = try AVAssetWriter(outputURL: out, fileType: .mp4)
let input = AVAssetWriterInput(mediaType: .video, outputSettings: [
    AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: W, AVVideoHeightKey: H,
    AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 16_000_000, AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel],
])
input.expectsMediaDataInRealTime = false
let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: [
    kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32ARGB, kCVPixelBufferWidthKey as String: W, kCVPixelBufferHeightKey as String: H,
])
writer.add(input)
writer.startWriting()
writer.startSession(atSourceTime: .zero)
let full = CGRect(x: 0, y: 0, width: W, height: H)

for t in 0..<total {
    autoreleasepool {
        while !input.isReadyForMoreMediaData { Thread.sleep(forTimeInterval: 0.005) }
        var pb: CVPixelBuffer?
        CVPixelBufferPoolCreatePixelBuffer(nil, adaptor.pixelBufferPool!, &pb)
        guard let buf = pb else { return }
        CVPixelBufferLockBaseAddress(buf, [])
        let ctx = CGContext(data: CVPixelBufferGetBaseAddress(buf), width: W, height: H, bitsPerComponent: 8,
                            bytesPerRow: CVPixelBufferGetBytesPerRow(buf), space: CGColorSpaceCreateDeviceRGB(),
                            bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue)!
        ctx.setFillColor(NSColor.black.cgColor)
        ctx.fill(full)
        ctx.interpolationQuality = .high

        // Shots: each one fades in over the previous one.
        var captionAlpha: [(Shot, CGFloat)] = []
        for (i, s) in shots.enumerated() where t >= s.offset && t < s.offset + s.count {
            let local = t - s.offset
            var a: CGFloat = i == 0 ? smooth(ramp(local, fade)) : smooth(ramp(local, fade))
            if i == 0 && !withTitle { a = smooth(ramp(local, fade)) }
            if let img = loadImage(frameURL(s, local)) {
                ctx.setAlpha(a)
                ctx.draw(img, in: full)
                ctx.setAlpha(1)
            }
            if !s.zh.isEmpty {
                let inA = ramp(local - fade / 2, capFade), outA = ramp(s.count - fade - local, capFade)
                captionAlpha.append((s, smooth(min(inA, outA))))
            }
        }
        // Fade the picture to black before the closing card.
        if withEnd && t >= videoEnd - fade * 2 {
            ctx.setFillColor(NSColor(white: 0, alpha: smooth(ramp(t - (videoEnd - fade * 2), fade * 2))).cgColor)
            ctx.fill(full)
        }

        NSGraphicsContext.current = NSGraphicsContext(cgContext: ctx, flipped: false)
        // Captions, lower left, with a soft dark band for legibility.
        for (s, a) in captionAlpha where a > 0.01 {
            let grad = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(),
                                  colors: [NSColor(white: 0, alpha: 0.45 * a).cgColor, NSColor(white: 0, alpha: 0).cgColor] as CFArray,
                                  locations: [0, 1])!
            ctx.drawLinearGradient(grad, start: CGPoint(x: 0, y: 0), end: CGPoint(x: 0, y: 260), options: [])
            ctx.setFillColor(accent.withAlphaComponent(a).cgColor)
            ctx.fill(CGRect(x: 96, y: 122, width: 8, height: 64))
            text(s.zh, 54, bold: true, alpha: a).draw(at: NSPoint(x: 124, y: 126))
            if !s.en.isEmpty { text(s.en, 28, bold: false, alpha: a * 0.9, kern: 1).draw(at: NSPoint(x: 126, y: 86)) }
        }
        // Title over the opening shot.
        if withTitle && t < titleFrames + fade {
            let a = smooth(min(ramp(t - 10, 20), ramp(titleFrames + fade - t, 20)))
            if a > 0.01 {
                let grad = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(),
                                      colors: [NSColor(white: 0, alpha: 0).cgColor, NSColor(white: 0, alpha: 0.4 * a).cgColor, NSColor(white: 0, alpha: 0).cgColor] as CFArray,
                                      locations: [0, 0.5, 1])!
                // Upper third (the sky), clear of the gate's name stone.
                ctx.drawLinearGradient(grad, start: CGPoint(x: 0, y: 700), end: CGPoint(x: 0, y: 1080), options: [])
                drawCentered(text("药不要上课", 130, bold: true, alpha: a, kern: 12), y: 860)
                drawCentered(text("CAMPUS  Rx", 46, bold: false, alpha: a * 0.95, color: accent, kern: 14), y: 795)
                drawCentered(text("在南方药科大学的四年 · Four years at Nanfang Pharmaceutical University", 26, bold: false, alpha: a * 0.85), y: 752)
            }
        }
        // Closing card.
        if withEnd && t >= videoEnd - fade {
            let a = smooth(min(ramp(t - videoEnd, 20), ramp(total - t, 12)))
            drawCentered(text("药不要上课", 120, bold: true, alpha: a, kern: 10), y: 560)
            drawCentered(text("CAMPUS  Rx", 46, bold: false, alpha: a, color: accent, kern: 12), y: 490)
            drawCentered(text("上课 · 实验 · 社团 · 军训 · 樱花季 · 毕业", 34, bold: false, alpha: a * 0.9), y: 400)
            drawCentered(text("支持中英双语  ·  Chinese & English", 30, bold: false, alpha: a * 0.85, color: accent), y: 345)
            drawCentered(text("敬请期待  ·  Coming soon", 30, bold: false, alpha: a * 0.75), y: 290)
        }
        NSGraphicsContext.current = nil

        CVPixelBufferUnlockBaseAddress(buf, [])
        adaptor.append(buf, withPresentationTime: CMTime(value: CMTimeValue(t), timescale: fps))
        if t % 150 == 0 { print("frame \(t)/\(total)") }
    }
}
input.markAsFinished()
let done = DispatchSemaphore(value: 0)
writer.finishWriting { done.signal() }
done.wait()
print(writer.status == .completed ? String(format: "OK %@ (%d frames, %.1f s)", out.path, total, Double(total) / Double(fps))
                                  : "FAILED \(writer.error?.localizedDescription ?? "")")
