import AppKit
import Foundation

final class SnowSettings {
    static let shared = SnowSettings()
    static let didChangeNotification = Notification.Name("com.desktopsnow.settingsChanged")

    static let currentConfigFormatVersion = 2

    var configFormatVersion: Int = 2
    var enabled = false
    var density: Double = 110
    var flakeSize: Double = 1.0
    var fallSpeed: Double = 1.0
    var wind: Double = 1.15
    var turbulence: Double = 1.25
    var maxWindowPile: Double = 14
    var maxBottomPile: Double = 20
    var settleOnWindows = true
    var settleOnBottom = true
    var mouseSwirl = true
    var pauseOnFullscreen = true
    var targetFps: Double = 60
    var uncappedFps = false
    var memoryBudgetMb: Double = 128

    var snowmanEnabled = true
    var snowmanMinInterval: Double = 40
    var snowmanMaxInterval: Double = 130
    var snowmanLifetime: Double = 95
    var hatMode: Int = 1          // 0 = random, 1 = top hat, 2 = beanie
    var randomColors = false
    var hatColorHex: Int = 0x222630
    var scarfColorHex: Int = 0xD73038
    var stripeColorHex: Int = 0xF8E1C3

    var garlandEnabled: Bool = true
    var garlandColorMode: Int = 0
    var garlandCustomColorHex: Int = 0xFFAA3B
    var garlandEffectMode: Int = 1
    var garlandBrightness: Double = 90
    var garlandAutoResolution: Bool = true
    var garlandTargetWidth: Int = 1920
    var garlandTargetHeight: Int = 1080

    var autoCheckUpdates: Bool = true
    var autoInstallUpdates: Bool = false
    var updateSource: String = Updater.defaultUpdateSource
    var autoStartInitialized: Bool = false

    private var saveWorkItem: DispatchWorkItem?
    private let store = UserDefaults.standard
    private let prefix = "ds."

    private init() {
        let hasSaved = store.object(forKey: prefix + "targetFps") != nil
        if !hasSaved {
            applyRecommendedDefaultsForHardware()
            save()
        } else {
            load()
        }
    }

    static var isLowSpecMac: Bool {
        let info = ProcessInfo.processInfo
        return info.processorCount <= 2 || info.physicalMemory <= 4_600_000_000
    }

    func applyRecommendedDefaultsForHardware() {
        resetValuesOnly()
        if Self.isLowSpecMac {
            applyLowSpecPresetValues()
        }
    }

    private func resetValuesOnly() {
        configFormatVersion = SnowSettings.currentConfigFormatVersion
        enabled = false
        density = 110
        flakeSize = 1.0
        fallSpeed = 1.0
        wind = 1.15
        turbulence = 1.25
        maxWindowPile = 14
        maxBottomPile = 20
        settleOnWindows = true
        settleOnBottom = true
        mouseSwirl = true
        pauseOnFullscreen = true
        targetFps = 60
        uncappedFps = false
        memoryBudgetMb = 128
        snowmanEnabled = true
        snowmanMinInterval = 40
        snowmanMaxInterval = 130
        snowmanLifetime = 95
        hatMode = 1
        randomColors = false
        hatColorHex = 0x222630
        scarfColorHex = 0xD73038
        stripeColorHex = 0xF8E1C3
        garlandEnabled = true
        garlandColorMode = 0
        garlandCustomColorHex = 0xFFAA3B
        garlandEffectMode = 1
        garlandBrightness = 90
        garlandAutoResolution = true
        garlandTargetWidth = 1920
        garlandTargetHeight = 1080
        autoCheckUpdates = true
        autoInstallUpdates = false
        updateSource = Updater.defaultUpdateSource
    }

    private func applyLowSpecPresetValues() {
        density = 75
        targetFps = 30
        uncappedFps = false
        memoryBudgetMb = 64
    }

    func applyLowSpecPreset() {
        applyLowSpecPresetValues()
        notifyChanged(saveImmediately: true)
    }

    func resetDefaults() {
        resetValuesOnly()
        notifyChanged(saveImmediately: true)
    }

    func notifyChanged(saveImmediately: Bool = false) {
        clamp()
        NotificationCenter.default.post(name: Self.didChangeNotification, object: self)
        saveWorkItem?.cancel()
        if saveImmediately {
            save()
        } else {
            let item = DispatchWorkItem { [weak self] in
                self?.save()
            }
            saveWorkItem = item
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.35, execute: item)
        }
    }

    func load() {
        func dbl(_ k: String, _ cur: Double) -> Double {
            (store.object(forKey: prefix + k) as? NSNumber)?.doubleValue ?? cur
        }
        func bl(_ k: String, _ cur: Bool) -> Bool {
            (store.object(forKey: prefix + k) as? NSNumber)?.boolValue ?? cur
        }
        func iv(_ k: String, _ cur: Int) -> Int {
            (store.object(forKey: prefix + k) as? NSNumber)?.intValue ?? cur
        }

        configFormatVersion = iv("configFormatVersion", 1)
        enabled = bl("enabled", enabled)
        density = dbl("density", density)
        flakeSize = dbl("flakeSize", flakeSize)
        fallSpeed = dbl("fallSpeed", fallSpeed)
        wind = dbl("wind", wind)
        turbulence = dbl("turbulence", turbulence)
        maxWindowPile = dbl("maxWindowPile", maxWindowPile)
        maxBottomPile = dbl("maxBottomPile", maxBottomPile)
        settleOnWindows = bl("settleOnWindows", settleOnWindows)
        settleOnBottom = bl("settleOnBottom", settleOnBottom)
        mouseSwirl = bl("mouseSwirl", mouseSwirl)
        pauseOnFullscreen = bl("pauseOnFullscreen", pauseOnFullscreen)
        targetFps = dbl("targetFps", targetFps)
        uncappedFps = bl("uncappedFps", uncappedFps)
        memoryBudgetMb = dbl("memoryBudgetMb", memoryBudgetMb)
        snowmanEnabled = bl("snowmanEnabled", snowmanEnabled)
        snowmanMinInterval = dbl("snowmanMinInterval", snowmanMinInterval)
        snowmanMaxInterval = dbl("snowmanMaxInterval", snowmanMaxInterval)
        snowmanLifetime = dbl("snowmanLifetime", snowmanLifetime)
        hatMode = iv("hatMode", hatMode)
        randomColors = bl("randomColors", randomColors)
        hatColorHex = iv("hatColorHex", hatColorHex)
        scarfColorHex = iv("scarfColorHex", scarfColorHex)
        stripeColorHex = iv("stripeColorHex", stripeColorHex)
        garlandEnabled = bl("garlandEnabled", garlandEnabled)
        garlandColorMode = iv("garlandColorMode", garlandColorMode)
        garlandCustomColorHex = iv("garlandCustomColorHex", garlandCustomColorHex)
        garlandEffectMode = iv("garlandEffectMode", garlandEffectMode)
        garlandBrightness = dbl("garlandBrightness", garlandBrightness)
        garlandAutoResolution = bl("garlandAutoResolution", garlandAutoResolution)
        garlandTargetWidth = iv("garlandTargetWidth", garlandTargetWidth)
        garlandTargetHeight = iv("garlandTargetHeight", garlandTargetHeight)
        autoCheckUpdates = bl("autoCheckUpdates", autoCheckUpdates)
        autoInstallUpdates = bl("autoInstallUpdates", autoInstallUpdates)
        autoStartInitialized = bl("autoStartInitialized", false)
        if let rawSource = store.string(forKey: prefix + "updateSource") {
            let trimmed = rawSource.trimmingCharacters(in: .whitespacesAndNewlines)
            updateSource = trimmed.isEmpty ? Updater.defaultUpdateSource : trimmed
        } else {
            updateSource = Updater.defaultUpdateSource
        }
        clamp()
        if configFormatVersion < SnowSettings.currentConfigFormatVersion {
            // One-time safe migration from <= v1.3.4: start with snow paused so settings open cleanly first
            enabled = false
            configFormatVersion = SnowSettings.currentConfigFormatVersion
            save()
        }
    }

    func save() {
        clamp()
        store.set(configFormatVersion, forKey: prefix + "configFormatVersion")
        store.set(enabled, forKey: prefix + "enabled")
        store.set(density, forKey: prefix + "density")
        store.set(flakeSize, forKey: prefix + "flakeSize")
        store.set(fallSpeed, forKey: prefix + "fallSpeed")
        store.set(wind, forKey: prefix + "wind")
        store.set(turbulence, forKey: prefix + "turbulence")
        store.set(maxWindowPile, forKey: prefix + "maxWindowPile")
        store.set(maxBottomPile, forKey: prefix + "maxBottomPile")
        store.set(settleOnWindows, forKey: prefix + "settleOnWindows")
        store.set(settleOnBottom, forKey: prefix + "settleOnBottom")
        store.set(mouseSwirl, forKey: prefix + "mouseSwirl")
        store.set(pauseOnFullscreen, forKey: prefix + "pauseOnFullscreen")
        store.set(targetFps, forKey: prefix + "targetFps")
        store.set(uncappedFps, forKey: prefix + "uncappedFps")
        store.set(memoryBudgetMb, forKey: prefix + "memoryBudgetMb")
        store.set(snowmanEnabled, forKey: prefix + "snowmanEnabled")
        store.set(snowmanMinInterval, forKey: prefix + "snowmanMinInterval")
        store.set(snowmanMaxInterval, forKey: prefix + "snowmanMaxInterval")
        store.set(snowmanLifetime, forKey: prefix + "snowmanLifetime")
        store.set(hatMode, forKey: prefix + "hatMode")
        store.set(randomColors, forKey: prefix + "randomColors")
        store.set(hatColorHex, forKey: prefix + "hatColorHex")
        store.set(scarfColorHex, forKey: prefix + "scarfColorHex")
        store.set(stripeColorHex, forKey: prefix + "stripeColorHex")
        store.set(garlandEnabled, forKey: prefix + "garlandEnabled")
        store.set(garlandColorMode, forKey: prefix + "garlandColorMode")
        store.set(garlandCustomColorHex, forKey: prefix + "garlandCustomColorHex")
        store.set(garlandEffectMode, forKey: prefix + "garlandEffectMode")
        store.set(garlandBrightness, forKey: prefix + "garlandBrightness")
        store.set(garlandAutoResolution, forKey: prefix + "garlandAutoResolution")
        store.set(garlandTargetWidth, forKey: prefix + "garlandTargetWidth")
        store.set(garlandTargetHeight, forKey: prefix + "garlandTargetHeight")
        store.set(autoCheckUpdates, forKey: prefix + "autoCheckUpdates")
        store.set(autoInstallUpdates, forKey: prefix + "autoInstallUpdates")
        store.set(autoStartInitialized, forKey: prefix + "autoStartInitialized")
        store.set(updateSource.trimmingCharacters(in: .whitespacesAndNewlines), forKey: prefix + "updateSource")
    }

    func clamp() {
        func c(_ v: Double, _ lo: Double, _ hi: Double) -> Double { min(hi, max(lo, v)) }
        density = c(density, 10, 2000)
        flakeSize = c(flakeSize, 0.4, 3.0)
        fallSpeed = c(fallSpeed, 0.3, 2.5)
        wind = c(wind, 0.0, 3.0)
        turbulence = c(turbulence, 0.0, 3.0)
        maxWindowPile = c(maxWindowPile, 4, 32)
        maxBottomPile = c(maxBottomPile, 6, 40)
        targetFps = c(targetFps, 1, 9999)
        memoryBudgetMb = c(memoryBudgetMb, 64, 1024)
        snowmanMinInterval = c(snowmanMinInterval, 5, 600)
        snowmanMaxInterval = c(snowmanMaxInterval, snowmanMinInterval, 1200)
        snowmanLifetime = c(snowmanLifetime, 10, 600)
        if hatMode < 0 || hatMode > 2 { hatMode = 1 }
        if garlandColorMode < 0 || garlandColorMode > 4 { garlandColorMode = 0 }
        if garlandEffectMode < 0 || garlandEffectMode > 4 { garlandEffectMode = 1 }
        garlandBrightness = c(garlandBrightness, 30, 100)
        if garlandTargetWidth < 640 { garlandTargetWidth = 640 }
        if garlandTargetWidth > 7680 { garlandTargetWidth = 7680 }
        if garlandTargetHeight < 480 { garlandTargetHeight = 480 }
        if garlandTargetHeight > 4320 { garlandTargetHeight = 4320 }
    }

    // MARK: Colors

    static func nsColor(hex: Int) -> NSColor {
        NSColor(srgbRed: CGFloat((hex >> 16) & 0xFF) / 255,
                green: CGFloat((hex >> 8) & 0xFF) / 255,
                blue: CGFloat(hex & 0xFF) / 255,
                alpha: 1)
    }

    static func hex(from color: NSColor) -> Int {
        let c = color.usingColorSpace(.sRGB) ?? color
        let r = Int((c.redComponent * 255).rounded())
        let g = Int((c.greenComponent * 255).rounded())
        let b = Int((c.blueComponent * 255).rounded())
        return (max(0, min(255, r)) << 16) | (max(0, min(255, g)) << 8) | max(0, min(255, b))
    }

    // MARK: LaunchAgent Auto-Start (macOS 10.13+ compatible)

    private static var launchAgentURL: URL {
        let lib = FileManager.default.urls(for: .libraryDirectory, in: .userDomainMask).first!
        return lib.appendingPathComponent("LaunchAgents/com.desktopsnow.app.plist")
    }

    static func wasPreviousSessionDirty() -> Bool {
        UserDefaults.standard.bool(forKey: "ds.sessionActive")
    }

    static func markSessionActive(_ active: Bool) {
        UserDefaults.standard.set(active, forKey: "ds.sessionActive")
        UserDefaults.standard.synchronize()
    }

    static func isPersistentBundlePath() -> Bool {
        let path = Bundle.main.bundleURL.path
        guard path.hasSuffix(".app") else { return false }
        if path.contains("/AppTranslocation/") || path.hasPrefix("/Volumes/") { return false }
        let tmp = NSTemporaryDirectory()
        if !tmp.isEmpty && path.hasPrefix(tmp) { return false }
        return true
    }

    static func isAutoStartEnabled() -> Bool {
        FileManager.default.fileExists(atPath: launchAgentURL.path)
    }

    @discardableResult
    static func setAutoStart(_ enable: Bool) -> Bool {
        let url = launchAgentURL
        do {
            if enable {
                guard let execPath = Bundle.main.executablePath else { return false }
                let dir = url.deletingLastPathComponent()
                try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true, attributes: nil)
                let plist: [String: Any] = [
                    "Label": "com.desktopsnow.app",
                    "ProgramArguments": [execPath, "--background"],
                    "RunAtLoad": true
                ]
                let data = try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
                try data.write(to: url, options: .atomic)
            } else if FileManager.default.fileExists(atPath: url.path) {
                try FileManager.default.removeItem(at: url)
            }
            return true
        } catch {
            return false
        }
    }
}
