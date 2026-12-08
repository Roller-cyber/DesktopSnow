import AppKit
import CoreGraphics

final class SnowmanCanvasView: NSView {
    var animTime: Float = 0
    var scale: CGFloat = 1
    var nearMouse: Bool = false
    var fadeAlpha: Float = 1
    var style = SnowmanStyle(
        hasTopHat: true,
        hatColor: NSColor(srgbRed: 34 / 255, green: 38 / 255, blue: 48 / 255, alpha: 1),
        hatRibbonColor: NSColor(srgbRed: 215 / 255, green: 48 / 255, blue: 56 / 255, alpha: 1),
        scarfColor: NSColor(srgbRed: 215 / 255, green: 48 / 255, blue: 56 / 255, alpha: 1),
        scarfStripeColor: NSColor(srgbRed: 248 / 255, green: 225 / 255, blue: 195 / 255, alpha: 1),
        beanieColor: NSColor(srgbRed: 48 / 255, green: 108 / 255, blue: 205 / 255, alpha: 1)
    )

    var onClicked: (() -> Void)?

    override var isFlipped: Bool { true }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool {
        true
    }

    override func resetCursorRects() {
        addCursorRect(CGRect(x: 16, y: 10, width: bounds.width - 32, height: SnowmanWindow.anchorBaseY - 12), cursor: .pointingHand)
    }

    override func mouseDown(with event: NSEvent) {
        let pt = convert(event.locationInWindow, from: nil)
        if pt.y < SnowmanWindow.anchorBaseY - 2 {
            onClicked?()
        }
    }

    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        ctx.clear(bounds)
        SnowmanPainter.paint(
            in: ctx,
            anchorX: SnowmanWindow.anchorX,
            anchorBaseY: SnowmanWindow.anchorBaseY,
            scale: scale,
            animTime: animTime,
            nearMouse: nearMouse,
            fadeAlpha: fadeAlpha,
            style: style
        )
    }
}

final class SnowmanWindow: NSWindow {
    static let winWidth: CGFloat = 116
    static let winHeight: CGFloat = 136
    static let anchorX: CGFloat = 58
    static let anchorBaseY: CGFloat = 126

    private let canvasView = SnowmanCanvasView(frame: CGRect(x: 0, y: 0, width: winWidth, height: winHeight))
    var onSnowmanClicked: (() -> Void)?

    init() {
        super.init(
            contentRect: CGRect(x: -500, y: -500, width: Self.winWidth, height: Self.winHeight),
            styleMask: .borderless,
            backing: .buffered,
            defer: false
        )
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        isReleasedWhenClosed = false
        acceptsMouseMovedEvents = true
        level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.floatingWindow)) + 3)
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]

        canvasView.onClicked = { [weak self] in
            self?.onSnowmanClicked?()
        }
        contentView = canvasView
    }

    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    func showAt(cgX: CGFloat, cgY: CGFloat) {
        setPosition(cgX: cgX, cgY: cgY)
        orderFrontRegardless()
    }

    func setPosition(cgX: CGFloat, cgY: CGFloat) {
        let primaryHeight = NSScreen.screens.first?.frame.height ?? 0
        let appKitY = primaryHeight - (cgY + Self.winHeight)
        setFrameOrigin(NSPoint(x: cgX, y: appKitY))
    }

    func hideSnowman() {
        orderOut(nil)
    }

    func renderFrame(
        cgX: CGFloat,
        cgY: CGFloat,
        animTime: Float,
        spawnProgress: Float,
        fadeAlpha: Float,
        style: SnowmanStyle,
        isExternalDrag: Bool
    ) {
        setPosition(cgX: cgX, cgY: cgY)

        // Never steal mouse during an active external window drag
        ignoresMouseEvents = isExternalDrag

        var scale: CGFloat = 1
        if spawnProgress < 1 {
            let t = max(0, min(1, spawnProgress))
            let inv = 1 - t
            scale = CGFloat(max(0.05, 1 - inv * inv * inv * cos(t * .pi * 1.4)))
        }

        let mouseCG = WindowTracker.appKitPointToCG(NSEvent.mouseLocation)
        let dx = mouseCG.x - (cgX + Self.anchorX)
        let dy = mouseCG.y - (cgY + Self.anchorBaseY - 45)
        let nearMouse = (dx * dx + dy * dy) < (90 * 90)

        canvasView.animTime = animTime
        canvasView.scale = scale
        canvasView.nearMouse = nearMouse
        canvasView.fadeAlpha = fadeAlpha
        canvasView.style = style
        canvasView.needsDisplay = true
    }
}
