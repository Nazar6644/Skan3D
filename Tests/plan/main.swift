import Foundation
import ImageIO
let p = demoPlan()
try p.dxf().write(toFile: "/tmp/plan.dxf", atomically: true, encoding: .utf8)
try p.pdf().write(to: URL(fileURLWithPath: "/tmp/plan.pdf"))
let d = CGImageDestinationCreateWithURL(URL(fileURLWithPath: "/tmp/plan.png") as CFURL, "public.png" as CFString, 1, nil)!
CGImageDestinationAddImage(d, p.image(scale: 1.6)!, nil)
CGImageDestinationFinalize(d)
