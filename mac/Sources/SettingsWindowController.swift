import AppKit
import CoreGraphics
import Foundation

struct TelemetrySnapshot {
    var actualFps: Double = 0
    var ramMb: Double = 0
    var flakeCount: Int = 0
    var debrisCapacity: Int = 384
}

// MARK: - Helpers

private final class FlippedView: NSView {
    override var isFlipped: Bool { true }
}

private final class FlatButton: NSButton {
    var fillColor: NSColor = srgbColor(42 / 255, 52 / 255, 68 / 255) {
        didSet { needsDisplay = true }
    }
    var strokeColor: NSColor = srgbColor(68 / 255, 84 / 255, 108 / 255) {
        didSet { needsDisplay = true }
    }
    var cornerRadiusPx: CGFloat = 4
    var labelColor: NSColor = srgbColor(236 / 255, 242 / 255, 250 / 255) {
        didSet { needsDisplay = true }
    }
    var labelFont: NSFont = NSFont.systemFont(ofSize: 12.5) {
        didSet { needsDisplay = true }
    }

    override var isFlipped: Bool { true }
    override var isEnabled: Bool {
        didSet { needsDisplay = true }
    }

    override init(frame frameRect: NSRect) {
        super.init(frame: frameRect)
        isBordered = false
        title = ""
    }

    required init?(coder: NSCoder) { nil }

    override func draw(_ dirtyRect: NSRect) {
        let rect = bounds.insetBy(dx: 0.5, dy: 0.5)
        let path = NSBezierPath(roundedRect: rect, xRadius: cornerRadiusPx, yRadius: cornerRadiusPx)
        let alphaScale: CGFloat = isEnabled ? 1.0 : 0.42
        fillColor.withAlphaComponent(fillColor.alphaComponent * alphaScale).setFill()
        path.fill()
        strokeColor.withAlphaComponent(strokeColor.alphaComponent * alphaScale).setStroke()
        path.lineWidth = 1
        path.stroke()

        if !title.isEmpty {
            let para = NSMutableParagraphStyle()
            para.alignment = .center
            let attrs: [NSAttributedString.Key: Any] = [
                .font: labelFont,
                .foregroundColor: isEnabled ? labelColor : labelColor.withAlphaComponent(0.48),
                .paragraphStyle: para
            ]
            let size = (title as NSString).size(withAttributes: attrs)
            let y = (bounds.height - size.height) * 0.5 - 0.5
            (title as NSString).draw(in: CGRect(x: 4, y: y, width: bounds.width - 8, height: size.height + 2), withAttributes: attrs)
        }
    }
}

private final class ModernSliderView: NSView {
    var minimum: Double = 0
    var maximum: Double = 100
    var value: Double = 50 {
        didSet {
            let clamped = min(maximum, max(minimum, value))
            if clamped != value { value = clamped }
            needsDisplay = true
        }
    }
    var step: Double = 1
    var minLabel: String = ""
    var maxLabel: String = ""
    var onChanged: ((Double) -> Void)?

    private var dragging = false
    private var hovering = false
    private var trackingAreaRef: NSTrackingArea?

    override var isFlipped: Bool { true }
    override var acceptsFirstResponder: Bool { true }

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        if let ta = trackingAreaRef { removeTrackingArea(ta) }
        let ta = NSTrackingArea(rect: bounds, options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect], owner: self, userInfo: nil)
        addTrackingArea(ta)
        trackingAreaRef = ta
    }

    override func mouseEntered(with event: NSEvent) { hovering = true; needsDisplay = true }
    override func mouseExited(with event: NSEvent) { hovering = false; needsDisplay = true }

    override func mouseDown(with event: NSEvent) {
        window?.makeFirstResponder(self)
        dragging = true
        updateValue(from: convert(event.locationInWindow, from: nil).x)
    }

    override func mouseDragged(with event: NSEvent) {
        if dragging {
            updateValue(from: convert(event.locationInWindow, from: nil).x)
        }
    }

    override func mouseUp(with event: NSEvent) {
        dragging = false
        needsDisplay = true
    }

    override func scrollWheel(with event: NSEvent) {
        let delta = event.scrollingDeltaY != 0 ? event.scrollingDeltaY : -event.scrollingDeltaX
        if abs(delta) > 0.05 {
            setSnapped(value + (delta > 0 ? step : -step))
        }
    }

    override func keyDown(with event: NSEvent) {
        switch event.keyCode {
        case 123, 125: setSnapped(value - step) // Left / Down
        case 124, 126: setSnapped(value + step) // Right / Up
        default: super.keyDown(with: event)
        }
    }

    private func updateValue(from x: CGFloat) {
        let padX: CGFloat = 9
        let trackW = max(10, bounds.width - padX * 2)
        let t = min(1, max(0, Double((x - padX) / trackW)))
        setSnapped(minimum + t * (maximum - minimum))
    }

    private func setSnapped(_ raw: Double) {
        let s = max(0.0001, step)
        let snapped = (raw / s).rounded() * s
        let clamped = min(maximum, max(minimum, snapped))
        if abs(clamped - value) > 0.0001 {
            value = clamped
            onChanged?(clamped)
        } else {
            needsDisplay = true
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        let padX: CGFloat = 9
        let trackW = max(10, bounds.width - padX * 2)
        let trackY: CGFloat = 10
        let trackH: CGFloat = 4
        let span = max(0.0001, maximum - minimum)
        let t = CGFloat(min(1, max(0, (value - minimum) / span)))
        let thumbX = padX + t * trackW

        let railRect = CGRect(x: padX, y: trackY - trackH * 0.5, width: trackW, height: trackH)
        srgbColor(52 / 255, 65 / 255, 86 / 255).setFill()
        NSBezierPath(roundedRect: railRect, xRadius: 2, yRadius: 2).fill()

        let fillW = max(0, thumbX - padX)
        if fillW > 1 {
            let fillRect = CGRect(x: padX, y: trackY - trackH * 0.5, width: fillW, height: trackH)
            srgbColor(72 / 255, 152 / 255, 242 / 255).setFill()
            NSBezierPath(roundedRect: fillRect, xRadius: 2, yRadius: 2).fill()
        }

        // Visible tick marks
        srgbColor(128 / 255, 152 / 255, 184 / 255).setStroke()
        for i in 0...4 {
            let tx = padX + (CGFloat(i) / 4.0) * trackW
            let p = NSBezierPath()
            p.lineWidth = 1.1
            p.move(to: CGPoint(x: tx, y: trackY + 6))
            p.line(to: CGPoint(x: tx, y: (i == 0 || i == 4) ? trackY + 11 : trackY + 9))
            p.stroke()
        }

        // Thumb
        let r: CGFloat = dragging ? 7.2 : (hovering ? 6.8 : 6.2)
        let glowAlpha: CGFloat = (dragging || hovering) ? 0.30 : 0.14
        srgbColor(110 / 255, 185 / 255, 255 / 255, glowAlpha).setFill()
        NSBezierPath(ovalIn: CGRect(x: thumbX - r - 2.5, y: trackY - r - 2.5, width: (r + 2.5) * 2, height: (r + 2.5) * 2)).fill()

        let thumbRect = CGRect(x: thumbX - r, y: trackY - r, width: r * 2, height: r * 2)
        srgbColor(236 / 255, 246 / 255, 1).setFill()
        NSBezierPath(ovalIn: thumbRect).fill()
        srgbColor(58 / 255, 138 / 255, 232 / 255).setStroke()
        let border = NSBezierPath(ovalIn: thumbRect)
        border.lineWidth = 1.8
        border.stroke()

        // Min & max limit labels
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10),
            .foregroundColor: srgbColor(158 / 255, 182 / 255, 212 / 255)
        ]
        if !minLabel.isEmpty {
            (minLabel as NSString).draw(at: CGPoint(x: padX - 4, y: trackY + 12), withAttributes: attrs)
        }
        if !maxLabel.isEmpty {
            let sz = (maxLabel as NSString).size(withAttributes: attrs)
            (maxLabel as NSString).draw(at: CGPoint(x: max(padX, bounds.width - padX + 4 - sz.width), y: trackY + 12), withAttributes: attrs)
        }
    }
}

private final class SnowmanPreviewNSView: NSView {
    private var animTime: Float = 0
    private var timer: Timer?
    var lightBackground = false { didSet { needsDisplay = true } }

    override var isFlipped: Bool { true }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        if window != nil && timer == nil {
            timer = Timer.scheduledTimer(withTimeInterval: 0.04, repeats: true) { [weak self] _ in
                guard let self = self else { return }
                self.animTime += 0.04
                self.needsDisplay = true
            }
        } else if window == nil {
            timer?.invalidate()
            timer = nil
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        let bg = lightBackground
            ? srgbCG(245 / 255, 247 / 255, 250 / 255)
            : srgbCG(26 / 255, 33 / 255, 46 / 255)
        ctx.setFillColor(bg)
        ctx.fill(bounds)

        // Snow ground strip
        ctx.setFillColor(srgbCG(240 / 255, 246 / 255, 1))
        ctx.fill(CGRect(x: 0, y: 174, width: bounds.width, height: 34))
        ctx.setStrokeColor(srgbCG(162 / 255, 190 / 255, 220 / 255))
        ctx.setLineWidth(1.2)
        ctx.move(to: CGPoint(x: 0, y: 174))
        ctx.addLine(to: CGPoint(x: bounds.width, y: 174))
        ctx.strokePath()

        let style = SnowmanController.buildPreviewStyle(SnowSettings.shared)
        SnowmanPainter.paint(
            in: ctx,
            anchorX: bounds.width * 0.5,
            anchorBaseY: 182,
            scale: 1.45,
            animTime: animTime,
            nearMouse: true,
            fadeAlpha: 1,
            style: style
        )
    }
}

// MARK: - Main Settings Window Controller (100% Pure AppKit, macOS 10.13+)

final class SettingsWindowController: NSWindowController, NSTextFieldDelegate {
    private let settings = SnowSettings.shared
    private let onSpawnSnowman: () -> Void
    private let onQuitApp: () -> Void
    private let getTelemetry: () -> TelemetrySnapshot
    private let onRestartForUpdate: () -> Void

    private var telemetryTimer: Timer?
    private var suppressUI = false
    private var pendingUpdate: UpdateInfo?
    private var isUpdateBusy = false

    private var tabButtons: [FlatButton] = []
    private var pages: [NSView] = []
    private var selectedTab = 0

    // Tab 1 controls
    private var slDensity: ModernSliderView!
    private var tfDensity: NSTextField!
    private var slSize: ModernSliderView!
    private var lblSizeVal: NSTextField!
    private var slSpeed: ModernSliderView!
    private var lblSpeedVal: NSTextField!
    private var slWind: ModernSliderView!
    private var lblWindVal: NSTextField!
    private var slTurb: ModernSliderView!
    private var lblTurbVal: NSTextField!
    private var slWinPile: ModernSliderView!
    private var lblWinPileVal: NSTextField!
    private var slBotPile: ModernSliderView!
    private var lblBotPileVal: NSTextField!
    private var chkWindows: NSButton!
    private var chkBottom: NSButton!
    private var chkMouse: NSButton!
    private var chkFullscreen: NSButton!

    // Tab 2 controls
    private var tfFps: NSTextField!
    private var chkUncapped: NSButton!
    private var slMem: ModernSliderView!
    private var lblMemVal: NSTextField!
    private var lblMemDetails: NSTextField!
    private var lblTelemetry: NSTextField!

    // Tab 3 controls
    private var previewView: SnowmanPreviewNSView!
    private var btnPreviewBg: FlatButton!
    private var chkSnowman: NSButton!
    private var popHatMode: NSPopUpButton!
    private var chkRandomColors: NSButton!
    private var wellHat: NSColorWell!
    private var wellScarf: NSColorWell!
    private var wellStripe: NSColorWell!
    private var tfMinSec: NSTextField!
    private var tfMaxSec: NSTextField!
    private var tfLifeSec: NSTextField!

    // Tab 4 controls
    private var chkAutoCheckUpdates: NSButton!
    private var chkAutoInstallUpdates: NSButton!
    private var tfUpdateSource: NSTextField!
    private var lblUpdateStatus: NSTextField!
    private var pbUpdate: NSProgressIndicator!
    private var btnCheckUpdates: FlatButton!
    private var btnDownloadUpdate: FlatButton!

    private let bgMain = srgbColor(22 / 255, 28 / 255, 38 / 255)
    private let bgDark = srgbColor(16 / 255, 21 / 255, 30 / 255)
    private let textMain = srgbColor(236 / 255, 242 / 255, 250 / 255)
    private let textSub = srgbColor(162 / 255, 192 / 255, 224 / 255)
    private let accentBlue = srgbColor(145 / 255, 195 / 255, 250 / 255)

    init(
        onSpawnSnowman: @escaping () -> Void,
        onQuitApp: @escaping () -> Void,
        getTelemetry: @escaping () -> TelemetrySnapshot,
        onRestartForUpdate: @escaping () -> Void = {}
    ) {
        self.onSpawnSnowman = onSpawnSnowman
        self.onQuitApp = onQuitApp
        self.getTelemetry = getTelemetry
        self.onRestartForUpdate = onRestartForUpdate

        let win = NSWindow(
            contentRect: CGRect(x: 0, y: 0, width: 530, height: 615),
            styleMask: [.titled, .closable, .miniaturizable],
            backing: .buffered,
            defer: false
        )
        win.title = "Настройки — DesktopSnow"
        win.isReleasedWhenClosed = false
        win.backgroundColor = bgMain
        if #available(macOS 10.14, *) {
            win.appearance = NSAppearance(named: .darkAqua)
        }

        super.init(window: win)
        buildUI()
        loadValues()
        selectTab(0)
        win.center()
    }

    required init?(coder: NSCoder) { nil }

    func showAndFocus(tabIndex: Int? = nil, triggerUpdateCheck: Bool = false, knownUpdate: UpdateInfo? = nil) {
        loadValues()
        if telemetryTimer == nil {
            telemetryTimer = Timer.scheduledTimer(withTimeInterval: 0.5, repeats: true) { [weak self] _ in
                self?.refreshTelemetry()
            }
        }
        if let idx = tabIndex {
            selectTab(idx)
        }
        refreshTelemetry()
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
        if let known = knownUpdate {
            showFoundUpdate(known)
        } else if triggerUpdateCheck {
            startUpdateCheck()
        }
    }

    private func buildUI() {
        guard let win = window else { return }
        let root = FlippedView(frame: CGRect(x: 0, y: 0, width: 530, height: 615))
        root.wantsLayer = true
        root.layer?.backgroundColor = bgMain.cgColor
        win.contentView = root

        // Top tab bar
        let tabBar = FlippedView(frame: CGRect(x: 0, y: 0, width: 530, height: 48))
        tabBar.wantsLayer = true
        tabBar.layer?.backgroundColor = bgDark.cgColor
        root.addSubview(tabBar)

        let titles = ["Снег и физика", "FPS и память", "Снеговик", "Обновления"]
        let tabRects: [CGRect] = [
            CGRect(x: 14, y: 9, width: 122, height: 30),
            CGRect(x: 144, y: 9, width: 122, height: 30),
            CGRect(x: 274, y: 9, width: 118, height: 30),
            CGRect(x: 400, y: 9, width: 116, height: 30)
        ]
        for (i, title) in titles.enumerated() {
            let b = FlatButton(frame: tabRects[i])
            b.title = title
            b.labelFont = NSFont.systemFont(ofSize: 12)
            b.tag = i
            b.target = self
            b.action = #selector(tabTapped(_:))
            tabBar.addSubview(b)
            tabButtons.append(b)
        }

        // Pages
        let pageRect = CGRect(x: 0, y: 48, width: 530, height: 513)
        let p0 = FlippedView(frame: pageRect)
        let p1 = FlippedView(frame: pageRect)
        let p2 = FlippedView(frame: pageRect)
        let p3 = FlippedView(frame: pageRect)
        buildSnowPage(p0)
        buildPerfPage(p1)
        buildSnowmanPage(p2)
        buildUpdatesPage(p3)
        root.addSubview(p0)
        root.addSubview(p1)
        root.addSubview(p2)
        root.addSubview(p3)
        pages = [p0, p1, p2, p3]

        // Footer
        let footer = FlippedView(frame: CGRect(x: 0, y: 561, width: 530, height: 54))
        footer.wantsLayer = true
        footer.layer?.backgroundColor = srgbCG(18 / 255, 23 / 255, 33 / 255)
        root.addSubview(footer)

        let btnQuit = FlatButton(frame: CGRect(x: 14, y: 12, width: 150, height: 30))
        btnQuit.title = "Выйти из программы"
        btnQuit.fillColor = srgbColor(88 / 255, 36 / 255, 46 / 255)
        btnQuit.strokeColor = srgbColor(132 / 255, 58 / 255, 70 / 255)
        btnQuit.labelFont = NSFont.systemFont(ofSize: 12)
        btnQuit.target = self
        btnQuit.action = #selector(quitTapped)
        footer.addSubview(btnQuit)

        let hint = makeLabel("Применяется сразу", frame: CGRect(x: 172, y: 18, width: 135, height: 18), size: 11, color: srgbColor(135 / 255, 175 / 255, 215 / 255))
        footer.addSubview(hint)

        let btnReset = FlatButton(frame: CGRect(x: 314, y: 12, width: 96, height: 30))
        btnReset.title = "Сбросить"
        btnReset.target = self
        btnReset.action = #selector(resetTapped)
        footer.addSubview(btnReset)

        let btnClose = FlatButton(frame: CGRect(x: 418, y: 12, width: 98, height: 30))
        btnClose.title = "Закрыть"
        btnClose.fillColor = srgbColor(46 / 255, 124 / 255, 212 / 255)
        btnClose.strokeColor = srgbColor(76 / 255, 148 / 255, 232 / 255)
        btnClose.target = self
        btnClose.action = #selector(closeTapped)
        footer.addSubview(btnClose)
    }

    private func buildSnowPage(_ p: NSView) {
        var y: CGFloat = 14
        addHeader(p, "Параметры снегопада", y: &y)

        p.addSubview(makeLabel("Количество снежинок (%):", frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        slDensity = ModernSliderView(frame: CGRect(x: 215, y: y, width: 214, height: 36))
        slDensity.minimum = 10; slDensity.maximum = 500; slDensity.step = 10
        slDensity.minLabel = "10%"; slDensity.maxLabel = "500%"
        slDensity.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            self.suppressUI = true
            self.tfDensity.stringValue = "\(Int(v.rounded()))"
            self.suppressUI = false
            self.settings.density = v
            self.settings.notifyChanged()
        }
        p.addSubview(slDensity)

        tfDensity = makeField(frame: CGRect(x: 438, y: y + 2, width: 72, height: 24))
        p.addSubview(tfDensity)
        y += 42

        (slSize, lblSizeVal) = addSliderRow(p, "Размер падающего снега:", min: 0.4, max: 3.0, step: 0.1, minLbl: "0.4x", maxLbl: "3.0x", y: &y) { [weak self] v in
            self?.settings.flakeSize = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slSpeed, lblSpeedVal) = addSliderRow(p, "Скорость падения:", min: 0.3, max: 2.5, step: 0.1, minLbl: "0.3x", maxLbl: "2.5x", y: &y) { [weak self] v in
            self?.settings.fallSpeed = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slWind, lblWindVal) = addSliderRow(p, "Сила ветра:", min: 0.0, max: 3.0, step: 0.1, minLbl: "0.0x", maxLbl: "3.0x", y: &y) { [weak self] v in
            self?.settings.wind = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slTurb, lblTurbVal) = addSliderRow(p, "Динамичность и порывы:", min: 0.0, max: 3.0, step: 0.1, minLbl: "0.0x", maxLbl: "3.0x", y: &y) { [weak self] v in
            self?.settings.turbulence = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slWinPile, lblWinPileVal) = addSliderRow(p, "Макс. сугроб (окна):", min: 4, max: 32, step: 1, minLbl: "4 px", maxLbl: "32 px", y: &y) { [weak self] v in
            self?.settings.maxWindowPile = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }
        (slBotPile, lblBotPileVal) = addSliderRow(p, "Макс. сугроб (Dock / низ):", min: 6, max: 40, step: 1, minLbl: "6 px", maxLbl: "40 px", y: &y) { [weak self] v in
            self?.settings.maxBottomPile = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }

        y += 8
        addHeader(p, "Взаимодействие", y: &y)
        chkWindows = addCheckbox(p, "Снег остаётся на окнах и программах", y: &y, action: #selector(checkboxChanged))
        chkBottom = addCheckbox(p, "Снег остаётся у Dock и внизу экрана", y: &y, action: #selector(checkboxChanged))
        chkMouse = addCheckbox(p, "Снежинки закручиваются от курсора", y: &y, action: #selector(checkboxChanged))
        chkFullscreen = addCheckbox(p, "Пауза в полноэкранных играх и видео", y: &y, action: #selector(checkboxChanged))
    }

    private func buildPerfPage(_ p: NSView) {
        var y: CGFloat = 14
        addHeader(p, "Частота кадров (FPS)", y: &y)

        p.addSubview(makeLabel("Целевой FPS:", frame: CGRect(x: 18, y: y + 4, width: 170, height: 20), size: 12.5, color: textMain))
        tfFps = makeField(frame: CGRect(x: 205, y: y + 1, width: 78, height: 24))
        p.addSubview(tfFps)

        let presets = [30, 60, 120, 144, 240]
        for (idx, fps) in presets.enumerated() {
            let chip = FlatButton(frame: CGRect(x: CGFloat(294 + idx * 43), y: y + 1, width: 39, height: 24))
            chip.title = "\(fps)"
            chip.tag = fps
            chip.labelFont = NSFont.systemFont(ofSize: 11.5)
            chip.fillColor = srgbColor(36 / 255, 45 / 255, 60 / 255)
            chip.target = self
            chip.action = #selector(fpsChipTapped(_:))
            p.addSubview(chip)
        }
        y += 34

        chkUncapped = addCheckbox(p, "Не ограничивать FPS (максимально возможная частота)", y: &y, action: #selector(checkboxChanged))
        p.addSubview(makeLabel("Можно ввести любое значение FPS или снять лимит полностью.", frame: CGRect(x: 20, y: y, width: 490, height: 18), size: 11, color: srgbColor(145 / 255, 165 / 255, 192 / 255)))
        y += 28

        let btnOldMac = FlatButton(frame: CGRect(x: 18, y: y, width: 320, height: 28))
        btnOldMac.title = "Экономный режим для старых Mac (30 FPS / 64 МБ)"
        btnOldMac.fillColor = srgbColor(38 / 255, 62 / 255, 92 / 255)
        btnOldMac.labelFont = NSFont.systemFont(ofSize: 11.8)
        btnOldMac.target = self
        btnOldMac.action = #selector(lowSpecPresetTapped)
        p.addSubview(btnOldMac)
        y += 42

        addHeader(p, "Оперативная память (RAM) и буферы", y: &y)

        (slMem, lblMemVal) = addSliderRow(p, "Бюджет памяти (МБ):", min: 64, max: 1024, step: 16, minLbl: "64 МБ", maxLbl: "1024 МБ", y: &y) { [weak self] v in
            self?.settings.memoryBudgetMb = v
            self?.refreshLabels()
            self?.settings.notifyChanged()
        }

        lblMemDetails = makeLabel("", frame: CGRect(x: 20, y: y + 2, width: 490, height: 22), size: 11.5, color: textSub)
        p.addSubview(lblMemDetails)
        y += 38

        addHeader(p, "Мониторинг в реальном времени", y: &y)

        let telBox = FlippedView(frame: CGRect(x: 18, y: y, width: 492, height: 70))
        telBox.wantsLayer = true
        telBox.layer?.backgroundColor = bgDark.cgColor
        telBox.layer?.cornerRadius = 6
        p.addSubview(telBox)

        lblTelemetry = makeLabel("", frame: CGRect(x: 14, y: 12, width: 464, height: 46), size: 12.5, color: srgbColor(185 / 255, 225 / 255, 255 / 255))
        lblTelemetry.font = NSFont.userFixedPitchFont(ofSize: 12.5) ?? NSFont.systemFont(ofSize: 12.5)
        telBox.addSubview(lblTelemetry)
    }

    private func buildSnowmanPage(_ p: NSView) {
        let previewBox = FlippedView(frame: CGRect(x: 18, y: 16, width: 168, height: 256))
        previewBox.wantsLayer = true
        previewBox.layer?.backgroundColor = bgDark.cgColor
        previewBox.layer?.cornerRadius = 6
        p.addSubview(previewBox)

        previewView = SnowmanPreviewNSView(frame: CGRect(x: 8, y: 8, width: 152, height: 206))
        previewBox.addSubview(previewView)

        btnPreviewBg = FlatButton(frame: CGRect(x: 8, y: 220, width: 152, height: 28))
        btnPreviewBg.title = "Фон: тёмный"
        btnPreviewBg.labelFont = NSFont.systemFont(ofSize: 11.5)
        btnPreviewBg.target = self
        btnPreviewBg.action = #selector(togglePreviewBg)
        previewBox.addSubview(btnPreviewBg)

        let rx: CGFloat = 202
        var ry: CGFloat = 16

        chkSnowman = makeCheckbox("Показывать случайного снеговика", frame: CGRect(x: rx, y: ry, width: 310, height: 22), action: #selector(checkboxChanged))
        p.addSubview(chkSnowman)
        ry += 30

        p.addSubview(makeLabel("Головной убор:", frame: CGRect(x: rx, y: ry + 4, width: 120, height: 20), size: 12.5, color: textMain))
        popHatMode = NSPopUpButton(frame: CGRect(x: rx + 124, y: ry, width: 184, height: 26), pullsDown: false)
        popHatMode.addItems(withTitles: ["Случайный выбор", "Цилиндр", "Вязаная шапка"])
        popHatMode.target = self
        popHatMode.action = #selector(hatModeChanged)
        p.addSubview(popHatMode)
        ry += 34

        chkRandomColors = makeCheckbox("Случайная палитра при появлении", frame: CGRect(x: rx, y: ry, width: 310, height: 22), action: #selector(checkboxChanged))
        p.addSubview(chkRandomColors)
        ry += 32

        wellHat = addColorRow(p, title: "Цвет цилиндра / шапки:", x: rx, y: &ry, tag: 1,
                              presets: [0x222630, 0x1E3A6E, 0x7E1F32, 0x1F5E4B, 0xE4ECF6])
        wellScarf = addColorRow(p, title: "Цвет шарфа и ленты:", x: rx, y: &ry, tag: 2,
                                presets: [0xD73038, 0x2098A2, 0x306CCD, 0xD89624, 0x9A3EA4])
        wellStripe = addColorRow(p, title: "Цвет полос и отворота:", x: rx, y: &ry, tag: 3,
                                 presets: [0xF8E1C3, 0xFFFFFF, 0xFAD455, 0xA5E4FA, 0x2E3644])

        var ty: CGFloat = 312
        addHeader(p, "Появление на экране", y: &ty)

        p.addSubview(makeLabel("Интервал появления (сек):", frame: CGRect(x: 20, y: ty + 3, width: 195, height: 20), size: 12.5, color: textMain))
        tfMinSec = makeField(frame: CGRect(x: 220, y: ty, width: 68, height: 24))
        p.addSubview(tfMinSec)
        p.addSubview(makeLabel("—", frame: CGRect(x: 294, y: ty + 3, width: 18, height: 20), size: 12.5, color: textMain))
        tfMaxSec = makeField(frame: CGRect(x: 314, y: ty, width: 68, height: 24))
        p.addSubview(tfMaxSec)
        ty += 34

        p.addSubview(makeLabel("Время до таяния без клика (сек):", frame: CGRect(x: 20, y: ty + 3, width: 225, height: 20), size: 12.5, color: textMain))
        tfLifeSec = makeField(frame: CGRect(x: 250, y: ty, width: 74, height: 24))
        p.addSubview(tfLifeSec)
        ty += 42

        let btnSummon = FlatButton(frame: CGRect(x: 18, y: ty, width: 320, height: 32))
        btnSummon.title = "Позвать / обновить снеговика на экране"
        btnSummon.fillColor = srgbColor(40 / 255, 96 / 255, 158 / 255)
        btnSummon.target = self
        btnSummon.action = #selector(summonTapped)
        p.addSubview(btnSummon)
    }

    private func buildUpdatesPage(_ p: NSView) {
        var y: CGFloat = 18
        addHeader(p, "Обновления по сети", y: &y)

        p.addSubview(makeLabel(
            "Текущая установленная версия: v\(Updater.currentVersion)",
            frame: CGRect(x: 20, y: y, width: 490, height: 20),
            size: 12.5,
            bold: true,
            color: textMain
        ))
        y += 28

        chkAutoCheckUpdates = addCheckbox(p, "Автоматически проверять обновления при запуске", y: &y, action: #selector(checkboxChanged))
        chkAutoInstallUpdates = addCheckbox(p, "Скачивать и устанавливать обновления автоматически (как в играх)", y: &y, action: #selector(checkboxChanged))

        y += 6
        p.addSubview(makeLabel(
            "Источник обновлений (GitHub user/repo или HTTPS URL на version.json):",
            frame: CGRect(x: 20, y: y, width: 490, height: 18),
            size: 12,
            color: textSub
        ))
        y += 22

        tfUpdateSource = makeField(frame: CGRect(x: 20, y: y, width: 490, height: 24))
        p.addSubview(tfUpdateSource)
        y += 36

        let statusBox = FlippedView(frame: CGRect(x: 20, y: y, width: 490, height: 132))
        statusBox.wantsLayer = true
        statusBox.layer?.backgroundColor = bgDark.cgColor
        statusBox.layer?.cornerRadius = 5
        statusBox.layer?.borderWidth = 1
        statusBox.layer?.borderColor = srgbCG(46 / 255, 58 / 255, 78 / 255)
        p.addSubview(statusBox)

        lblUpdateStatus = makeLabel(
            "Нажми «Проверить сейчас», чтобы проверить наличие новой версии.",
            frame: CGRect(x: 12, y: 12, width: 466, height: 88),
            size: 12,
            color: textMain
        )
        statusBox.addSubview(lblUpdateStatus)

        pbUpdate = NSProgressIndicator(frame: CGRect(x: 12, y: 106, width: 466, height: 14))
        pbUpdate.style = .bar
        pbUpdate.isIndeterminate = false
        pbUpdate.minValue = 0
        pbUpdate.maxValue = 100
        pbUpdate.doubleValue = 0
        pbUpdate.isHidden = true
        statusBox.addSubview(pbUpdate)
        y += 146

        btnCheckUpdates = FlatButton(frame: CGRect(x: 20, y: y, width: 182, height: 32))
        btnCheckUpdates.title = "Проверить сейчас"
        btnCheckUpdates.target = self
        btnCheckUpdates.action = #selector(checkUpdatesTapped)
        p.addSubview(btnCheckUpdates)

        btnDownloadUpdate = FlatButton(frame: CGRect(x: 214, y: y, width: 204, height: 32))
        btnDownloadUpdate.title = "Скачать и установить"
        btnDownloadUpdate.fillColor = srgbColor(44 / 255, 122 / 255, 77 / 255)
        btnDownloadUpdate.strokeColor = srgbColor(64 / 255, 152 / 255, 98 / 255)
        btnDownloadUpdate.isEnabled = false
        btnDownloadUpdate.target = self
        btnDownloadUpdate.action = #selector(downloadUpdateTapped)
        p.addSubview(btnDownloadUpdate)
        y += 46

        p.addSubview(makeLabel(
            "Если программа собрана через GitHub Actions из твоего репозитория, адрес репозитория прописывается автоматически. При выходе нового релиза все друзья получат обновление по сети без ручного скачивания .app.",
            frame: CGRect(x: 20, y: y, width: 490, height: 60),
            size: 11.5,
            color: textSub
        ))
    }

    // MARK: Row Builders

    private func addHeader(_ p: NSView, _ title: String, y: inout CGFloat) {
        p.addSubview(makeLabel(title, frame: CGRect(x: 18, y: y, width: 400, height: 20), size: 13, bold: true, color: accentBlue))
        y += 24
    }

    private func addSliderRow(
        _ p: NSView,
        _ title: String,
        min: Double,
        max: Double,
        step: Double,
        minLbl: String,
        maxLbl: String,
        y: inout CGFloat,
        onChange: @escaping (Double) -> Void
    ) -> (ModernSliderView, NSTextField) {
        p.addSubview(makeLabel(title, frame: CGRect(x: 18, y: y + 4, width: 195, height: 20), size: 12.5, color: textMain))
        let sl = ModernSliderView(frame: CGRect(x: 215, y: y, width: 222, height: 36))
        sl.minimum = min; sl.maximum = max; sl.step = step
        sl.minLabel = minLbl; sl.maxLabel = maxLbl
        sl.onChanged = { [weak self] v in
            guard let self = self, !self.suppressUI else { return }
            onChange(v)
        }
        p.addSubview(sl)

        let valLbl = makeLabel("", frame: CGRect(x: 442, y: y + 4, width: 68, height: 20), size: 12.5, color: textSub)
        valLbl.alignment = .right
        p.addSubview(valLbl)
        y += 40
        return (sl, valLbl)
    }

    private func addCheckbox(_ p: NSView, _ title: String, y: inout CGFloat, action: Selector) -> NSButton {
        let chk = makeCheckbox(title, frame: CGRect(x: 20, y: y, width: 490, height: 22), action: action)
        p.addSubview(chk)
        y += 26
        return chk
    }

    private func makeCheckbox(_ title: String, frame: CGRect, action: Selector) -> NSButton {
        let chk = NSButton(checkboxWithTitle: title, target: self, action: action)
        chk.frame = frame
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 12.5),
            .foregroundColor: textMain
        ]
        chk.attributedTitle = NSAttributedString(string: title, attributes: attrs)
        return chk
    }

    private func addColorRow(_ p: NSView, title: String, x: CGFloat, y: inout CGFloat, tag: Int, presets: [Int]) -> NSColorWell {
        p.addSubview(makeLabel(title, frame: CGRect(x: x, y: y, width: 280, height: 18), size: 12.5, color: textMain))
        y += 22

        let well = NSColorWell(frame: CGRect(x: x, y: y, width: 48, height: 24))
        well.tag = tag
        well.target = self
        well.action = #selector(colorWellChanged(_:))
        p.addSubview(well)

        for (i, hex) in presets.enumerated() {
            let sw = FlatButton(frame: CGRect(x: x + 58 + CGFloat(i) * 30, y: y + 1, width: 25, height: 22))
            sw.fillColor = SnowSettings.nsColor(hex: hex)
            sw.strokeColor = srgbColor(120 / 255, 145 / 255, 175 / 255)
            sw.tag = (tag << 24) | hex
            sw.target = self
            sw.action = #selector(swatchTapped(_:))
            p.addSubview(sw)
        }
        y += 34
        return well
    }

    private func makeLabel(_ text: String, frame: CGRect, size: CGFloat, bold: Bool = false, color: NSColor) -> NSTextField {
        let lbl = NSTextField(labelWithString: text)
        lbl.frame = frame
        lbl.font = bold ? NSFont.boldSystemFont(ofSize: size) : NSFont.systemFont(ofSize: size)
        lbl.textColor = color
        lbl.lineBreakMode = .byWordWrapping
        return lbl
    }

    private func makeField(frame: CGRect) -> NSTextField {
        let tf = NSTextField(frame: frame)
        tf.font = NSFont.systemFont(ofSize: 12.5)
        tf.textColor = .white
        tf.backgroundColor = srgbColor(36 / 255, 44 / 255, 58 / 255)
        tf.drawsBackground = true
        tf.isBezeled = true
        tf.bezelStyle = .roundedBezel
        tf.delegate = self
        return tf
    }

    // MARK: State Binding

    private func loadValues() {
        suppressUI = true
        defer { suppressUI = false }

        slDensity.value = min(500, max(10, settings.density))
        tfDensity.stringValue = "\(Int(settings.density.rounded()))"
        slSize.value = settings.flakeSize
        slSpeed.value = settings.fallSpeed
        slWind.value = settings.wind
        slTurb.value = settings.turbulence
        slWinPile.value = settings.maxWindowPile
        slBotPile.value = settings.maxBottomPile

        chkWindows.state = settings.settleOnWindows ? .on : .off
        chkBottom.state = settings.settleOnBottom ? .on : .off
        chkMouse.state = settings.mouseSwirl ? .on : .off
        chkFullscreen.state = settings.pauseOnFullscreen ? .on : .off

        tfFps.stringValue = "\(Int(settings.targetFps.rounded()))"
        tfFps.isEnabled = !settings.uncappedFps
        chkUncapped.state = settings.uncappedFps ? .on : .off
        slMem.value = settings.memoryBudgetMb

        chkSnowman.state = settings.snowmanEnabled ? .on : .off
        popHatMode.selectItem(at: max(0, min(2, settings.hatMode)))
        chkRandomColors.state = settings.randomColors ? .on : .off
        wellHat.color = SnowSettings.nsColor(hex: settings.hatColorHex)
        wellScarf.color = SnowSettings.nsColor(hex: settings.scarfColorHex)
        wellStripe.color = SnowSettings.nsColor(hex: settings.stripeColorHex)
        tfMinSec.stringValue = "\(Int(settings.snowmanMinInterval.rounded()))"
        tfMaxSec.stringValue = "\(Int(settings.snowmanMaxInterval.rounded()))"
        tfLifeSec.stringValue = "\(Int(settings.snowmanLifetime.rounded()))"

        chkAutoCheckUpdates.state = settings.autoCheckUpdates ? .on : .off
        chkAutoInstallUpdates.state = settings.autoInstallUpdates ? .on : .off
        tfUpdateSource.stringValue = settings.updateSource

        refreshLabels()
        previewView.needsDisplay = true
    }

    private func refreshLabels() {
        lblSizeVal.stringValue = String(format: "%.1fx", settings.flakeSize)
        lblSpeedVal.stringValue = String(format: "%.1fx", settings.fallSpeed)
        lblWindVal.stringValue = String(format: "%.1fx", settings.wind)
        lblTurbVal.stringValue = String(format: "%.1fx", settings.turbulence)
        lblWinPileVal.stringValue = "\(Int(settings.maxWindowPile.rounded())) px"
        lblBotPileVal.stringValue = "\(Int(settings.maxBottomPile.rounded())) px"

        let mem = Int(settings.memoryBudgetMb.rounded())
        lblMemVal.stringValue = "\(mem) МБ"
        let rotFrames = mem >= 512 ? 60 : (mem >= 256 ? 36 : (mem >= 128 ? 18 : 6))
        let debrisCap = mem >= 512 ? 2048 : (mem >= 256 ? 1024 : (mem >= 128 ? 384 : 128))
        let dirtyCap = mem >= 512 ? 65_536 : (mem >= 256 ? 32_768 : (mem >= 128 ? 16_384 : 4_096))
        lblMemDetails.stringValue = "Кристаллов в кэше: \(rotFrames) ракурсов  •  Пул осколков: \(debrisCap)  •  Буфер: \(dirtyCap)"
    }

    private func refreshTelemetry() {
        guard selectedTab == 1, window?.isVisible == true else { return }
        let t = getTelemetry()
        lblTelemetry.stringValue = String(
            format: "FPS: %.1f   |   RAM: %.1f МБ\nСнежинок: %d   |   Ёмкость осколков: %d",
            t.actualFps, t.ramMb, t.flakeCount, t.debrisCapacity
        )
    }

    func selectTab(_ index: Int) {
        selectedTab = index
        for (i, p) in pages.enumerated() { p.isHidden = (i != index) }
        for (i, b) in tabButtons.enumerated() {
            let active = (i == index)
            b.fillColor = active ? srgbColor(44 / 255, 106 / 255, 184 / 255) : srgbColor(28 / 255, 35 / 255, 48 / 255)
            b.labelColor = active ? .white : srgbColor(185 / 255, 200 / 255, 222 / 255)
        }
        refreshTelemetry()
    }

    // MARK: Actions

    @objc private func tabTapped(_ sender: NSButton) {
        selectTab(sender.tag)
    }

    @objc private func checkboxChanged(_ sender: NSButton) {
        guard !suppressUI else { return }
        settings.settleOnWindows = chkWindows.state == .on
        settings.settleOnBottom = chkBottom.state == .on
        settings.mouseSwirl = chkMouse.state == .on
        settings.pauseOnFullscreen = chkFullscreen.state == .on
        settings.uncappedFps = chkUncapped.state == .on
        tfFps.isEnabled = !settings.uncappedFps
        settings.snowmanEnabled = chkSnowman.state == .on
        settings.randomColors = chkRandomColors.state == .on
        settings.autoCheckUpdates = chkAutoCheckUpdates.state == .on
        settings.autoInstallUpdates = chkAutoInstallUpdates.state == .on
        previewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func fpsChipTapped(_ sender: NSButton) {
        suppressUI = true
        chkUncapped.state = .off
        tfFps.isEnabled = true
        tfFps.stringValue = "\(sender.tag)"
        suppressUI = false

        settings.uncappedFps = false
        settings.targetFps = Double(sender.tag)
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func lowSpecPresetTapped() {
        settings.applyLowSpecPreset()
        loadValues()
    }

    @objc private func togglePreviewBg() {
        previewView.lightBackground.toggle()
        btnPreviewBg.title = previewView.lightBackground ? "Фон: светлый" : "Фон: тёмный"
    }

    @objc private func hatModeChanged() {
        guard !suppressUI else { return }
        settings.hatMode = popHatMode.indexOfSelectedItem
        previewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func colorWellChanged(_ sender: NSColorWell) {
        guard !suppressUI else { return }
        let hex = SnowSettings.hex(from: sender.color)
        switch sender.tag {
        case 1: settings.hatColorHex = hex
        case 2: settings.scarfColorHex = hex
        case 3: settings.stripeColorHex = hex
        default: break
        }
        settings.randomColors = false
        chkRandomColors.state = .off
        previewView.needsDisplay = true
        settings.notifyChanged()
    }

    @objc private func swatchTapped(_ sender: NSButton) {
        let rowTag = (sender.tag >> 24) & 0xFF
        let hex = sender.tag & 0xFFFFFF
        let col = SnowSettings.nsColor(hex: hex)
        switch rowTag {
        case 1: settings.hatColorHex = hex; wellHat.color = col
        case 2: settings.scarfColorHex = hex; wellScarf.color = col
        case 3: settings.stripeColorHex = hex; wellStripe.color = col
        default: break
        }
        settings.randomColors = false
        chkRandomColors.state = .off
        previewView.needsDisplay = true
        settings.notifyChanged(saveImmediately: true)
    }

    @objc private func summonTapped() {
        onSpawnSnowman()
    }

    @objc private func checkUpdatesTapped() {
        startUpdateCheck()
    }

    @objc private func downloadUpdateTapped() {
        startUpdateDownloadAndApply()
    }

    func showFoundUpdate(_ info: UpdateInfo) {
        pendingUpdate = info
        pbUpdate.isHidden = true
        pbUpdate.doubleValue = 0
        btnDownloadUpdate.isEnabled = true
        let notes = info.releaseNotes.trimmingCharacters(in: .whitespacesAndNewlines)
        let previewNotes = notes.isEmpty ? "" : "\n\nЧто нового:\n" + String(notes.prefix(240))
        lblUpdateStatus.stringValue = "Доступна новая версия: \(info.version) (установлена v\(Updater.currentVersion)).\(previewNotes)"
    }

    func startUpdateCheck() {
        guard !isUpdateBusy else { return }
        let src = tfUpdateSource.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        settings.updateSource = src
        settings.notifyChanged(saveImmediately: true)

        isUpdateBusy = true
        pendingUpdate = nil
        btnCheckUpdates.isEnabled = false
        btnDownloadUpdate.isEnabled = false
        pbUpdate.isHidden = true
        lblUpdateStatus.stringValue = "Проверяем наличие обновлений..."

        Updater.checkForUpdate(source: src) { [weak self] res in
            guard let self = self else { return }
            self.isUpdateBusy = false
            self.btnCheckUpdates.isEnabled = true

            if !res.hasSource || !res.errorMessage.isEmpty {
                self.lblUpdateStatus.stringValue = res.errorMessage.isEmpty
                    ? "Не удалось проверить обновления."
                    : res.errorMessage
                return
            }

            if res.updateAvailable, let info = res.info {
                self.showFoundUpdate(info)
            } else {
                let ver = res.info?.version ?? Updater.currentVersion
                self.lblUpdateStatus.stringValue = "У тебя уже самая последняя версия (v\(Updater.currentVersion), на сервере: \(ver))."
            }
        }
    }

    func startUpdateDownloadAndApply() {
        guard !isUpdateBusy, let info = pendingUpdate else { return }
        isUpdateBusy = true
        btnCheckUpdates.isEnabled = false
        btnDownloadUpdate.isEnabled = false
        pbUpdate.doubleValue = 0
        pbUpdate.isHidden = false
        lblUpdateStatus.stringValue = "Скачиваем обновление \(info.version)..."

        Updater.downloadVerifyAndStage(
            info: info,
            progress: { [weak self] pct in
                guard let self = self else { return }
                self.pbUpdate.doubleValue = Double(pct)
                self.lblUpdateStatus.stringValue = "Скачиваем обновление \(info.version): \(pct)%"
            },
            completion: { [weak self] result in
                guard let self = self else { return }
                switch result {
                case .failure(let err):
                    self.isUpdateBusy = false
                    self.btnCheckUpdates.isEnabled = true
                    self.btnDownloadUpdate.isEnabled = (self.pendingUpdate != nil)
                    self.pbUpdate.isHidden = true
                    self.lblUpdateStatus.stringValue = err
                case .success(let stagedAppUrl):
                    self.lblUpdateStatus.stringValue = "Проверка SHA-256 пройдена. Перезапускаем DesktopSnow..."
                    if Updater.launchApplyUpdateAndQuit(stagedAppUrl: stagedAppUrl) {
                        self.settings.save()
                        self.onRestartForUpdate()
                    } else {
                        self.isUpdateBusy = false
                        self.btnCheckUpdates.isEnabled = true
                        self.btnDownloadUpdate.isEnabled = true
                        self.lblUpdateStatus.stringValue = "Не удалось запустить установщик обновления. Проверь права на запись в папку с приложением."
                    }
                }
            }
        )
    }

    @objc private func resetTapped() {
        settings.resetDefaults()
        loadValues()
    }

    @objc private func closeTapped() {
        settings.save()
        window?.close()
    }

    @objc private func quitTapped() {
        settings.save()
        onQuitApp()
    }

    func controlTextDidChange(_ obj: Notification) {
        applyTextField(obj.object as? NSTextField, clampBack: false)
    }

    func controlTextDidEndEditing(_ obj: Notification) {
        applyTextField(obj.object as? NSTextField, clampBack: true)
    }

    private func applyTextField(_ tf: NSTextField?, clampBack: Bool) {
        guard let tf = tf, !suppressUI else { return }
        if tf === tfUpdateSource {
            settings.updateSource = tfUpdateSource.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
            settings.notifyChanged(saveImmediately: clampBack)
            return
        }
        let val = Double(tf.stringValue.trimmingCharacters(in: .whitespaces))
        guard let v = val else { return }

        if tf === tfDensity {
            settings.density = v
            settings.clamp()
            suppressUI = true
            slDensity.value = min(500, max(10, settings.density))
            if clampBack { tf.stringValue = "\(Int(settings.density.rounded()))" }
            suppressUI = false
            settings.notifyChanged()
        } else if tf === tfFps {
            settings.targetFps = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tf.stringValue = "\(Int(settings.targetFps.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfMinSec {
            settings.snowmanMinInterval = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tfMinSec.stringValue = "\(Int(settings.snowmanMinInterval.rounded()))"
                tfMaxSec.stringValue = "\(Int(settings.snowmanMaxInterval.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfMaxSec {
            settings.snowmanMaxInterval = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tfMaxSec.stringValue = "\(Int(settings.snowmanMaxInterval.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        } else if tf === tfLifeSec {
            settings.snowmanLifetime = v
            settings.clamp()
            if clampBack {
                suppressUI = true
                tfLifeSec.stringValue = "\(Int(settings.snowmanLifetime.rounded()))"
                suppressUI = false
            }
            settings.notifyChanged()
        }
    }
}
