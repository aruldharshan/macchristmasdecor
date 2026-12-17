import AppKit
import CoreGraphics

struct Flake {
    var x: CGFloat
    var y: CGFloat
    var radius: CGFloat
    var speed: CGFloat
    var phase: CGFloat
}

final class SnowView: NSView {
    private var flakes: [Flake] = []
    private var elapsed: CGFloat = 0
    private var lastTime: TimeInterval?
    private var windowEdges: [CGRect] = []
    private var lastWindowCheck: CGFloat = 0
    private var snowDepth = Array(repeating: CGFloat(3), count: 100)
    private let treePositions: [CGFloat] = [
        0.04...0.10, 0.16...0.23, 0.39...0.51, 0.70...0.78, 0.86...0.95
    ].map { CGFloat.random(in: $0) }

    override var isOpaque: Bool { false }

    private var groundY: CGFloat {
        guard let screen = window?.screen else { return 10 }
        return max(0, screen.visibleFrame.minY - screen.frame.minY) + 10
    }

    init(frame: CGRect, screen: NSScreen) {
        super.init(frame: frame)
        flakes = (0..<160).map { _ in
            Flake(x: CGFloat.random(in: 0...max(frame.width, 1)),
                  y: CGFloat.random(in: 0...max(frame.height, 1)),
                  radius: CGFloat.random(in: 1.2...3.2),
                  speed: CGFloat.random(in: 18...55),
                  phase: CGFloat.random(in: 0...(.pi * 2)))
        }
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) is not supported") }

    func tick(_ time: TimeInterval) {
        let delta = min(CGFloat(time - (lastTime ?? time)), 0.1)
        lastTime = time
        elapsed += delta
        for i in flakes.indices {
            flakes[i].y -= flakes[i].speed * delta
            flakes[i].x += sin(elapsed + flakes[i].phase) * delta * 9
            let bin = snowBin(for: flakes[i].x)
            if flakes[i].y <= groundY + snowDepth[bin] {
                for offset in -2...2 {
                    let neighbor = bin + offset
                    if snowDepth.indices.contains(neighbor) {
                        snowDepth[neighbor] = min(75, snowDepth[neighbor] + max(0, 3 - CGFloat(abs(offset))))
                    }
                }
                flakes[i].y = bounds.height + 5
                flakes[i].x = CGFloat.random(in: 0...max(bounds.width, 1))
            }
            if flakes[i].x < -5 { flakes[i].x = bounds.width + 5 }
            if flakes[i].x > bounds.width + 5 { flakes[i].x = -5 }
        }
        let sweeperX = cleanerPosition().x
        for i in snowDepth.indices {
            let x = CGFloat(i) / CGFloat(snowDepth.count - 1) * bounds.width
            if abs(x - sweeperX) < 35 {
                snowDepth[i] = max(3, snowDepth[i] - delta * 24)
            }
        }
        if elapsed - lastWindowCheck > 0.5 {
            windowEdges = findWindowEdges()
            lastWindowCheck = elapsed
        }
        needsDisplay = true
    }

    func resetClock() { lastTime = nil }

    private func snowBin(for x: CGFloat) -> Int {
        let fraction = min(max(x / max(bounds.width, 1), 0), 1)
        return min(Int(fraction * CGFloat(snowDepth.count)), snowDepth.count - 1)
    }

    private func cleanerPosition() -> (x: CGFloat, direction: CGFloat) {
        let left: CGFloat = 35
        let right = max(left, bounds.width - 35)
        let journey = (elapsed / max((right - left) / 45, 1)).truncatingRemainder(dividingBy: 2)
        let fraction = journey <= 1 ? journey : 2 - journey
        return (left + fraction * (right - left), journey <= 1 ? 1 : -1)
    }

    private func findWindowEdges() -> [CGRect] {
        guard let screen = window?.screen,
              let main = NSScreen.screens.first,
              let entries = CGWindowListCopyWindowInfo(.optionOnScreenOnly, kCGNullWindowID) as? [[String: Any]]
        else { return [] }
        var edges: [CGRect] = []
        var occluders: [CGRect] = []
        for entry in entries {
            guard let pid = entry[kCGWindowOwnerPID as String] as? Int32,
                  pid != ProcessInfo.processInfo.processIdentifier,
                  NSRunningApplication(processIdentifier: pid)?.activationPolicy == .regular,
                  let layer = entry[kCGWindowLayer as String] as? Int, layer == 0,
                  let dictionary = entry[kCGWindowBounds as String] as? [String: NSNumber],
                  let x = dictionary["X"], let y = dictionary["Y"],
                  let width = dictionary["Width"], let height = dictionary["Height"]
            else { continue }
            let rect = CGRect(x: x.doubleValue, y: y.doubleValue,
                              width: width.doubleValue, height: height.doubleValue)
            guard rect.width > 250, rect.height > 150 else { continue }
            let appRect = CGRect(x: rect.minX, y: main.frame.maxY - rect.maxY,
                                 width: rect.width, height: rect.height)
            let edgeY = appRect.maxY - screen.frame.minY
            let left = max(appRect.minX, screen.frame.minX)
            let right = min(appRect.maxX, screen.frame.maxX)
            if right > left, edgeY > 24, edgeY <= bounds.height {
                var segments = [(left, right)]
                for cover in occluders where cover.minY < appRect.maxY && cover.maxY >= appRect.maxY {
                    segments = segments.flatMap { start, end in
                        if cover.maxX <= start || cover.minX >= end { return [(start, end)] }
                        var visible: [(CGFloat, CGFloat)] = []
                        if cover.minX > start { visible.append((start, min(cover.minX, end))) }
                        if cover.maxX < end { visible.append((max(cover.maxX, start), end)) }
                        return visible
                    }
                }
                for (start, end) in segments where end - start > 45 {
                    edges.append(CGRect(x: start - screen.frame.minX,
                                        y: min(edgeY, bounds.height - 8), width: end - start, height: 0))
                }
            }
            occluders.append(appRect)
        }
        return edges
    }

    override func draw(_ dirtyRect: NSRect) {
        NSColor.clear.setFill()
        dirtyRect.fill()
        for flake in flakes {
            NSColor.white.withAlphaComponent(0.82).setFill()
            NSBezierPath(ovalIn: CGRect(x: flake.x, y: flake.y,
                                       width: flake.radius * 2, height: flake.radius * 2)).fill()
        }
        drawGround()
        for (i, position) in treePositions.enumerated() {
            drawTree(x: position * bounds.width, scale: 0.85 + CGFloat(i % 3) * 0.1)
        }
        windowEdges.forEach { drawWindowSnow($0) }
        drawLights()
        drawSantaFlyby()
        let cleaner = cleanerPosition()
        drawCleaner(x: cleaner.x, y: groundY + snowDepth[snowBin(for: cleaner.x)], direction: cleaner.direction)
    }

    private func drawSantaFlyby() {
        let phase = elapsed.truncatingRemainder(dividingBy: 75) - 5
        guard phase >= 0, phase < 24, let screen = window?.screen else { return }
        let desktop = NSScreen.screens.reduce(CGRect.null) { $0.union($1.frame) }
        let x = desktop.minX - 650 + (desktop.width + 1300) * phase / 24 - screen.frame.minX
        let y = desktop.maxY - 320 - screen.frame.minY + 8 * sin(phase * 1.5)
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        let transform = NSAffineTransform()
        transform.translateX(by: x, yBy: y)
        transform.scale(by: 0.8)
        transform.concat()

        drawSantaTeam(phase: phase)
    }

    private func drawSantaTeam(phase: CGFloat) {
        let red = NSColor(calibratedRed: 0.34, green: 0.075, blue: 0.13, alpha: 1)
        let darkRed = NSColor(calibratedRed: 0.14, green: 0.045, blue: 0.08, alpha: 1)
        let gold = NSColor(calibratedRed: 0.79, green: 0.66, blue: 0.43, alpha: 1)
        let cream = NSColor(calibratedRed: 0.89, green: 0.87, blue: 0.79, alpha: 1)
        let charcoal = NSColor(calibratedRed: 0.12, green: 0.14, blue: 0.16, alpha: 1)
        func oval(_ rect: CGRect, _ color: NSColor) {
            color.setFill()
            NSBezierPath(ovalIn: rect).fill()
        }
        func fill(_ path: NSBezierPath, _ color: NSColor) {
            color.setFill()
            path.fill()
            path.lineWidth = 0.7
            gold.withAlphaComponent(0.55).setStroke()
            path.stroke()
        }
        func stroke(_ points: [CGPoint], color: NSColor, width: CGFloat) {
            guard let first = points.first else { return }
            let path = NSBezierPath()
            path.move(to: first)
            for point in points.dropFirst() { path.line(to: point) }
            path.lineWidth = width
            path.lineCapStyle = .round
            color.setStroke()
            path.stroke()
        }

        for i in 0..<28 {
            let distance = CGFloat(i) * 9
            let sparkleY = 12 + 9 * sin(CGFloat(i) * 2.4 + phase * 0.8)
            let alpha = (1 - CGFloat(i) / 28) * (0.25 + 0.2 * sin(phase * 2 + CGFloat(i)))
            let size: CGFloat = i % 5 == 0 ? 2 : 1
            oval(CGRect(x: -28 - distance, y: sparkleY, width: size, height: size),
                 cream.withAlphaComponent(alpha))
        }
        let reins = NSBezierPath()
        reins.move(to: CGPoint(x: 103, y: 82))
        reins.curve(to: CGPoint(x: 414, y: 93),
                    controlPoint1: CGPoint(x: 215, y: 45),
                    controlPoint2: CGPoint(x: 320, y: 66))
        reins.lineWidth = 0.9
        gold.withAlphaComponent(0.8).setStroke()
        reins.stroke()
        for i in 0..<2 {
            NSGraphicsContext.saveGraphicsState()
            let deerTransform = NSAffineTransform()
            deerTransform.translateX(by: CGFloat(199 + i * 122),
                                     yBy: CGFloat(18 + i * 13) + 2 * sin(phase * 4 + CGFloat(i)))
            deerTransform.concat()
            for leg in 0..<4 {
                let lx = CGFloat(9 + (leg % 2) * 45)
                let stride = 11 * sin(phase * 4.5 + CGFloat(leg) * 1.8)
                let limb = NSBezierPath()
                limb.move(to: CGPoint(x: lx, y: 49))
                limb.curve(to: CGPoint(x: lx + stride - 7, y: 23),
                           controlPoint1: CGPoint(x: lx + stride, y: 39),
                           controlPoint2: CGPoint(x: lx + stride - 10, y: 30))
                limb.line(to: CGPoint(x: lx + stride + (leg % 2 == 0 ? -23 : 21), y: 13))
                limb.lineWidth = leg < 2 ? 2 : 3
                limb.lineCapStyle = .round
                (leg < 2 ? gold.withAlphaComponent(0.5) : charcoal).setStroke()
                limb.stroke()
            }
            let deer = NSBezierPath()
            deer.move(to: CGPoint(x: 0, y: 53))
            deer.curve(to: CGPoint(x: 52, y: 62),
                       controlPoint1: CGPoint(x: -6, y: 73), controlPoint2: CGPoint(x: 35, y: 65))
            deer.curve(to: CGPoint(x: 72, y: 91),
                       controlPoint1: CGPoint(x: 65, y: 68), controlPoint2: CGPoint(x: 61, y: 88))
            deer.line(to: CGPoint(x: 65, y: 105))
            deer.line(to: CGPoint(x: 80, y: 96))
            deer.line(to: CGPoint(x: 96, y: 88))
            deer.line(to: CGPoint(x: 99, y: 83))
            deer.line(to: CGPoint(x: 83, y: 81))
            deer.curve(to: CGPoint(x: 59, y: 45),
                       controlPoint1: CGPoint(x: 75, y: 77), controlPoint2: CGPoint(x: 78, y: 52))
            deer.curve(to: CGPoint(x: 0, y: 53),
                       controlPoint1: CGPoint(x: 35, y: 42), controlPoint2: CGPoint(x: 13, y: 37))
            deer.close()
            fill(deer, charcoal)
            stroke([CGPoint(x: 1, y: 57), CGPoint(x: -11, y: 65)],
                   color: charcoal, width: 3)
            for side in 0..<2 {
                let ax = CGFloat(72 + side * 7)
                stroke([CGPoint(x: ax, y: 94), CGPoint(x: ax - 8, y: 112),
                        CGPoint(x: ax - 5, y: 132)], color: gold, width: 1.4)
                stroke([CGPoint(x: ax - 8, y: 110), CGPoint(x: ax - 22, y: 118),
                        CGPoint(x: ax - 27, y: 130)], color: gold, width: 1.1)
                stroke([CGPoint(x: ax - 7, y: 120), CGPoint(x: ax + 3, y: 129)],
                       color: gold, width: 1.1)
            }
            stroke([CGPoint(x: 63, y: 67), CGPoint(x: 77, y: 74)], color: gold, width: 1.5)
            oval(CGRect(x: 83, y: 89, width: 1.5, height: 1.5), cream)
            NSGraphicsContext.restoreGraphicsState()
        }

        oval(CGRect(x: -15, y: 27, width: 55, height: 66), charcoal)
        let coat = NSBezierPath()
        coat.move(to: CGPoint(x: 18, y: 37))
        coat.curve(to: CGPoint(x: 45, y: 108),
                     controlPoint1: CGPoint(x: 29, y: 67), controlPoint2: CGPoint(x: 24, y: 99))
        coat.curve(to: CGPoint(x: 70, y: 96),
                     controlPoint1: CGPoint(x: 52, y: 118), controlPoint2: CGPoint(x: 67, y: 110))
        coat.line(to: CGPoint(x: 85, y: 84))
        coat.line(to: CGPoint(x: 104, y: 81))
        coat.line(to: CGPoint(x: 104, y: 75))
        coat.line(to: CGPoint(x: 79, y: 76))
        coat.line(to: CGPoint(x: 65, y: 86))
        coat.curve(to: CGPoint(x: 93, y: 37),
                     controlPoint1: CGPoint(x: 66, y: 56), controlPoint2: CGPoint(x: 88, y: 57))
        coat.close()
        fill(coat, red)
        stroke([CGPoint(x: 46, y: 99), CGPoint(x: 41, y: 75), CGPoint(x: 36, y: 46)],
               color: gold.withAlphaComponent(0.5), width: 1)
        stroke([CGPoint(x: 100, y: 78), CGPoint(x: 108, y: 78)], color: charcoal, width: 5)
        let profile = NSBezierPath()
        profile.move(to: CGPoint(x: 44, y: 126))
        profile.curve(to: CGPoint(x: 65, y: 132),
                        controlPoint1: CGPoint(x: 48, y: 145), controlPoint2: CGPoint(x: 65, y: 145))
        profile.line(to: CGPoint(x: 65, y: 124))
        profile.line(to: CGPoint(x: 73, y: 119))
        profile.line(to: CGPoint(x: 66, y: 116))
        profile.line(to: CGPoint(x: 64, y: 108))
        profile.line(to: CGPoint(x: 45, y: 106))
        profile.close()
        fill(profile, NSColor(calibratedRed: 0.68, green: 0.54, blue: 0.43, alpha: 1))
        let beard = NSBezierPath()
        beard.move(to: CGPoint(x: 45, y: 124))
        beard.curve(to: CGPoint(x: 70, y: 113),
                    controlPoint1: CGPoint(x: 47, y: 113), controlPoint2: CGPoint(x: 57, y: 114))
        beard.curve(to: CGPoint(x: 33, y: 86),
                    controlPoint1: CGPoint(x: 68, y: 97), controlPoint2: CGPoint(x: 44, y: 88))
        beard.curve(to: CGPoint(x: 45, y: 124),
                    controlPoint1: CGPoint(x: 40, y: 99), controlPoint2: CGPoint(x: 35, y: 114))
        beard.close()
        fill(beard, cream)
        stroke([CGPoint(x: 62, y: 126), CGPoint(x: 65, y: 126)], color: charcoal, width: 1)
        let hat = NSBezierPath()
        hat.move(to: CGPoint(x: 39, y: 136))
        hat.curve(to: CGPoint(x: 14, y: 150),
                  controlPoint1: CGPoint(x: 40, y: 163), controlPoint2: CGPoint(x: 20, y: 163))
        hat.curve(to: CGPoint(x: 68, y: 138),
                  controlPoint1: CGPoint(x: 41, y: 175), controlPoint2: CGPoint(x: 66, y: 162))
        hat.close()
        fill(hat, red)
        stroke([CGPoint(x: 39, y: 136), CGPoint(x: 67, y: 138)], color: cream, width: 4)
        oval(CGRect(x: 10, y: 147, width: 6, height: 6), cream)

        let sleigh = NSBezierPath()
        sleigh.move(to: CGPoint(x: -31, y: 58))
        sleigh.curve(to: CGPoint(x: 93, y: 19),
                     controlPoint1: CGPoint(x: -12, y: 13), controlPoint2: CGPoint(x: 40, y: 8))
        sleigh.curve(to: CGPoint(x: 133, y: 62),
                     controlPoint1: CGPoint(x: 126, y: 22), controlPoint2: CGPoint(x: 140, y: 44))
        sleigh.curve(to: CGPoint(x: 98, y: 40),
                     controlPoint1: CGPoint(x: 112, y: 46), controlPoint2: CGPoint(x: 116, y: 34))
        sleigh.line(to: CGPoint(x: 5, y: 40))
        sleigh.line(to: CGPoint(x: -17, y: 63))
        sleigh.close()
        fill(sleigh, darkRed)
        sleigh.lineWidth = 1.5
        gold.setStroke()
        sleigh.stroke()
        let flourish = NSBezierPath()
        flourish.move(to: CGPoint(x: 17, y: 29))
        flourish.curve(to: CGPoint(x: 91, y: 29),
                      controlPoint1: CGPoint(x: 52, y: 14), controlPoint2: CGPoint(x: 63, y: 43))
        flourish.lineWidth = 0.9
        flourish.stroke()
        stroke([CGPoint(x: 9, y: 20), CGPoint(x: 5, y: 6)], color: gold, width: 2)
        stroke([CGPoint(x: 99, y: 24), CGPoint(x: 104, y: 6)], color: gold, width: 2)
        let runner = NSBezierPath()
        runner.move(to: CGPoint(x: -30, y: 10))
        runner.curve(to: CGPoint(x: 120, y: 7),
                     controlPoint1: CGPoint(x: -8, y: -1), controlPoint2: CGPoint(x: 95, y: 1))
        runner.curve(to: CGPoint(x: 142, y: 27),
                     controlPoint1: CGPoint(x: 140, y: 12), controlPoint2: CGPoint(x: 151, y: 25))
        runner.lineWidth = 2
        runner.lineCapStyle = .round
        gold.setStroke()
        runner.stroke()
    }

    private func drawLights() {
        let screenTop = window?.screen.map { $0.visibleFrame.maxY - $0.frame.minY } ?? bounds.height
        let top = min(bounds.height - 12, screenTop - 8)
        let loopCount = max(1, Int((bounds.width / 280).rounded()))
        let loopWidth = bounds.width / CGFloat(loopCount)
        let drop: CGFloat = 58
        func cableY(_ x: CGFloat) -> CGFloat {
            let t = (x / loopWidth).truncatingRemainder(dividingBy: 1)
            return top - 4 * drop * t * (1 - t)
        }
        let cable = NSBezierPath()
        cable.move(to: CGPoint(x: 0, y: top))
        for loop in 0..<loopCount {
            let start = CGFloat(loop) * loopWidth
            cable.curve(to: CGPoint(x: start + loopWidth, y: top),
                        controlPoint1: CGPoint(x: start + loopWidth / 3, y: top - 4 * drop / 3),
                        controlPoint2: CGPoint(x: start + 2 * loopWidth / 3, y: top - 4 * drop / 3))
        }
        NSColor(calibratedRed: 0.1, green: 0.25, blue: 0.15, alpha: 0.9).setStroke()
        cable.lineWidth = 2
        cable.stroke()
        let colors: [NSColor] = [.systemRed, .systemYellow, .systemGreen, .systemCyan, .systemPurple]
        var index = 0
        var x: CGFloat = 14
        while x < bounds.width {
            let anchorY = cableY(x)
            let y = anchorY - 11
            let brightness = 0.45 + 0.55 * (0.5 + 0.5 * sin(elapsed * 2 - CGFloat(index) * 0.55))
            let color = colors[index % colors.count]
            NSColor(calibratedRed: 0.1, green: 0.25, blue: 0.15, alpha: 0.95).setFill()
            CGRect(x: x - 1, y: y + 4, width: 2, height: anchorY - y - 4).fill()
            NSBezierPath(roundedRect: CGRect(x: x - 3, y: y + 2, width: 6, height: 5),
                         xRadius: 1, yRadius: 1).fill()
            for radius: CGFloat in [15, 10, 7] {
                color.withAlphaComponent(0.055 * brightness).setFill()
                NSBezierPath(ovalIn: CGRect(x: x - radius, y: y - radius,
                                           width: radius * 2, height: radius * 2)).fill()
            }
            color.withAlphaComponent(brightness).setFill()
            NSBezierPath(ovalIn: CGRect(x: x - 4, y: y - 7, width: 8, height: 12)).fill()
            NSColor.white.withAlphaComponent(0.65 * brightness).setFill()
            NSBezierPath(ovalIn: CGRect(x: x - 2, y: y, width: 2, height: 3)).fill()
            index += 1
            x += 28
        }
    }

    private func drawGround() {
        let path = NSBezierPath()
        path.move(to: CGPoint(x: 0, y: groundY))
        path.line(to: CGPoint(x: 0, y: groundY + snowDepth[0]))
        for i in snowDepth.indices {
            let x = CGFloat(i) / CGFloat(snowDepth.count - 1) * bounds.width
            path.line(to: CGPoint(x: x, y: groundY + snowDepth[i]))
        }
        path.line(to: CGPoint(x: bounds.width, y: groundY))
        path.close()
        NSColor.white.withAlphaComponent(0.7).setFill()
        path.fill()
    }

    private func drawTree(x: CGFloat, scale: CGFloat) {
        let base = groundY + snowDepth[snowBin(for: x)]
        NSGraphicsContext.saveGraphicsState()
        defer { NSGraphicsContext.restoreGraphicsState() }
        let transform = NSAffineTransform()
        transform.translateX(by: x, yBy: base)
        transform.scale(by: scale)
        transform.concat()
        NSColor.systemBrown.setFill()
        CGRect(x: -4, y: 0, width: 8, height: 17).fill()
        for tier in 0..<3 {
            let y = 10 + CGFloat(tier) * 17
            let halfWidth = CGFloat(30 - tier * 6)
            let triangle = NSBezierPath()
            triangle.move(to: CGPoint(x: -halfWidth, y: y))
            triangle.line(to: CGPoint(x: halfWidth, y: y))
            triangle.line(to: CGPoint(x: 0, y: y + 32))
            triangle.close()
            NSColor(calibratedRed: 0.05, green: 0.38 + CGFloat(tier) * 0.05, blue: 0.2, alpha: 0.95).setFill()
            triangle.fill()
        }
        let gold = NSColor(calibratedRed: 1, green: 0.8, blue: 0.4, alpha: 1)
        func glow(at point: CGPoint, color: NSColor, brightness: CGFloat) {
            for radius: CGFloat in [9, 6, 4] {
                color.withAlphaComponent(0.08 * brightness).setFill()
                NSBezierPath(ovalIn: CGRect(x: point.x - radius, y: point.y - radius,
                                           width: radius * 2, height: radius * 2)).fill()
            }
            color.withAlphaComponent(brightness).setFill()
            NSBezierPath(ovalIn: CGRect(x: point.x - 1.5, y: point.y - 1.5,
                                       width: 3, height: 3)).fill()
        }
        for tier in 0..<3 {
            let y = 22 + CGFloat(tier) * 18
            let halfWidth = CGFloat(20 - tier * 6)
            let strand = NSBezierPath()
            strand.move(to: CGPoint(x: -halfWidth, y: y))
            strand.curve(to: CGPoint(x: halfWidth, y: y),
                         controlPoint1: CGPoint(x: -halfWidth / 3, y: y - 4),
                         controlPoint2: CGPoint(x: halfWidth / 3, y: y - 4))
            gold.withAlphaComponent(0.4).setStroke()
            strand.lineWidth = 0.6
            strand.stroke()
            for bulb in 0..<(5 - tier) {
                let t = CGFloat(bulb) / CGFloat(4 - tier)
                let point = CGPoint(x: -halfWidth + t * 2 * halfWidth,
                                    y: y - 12 * t * (1 - t))
                let brightness = 0.5 + 0.5 * (0.5 + 0.5 * sin(elapsed * 1.8 - x / 100
                    - CGFloat(tier) * 0.7 - CGFloat(bulb) * 0.6))
                glow(at: point, color: bulb % 3 == 0 ? .systemRed : gold, brightness: brightness)
            }
        }
        glow(at: CGPoint(x: 0, y: 76), color: gold,
             brightness: 0.8 + 0.2 * sin(elapsed * 1.4 + x / 100))
        let star = NSBezierPath()
        for i in 0..<10 {
            let angle = CGFloat.pi / 2 + CGFloat(i) * .pi / 5
            let radius: CGFloat = i % 2 == 0 ? 5 : 2.2
            let point = CGPoint(x: cos(angle) * radius, y: 76 + sin(angle) * radius)
            if i == 0 { star.move(to: point) } else { star.line(to: point) }
        }
        star.close()
        gold.setFill()
        star.fill()
    }

    private func drawWindowSnow(_ edge: CGRect) {
        let left = edge.minX + 18
        let right = edge.maxX - 18
        guard right > left else { return }
        NSColor.white.withAlphaComponent(0.9).setFill()
        let snow = NSBezierPath()
        snow.move(to: CGPoint(x: left, y: edge.minY))
        snow.line(to: CGPoint(x: left, y: edge.minY + 4))
        var x = left
        while x <= right {
            let height: CGFloat = 4 + 2 * sin(x / 19)
            snow.line(to: CGPoint(x: x, y: edge.minY + height))
            x += 5
        }
        snow.line(to: CGPoint(x: right, y: edge.minY))
        snow.close()
        snow.fill()
    }

    private func drawCleaner(x personX: CGFloat, y: CGFloat, direction: CGFloat) {
        NSColor.systemRed.setFill()
        NSBezierPath(roundedRect: CGRect(x: personX - 6, y: y + 7, width: 12, height: 13),
                     xRadius: 4, yRadius: 4).fill()
        NSColor(calibratedRed: 1, green: 0.82, blue: 0.67, alpha: 1).setFill()
        NSBezierPath(ovalIn: CGRect(x: personX - 5, y: y + 19, width: 10, height: 10)).fill()
        NSColor.systemRed.setFill()
        let hat = NSBezierPath()
        hat.move(to: CGPoint(x: personX - 6, y: y + 26))
        hat.line(to: CGPoint(x: personX + 5, y: y + 26))
        hat.line(to: CGPoint(x: personX - 2, y: y + 35))
        hat.close()
        hat.fill()
        NSColor.white.setFill()
        NSBezierPath(ovalIn: CGRect(x: personX - 4, y: y + 33, width: 4, height: 4)).fill()
        NSColor.darkGray.setStroke()
        let legs = NSBezierPath()
        legs.lineWidth = 2
        legs.move(to: CGPoint(x: personX - 3, y: y + 8))
        legs.line(to: CGPoint(x: personX - 4, y: y + 1))
        legs.move(to: CGPoint(x: personX + 3, y: y + 8))
        legs.line(to: CGPoint(x: personX + 5, y: y + 1))
        legs.move(to: CGPoint(x: personX + direction * 4, y: y + 16))
        legs.line(to: CGPoint(x: personX + direction * 17, y: y + 1))
        legs.stroke()
        NSColor.systemBrown.setFill()
        NSBezierPath(roundedRect: CGRect(x: personX + direction * 17 - 4, y: y, width: 8, height: 3),
                     xRadius: 1, yRadius: 1).fill()
    }
}

final class SnowApp: NSObject, NSApplicationDelegate {
    private var windows: [NSWindow] = []
    private var views: [SnowView] = []
    private var timer: Timer?
    private var statusItem: NSStatusItem!
    private var activity: NSObjectProtocol?
    private var paused = false

    func applicationDidFinishLaunching(_ notification: Notification) {
        activity = ProcessInfo.processInfo.beginActivity(
            options: .userInitiatedAllowingIdleSystemSleep,
            reason: "Keep the snow animation running in the background"
        )
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        statusItem.button?.title = "❄"
        let menu = NSMenu()
        menu.addItem(NSMenuItem(title: "Christmas Snow", action: nil, keyEquivalent: ""))
        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Pause Snow", action: #selector(togglePause(_:)), keyEquivalent: "p"))
        menu.addItem(NSMenuItem(title: "Quit Christmas Snow", action: #selector(quit), keyEquivalent: "q"))
        statusItem.menu = menu
        rebuildWindows()
        NotificationCenter.default.addObserver(self, selector: #selector(rebuildWindows),
                                               name: NSApplication.didChangeScreenParametersNotification, object: nil)
        timer = Timer.scheduledTimer(withTimeInterval: 1.0 / 30.0, repeats: true) { [weak self] _ in
            guard let self, !self.paused else { return }
            let now = ProcessInfo.processInfo.systemUptime
            self.views.forEach { $0.tick(now) }
        }
    }

    @objc private func rebuildWindows() {
        windows.forEach { $0.close() }
        windows.removeAll()
        views.removeAll()
        for screen in NSScreen.screens {
            let window = NSPanel(contentRect: screen.frame, styleMask: [.borderless, .nonactivatingPanel],
                                 backing: .buffered, defer: false, screen: screen)
            window.setFrame(screen.frame, display: false)
            window.isReleasedWhenClosed = false
            window.isFloatingPanel = true
            window.hidesOnDeactivate = false
            window.animationBehavior = .none
            window.isOpaque = false
            window.backgroundColor = .clear
            window.hasShadow = false
            window.ignoresMouseEvents = true
            window.level = .floating
            window.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary, .ignoresCycle, .transient]
            let view = SnowView(frame: CGRect(origin: .zero, size: screen.frame.size), screen: screen)
            window.contentView = view
            window.orderFrontRegardless()
            windows.append(window)
            views.append(view)
        }
    }

    @objc private func togglePause(_ sender: NSMenuItem) {
        paused.toggle()
        sender.title = paused ? "Resume Snow" : "Pause Snow"
        windows.forEach { paused ? $0.orderOut(nil) : $0.orderFrontRegardless() }
        views.forEach { $0.resetClock() }
    }

    @objc private func quit() { NSApplication.shared.terminate(nil) }

    func applicationWillTerminate(_ notification: Notification) {
        if let activity { ProcessInfo.processInfo.endActivity(activity) }
    }
}

let app = NSApplication.shared
let delegate = SnowApp()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
