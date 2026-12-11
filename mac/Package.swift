// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "Colonel",
    platforms: [.macOS(.v14)],
    targets: [
        .executableTarget(name: "Colonel"),
        .testTarget(name: "ColonelTests", dependencies: ["Colonel"]),
    ]
)
