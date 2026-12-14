import AppKit
import Darwin
import Foundation

final class AppDelegate: NSObject, NSApplicationDelegate {
    private static let openSettingsNotification = Notification.Name("com.desktopsnow.openSettings")

    private let settings = SnowSettings.shared
    private let tracker = WindowTracker()
    private let launchedInBackground = CommandLine.arguments.contains("--background")

    private var overlays: [OverlayWindow] = []
    private var sim: SnowSimulation?
    private var snowman: SnowmanController?
    private var cursorTrail: CursorTrailEngine?

    private var statusItem: NSStatusItem!
    private var enabledMenuItem: NSMenuItem!
    private var garlandMenuItem: NSMenuItem!
    private var autoStartMenuItem: NSMenuItem!
    private var checkUpdatesMenuItem: NSMenuItem!
    private var pendingStartupUpdate: UpdateInfo?
    private var settingsController: SettingsWindowController?

    private var lastFrameNs: UInt64 = DispatchTime.now().uptimeNanoseconds
    private var fpsWindowStartNs: UInt64 = DispatchTime.now().uptimeNanoseconds
    private var garlandAnimTime: Double = 0
    private var fpsFrameAccum = 0
    private var measuredFps: Double = 0
    private var measuredRamMb: Double = 0
    private var windowPollAccum: Float = 0
    private var levelAccum: Float = 0
    private var dragScanAccum: Float = 0
    private var dirtySessionRecovered = false

    // Drag smoothness tracking
    private var prevMouseDown = false
    private var prevAppRects: [Int64: CGRect] = [:]
    private var customDragCooldown: Float = 0
    private var draggingWindowId: Int64 = 0
    private var wasDraggingWindow = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        if let bundleId = Bundle.main.bundleIdentifier {
            let others = NSRunningApplication.runningApplications(withBundleIdentifier: bundleId)
                .filter { $0.processIdentifier != ProcessInfo.processInfo.processIdentifier }
            if !others.isEmpty {
                DistributedNotificationCenter.default().postNotificationName(
                    Self.openSettingsNotification,
                    object: nil,
                    userInfo: nil,
                    deliverImmediately: true
                )
                NSApp.terminate(nil)
                return
            }
        }

        NSApp.setActivationPolicy(.accessory)
        NSApp.mainMenu = buildMainMenu()

        if SnowSettings.wasPreviousSessionDirty() {
            SnowSettings.markSessionActive(false)
            if settings.enabled {
                settings.enabled = false
                settings.save()
                dirtySessionRecovered = true
            }
        }

        setupMenuBar()
        rebuildMonitors()

        DistributedNotificationCenter.default().addObserver(
            self,
            selector: #selector(handleExternalOpenSettings),
            name: Self.openSettingsNotification,
            object: nil
        )

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(handleScreenChange),
            name: NSApplication.didChangeScreenParametersNotification,
            object: nil
        )

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(handleSettingsChanged),
            name: SnowSettings.didChangeNotification,
            object: nil
        )

        if !settings.autoStartInitialized {
            if SnowSettings.isPersistentBundlePath() {
                if !SnowSettings.isAutoStartEnabled() {
                    SnowSettings.setAutoStart(true)
                }
                settings.autoStartInitialized = true
                settings.save()
                autoStartMenuItem.state = SnowSettings.isAutoStartEnabled() ? .on : .off
            }
        } else if SnowSettings.isAutoStartEnabled() && SnowSettings.isPersistentBundlePath() {
            SnowSettings.setAutoStart(true)
        }

        var rolledRandom = false
        if settings.cursorRandomEnabled {
            CursorEngine.randomizeCursor(into: settings)
            rolledRandom = true
        }
        if settings.cursorTrailRandomEnabled {
            TrailSpriteCache.randomizeTrailAndFourColors(into: settings)
            rolledRandom = true
        }
        if rolledRandom {
            settings.save()
        }

        let showOnLaunch = !launchedInBackground || dirtySessionRecovered
        if showOnLaunch {
            openSettings()
        }

        SnowSettings.markSessionActive(settings.enabled)
        if settings.enabled || settings.garlandEnabled || settings.cursorTrailEnabled || settings.cursorThemeEnabled {
            if showOnLaunch {
                DispatchQueue.main.asyncAfter(deadline: .now() + 0.05) { [weak self] in
                    guard let self = self,
                          self.settings.enabled || self.settings.garlandEnabled || self.settings.cursorTrailEnabled || self.settings.cursorThemeEnabled else { return }
                    self.startPacerLoop()
                }
            } else {
                startPacerLoop()
            }
        }
        scheduleSilentStartupUpdateCheck()
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        openSettings()
        return true
    }

    func applicationWillTerminate(_ notification: Notification) {
        SnowSettings.markSessionActive(false)
        PacingStore.shared.stop()
    }

    @objc private func handleExternalOpenSettings() {
        openSettings()
    }

    @objc private func handleScreenChange() {
        rebuildMonitors()
    }

    @objc private func handleSettingsChanged() {
        applyLiveSettings()
    }

    private func setupMenuBar() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let btn = statusItem.button {
            btn.image = createMenuBarSnowflakeIcon()
            btn.toolTip = "DesktopSnow"
        }

        let menu = NSMenu()

        enabledMenuItem = NSMenuItem(title: "Снег включён", action: #selector(toggleEnabled), keyEquivalent: "")
        enabledMenuItem.target = self
        enabledMenuItem.state = settings.enabled ? .on : .off
        menu.addItem(enabledMenuItem)

        garlandMenuItem = NSMenuItem(title: "Гирлянда наверху экрана", action: #selector(toggleGarland), keyEquivalent: "")
        garlandMenuItem.target = self
        garlandMenuItem.state = settings.garlandEnabled ? .on : .off
        menu.addItem(garlandMenuItem)

        let spawnItem = NSMenuItem(title: "Позвать снеговика сейчас", action: #selector(spawnSnowmanMenuAction), keyEquivalent: "")
        spawnItem.target = self
        menu.addItem(spawnItem)

        let shakeItem = NSMenuItem(title: "Стряхнуть сугробы", action: #selector(shakeSnowAction), keyEquivalent: "")
        shakeItem.target = self
        menu.addItem(shakeItem)

        menu.addItem(NSMenuItem.separator())

        let settingsItem = NSMenuItem(title: "Настройки...", action: #selector(openSettings), keyEquivalent: ",")
        settingsItem.target = self
        menu.addItem(settingsItem)

        checkUpdatesMenuItem = NSMenuItem(title: "Проверить обновления...", action: #selector(checkUpdatesMenuAction), keyEquivalent: "")
        checkUpdatesMenuItem.target = self
        menu.addItem(checkUpdatesMenuItem)

        autoStartMenuItem = NSMenuItem(title: "Автозапуск при входе", action: #selector(toggleAutoStart), keyEquivalent: "")
        autoStartMenuItem.target = self
        autoStartMenuItem.state = SnowSettings.isAutoStartEnabled() ? .on : .off
        menu.addItem(autoStartMenuItem)

        menu.addItem(NSMenuItem.separator())

        let quitItem = NSMenuItem(title: "Выход", action: #selector(quitAction), keyEquivalent: "q")
        quitItem.target = self
        menu.addItem(quitItem)

        statusItem.menu = menu
    }

    private func buildMainMenu() -> NSMenu {
        let mainMenu = NSMenu()

        let appItem = NSMenuItem()
        let appMenu = NSMenu(title: "DesktopSnow")
        let aboutItem = NSMenuItem(title: "О программе DesktopSnow", action: #selector(NSApplication.orderFrontStandardAboutPanel(_:)), keyEquivalent: "")
        aboutItem.target = NSApp
        appMenu.addItem(aboutItem)
        appMenu.addItem(NSMenuItem.separator())
        let prefsItem = NSMenuItem(title: "Настройки…", action: #selector(openSettings), keyEquivalent: ",")
        prefsItem.target = self
        appMenu.addItem(prefsItem)
        appMenu.addItem(NSMenuItem.separator())
        let hideItem = NSMenuItem(title: "Скрыть DesktopSnow", action: #selector(NSApplication.hide(_:)), keyEquivalent: "h")
        hideItem.target = NSApp
        appMenu.addItem(hideItem)
        appMenu.addItem(NSMenuItem.separator())
        let quitMenuItem = NSMenuItem(title: "Выйти из DesktopSnow", action: #selector(quitAction), keyEquivalent: "q")
        quitMenuItem.target = self
        appMenu.addItem(quitMenuItem)
        appItem.submenu = appMenu
        mainMenu.addItem(appItem)

        let editItem = NSMenuItem()
        let editMenu = NSMenu(title: "Правка")
        editMenu.addItem(NSMenuItem(title: "Отменить", action: Selector(("undo:")), keyEquivalent: "z"))
        editMenu.addItem(NSMenuItem.separator())
        editMenu.addItem(NSMenuItem(title: "Вырезать", action: #selector(NSText.cut(_:)), keyEquivalent: "x"))
        editMenu.addItem(NSMenuItem(title: "Копировать", action: #selector(NSText.copy(_:)), keyEquivalent: "c"))
        editMenu.addItem(NSMenuItem(title: "Вставить", action: #selector(NSText.paste(_:)), keyEquivalent: "v"))
        editMenu.addItem(NSMenuItem(title: "Выделить всё", action: #selector(NSText.selectAll(_:)), keyEquivalent: "a"))
        editItem.submenu = editMenu
        mainMenu.addItem(editItem)

        let winItem = NSMenuItem()
        let winMenu = NSMenu(title: "Окно")
        winMenu.addItem(NSMenuItem(title: "Свернуть", action: #selector(NSWindow.performMiniaturize(_:)), keyEquivalent: "m"))
        winMenu.addItem(NSMenuItem(title: "Закрыть", action: #selector(NSWindow.performClose(_:)), keyEquivalent: "w"))
        winItem.submenu = winMenu
        mainMenu.addItem(winItem)
        NSApp.windowsMenu = winMenu

        return mainMenu
    }

    private func createMenuBarSnowflakeIcon() -> NSImage {
        let img = NSImage(size: NSSize(width: 18, height: 18), flipped: false) { rect in
            NSColor.black.setStroke()
            let cx = rect.midX
            let cy = rect.midY
            let r: CGFloat = 7.0
            let bLen: CGFloat = 2.6

            for k in 0..<6 {
                let ang = Double(k) * .pi / 3.0
                let dx = CGFloat(cos(ang))
                let dy = CGFloat(sin(ang))

                let arm = NSBezierPath()
                arm.lineWidth = 1.4
                arm.lineCapStyle = .round
                arm.move(to: NSPoint(x: cx, y: cy))
                arm.line(to: NSPoint(x: cx + dx * r, y: cy + dy * r))
                arm.stroke()

                let bx = cx + dx * (r * 0.58)
                let by = cy + dy * (r * 0.58)
                for delta in [-0.62, 0.62] {
                    let twig = NSBezierPath()
                    twig.lineWidth = 1.15
                    twig.lineCapStyle = .round
                    twig.move(to: NSPoint(x: bx, y: by))
                    twig.line(to: NSPoint(x: bx + CGFloat(cos(ang + delta)) * bLen,
                                          y: by + CGFloat(sin(ang + delta)) * bLen))
                    twig.stroke()
                }
            }
            return true
        }
        img.isTemplate = true
        return img
    }

    @objc private func toggleEnabled() {
        settings.enabled = !settings.enabled
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func toggleGarland() {
        settings.garlandEnabled = !settings.garlandEnabled
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func spawnSnowmanMenuAction() {
        if !settings.enabled {
            settings.enabled = true
        }
        if !settings.snowmanEnabled {
            settings.snowmanEnabled = true
        }
        settings.notifyChanged(saveImmediately: true)
        snowman?.forceSpawnNow()
    }

    @objc private func shakeSnowAction() {
        sim?.shakeAllSnow()
    }

    @objc private func toggleAutoStart() {
        let next = !SnowSettings.isAutoStartEnabled()
        if SnowSettings.setAutoStart(next) {
            autoStartMenuItem.state = SnowSettings.isAutoStartEnabled() ? .on : .off
            settings.autoStartInitialized = true
            settings.save()
        }
    }

    @objc private func quitAction() {
        settings.save()
        NSApp.terminate(nil)
    }

    private func terminateForUpdate() {
        settings.save()
        NSStatusBar.system.removeStatusItem(statusItem)
        NSApp.terminate(nil)
    }

    @objc private func openSettings() {
        presentSettings(tabIndex: nil, triggerUpdateCheck: false, knownUpdate: pendingStartupUpdate)
    }

    @objc private func checkUpdatesMenuAction() {
        if let pending = pendingStartupUpdate {
            presentSettings(tabIndex: 5, triggerUpdateCheck: false, knownUpdate: pending)
        } else {
            presentSettings(tabIndex: 5, triggerUpdateCheck: true, knownUpdate: nil)
        }
    }

    private func presentSettings(tabIndex: Int?, triggerUpdateCheck: Bool, knownUpdate: UpdateInfo?) {
        if settingsController == nil {
            settingsController = SettingsWindowController(
                onSpawnSnowman: { [weak self] in self?.spawnSnowmanMenuAction() },
                onQuitApp: { [weak self] in self?.quitAction() },
                getTelemetry: { [weak self] in
                    guard let self = self else { return TelemetrySnapshot() }
                    return TelemetrySnapshot(
                        actualFps: self.measuredFps,
                        ramMb: self.measuredRamMb,
                        flakeCount: self.sim?.activeFlakeCount ?? 0,
                        debrisCapacity: self.sim?.debris.count ?? 0
                    )
                },
                onRestartForUpdate: { [weak self] in self?.terminateForUpdate() }
            )
            NotificationCenter.default.addObserver(
                self,
                selector: #selector(settingsWindowWillClose(_:)),
                name: NSWindow.willCloseNotification,
                object: settingsController?.window
            )
        }
        NSApp.setActivationPolicy(.regular)
        if dirtySessionRecovered {
            settingsController?.setDirtyRecovered(true)
            dirtySessionRecovered = false
        }
        settingsController?.showAndFocus(tabIndex: tabIndex, triggerUpdateCheck: triggerUpdateCheck, knownUpdate: knownUpdate)
    }

    @objc private func settingsWindowWillClose(_ notification: Notification) {
        DispatchQueue.main.async {
            NSApp.setActivationPolicy(.accessory)
        }
    }

    private func scheduleSilentStartupUpdateCheck() {
        guard settings.autoCheckUpdates else { return }
        let src = settings.updateSource.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !src.isEmpty else { return }

        DispatchQueue.main.asyncAfter(deadline: .now() + 4.0) { [weak self] in
            guard let self = self, self.settings.autoCheckUpdates else { return }
            let currentSource = self.settings.updateSource.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !currentSource.isEmpty else { return }

            Updater.checkForUpdate(source: currentSource) { [weak self] res in
                guard let self = self, res.updateAvailable, let info = res.info else { return }
                self.pendingStartupUpdate = info
                self.checkUpdatesMenuItem?.title = "Обновить до \(info.version)..."

                if self.settings.autoInstallUpdates && Updater.canSelfUpdateCurrentBundle().ok {
                    Updater.downloadVerifyAndStage(info: info, progress: nil) { [weak self] stageResult in
                        guard let self = self else { return }
                        if case .success(let stagedAppUrl) = stageResult {
                            if Updater.launchApplyUpdateAndQuit(stagedAppUrl: stagedAppUrl) {
                                self.terminateForUpdate()
                            }
                        }
                    }
                } else {
                    self.promptAvailableUpdateAlert(info)
                }
            }
        }
    }

    private func promptAvailableUpdateAlert(_ info: UpdateInfo) {
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = "Доступно обновление DesktopSnow \(info.version)"
        alert.informativeText = "Установлена версия v\(Updater.currentVersion). Открыть окно обновления и установить новую версию?"
        alert.alertStyle = .informational
        alert.addButton(withTitle: "Открыть обновление")
        alert.addButton(withTitle: "Позже")
        let response = alert.runModal()
        if response == .alertFirstButtonReturn {
            presentSettings(tabIndex: 5, triggerUpdateCheck: false, knownUpdate: info)
        }
    }

    private func makeSimConfig() -> SimConfigSnapshot {
        SimConfigSnapshot(
            densityPercent: settings.density,
            flakeSize: settings.flakeSize,
            fallSpeed: settings.fallSpeed,
            wind: settings.wind,
            turbulence: settings.turbulence,
            maxWindowPile: Int(settings.maxWindowPile),
            maxBottomPile: Int(settings.maxBottomPile),
            mouseSwirl: settings.mouseSwirl,
            memoryBudgetMb: Int(settings.memoryBudgetMb)
        )
    }

    private func applyLiveSettings() {
        enabledMenuItem?.state = settings.enabled ? .on : .off
        garlandMenuItem?.state = settings.garlandEnabled ? .on : .off
        SnowSettings.markSessionActive(settings.enabled)
        settingsController?.refreshSnowToggleExternal()
        PacingStore.shared.setParams(uncapped: settings.uncappedFps, fps: settings.targetFps)
        sim?.updateConfig(makeSimConfig())
        snowman?.applySettingsChanged()
        if let trail = cursorTrail {
            if settings.cursorTrailEnabled {
                TrailSpriteCache.ensureBuilt(settings)
            } else {
                trail.clear()
            }
        }
        settingsController?.refreshCursorThemes()
        // Trigger window rescan cleanly on next cycle rather than blocking UI thread
        windowPollAccum = 10
        let anyActive = settings.enabled || settings.garlandEnabled || settings.cursorTrailEnabled || settings.cursorThemeEnabled
        if !anyActive {
            PacingStore.shared.stop()
            snowman?.hideImmediate()
            for ov in overlays { ov.renderBlank() }
        } else {
            if !PacingStore.shared.isRunning {
                startPacerLoop()
            }
            if !settings.enabled {
                snowman?.hideImmediate()
                if !settings.garlandEnabled && !settings.cursorThemeEnabled && (!settings.cursorTrailEnabled || (cursorTrail?.activeCount ?? 0) == 0) {
                    for ov in overlays { ov.renderBlank() }
                }
            }
        }
    }

    private func rebuildMonitors() {
        snowman?.hideImmediate()
        for ov in overlays { ov.close() }
        overlays.removeAll()

        let monInfos = WindowTracker.collectMonitorInfos()
        for m in monInfos {
            let ov = OverlayWindow(monitor: m)
            ov.orderFrontRegardless()
            overlays.append(ov)
        }

        let newSim = SnowSimulation(monitors: monInfos, config: makeSimConfig())
        self.sim = newSim
        self.snowman = SnowmanController(sim: newSim, settings: settings)
        if let trail = cursorTrail {
            trail.updateMonitors(monInfos)
        } else {
            cursorTrail = CursorTrailEngine(monitors: monInfos)
        }

        if settings.enabled || settings.garlandEnabled {
            let snap = tracker.scan(
                settleOnWindows: settings.settleOnWindows,
                settleOnBottom: settings.settleOnBottom,
                pauseOnFullscreen: settings.pauseOnFullscreen
            )
            newSim.applyWindowSnapshot(snap)
        }
    }

    // MARK: High-Precision Coalesced Pacing Loop

    private func startPacerLoop() {
        let store = PacingStore.shared
        guard !store.isRunning else { return }
        store.setParams(uncapped: settings.uncappedFps, fps: settings.targetFps)
        store.start()
        let queue = DispatchQueue(label: "com.desktopsnow.pacer", qos: .userInteractive)
        queue.async { [weak self] in
            var nextFrameNs = DispatchTime.now().uptimeNanoseconds
            while store.isRunning {
                let (uncapped, targetFps) = store.getParams()

                if !uncapped {
                    let frameIntervalNs = UInt64(1_000_000_000.0 / max(1.0, targetFps))
                    let now = DispatchTime.now().uptimeNanoseconds
                    if now < nextFrameNs {
                        let remNs = nextFrameNs - now
                        if remNs > 2_000_000 {
                            Thread.sleep(forTimeInterval: Double(remNs - 1_200_000) / 1_000_000_000.0)
                        } else {
                            Thread.sleep(forTimeInterval: 0.0005)
                        }
                        continue
                    }
                    nextFrameNs &+= frameIntervalNs
                    if nextFrameNs + frameIntervalNs * 2 < now {
                        nextFrameNs = now
                    }
                }

                if store.tryAcquireFrame() {
                    DispatchQueue.main.async { [weak self] in
                        let t0 = DispatchTime.now().uptimeNanoseconds
                        self?.runSingleFrame()
                        let dtMs = Double(DispatchTime.now().uptimeNanoseconds &- t0) / 1_000_000.0
                        store.releaseFrame(renderMs: dtMs)
                    }
                    store.waitFrameDone(ms: 50)
                    var extraWait = 0
                    while store.isRunning && store.isFramePending && extraWait < 12 {
                        store.waitFrameDone(ms: 35)
                        extraWait += 1
                    }
                } else {
                    store.waitFrameDone(ms: 16)
                }

                // Adaptive cooldown guarantees main RunLoop and WindowServer remain responsive even at 2000% + Uncapped
                let nowAfter = DispatchTime.now().uptimeNanoseconds
                if uncapped || nowAfter >= nextFrameNs {
                    let renderMs = store.getLastRenderMs()
                    let cooldownSec = max(0.002, min(0.035, (renderMs * 0.45) / 1000.0))
                    Thread.sleep(forTimeInterval: cooldownSec)
                }
            }
        }
    }

    private func runSingleFrame() {
        PacingStore.shared.setParams(uncapped: settings.uncappedFps, fps: settings.targetFps)

        guard let sim = sim, let snowman = snowman else { return }

        let now = DispatchTime.now().uptimeNanoseconds
        var dt = Float(Double(now &- lastFrameNs) / 1_000_000_000.0)
        lastFrameNs = now
        if dt <= 0 { dt = 0.001 }
        if dt > 0.1 { dt = 0.1 }

        fpsFrameAccum += 1
        let fpsElapsed = Double(now &- fpsWindowStartNs) / 1_000_000_000.0
        if fpsElapsed >= 0.5 {
            measuredFps = Double(fpsFrameAccum) / fpsElapsed
            measuredRamMb = Self.currentMemoryMb()
            fpsFrameAccum = 0
            fpsWindowStartNs = now
        }

        guard settings.enabled || settings.garlandEnabled || settings.cursorTrailEnabled || settings.cursorThemeEnabled else { return }

        garlandAnimTime += Double(dt)
        cursorTrail?.step(dt: dt, settings: settings)
        let hideDesktopCursor = settingsController?.isMouseInsideWindow() ?? false

        if !settings.enabled {
            if settings.garlandEnabled {
                windowPollAccum += dt
                if windowPollAccum >= 0.30 {
                    windowPollAccum = 0
                    let snap = tracker.scan(
                        settleOnWindows: false,
                        settleOnBottom: false,
                        pauseOnFullscreen: settings.pauseOnFullscreen
                    )
                    sim.applyWindowSnapshot(snap)
                }
                for ov in overlays {
                    if sim.isMonitorPaused(ov.monitorIndex) {
                        ov.renderBlank()
                    } else {
                        ov.render(
                            sim: sim,
                            settings: settings,
                            animTime: garlandAnimTime,
                            renderSnow: false,
                            cursorTrail: cursorTrail,
                            hideDesktopCursor: hideDesktopCursor
                        )
                    }
                }
            } else if (cursorTrail?.activeCount ?? 0) > 0 || settings.cursorThemeEnabled {
                for ov in overlays {
                    ov.render(
                        sim: sim,
                        settings: settings,
                        animTime: garlandAnimTime,
                        renderSnow: false,
                        cursorTrail: cursorTrail,
                        hideDesktopCursor: hideDesktopCursor
                    )
                }
            } else {
                for ov in overlays {
                    ov.renderBlank()
                }
            }
            return
        }

        let mouseDown = (NSEvent.pressedMouseButtons & 1) != 0
        if mouseDown && !NSApp.isActive {
            dragScanAccum += dt
            if dragScanAccum >= 0.045 {
                dragScanAccum = 0
                detectMovingWindowWhileMouseDown()
            }
        } else {
            dragScanAccum = 0.05
            prevMouseDown = false
            prevAppRects.removeAll(keepingCapacity: true)
            draggingWindowId = 0
        }

        if customDragCooldown > 0 {
            customDragCooldown -= dt
        }

        let isDraggingWindow = customDragCooldown > 0
        if isDraggingWindow {
            wasDraggingWindow = true
            if draggingWindowId != 0 {
                sim.setMovingWindow(draggingWindowId)
                snowman.onWindowDragging(draggingWindowId)
            }
            windowPollAccum = 0
        } else {
            if wasDraggingWindow {
                wasDraggingWindow = false
                sim.clearAllDraggingFlags()
                windowPollAccum = 10
            }

            windowPollAccum += dt
            if windowPollAccum >= 0.15 {
                windowPollAccum = 0
                let snap = tracker.scan(
                    settleOnWindows: settings.settleOnWindows,
                    settleOnBottom: settings.settleOnBottom,
                    pauseOnFullscreen: settings.pauseOnFullscreen
                )
                sim.applyWindowSnapshot(snap)
            }
        }

        sim.step(dt: dt)
        snowman.step(dt: dt, isExternalDrag: mouseDown || isDraggingWindow)

        for ov in overlays {
            if sim.isMonitorPaused(ov.monitorIndex) {
                ov.renderBlank()
            } else {
                ov.render(
                    sim: sim,
                    settings: settings,
                    animTime: garlandAnimTime,
                    renderSnow: true,
                    cursorTrail: cursorTrail,
                    hideDesktopCursor: hideDesktopCursor
                )
            }
        }

        if !isDraggingWindow && !mouseDown {
            levelAccum += dt
            if levelAccum >= 2.5 {
                levelAccum = 0
                for ov in overlays where !sim.isMonitorPaused(ov.monitorIndex) {
                    ov.ensureLevel()
                }
                snowman.ensureLevel()
            }
        }
    }

    private func detectMovingWindowWhileMouseDown() {
        let ownPid = ProcessInfo.processInfo.processIdentifier
        guard let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] else {
            return
        }

        let normalLayer = Int(CGWindowLevelForKey(.normalWindow))
        var nextRects: [Int64: CGRect] = [:]

        for info in list {
            guard let pidNum = info[kCGWindowOwnerPID as String] as? NSNumber,
                  pid_t(pidNum.int32Value) != ownPid,
                  let layer = (info[kCGWindowLayer as String] as? NSNumber)?.intValue,
                  layer == normalLayer,
                  let wid = (info[kCGWindowNumber as String] as? NSNumber)?.int64Value,
                  let boundsDict = info[kCGWindowBounds as String] as? NSDictionary,
                  let rect = CGRect(dictionaryRepresentation: boundsDict as CFDictionary) else {
                continue
            }

            nextRects[wid] = rect
            if prevMouseDown, let old = prevAppRects[wid] {
                let diff = abs(rect.minX - old.minX)
                         + abs(rect.minY - old.minY)
                         + abs(rect.width - old.width)
                         + abs(rect.height - old.height)
                if diff >= 2 {
                    customDragCooldown = 0.08
                    draggingWindowId = wid
                }
            }
        }

        prevAppRects = nextRects
        prevMouseDown = true
    }

    private static func currentMemoryMb() -> Double {
        var info = mach_task_basic_info()
        var count = mach_msg_type_number_t(MemoryLayout<mach_task_basic_info>.size) / 4
        let kerr: kern_return_t = withUnsafeMutablePointer(to: &info) {
            $0.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
                task_info(mach_task_self_, task_flavor_t(MACH_TASK_BASIC_INFO), $0, &count)
            }
        }
        return kerr == KERN_SUCCESS ? Double(info.resident_size) / (1024.0 * 1024.0) : 0
    }
}

private final class PacingStore {
    static let shared = PacingStore()
    private let lock = NSLock()
    private let frameDoneSem = DispatchSemaphore(value: 0)
    private var running = false
    private var framePending = false
    private var uncapped = false
    private var fps: Double = 60
    private var lastRenderMs: Double = 1.0

    var isRunning: Bool {
        lock.lock()
        let r = running
        lock.unlock()
        return r
    }

    var isFramePending: Bool {
        lock.lock()
        let p = framePending
        lock.unlock()
        return p
    }

    func start() {
        lock.lock()
        running = true
        framePending = false
        lock.unlock()
    }

    func stop() {
        lock.lock()
        running = false
        lock.unlock()
        frameDoneSem.signal()
    }

    func setParams(uncapped: Bool, fps: Double) {
        lock.lock()
        self.uncapped = uncapped
        self.fps = fps
        lock.unlock()
    }

    func getParams() -> (Bool, Double) {
        lock.lock()
        let res = (uncapped, fps)
        lock.unlock()
        return res
    }

    func getLastRenderMs() -> Double {
        lock.lock()
        let m = lastRenderMs
        lock.unlock()
        return m
    }

    func tryAcquireFrame() -> Bool {
        lock.lock()
        let ok = !framePending
        if ok { framePending = true }
        lock.unlock()
        return ok
    }

    func releaseFrame(renderMs: Double) {
        lock.lock()
        framePending = false
        lastRenderMs = renderMs
        lock.unlock()
        frameDoneSem.signal()
    }

    func waitFrameDone(ms: Int) {
        _ = frameDoneSem.wait(timeout: .now() + .milliseconds(ms))
    }
}

#if compiler(>=5.5)
extension PacingStore: @unchecked Sendable {}
#endif
