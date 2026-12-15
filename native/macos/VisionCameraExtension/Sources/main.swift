import CoreMediaIO
import Foundation

let providerSource = VisionProviderSource(clientQueue: nil)
CMIOExtensionProvider.startService(provider: providerSource.provider)
CFRunLoopRun()
