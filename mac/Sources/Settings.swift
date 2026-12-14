import AppKit
import Foundation

final class SnowSettings {
    static let shared = SnowSettings()
    static let didChangeNotification = Notification.Name("com.desktopsnow.settingsChanged")

    static let currentConfigFormatVersion = 3

    var configFormatVersion: Int = 3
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

    // Cursor & Trail (v1.4)
    static let cursorShapeCount = 6
    static let trailStyleCount = 7
    static let trailOrderLen = 8

    var cursorThemeEnabled: Bool = false
    var cursorReplaceHand: Bool = false
    var cursorRandomEnabled: Bool = false
    var cursorKind: Int = 0                 // 0..5 = shapes, 6 = custom file
    var cursorSizePx: Int = 36
    var cursorCustomFilePath: String = ""
    var cursorCustomHotspot: Int = 0
    var cursorShapeThemes: [Int] = [0, 0, 0, 0, 0, 0]
    var cursorShapeUseCustom: [Bool] = [false, false, false, false, false, false]
    var cursorShapePrimaryHex: [Int] = [0x42B8FF, 0xDA2A38, 0xFFCC3E, 0xE82E3E, 0x1EAE52, 0x3A7CE4]
    var cursorShapeAccentHex: [Int] = [0xFFFFFF, 0xF8FBFF, 0xFFF7C6, 0xFFFFFF, 0xFFD648, 0xFFFFFF]
    var cursorShapeDecor: [Int] = [1, 1, 2, 0, 0, 0]

    var cursorTrailEnabled: Bool = false
    var cursorTrailRandomEnabled: Bool = false
    var cursorTrailRandomOrderEnabled: Bool = false
    var cursorTrailStyle: Int = 0
    var cursorTrailSizePercent: Int = 100
    var cursorTrailLengthPercent: Int = 100
    var cursorTrailDensityPercent: Int = 100
    var cursorTrailStyleThemes: [Int] = [0, 0, 0, 0, 0, 0, 0]
    var cursorTrailStyleUseCustom: [Bool] = [false, false, false, false, false, false, false]
    var cursorTrailStyleColor1Hex: [Int] = [0xF22A38, 0xE83440, 0xE82A38, 0xFFFFFF, 0xFF364A, 0xF22A3A, 0xF22A38]
    var cursorTrailStyleColor2Hex: [Int] = [0xFFCC18, 0xFFFFFF, 0xFFFFFF, 0x60E0FF, 0xFFD428, 0xFFCA1C, 0xFFCC18]
    var cursorTrailStyleColor3Hex: [Int] = [0x20D85A, 0x24CE9B, 0x20C456, 0x205CE4, 0x2CE676, 0x22D45C, 0x20D85A]
    var cursorTrailStyleColor4Hex: [Int] = [0x2C8EFF, 0x38B2FF, 0xFFD230, 0xAA68FF, 0x38A2FF, 0x3090FF, 0x2C8EFF]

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

        cursorThemeEnabled = false
        cursorReplaceHand = false
        cursorRandomEnabled = false
        cursorKind = 0
        cursorSizePx = 36
        cursorCustomFilePath = ""
        cursorCustomHotspot = 0
        cursorShapeThemes = [0, 0, 0, 0, 0, 0]
        cursorShapeUseCustom = [false, false, false, false, false, false]
        cursorShapePrimaryHex = [0x42B8FF, 0xDA2A38, 0xFFCC3E, 0xE82E3E, 0x1EAE52, 0x3A7CE4]
        cursorShapeAccentHex = [0xFFFFFF, 0xF8FBFF, 0xFFF7C6, 0xFFFFFF, 0xFFD648, 0xFFFFFF]
        cursorShapeDecor = [1, 1, 2, 0, 0, 0]

        cursorTrailEnabled = false
        cursorTrailRandomEnabled = false
        cursorTrailRandomOrderEnabled = false
        cursorTrailStyle = 0
        cursorTrailSizePercent = 100
        cursorTrailLengthPercent = 100
        cursorTrailDensityPercent = 100
        cursorTrailStyleThemes = [0, 0, 0, 0, 0, 0, 0]
        cursorTrailStyleUseCustom = [false, false, false, false, false, false, false]
        cursorTrailStyleColor1Hex = [0xF22A38, 0xE83440, 0xE82A38, 0xFFFFFF, 0xFF364A, 0xF22A3A, 0xF22A38]
        cursorTrailStyleColor2Hex = [0xFFCC18, 0xFFFFFF, 0xFFFFFF, 0x60E0FF, 0xFFD428, 0xFFCA1C, 0xFFCC18]
        cursorTrailStyleColor3Hex = [0x20D85A, 0x24CE9B, 0x20C456, 0x205CE4, 0x2CE676, 0x22D45C, 0x20D85A]
        cursorTrailStyleColor4Hex = [0x2C8EFF, 0x38B2FF, 0xFFD230, 0xAA68FF, 0x38A2FF, 0x3090FF, 0x2C8EFF]
    }

    private func ensureCursorArrays() {
        let defPrim = [0x42B8FF, 0xDA2A38, 0xFFCC3E, 0xE82E3E, 0x1EAE52, 0x3A7CE4]
        let defAcc = [0xFFFFFF, 0xF8FBFF, 0xFFF7C6, 0xFFFFFF, 0xFFD648, 0xFFFFFF]
        let defDec = [1, 1, 2, 0, 0, 0]
        if cursorShapeThemes.count != Self.cursorShapeCount { cursorShapeThemes = [Int](repeating: 0, count: Self.cursorShapeCount) }
        if cursorShapeUseCustom.count != Self.cursorShapeCount { cursorShapeUseCustom = [Bool](repeating: false, count: Self.cursorShapeCount) }
        if cursorShapePrimaryHex.count != Self.cursorShapeCount { cursorShapePrimaryHex = defPrim }
        if cursorShapeAccentHex.count != Self.cursorShapeCount { cursorShapeAccentHex = defAcc }
        if cursorShapeDecor.count != Self.cursorShapeCount { cursorShapeDecor = defDec }
    }

    private func ensureTrailArrays() {
        let c1 = [0xF22A38, 0xE83440, 0xE82A38, 0xFFFFFF, 0xFF364A, 0xF22A3A, 0xF22A38]
        let c2 = [0xFFCC18, 0xFFFFFF, 0xFFFFFF, 0x60E0FF, 0xFFD428, 0xFFCA1C, 0xFFCC18]
        let c3 = [0x20D85A, 0x24CE9B, 0x20C456, 0x205CE4, 0x2CE676, 0x22D45C, 0x20D85A]
        let c4 = [0x2C8EFF, 0x38B2FF, 0xFFD230, 0xAA68FF, 0x38A2FF, 0x3090FF, 0x2C8EFF]
        if cursorTrailStyleThemes.count != Self.trailStyleCount { cursorTrailStyleThemes = [Int](repeating: 0, count: Self.trailStyleCount) }
        if cursorTrailStyleUseCustom.count != Self.trailStyleCount { cursorTrailStyleUseCustom = [Bool](repeating: false, count: Self.trailStyleCount) }
        if cursorTrailStyleColor1Hex.count != Self.trailStyleCount { cursorTrailStyleColor1Hex = c1 }
        if cursorTrailStyleColor2Hex.count != Self.trailStyleCount { cursorTrailStyleColor2Hex = c2 }
        if cursorTrailStyleColor3Hex.count != Self.trailStyleCount { cursorTrailStyleColor3Hex = c3 }
        if cursorTrailStyleColor4Hex.count != Self.trailStyleCount { cursorTrailStyleColor4Hex = c4 }
    }

    func activeCursorTheme() -> Int {
        ensureCursorArrays()
        return cursorShapeThemes[min(Self.cursorShapeCount - 1, max(0, cursorKind))]
    }
    func setActiveCursorTheme(_ t: Int) {
        ensureCursorArrays()
        cursorShapeThemes[min(Self.cursorShapeCount - 1, max(0, cursorKind))] = min(4, max(0, t))
    }
    func activeCursorUseCustom() -> Bool {
        ensureCursorArrays()
        return cursorShapeUseCustom[min(Self.cursorShapeCount - 1, max(0, cursorKind))]
    }
    func setActiveCursorUseCustom(_ u: Bool) {
        ensureCursorArrays()
        cursorShapeUseCustom[min(Self.cursorShapeCount - 1, max(0, cursorKind))] = u
    }
    func activeCursorPrimaryHex() -> Int {
        ensureCursorArrays()
        return cursorShapePrimaryHex[min(Self.cursorShapeCount - 1, max(0, cursorKind))]
    }
    func setActiveCursorPrimaryHex(_ hex: Int) {
        ensureCursorArrays()
        cursorShapePrimaryHex[min(Self.cursorShapeCount - 1, max(0, cursorKind))] = hex & 0xFFFFFF
    }
    func activeCursorAccentHex() -> Int {
        ensureCursorArrays()
        return cursorShapeAccentHex[min(Self.cursorShapeCount - 1, max(0, cursorKind))]
    }
    func setActiveCursorAccentHex(_ hex: Int) {
        ensureCursorArrays()
        cursorShapeAccentHex[min(Self.cursorShapeCount - 1, max(0, cursorKind))] = hex & 0xFFFFFF
    }
    func activeCursorDecor() -> Int {
        ensureCursorArrays()
        return cursorShapeDecor[min(Self.cursorShapeCount - 1, max(0, cursorKind))]
    }
    func setActiveCursorDecor(_ d: Int) {
        ensureCursorArrays()
        cursorShapeDecor[min(Self.cursorShapeCount - 1, max(0, cursorKind))] = min(4, max(0, d))
    }

    func activeTrailTheme() -> Int {
        ensureTrailArrays()
        return cursorTrailStyleThemes[min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))]
    }
    func setActiveTrailTheme(_ t: Int) {
        ensureTrailArrays()
        cursorTrailStyleThemes[min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))] = min(4, max(0, t))
    }
    func activeTrailUseCustom() -> Bool {
        ensureTrailArrays()
        return cursorTrailStyleUseCustom[min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))]
    }
    func setActiveTrailUseCustom(_ u: Bool) {
        ensureTrailArrays()
        cursorTrailStyleUseCustom[min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))] = u
    }
    func activeTrailColorHex(slot: Int) -> Int {
        ensureTrailArrays()
        let st = min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))
        switch min(3, max(0, slot)) {
        case 0: return cursorTrailStyleColor1Hex[st]
        case 1: return cursorTrailStyleColor2Hex[st]
        case 2: return cursorTrailStyleColor3Hex[st]
        default: return cursorTrailStyleColor4Hex[st]
        }
    }
    func setActiveTrailColorHex(slot: Int, hex: Int) {
        ensureTrailArrays()
        let st = min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))
        let h = hex & 0xFFFFFF
        switch min(3, max(0, slot)) {
        case 0: cursorTrailStyleColor1Hex[st] = h
        case 1: cursorTrailStyleColor2Hex[st] = h
        case 2: cursorTrailStyleColor3Hex[st] = h
        default: cursorTrailStyleColor4Hex[st] = h
        }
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

        cursorThemeEnabled = bl("cursorThemeEnabled", cursorThemeEnabled)
        cursorReplaceHand = bl("cursorReplaceHand", cursorReplaceHand)
        cursorRandomEnabled = bl("cursorRandomEnabled", cursorRandomEnabled)
        cursorKind = iv("cursorKind", cursorKind)
        cursorSizePx = iv("cursorSizePx", cursorSizePx)
        cursorCustomFilePath = store.string(forKey: prefix + "cursorCustomFilePath") ?? ""
        cursorCustomHotspot = iv("cursorCustomHotspot", cursorCustomHotspot)
        if let a = store.array(forKey: prefix + "cursorShapeThemes") as? [Int], a.count == Self.cursorShapeCount { cursorShapeThemes = a }
        if let a = store.array(forKey: prefix + "cursorShapeUseCustom") as? [Bool], a.count == Self.cursorShapeCount { cursorShapeUseCustom = a }
        if let a = store.array(forKey: prefix + "cursorShapePrimaryHex") as? [Int], a.count == Self.cursorShapeCount { cursorShapePrimaryHex = a }
        if let a = store.array(forKey: prefix + "cursorShapeAccentHex") as? [Int], a.count == Self.cursorShapeCount { cursorShapeAccentHex = a }
        if let a = store.array(forKey: prefix + "cursorShapeDecor") as? [Int], a.count == Self.cursorShapeCount { cursorShapeDecor = a }

        cursorTrailEnabled = bl("cursorTrailEnabled", cursorTrailEnabled)
        cursorTrailRandomEnabled = bl("cursorTrailRandomEnabled", cursorTrailRandomEnabled)
        cursorTrailRandomOrderEnabled = bl("cursorTrailRandomOrderEnabled", cursorTrailRandomOrderEnabled)
        cursorTrailStyle = iv("cursorTrailStyle", cursorTrailStyle)
        cursorTrailSizePercent = iv("cursorTrailSizePercent", cursorTrailSizePercent)
        cursorTrailLengthPercent = iv("cursorTrailLengthPercent", cursorTrailLengthPercent)
        cursorTrailDensityPercent = iv("cursorTrailDensityPercent", cursorTrailDensityPercent)
        if let a = store.array(forKey: prefix + "cursorTrailStyleThemes") as? [Int], a.count == Self.trailStyleCount { cursorTrailStyleThemes = a }
        if let a = store.array(forKey: prefix + "cursorTrailStyleUseCustom") as? [Bool], a.count == Self.trailStyleCount { cursorTrailStyleUseCustom = a }
        if let a = store.array(forKey: prefix + "cursorTrailStyleColor1Hex") as? [Int], a.count == Self.trailStyleCount { cursorTrailStyleColor1Hex = a }
        if let a = store.array(forKey: prefix + "cursorTrailStyleColor2Hex") as? [Int], a.count == Self.trailStyleCount { cursorTrailStyleColor2Hex = a }
        if let a = store.array(forKey: prefix + "cursorTrailStyleColor3Hex") as? [Int], a.count == Self.trailStyleCount { cursorTrailStyleColor3Hex = a }
        if let a = store.array(forKey: prefix + "cursorTrailStyleColor4Hex") as? [Int], a.count == Self.trailStyleCount { cursorTrailStyleColor4Hex = a }

        clamp()
        if configFormatVersion < SnowSettings.currentConfigFormatVersion {
            if configFormatVersion < 2 {
                // One-time safe migration from <= v1.3.4: start with snow paused
                enabled = false
            }
            // One-time safe v1.4 migration: keep all cursor & trail options off until user enables them
            cursorThemeEnabled = false
            cursorReplaceHand = false
            cursorRandomEnabled = false
            cursorTrailEnabled = false
            cursorTrailRandomEnabled = false
            cursorTrailRandomOrderEnabled = false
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

        store.set(cursorThemeEnabled, forKey: prefix + "cursorThemeEnabled")
        store.set(cursorReplaceHand, forKey: prefix + "cursorReplaceHand")
        store.set(cursorRandomEnabled, forKey: prefix + "cursorRandomEnabled")
        store.set(cursorKind, forKey: prefix + "cursorKind")
        store.set(cursorSizePx, forKey: prefix + "cursorSizePx")
        store.set(cursorCustomFilePath, forKey: prefix + "cursorCustomFilePath")
        store.set(cursorCustomHotspot, forKey: prefix + "cursorCustomHotspot")
        store.set(cursorShapeThemes, forKey: prefix + "cursorShapeThemes")
        store.set(cursorShapeUseCustom, forKey: prefix + "cursorShapeUseCustom")
        store.set(cursorShapePrimaryHex, forKey: prefix + "cursorShapePrimaryHex")
        store.set(cursorShapeAccentHex, forKey: prefix + "cursorShapeAccentHex")
        store.set(cursorShapeDecor, forKey: prefix + "cursorShapeDecor")

        store.set(cursorTrailEnabled, forKey: prefix + "cursorTrailEnabled")
        store.set(cursorTrailRandomEnabled, forKey: prefix + "cursorTrailRandomEnabled")
        store.set(cursorTrailRandomOrderEnabled, forKey: prefix + "cursorTrailRandomOrderEnabled")
        store.set(cursorTrailStyle, forKey: prefix + "cursorTrailStyle")
        store.set(cursorTrailSizePercent, forKey: prefix + "cursorTrailSizePercent")
        store.set(cursorTrailLengthPercent, forKey: prefix + "cursorTrailLengthPercent")
        store.set(cursorTrailDensityPercent, forKey: prefix + "cursorTrailDensityPercent")
        store.set(cursorTrailStyleThemes, forKey: prefix + "cursorTrailStyleThemes")
        store.set(cursorTrailStyleUseCustom, forKey: prefix + "cursorTrailStyleUseCustom")
        store.set(cursorTrailStyleColor1Hex, forKey: prefix + "cursorTrailStyleColor1Hex")
        store.set(cursorTrailStyleColor2Hex, forKey: prefix + "cursorTrailStyleColor2Hex")
        store.set(cursorTrailStyleColor3Hex, forKey: prefix + "cursorTrailStyleColor3Hex")
        store.set(cursorTrailStyleColor4Hex, forKey: prefix + "cursorTrailStyleColor4Hex")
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

        ensureCursorArrays()
        cursorKind = min(Self.cursorShapeCount, max(0, cursorKind))
        cursorSizePx = min(64, max(24, cursorSizePx))
        cursorCustomHotspot = min(2, max(0, cursorCustomHotspot))
        cursorCustomFilePath = cursorCustomFilePath.trimmingCharacters(in: .whitespacesAndNewlines)
        for i in 0..<Self.cursorShapeCount {
            cursorShapeThemes[i] = min(4, max(0, cursorShapeThemes[i]))
            cursorShapeDecor[i] = min(4, max(0, cursorShapeDecor[i]))
        }

        ensureTrailArrays()
        cursorTrailStyle = min(Self.trailStyleCount - 1, max(0, cursorTrailStyle))
        cursorTrailSizePercent = min(200, max(50, cursorTrailSizePercent))
        cursorTrailLengthPercent = min(250, max(40, cursorTrailLengthPercent))
        cursorTrailDensityPercent = min(200, max(40, cursorTrailDensityPercent))
        for i in 0..<Self.trailStyleCount {
            cursorTrailStyleThemes[i] = min(4, max(0, cursorTrailStyleThemes[i]))
        }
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
