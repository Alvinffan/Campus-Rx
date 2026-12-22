// Usage: swift Tools/claude/add_audio.swift <video.mp4> <music.wav> <out.mp4>
// Puts a soundtrack under a silent video: the music is encoded to AAC, the video track is copied as is
// (no re-encode), and the result is cut to the video's length.
import AVFoundation

let args = CommandLine.arguments
guard args.count >= 4 else { print("usage: add_audio <video.mp4> <music.wav> <out.mp4>"); exit(1) }
let videoURL = URL(fileURLWithPath: args[1]), musicURL = URL(fileURLWithPath: args[2]), outURL = URL(fileURLWithPath: args[3])

func export(_ session: AVAssetExportSession) {
    let done = DispatchSemaphore(value: 0)
    session.exportAsynchronously { done.signal() }
    done.wait()
    if session.status != .completed { print("FAILED \(session.error?.localizedDescription ?? "")"); exit(1) }
}

// 1. WAV → AAC (.m4a), so the MP4 can take it without re-encoding the video.
let m4a = URL(fileURLWithPath: NSTemporaryDirectory()).appendingPathComponent("promo_music.m4a")
try? FileManager.default.removeItem(at: m4a)
let toAac = AVAssetExportSession(asset: AVURLAsset(url: musicURL), presetName: AVAssetExportPresetAppleM4A)!
toAac.outputURL = m4a
toAac.outputFileType = .m4a
export(toAac)

// 2. Video track + music track, passthrough.
let video = AVURLAsset(url: videoURL), music = AVURLAsset(url: m4a)
let comp = AVMutableComposition()
let duration = video.duration
guard let vSrc = video.tracks(withMediaType: .video).first, let aSrc = music.tracks(withMediaType: .audio).first else {
    print("FAILED missing track"); exit(1)
}
let vDst = comp.addMutableTrack(withMediaType: .video, preferredTrackID: kCMPersistentTrackID_Invalid)!
try vDst.insertTimeRange(CMTimeRange(start: .zero, duration: duration), of: vSrc, at: .zero)
vDst.preferredTransform = vSrc.preferredTransform
let aDst = comp.addMutableTrack(withMediaType: .audio, preferredTrackID: kCMPersistentTrackID_Invalid)!
try aDst.insertTimeRange(CMTimeRange(start: .zero, duration: CMTimeMinimum(duration, music.duration)), of: aSrc, at: .zero)

try? FileManager.default.removeItem(at: outURL)
let mux = AVAssetExportSession(asset: comp, presetName: AVAssetExportPresetPassthrough)!
mux.outputURL = outURL
mux.outputFileType = .mp4
export(mux)
print(String(format: "OK %@ (%.1f s)", outURL.path, CMTimeGetSeconds(duration)))
