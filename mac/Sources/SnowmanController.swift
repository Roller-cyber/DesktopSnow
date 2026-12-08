import AppKit
import Foundation

final class SnowmanController {
    private enum State {
        case hidden
        case spawning
        case active
        case fadingOut
    }

    private let window = SnowmanWindow()
    private let sim: SnowSimulation
    private var settings: SnowSettings

    private var state: State = .hidden
    private var nextSpawnCountdown: Float = 40
    private var stateTime: Float = 0
    private var animTime: Float = 0
    private var renderAccum: Float = 0

    private var hostKey: Int64 = 0
    private var hostMonitorIndex: Int = 0
    private var offsetFromHostLeft: Int = 0
    private var lastWorldCenterX: Int = 0
    private var lastWorldBaseY: Int = 0
    private var currentStyle: SnowmanStyle

    private static let scarfPalettes: [[NSColor]] = [
        [NSColor(srgbRed: 215 / 255, green: 48 / 255, blue: 56 / 255, alpha: 1),
         NSColor(srgbRed: 248 / 255, green: 225 / 255, blue: 195 / 255, alpha: 1),
         NSColor(srgbRed: 46 / 255, green: 118 / 255, blue: 180 / 255, alpha: 1)],
        [NSColor(srgbRed: 32 / 255, green: 152 / 255, blue: 162 / 255, alpha: 1),
         NSColor(srgbRed: 236 / 255, green: 248 / 255, blue: 250 / 255, alpha: 1),
         NSColor(srgbRed: 195 / 255, green: 58 / 255, blue: 72 / 255, alpha: 1)],
        [NSColor(srgbRed: 48 / 255, green: 108 / 255, blue: 205 / 255, alpha: 1),
         NSColor(srgbRed: 228 / 255, green: 240 / 255, blue: 255 / 255, alpha: 1),
         NSColor(srgbRed: 215 / 255, green: 155 / 255, blue: 42 / 255, alpha: 1)],
        [NSColor(srgbRed: 175 / 255, green: 62 / 255, blue: 156 / 255, alpha: 1),
         NSColor(srgbRed: 245 / 255, green: 222 / 255, blue: 245 / 255, alpha: 1),
         NSColor(srgbRed: 52 / 255, green: 136 / 255, blue: 115 / 255, alpha: 1)]
    ]

    var isActive: Bool { state != .hidden }

    init(sim: SnowSimulation, settings: SnowSettings) {
        self.sim = sim
        self.settings = settings
        self.currentStyle = Self.buildPreviewStyle(settings)
        window.onSnowmanClicked = { [weak self] in
            self?.handleClick()
        }
        scheduleNextSpawn()
    }

    static func buildPreviewStyle(_ settings: SnowSettings) -> SnowmanStyle {
        let hatCol = SnowSettings.nsColor(hex: settings.hatColorHex)
        let scarfCol = SnowSettings.nsColor(hex: settings.scarfColorHex)
        let stripeCol = SnowSettings.nsColor(hex: settings.stripeColorHex)
        return SnowmanStyle(
            hasTopHat: settings.hatMode != 2,
            hatColor: hatCol,
            hatRibbonColor: scarfCol,
            scarfColor: scarfCol,
            scarfStripeColor: stripeCol,
            beanieColor: hatCol
        )
    }

    private static func buildRuntimeStyle(_ settings: SnowSettings, fallbackTopHat: Bool) -> SnowmanStyle {
        let topHat: Bool
        if settings.hatMode == 1 { topHat = true }
        else if settings.hatMode == 2 { topHat = false }
        else { topHat = Bool.random() }

        if settings.randomColors {
            let pal = scarfPalettes.randomElement()!
            return SnowmanStyle(
                hasTopHat: topHat,
                hatColor: NSColor(srgbRed: 34 / 255, green: 38 / 255, blue: 48 / 255, alpha: 1),
                hatRibbonColor: pal[0],
                scarfColor: pal[0],
                scarfStripeColor: pal[1],
                beanieColor: pal[2]
            )
        }
        let hatCol = SnowSettings.nsColor(hex: settings.hatColorHex)
        let scarfCol = SnowSettings.nsColor(hex: settings.scarfColorHex)
        let stripeCol = SnowSettings.nsColor(hex: settings.stripeColorHex)
        return SnowmanStyle(
            hasTopHat: topHat,
            hatColor: hatCol,
            hatRibbonColor: scarfCol,
            scarfColor: scarfCol,
            scarfStripeColor: stripeCol,
            beanieColor: hatCol
        )
    }

    func applySettingsChanged() {
        if !settings.snowmanEnabled && state != .hidden {
            hideImmediate()
            return
        }
        if state != .hidden && !settings.randomColors {
            currentStyle = Self.buildRuntimeStyle(settings, fallbackTopHat: currentStyle.hasTopHat)
            renderAccum = 1
        }
        if state == .hidden && nextSpawnCountdown > Float(settings.snowmanMaxInterval) {
            scheduleNextSpawn()
        }
    }

    func hideImmediate() {
        state = .hidden
        window.hideSnowman()
        scheduleNextSpawn()
    }

    @discardableResult
    func forceSpawnNow() -> Bool {
        guard settings.enabled && settings.snowmanEnabled else { return false }
        if state != .hidden { hideImmediate() }
        return trySpawn()
    }

    func ensureLevel() {
        if state != .hidden && window.isVisible {
            window.orderFrontRegardless()
        }
    }

    func onWindowDragging(_ movingWindowId: Int64) {
        guard state != .hidden && movingWindowId != 0 else { return }
        if let host = sim.findSurface(byKey: hostKey), host.windowId == movingWindowId {
            window.hideSnowman()
            state = .hidden
            if !sim.isMonitorPaused(hostMonitorIndex) {
                sim.triggerSnowmanCrumble(
                    monitorIndex: hostMonitorIndex,
                    centerX: Float(lastWorldCenterX),
                    baseY: Float(lastWorldBaseY),
                    style: currentStyle
                )
            }
            scheduleNextSpawn()
        }
    }

    func step(dt: Float, isExternalDrag: Bool) {
        guard settings.enabled && settings.snowmanEnabled else {
            if state != .hidden { hideImmediate() }
            return
        }

        if state == .hidden {
            nextSpawnCountdown -= dt
            if nextSpawnCountdown <= 0 {
                if !trySpawn() {
                    nextSpawnCountdown = 5
                }
            }
            return
        }

        stateTime += dt
        animTime += dt

        var hostValid = false
        var worldCenterX = lastWorldCenterX
        var worldBaseY = lastWorldBaseY

        if let host = sim.findSurface(byKey: hostKey),
           !sim.isMonitorPaused(host.monitorIndex),
           !host.beingDragged {
            worldCenterX = host.left + offsetFromHostLeft
            if host.visibleSpans.contains(where: { worldCenterX >= $0.x1 + 14 && worldCenterX <= $0.x2 - 14 }) {
                hostValid = true
                let col = max(0, min(host.columnCount - 1, offsetFromHostLeft / SurfaceState.stepPx))
                let pileH = col < host.columns.count ? host.columns[col] : 0
                worldBaseY = host.top - 2 - Int(min(6, pileH * 0.45))
            }
        }

        if !hostValid {
            window.hideSnowman()
            state = .hidden
            if !sim.isMonitorPaused(hostMonitorIndex) {
                sim.triggerSnowmanCrumble(
                    monitorIndex: hostMonitorIndex,
                    centerX: Float(lastWorldCenterX),
                    baseY: Float(lastWorldBaseY),
                    style: currentStyle
                )
            }
            scheduleNextSpawn()
            return
        }

        lastWorldCenterX = worldCenterX
        lastWorldBaseY = worldBaseY

        let winCgX = CGFloat(worldCenterX) - SnowmanWindow.anchorX
        let winCgY = CGFloat(worldBaseY) - SnowmanWindow.anchorBaseY

        var spawnProgress: Float = 1
        var fadeAlpha: Float = 1

        switch state {
        case .hidden:
            return
        case .spawning:
            spawnProgress = min(1, stateTime / 0.45)
            if spawnProgress >= 1 {
                state = .active
                stateTime = 0
            }
        case .active:
            if stateTime >= Float(settings.snowmanLifetime) {
                state = .fadingOut
                stateTime = 0
            }
        case .fadingOut:
            fadeAlpha = max(0, 1 - stateTime / 0.7)
            if fadeAlpha <= 0 {
                hideImmediate()
                return
            }
        }

        renderAccum += dt
        if renderAccum >= 0.04 || state == .spawning || state == .fadingOut {
            renderAccum = 0
            window.renderFrame(
                cgX: winCgX,
                cgY: winCgY,
                animTime: animTime,
                spawnProgress: spawnProgress,
                fadeAlpha: fadeAlpha,
                style: currentStyle,
                isExternalDrag: isExternalDrag
            )
        } else {
            window.setPosition(cgX: winCgX, cgY: winCgY)
            window.ignoresMouseEvents = isExternalDrag
        }
    }

    private func handleClick() {
        guard state != .hidden else { return }
        window.hideSnowman()
        state = .hidden
        sim.triggerSnowmanCrumble(
            monitorIndex: hostMonitorIndex,
            centerX: Float(lastWorldCenterX),
            baseY: Float(lastWorldBaseY),
            style: currentStyle
        )
        scheduleNextSpawn()
    }

    private func trySpawn() -> Bool {
        let candidates = sim.snowmanCandidateLedges(requiredWidth: 104, requiredHeadroom: 122)
        guard !candidates.isEmpty else { return false }

        let windowLedges = candidates.filter { !$0.isBottomDock }
        let bottomLedges = candidates.filter { $0.isBottomDock }

        let chosen: SurfaceState
        if !windowLedges.isEmpty && (bottomLedges.isEmpty || Int.random(in: 0..<100) < 70) {
            chosen = windowLedges.randomElement()!
        } else {
            chosen = bottomLedges.randomElement()!
        }

        let wideSpans = chosen.visibleSpans.filter { $0.x2 - $0.x1 >= 104 }
        guard let span = wideSpans.randomElement() else { return false }

        let minX = span.x1 + 48
        let maxX = span.x2 - 48
        guard maxX >= minX else { return false }

        let worldX = Int.random(in: minX...maxX)
        let offsetLeft = worldX - chosen.left
        let col = max(0, min(chosen.columnCount - 1, offsetLeft / SurfaceState.stepPx))
        let pileH = col < chosen.columns.count ? chosen.columns[col] : 0
        let worldBaseY = chosen.top - 2 - Int(min(6, pileH * 0.45))

        currentStyle = Self.buildRuntimeStyle(settings, fallbackTopHat: true)
        hostKey = chosen.key
        hostMonitorIndex = chosen.monitorIndex
        offsetFromHostLeft = offsetLeft
        lastWorldCenterX = worldX
        lastWorldBaseY = worldBaseY

        state = .spawning
        stateTime = 0
        animTime = 0
        renderAccum = 1

        let winCgX = CGFloat(worldX) - SnowmanWindow.anchorX
        let winCgY = CGFloat(worldBaseY) - SnowmanWindow.anchorBaseY
        window.showAt(cgX: winCgX, cgY: winCgY)
        window.renderFrame(
            cgX: winCgX,
            cgY: winCgY,
            animTime: 0,
            spawnProgress: 0.1,
            fadeAlpha: 1,
            style: currentStyle,
            isExternalDrag: false
        )
        return true
    }

    private func scheduleNextSpawn() {
        let minS = Float(max(5, settings.snowmanMinInterval))
        let maxS = Float(max(Double(minS), settings.snowmanMaxInterval))
        nextSpawnCountdown = Float.random(in: minS...maxS)
    }
}
