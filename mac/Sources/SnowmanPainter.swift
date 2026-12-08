import AppKit
import CoreGraphics

enum SnowmanPainter {
    /// Paints the snowman in a top-down coordinate system (`y` increases downward).
    static func paint(
        in ctx: CGContext,
        anchorX: CGFloat,
        anchorBaseY: CGFloat,
        scale: CGFloat,
        animTime: Float,
        nearMouse: Bool,
        fadeAlpha: Float,
        style: SnowmanStyle
    ) {
        let breath = CGFloat(sin(animTime * 2.6)) * 1.1
        let waveAngle: CGFloat = nearMouse
            ? CGFloat(sin(animTime * 10.5)) * 24 - 18
            : CGFloat(sin(animTime * 2.1)) * 6
        let alpha = CGFloat(max(0, min(1, fadeAlpha)))

        ctx.saveGState()
        ctx.setAllowsAntialiasing(true)
        ctx.setShouldAntialias(true)
        ctx.translateBy(x: anchorX, y: anchorBaseY)
        ctx.scaleBy(x: scale, y: scale)

        // Ground shadow (strictly above anchorBaseY so it never touches title bar)
        ctx.setFillColor(srgbCG(70 / 255, 95 / 255, 125 / 255, alpha * 0.20))
        ctx.fillEllipse(in: CGRect(x: -22, y: -6.5, width: 44, height: 6.5))

        // Twig arms
        drawTwigArm(ctx, x: -17, y: -47 + breath * 0.6, dir: -1, angleDeg: -22 + CGFloat(sin(animTime * 1.8)) * 4, alpha: alpha)
        drawTwigArm(ctx, x: 17, y: -47 + breath * 0.6, dir: 1, angleDeg: waveAngle, alpha: alpha)

        // Bottom & middle snowballs
        drawSnowball(ctx, cx: 0, cy: -20, rx: 22, ry: 20, alpha: alpha)
        drawSnowball(ctx, cx: 0, cy: -48 + breath * 0.6, rx: 16.5, ry: 15.5, alpha: alpha)

        // Coal buttons
        ctx.setFillColor(srgbCG(34 / 255, 38 / 255, 46 / 255, alpha))
        ctx.fillEllipse(in: CGRect(x: -2.3, y: -51 + breath * 0.6, width: 4.6, height: 4.6))
        ctx.fillEllipse(in: CGRect(x: -2.3, y: -41 + breath * 0.4, width: 4.6, height: 4.6))
        ctx.fillEllipse(in: CGRect(x: -2.2, y: -26, width: 4.4, height: 4.4))

        // Head
        let headY: CGFloat = -72 + breath
        drawSnowball(ctx, cx: 0, cy: headY, rx: 12.5, ry: 12, alpha: alpha)

        // Scarf
        drawScarf(ctx, cx: 0, cy: -61 + breath * 0.8, t: animTime, style: style, alpha: alpha)

        // Eyes (blink periodically)
        let blinkCycle = animTime.truncatingRemainder(dividingBy: 4.1)
        let blinking = blinkCycle > 3.92
        let coalCol = srgbCG(28 / 255, 32 / 255, 38 / 255, alpha)
        if blinking {
            ctx.setStrokeColor(coalCol)
            ctx.setLineWidth(1.6)
            ctx.setLineCap(.round)
            ctx.move(to: CGPoint(x: -6.2, y: headY - 3))
            ctx.addLine(to: CGPoint(x: -2.6, y: headY - 3))
            ctx.move(to: CGPoint(x: 2.2, y: headY - 3))
            ctx.addLine(to: CGPoint(x: 5.8, y: headY - 3))
            ctx.strokePath()
        } else {
            ctx.setFillColor(coalCol)
            ctx.fillEllipse(in: CGRect(x: -6.0, y: headY - 4.8, width: 3.4, height: 3.6))
            ctx.fillEllipse(in: CGRect(x: 2.4, y: headY - 4.8, width: 3.4, height: 3.6))
            ctx.setFillColor(srgbCG(1, 1, 1, alpha))
            ctx.fillEllipse(in: CGRect(x: -5.2, y: headY - 4.3, width: 1.2, height: 1.2))
            ctx.fillEllipse(in: CGRect(x: 3.2, y: headY - 4.3, width: 1.2, height: 1.2))
        }

        // Smiling coal mouth
        ctx.setFillColor(coalCol)
        ctx.fillEllipse(in: CGRect(x: -5.0, y: headY + 3.2, width: 2.1, height: 2.1))
        ctx.fillEllipse(in: CGRect(x: -2.5, y: headY + 4.4, width: 2.1, height: 2.1))
        ctx.fillEllipse(in: CGRect(x: 0.2, y: headY + 4.5, width: 2.1, height: 2.1))
        ctx.fillEllipse(in: CGRect(x: 2.9, y: headY + 3.5, width: 2.1, height: 2.1))

        // Rosy cheeks
        ctx.setFillColor(srgbCG(1, 130 / 255, 145 / 255, alpha * 0.35))
        ctx.fillEllipse(in: CGRect(x: -9.5, y: headY - 0.5, width: 4.2, height: 2.8))
        ctx.fillEllipse(in: CGRect(x: 5.3, y: headY - 0.5, width: 4.2, height: 2.8))

        // Carrot nose
        ctx.setFillColor(srgbCG(1, 122 / 255, 26 / 255, alpha))
        ctx.setStrokeColor(srgbCG(204 / 255, 80 / 255, 10 / 255, alpha))
        ctx.setLineWidth(1)
        ctx.move(to: CGPoint(x: -0.5, y: headY - 1.5))
        ctx.addLine(to: CGPoint(x: 11.5, y: headY + 0.7))
        ctx.addLine(to: CGPoint(x: -0.5, y: headY + 2.6))
        ctx.closePath()
        ctx.drawPath(using: .fillStroke)

        // Hat
        if style.hasTopHat {
            drawTopHat(ctx, cx: 0, cy: headY - 10, hatColor: style.hatColor, ribbonColor: style.hatRibbonColor, alpha: alpha)
        } else {
            drawBeanie(ctx, cx: 0, cy: headY - 8, mainColor: style.beanieColor, cuffColor: style.scarfStripeColor, alpha: alpha)
        }

        ctx.restoreGState()
    }

    private static func drawSnowball(_ ctx: CGContext, cx: CGFloat, cy: CGFloat, rx: CGFloat, ry: CGFloat, alpha: CGFloat) {
        let rect = CGRect(x: cx - rx, y: cy - ry, width: rx * 2, height: ry * 2)
        ctx.saveGState()
        ctx.addEllipse(in: rect)
        ctx.clip()

        let cs = CGColorSpaceCreateDeviceRGB()
        let colors = [
            srgbCG(1, 1, 1, alpha),
            srgbCG(218 / 255, 232 / 255, 246 / 255, alpha)
        ] as CFArray
        let locs: [CGFloat] = [0, 1]
        if let grad = CGGradient(colorsSpace: cs, colors: colors, locations: locs) {
            let center = CGPoint(x: cx - rx * 0.28, y: cy - ry * 0.30)
            ctx.drawRadialGradient(grad, startCenter: center, startRadius: 1, endCenter: CGPoint(x: cx, y: cy), endRadius: max(rx, ry) * 1.15, options: [.drawsAfterEndLocation])
        }
        ctx.restoreGState()

        ctx.setStrokeColor(srgbCG(132 / 255, 162 / 255, 194 / 255, alpha * 0.85))
        ctx.setLineWidth(1.35)
        ctx.strokeEllipse(in: rect)
    }

    private static func drawTwigArm(_ ctx: CGContext, x: CGFloat, y: CGFloat, dir: CGFloat, angleDeg: CGFloat, alpha: CGFloat) {
        ctx.saveGState()
        ctx.translateBy(x: x, y: y)
        ctx.rotate(by: (angleDeg * dir) * .pi / 180)
        ctx.setStrokeColor(srgbCG(108 / 255, 69 / 255, 36 / 255, alpha))
        ctx.setLineCap(.round)
        ctx.setLineWidth(2.4)
        ctx.move(to: .zero)
        ctx.addLine(to: CGPoint(x: dir * 19, y: -6))
        ctx.strokePath()

        ctx.setLineWidth(1.7)
        ctx.move(to: CGPoint(x: dir * 13, y: -4))
        ctx.addLine(to: CGPoint(x: dir * 18, y: -11))
        ctx.move(to: CGPoint(x: dir * 15, y: -4.5))
        ctx.addLine(to: CGPoint(x: dir * 21, y: -1))
        ctx.strokePath()
        ctx.restoreGState()
    }

    private static func drawScarf(_ ctx: CGContext, cx: CGFloat, cy: CGFloat, t: Float, style: SnowmanStyle, alpha: CGFloat) {
        let mainCg = style.scarfColor.withAlphaComponent(alpha).cgColor
        let stripeCg = style.scarfStripeColor.withAlphaComponent(alpha).cgColor
        let outlineCg = srgbCG(40 / 255, 40 / 255, 60 / 255, alpha * 0.6)
        let sway = CGFloat(sin(t * 3.1)) * 2.2

        ctx.setFillColor(mainCg)
        ctx.setStrokeColor(outlineCg)
        ctx.setLineWidth(1)
        ctx.move(to: CGPoint(x: cx + 4, y: cy + 2))
        ctx.addLine(to: CGPoint(x: cx + 12 + sway, y: cy + 16))
        ctx.addLine(to: CGPoint(x: cx + 5 + sway, y: cy + 17.5))
        ctx.addLine(to: CGPoint(x: cx - 1, y: cy + 3))
        ctx.closePath()
        ctx.drawPath(using: .fillStroke)

        let wrap = CGPath(roundedRect: CGRect(x: cx - 13, y: cy - 3.5, width: 26, height: 7.5), cornerWidth: 2.5, cornerHeight: 2.5, transform: nil)
        ctx.setFillColor(mainCg)
        ctx.addPath(wrap)
        ctx.fillPath()

        ctx.setFillColor(stripeCg)
        ctx.fill(CGRect(x: cx - 5, y: cy - 3.2, width: 4, height: 7))
        ctx.fill(CGRect(x: cx + 3, y: cy - 3.2, width: 3.5, height: 7))
    }

    private static func drawTopHat(_ ctx: CGContext, cx: CGFloat, cy: CGFloat, hatColor: NSColor, ribbonColor: NSColor, alpha: CGFloat) {
        ctx.saveGState()
        ctx.translateBy(x: cx, y: cy)
        ctx.rotate(by: -6 * .pi / 180)

        let srgb = hatColor.usingColorSpace(.sRGB) ?? hatColor
        let hiColor = NSColor(srgbRed: min(1, srgb.redComponent + 0.14),
                              green: min(1, srgb.greenComponent + 0.15),
                              blue: min(1, srgb.blueComponent + 0.17),
                              alpha: alpha)
        let rimColor = NSColor(srgbRed: srgb.redComponent * 0.55,
                               green: srgb.greenComponent * 0.55,
                               blue: srgb.blueComponent * 0.55,
                               alpha: alpha)

        ctx.setFillColor(srgb.withAlphaComponent(alpha).cgColor)
        ctx.addPath(CGPath(roundedRect: CGRect(x: -10.5, y: -19, width: 21, height: 19), cornerWidth: 3, cornerHeight: 3, transform: nil))
        ctx.fillPath()

        ctx.setFillColor(hiColor.cgColor)
        ctx.fill(CGRect(x: -7, y: -17, width: 4, height: 14))

        ctx.setFillColor(ribbonColor.withAlphaComponent(alpha).cgColor)
        ctx.fill(CGRect(x: -10.5, y: -4.5, width: 21, height: 4))

        ctx.setFillColor(srgb.withAlphaComponent(alpha).cgColor)
        ctx.addPath(CGPath(roundedRect: CGRect(x: -16, y: -1.5, width: 32, height: 4.5), cornerWidth: 1.8, cornerHeight: 1.8, transform: nil))
        ctx.fillPath()

        ctx.setStrokeColor(rimColor.cgColor)
        ctx.setLineWidth(1.1)
        ctx.move(to: CGPoint(x: -15, y: 2.8))
        ctx.addLine(to: CGPoint(x: 15, y: 2.8))
        ctx.strokePath()

        ctx.restoreGState()
    }

    private static func drawBeanie(_ ctx: CGContext, cx: CGFloat, cy: CGFloat, mainColor: NSColor, cuffColor: NSColor, alpha: CGFloat) {
        ctx.saveGState()
        ctx.translateBy(x: cx, y: cy)
        ctx.rotate(by: 4 * .pi / 180)

        ctx.setFillColor(mainColor.withAlphaComponent(alpha).cgColor)
        ctx.move(to: CGPoint(x: -12.4, y: -2))
        ctx.addCurve(to: CGPoint(x: 12.4, y: -2),
                     control1: CGPoint(x: -11, y: -17.5),
                     control2: CGPoint(x: 11, y: -17.5))
        ctx.closePath()
        ctx.fillPath()

        let cuffPath = CGPath(roundedRect: CGRect(x: -13.5, y: -3.5, width: 27, height: 6.2), cornerWidth: 2.5, cornerHeight: 2.5, transform: nil)
        ctx.setFillColor(cuffColor.withAlphaComponent(alpha).cgColor)
        ctx.addPath(cuffPath)
        ctx.fillPath()

        let rimCg = srgbCG(132 / 255, 162 / 255, 194 / 255, alpha * 0.8)
        ctx.setStrokeColor(rimCg)
        ctx.setLineWidth(1.15)
        ctx.addPath(cuffPath)
        ctx.strokePath()

        let pomRect = CGRect(x: -4.5, y: -19.5, width: 9, height: 9)
        ctx.setFillColor(srgbCG(248 / 255, 251 / 255, 1, alpha))
        ctx.fillEllipse(in: pomRect)
        ctx.strokeEllipse(in: pomRect)

        ctx.restoreGState()
    }
}
