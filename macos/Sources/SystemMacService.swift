import Cocoa
import ApplicationServices

public final class RinSystemMacService {
    /// Single Source of Truth: dynamically read from Info.plist stamped from root VERSION file!
    public static let version: String = (Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String) ?? "2.10.0"
    public static let buildDate: String = (Bundle.main.infoDictionary?["RinBuildDate"] as? String) ?? "Dec 14 2026"
    public static let copyrightNotice = "Copyright © Tiến Phạm"
    public static let facebookUrl = "https://www.facebook.com/rinnpham.81/"
    public static let githubUrl = "https://github.com/RinPT95/RinKey"
    public static let donateAccount = "6696669669"
    public static let donateBank = "MB Bank"
    public static let brandColorVietnamese = "#16A34A"
    public static let brandColorEnglish = "#DC2626"

    private static let launchAgentLabel = "vn.rinkey.mac"
    private static let wavVietnamese: Data = synthesizeDualToneWav(f1: 880, f2: 1175, ms1: 40, ms2: 48, volume: 0.20)
    private static let wavEnglish: Data = synthesizeDualToneWav(f1: 587, f2: 440, ms1: 40, ms2: 48, volume: 0.18)

    // Pre-cached Retina menu bar badges & NSSound instances (zero allocation on app switch / V-E toggle!)
    private static let cachedBadgeV: NSImage = renderStatusBadgeImage(isVietnamese: true, hexColor: brandColorVietnamese)
    private static let cachedBadgeE: NSImage = renderStatusBadgeImage(isVietnamese: false, hexColor: brandColorEnglish)
    private static let cachedSoundV: NSSound? = NSSound(data: wavVietnamese)
    private static let cachedSoundE: NSSound? = NSSound(data: wavEnglish)

    public static var launchAgentURL: URL {
        let home = FileManager.default.homeDirectoryForCurrentUser
        return home.appendingPathComponent("Library/LaunchAgents/\(launchAgentLabel).plist")
    }

    public static func isAccessibilityTrusted(prompt: Bool = false) -> Bool {
        let key = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
        let opts = [key: prompt] as CFDictionary
        return AXIsProcessTrustedWithOptions(opts)
    }

    public static func openAccessibilityPreferences() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
            NSWorkspace.shared.open(url)
        }
    }

    public static func isLaunchAtLoginEnabled() -> Bool {
        return FileManager.default.fileExists(atPath: launchAgentURL.path)
    }

    /// Universal macOS 10.15–15+ LaunchAgent login item (silent background launch, no mini popup!).
    @discardableResult
    public static func setLaunchAtLogin(_ enabled: Bool) -> Bool {
        let fm = FileManager.default
        let url = launchAgentURL
        if !enabled {
            if fm.fileExists(atPath: url.path) {
                try? fm.removeItem(at: url)
            }
            return true
        }

        let execPath = Bundle.main.executablePath ?? CommandLine.arguments[0]
        let dir = url.deletingLastPathComponent()
        try? fm.createDirectory(at: dir, withIntermediateDirectories: true, attributes: nil)

        let plist: [String: Any] = [
            "Label": launchAgentLabel,
            "ProgramArguments": [execPath, "--minimized"],
            "RunAtLoad": true,
            "KeepAlive": false,
            "ProcessType": "Interactive"
        ]
        do {
            let data = try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
            try data.write(to: url, options: .atomic)
            return true
        } catch {
            return false
        }
    }

    public static func playSwitchTone(vietnamese: Bool) {
        DispatchQueue.main.async {
            let sound = vietnamese ? cachedSoundV : cachedSoundE
            sound?.stop()
            sound?.play()
        }
    }

    /// Returns cached Retina menu bar icon: Green "V" (#16A34A) or Red "E" (#DC2626).
    public static func makeStatusBadgeImage(isVietnamese: Bool, hexColor: String) -> NSImage {
        if isVietnamese && hexColor.caseInsensitiveCompare(brandColorVietnamese) == .orderedSame {
            return cachedBadgeV
        }
        if !isVietnamese && hexColor.caseInsensitiveCompare(brandColorEnglish) == .orderedSame {
            return cachedBadgeE
        }
        return renderStatusBadgeImage(isVietnamese: isVietnamese, hexColor: hexColor)
    }

    private static func renderStatusBadgeImage(isVietnamese: Bool, hexColor: String) -> NSImage {
        let size = NSSize(width: 21, height: 18)
        let img = NSImage(size: size, flipped: false) { rect in
            let baseColor = colorFromHex(hexColor, fallback: isVietnamese ? NSColor.systemGreen : NSColor.systemRed)
            let insetRect = rect.insetBy(dx: 0.9, dy: 0.8)
            let path = NSBezierPath(roundedRect: insetRect, xRadius: 5.5, yRadius: 5.5)

            // Liquid Glass gradient core (brighter top-left to deeper bottom-right)
            let topColor = baseColor.blended(withFraction: 0.24, of: .white) ?? baseColor
            let botColor = baseColor.blended(withFraction: 0.16, of: .black) ?? baseColor
            if let grad = NSGradient(starting: topColor, ending: botColor) {
                grad.draw(in: path, angle: -65)
            } else {
                baseColor.setFill()
                path.fill()
            }

            // Upper lens dome sheen
            NSGraphicsContext.current?.saveGraphicsState()
            path.addClip()
            let domeRect = NSRect(x: insetRect.minX - 2, y: insetRect.midY + 0.5, width: insetRect.width + 4, height: insetRect.height * 0.72)
            let domePath = NSBezierPath(ovalIn: domeRect)
            NSColor(calibratedWhite: 1.0, alpha: 0.22).setFill()
            domePath.fill()
            NSGraphicsContext.current?.restoreGraphicsState()

            // Specular translucent outer rim
            NSColor(calibratedWhite: 1.0, alpha: 0.44).setStroke()
            path.lineWidth = 0.85
            path.stroke()

            let letter = isVietnamese ? "V" : "E"
            let shadow = NSShadow()
            shadow.shadowColor = NSColor(calibratedWhite: 0.0, alpha: 0.28)
            shadow.shadowOffset = NSSize(width: 0, height: -0.6)
            shadow.shadowBlurRadius = 1.0

            let attrs: [NSAttributedString.Key: Any] = [
                .font: NSFont.systemFont(ofSize: 11.8, weight: .heavy),
                .foregroundColor: NSColor.white,
                .shadow: shadow
            ]
            let attrStr = NSAttributedString(string: letter, attributes: attrs)
            let strSize = attrStr.size()
            let drawPt = NSPoint(
                x: (rect.width - strSize.width) / 2.0,
                y: (rect.height - strSize.height) / 2.0 + 0.25
            )
            attrStr.draw(at: drawPt)
            return true
        }
        img.isTemplate = false
        return img
    }

    public static func colorFromHex(_ hex: String, fallback: NSColor) -> NSColor {
        let cleaned = hex.trimmingCharacters(in: CharacterSet.whitespacesAndNewlines).replacingOccurrences(of: "#", with: "")
        guard cleaned.count == 6, let val = UInt32(cleaned, radix: 16) else { return fallback }
        let r = CGFloat((val >> 16) & 0xFF) / 255.0
        let g = CGFloat((val >> 8) & 0xFF) / 255.0
        let b = CGFloat(val & 0xFF) / 255.0
        return NSColor(calibratedRed: r, green: g, blue: b, alpha: 1.0)
    }

    private static func synthesizeDualToneWav(f1: Double, f2: Double, ms1: Int, ms2: Int, volume: Double) -> Data {
        let sampleRate = 22050
        let n1 = sampleRate * ms1 / 1000
        let n2 = sampleRate * ms2 / 1000
        let totalSamples = n1 + n2
        let dataSize = UInt32(totalSamples * 2)

        var data = Data()
        func appendLE<T: FixedWidthInteger>(_ v: T) {
            var le = v.littleEndian
            withUnsafeBytes(of: &le) { data.append(contentsOf: $0) }
        }

        data.append(contentsOf: "RIFF".utf8)
        appendLE(UInt32(36) + dataSize)
        data.append(contentsOf: "WAVEfmt ".utf8)
        appendLE(UInt32(16))
        appendLE(UInt16(1))
        appendLE(UInt16(1))
        appendLE(UInt32(sampleRate))
        appendLE(UInt32(sampleRate * 2))
        appendLE(UInt16(2))
        appendLE(UInt16(16))
        data.append(contentsOf: "data".utf8)
        appendLE(dataSize)

        for i in 0..<totalSamples {
            let freq = i < n1 ? f1 : f2
            let local = i < n1 ? i : (i - n1)
            let localLen = i < n1 ? n1 : n2
            let env = sin(Double.pi * Double(local) / Double(localLen))
            let sample = sin(2.0 * Double.pi * freq * Double(local) / Double(sampleRate)) * volume * env
            let pcm = Int16(max(-32767.0, min(32767.0, sample * 32767.0)))
            appendLE(pcm)
        }
        return data
    }

    public static func checkForUpdates(completion: @escaping (Bool, String, String, String) -> Void) {
        guard let url = URL(string: "https://api.github.com/repos/RinPT95/RinKey/releases/latest") else {
            completion(false, version, githubUrl + "/releases", "URL kiểm tra cập nhật không hợp lệ.")
            return
        }
        var req = URLRequest(url: url, timeoutInterval: 10)
        req.setValue("RinKey-macOS/\(version)", forHTTPHeaderField: "User-Agent")
        req.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")

        URLSession.shared.dataTask(with: req) { data, resp, err in
            if let err = err {
                DispatchQueue.main.async {
                    completion(false, version, githubUrl + "/releases", "Không thể kiểm tra cập nhật: \(err.localizedDescription)")
                }
                return
            }
            guard let http = resp as? HTTPURLResponse, (200...299).contains(http.statusCode),
                  let data = data,
                  let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] else {
                DispatchQueue.main.async {
                    completion(false, version, githubUrl + "/releases", "Chưa tìm thấy bản phát hành mới. Hiện tại: v\(version).")
                }
                return
            }
            let rawTag = (obj["tag_name"] as? String) ?? version
            let latest = rawTag.trimmingCharacters(in: CharacterSet(charactersIn: "vV "))
            let htmlUrl = (obj["html_url"] as? String) ?? (githubUrl + "/releases")
            let hasNew = latest.compare(version, options: .numeric) == .orderedDescending
            let msg = hasNew
                ? "Đã có phiên bản mới RinKey v\(latest) (hiện tại: v\(version))!"
                : "RinKey v\(version) là phiên bản mới nhất."
            DispatchQueue.main.async {
                completion(hasNew, latest, htmlUrl, msg)
            }
        }.resume()
    }
}
