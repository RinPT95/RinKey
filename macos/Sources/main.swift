import Cocoa

if CommandLine.arguments.contains("--selftest") {
    let res = RinMacSelfTestRunner.runAll()
    print(res.report)
    exit(res.allPassed ? 0 : 1)
}

let app = NSApplication.shared
let delegate = RinMacAppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
