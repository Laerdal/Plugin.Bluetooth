# Windows Platform Guide

Comprehensive guide for Plugin.Bluetooth on Windows platform using Windows Runtime (WinRT) APIs.

## Table of Contents
- [Overview](#overview)
- [Requirements](#requirements)
- [WinRT Bluetooth Architecture](#winrt-bluetooth-architecture)
- [Configuration](#configuration)
- [Feature Support](#feature-support)
- [Scan-Response Handling](#scan-response-handling)
- [Platform Limitations](#platform-limitations)
- [Best Practices](#best-practices)
- [Troubleshooting](#troubleshooting)

## Overview

Windows uses the **Windows Runtime (WinRT)** Bluetooth APIs introduced in Windows 10. These APIs provide managed access to Bluetooth Low Energy functionality through the `Windows.Devices.Bluetooth` and `Windows.Devices.Bluetooth.GenericAttributeProfile` namespaces.

### Key Characteristics
- **System-Managed**: Most operations (MTU, PHY) are automatically handled by Windows
- **Desktop-Focused**: Designed primarily for desktop and laptop scenarios
- **Limited Control**: Less configurability compared to Android/iOS
- **Most Restrictive**: Several features not supported (L2CAP, PHY, post-connection RSSI)
- **Stable**: Generally reliable when supported features are used

### Supported Windows Versions
- **Minimum**: Windows 10 version 1809 (Build 17763) - October 2018 Update
- **Recommended**: Windows 11 or Windows 10 version 22H2 or later
- **UWP & Desktop**: Supports both UWP apps and desktop apps (Win32, WPF, WinForms via .NET)

## Requirements

### Minimum Versions
- **Windows**: 10.0.17763 (October 2018 Update) or later
- **.NET**: .NET 6.0+ (for Windows app development)
- **Windows SDK**: 10.0.17763 or later
- **Bluetooth Hardware**: Bluetooth 4.0+ adapter required

### Hardware Requirements
- Bluetooth 4.0 or later adapter (Bluetooth LE support)
- Most modern laptops have built-in Bluetooth
- USB Bluetooth dongles supported (ensure Windows 10/11 compatible drivers)

## WinRT Bluetooth Architecture

### Class Hierarchy

Plugin.Bluetooth maps to Windows WinRT APIs as follows:

| Plugin.Bluetooth | Windows WinRT | Description |
|------------------|---------------|-------------|
| `IBluetoothScanner` | `BluetoothLEAdvertisementWatcher` | Scans for BLE advertisements |
| `IBluetoothRemoteDevice` | `BluetoothLEDevice` | Represents remote BLE device |
| `IBluetoothRemoteService` | `GattDeviceService` | GATT service on remote device |
| `IBluetoothRemoteCharacteristic` | `GattCharacteristic` | GATT characteristic |
| `IBluetoothRemoteDescriptor` | `GattDescriptor` | GATT descriptor |
| `IBluetoothAdapter` | `BluetoothAdapter` + `Radio` | Local Bluetooth adapter |
| N/A | `GattSession` | Session for reliable connection |

### Implementation Details
- **BluetoothLeDeviceProxy**: Wraps `BluetoothLEDevice` with event delegation
- **GattSessionWrapper**: Manages `GattSession` for maintaining connections
- **Async/Await**: All operations use native `IAsyncOperation` with cancellation token support
- **Cache Modes**: Support for cached vs. uncached GATT reads

## Configuration

### Package.appxmanifest (UWP/MSIX Packaged Apps)

For packaged Windows apps (UWP, MSIX), add Bluetooth capability:

```xml
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities">

  <Capabilities>
    <!-- Required for Bluetooth access -->
    <DeviceCapability Name="bluetooth" />

    <!-- Optional: For accessing device information -->
    <DeviceCapability Name="bluetoothDeviceInformation" />
  </Capabilities>

</Package>
```

### Unpackaged Desktop Apps (Win32, WPF, WinForms)

For traditional desktop applications:
1. **No manifest required** - WinRT APIs available directly
2. **Runtime Components**: Ensure `.NET Desktop Runtime` includes Windows SDK components
3. **Target Framework**: Use `net6.0-windows10.0.17763.0` or later

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0-windows10.0.22621.0</TargetFramework>
    <UseWPF>true</UseWPF> <!-- Or UseWindowsForms -->
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

### User Permissions

Windows automatically prompts users for Bluetooth access:
- First BLE operation triggers consent dialog
- User can allow or deny access
- Permissions managed via **Settings → Privacy → Bluetooth**

No programmatic permission request needed (unlike Android/iOS).

## Feature Support

### ✅ Fully Supported Features

#### 1. Scanning
```csharp
var options = new ScanningOptions
{
    ScanMode = BluetoothScanMode.Balanced,   // maps to active scanning (see below)
    RssiThreshold = -70,                     // maps to the native in-range RSSI threshold
    EnableExtendedAdvertising = false,       // maps to AllowExtendedAdvertisements (Windows 10 2004+)
    Windows = new WindowsScanningOptions
    {
        // See "Scan-Response Handling" below for MergeScanResponses/ScanResponseMergeWindow.
        // Knobs with no cross-platform equivalent, forwarded straight to the native filter:
        SignalStrengthOutOfRangeThresholdInDBm = -85,
        SignalStrengthSamplingInterval = TimeSpan.FromSeconds(1),
        SignalStrengthOutOfRangeTimeout = TimeSpan.FromSeconds(5)
    }
};

await scanner.StartScanningAsync(options);

// Device discovery via events
scanner.DeviceListChanged += (sender, args) =>
{
    foreach (var device in scanner.Devices)
    {
        Console.WriteLine($"Found: {device.Name} RSSI: {device.SignalStrengthInDbm} dBm");
    }
};
```

**Scanning Characteristics:**
- Continuous scanning when active
- RSSI available during scan
- Advertisement data parsing (LocalName, ServiceUUIDs, ManufacturerData, ServiceData)
- Lower power consumption than Android in most cases
- `ScanMode.LowPower` switches the native watcher to **passive** scanning — lowest power, but scan
  responses are never solicited at all (see below) — unless `WindowsScanningOptions.ScanningMode`
  is set, which takes precedence. Every other `ScanMode` value scans **active**, matching this
  plugin's existing default.
- `ScanningOptions.ServiceUuids` is applied **in software**, after each advertisement is received: the
  native `BluetoothLEAdvertisementWatcher.AdvertisementFilter` is not used, the radio still receives
  everything, and the filter saves no power. An advertisement passes when it lists one of the UUIDs, or
  when another PDU of the same address did in the last 10 seconds: Windows delivers an advertisement and
  its scan response as separate PDUs and the UUID can be in either of them, so a device that matched is
  not cut in half, and a device is never created from a PDU with no UUID and no match behind it. With
  `MergeScanResponses` the filter sees the merged advertisement, whose service UUIDs are those of both
  PDUs. `IBluetoothScanner.AdvertisementFilter` still runs afterwards, for anything the UUIDs cannot say.
- `ScanningOptions.IgnoreNamelessAdvertisements` and `ScanningOptions.AdvertisementFilter` run at the same place, and judge one PDU at a
  time unless `MergeScanResponses` is on. A name is often only in the scan response, so without merging
  `IgnoreNamelessAdvertisements` drops the advertisement and keeps only the scan response.

#### 2. Connection
```csharp
var connectionOptions = new ConnectionOptions
{
    // Windows-specific options (currently none exposed by WinRT)
    Windows = new WindowsConnectionOptions()
};

await device.ConnectAsync(connectionOptions);
```

**Connection Process:**
1. Resolve `BluetoothLEDevice` from address
2. Create `GattSession` for reliable connection
3. Set `MaintainConnection = true` to keep GATT session active
4. Request device access (permissions)
5. Read GATT services to establish connection

**Connection Reliability:**
- Generally stable once connected
- `GattSession` keeps connection alive
- Auto-reconnect not built-in (implement manually if needed)

**Disconnection Process:**
1. Release the explored services and their characteristics (a listening characteristic stops listening)
2. Dispose the `BluetoothLEDevice`, set `MaintainConnection = false` and wait for the `GattSession` to report `Closed`
3. Complete `DisconnectAsync`

- Windows keeps the GATT session open while any native service object is alive, which is why step 1 comes first.
- Windows reports the session as closed about 3 seconds after step 2, so `DisconnectAsync` takes about 3 seconds.
- `DisconnectAsync` called while `ConnectAsync` is still running stops the connect and waits for it to unwind. The connect may then
  return normally or fail with `DeviceFailedToConnectException`; the disconnect completes either way.

#### 3. GATT Operations
All standard GATT operations fully supported:

```csharp
// Service discovery
await device.ExploreServicesAsync();

// Characteristic operations
var value = await characteristic.ReadValueAsync();
await characteristic.WriteValueAsync(data);
await characteristic.StartListeningAsync(); // Notifications
```

**GATT Features:**
- Service/characteristic/descriptor discovery
- Read operations with cached or uncached modes
- Write with response
- Write without response
- Notifications and indications
- Reliable write (if peripheral supports)

**Notifications:**
- Some peripherals refuse to let a client read the Client Characteristic Configuration Descriptor (ATT error 0x02, Read Not
  Permitted) although writing it works. `IsListening` then reports what this client last wrote, so `StartListeningAsync` and
  `StopListeningAsync` work on them.
- Service Changed (`0x2A05`) reports `CanListen = false`: Windows subscribes to it by itself and refuses (`AccessDenied`) any change
  an app makes to that subscription.
- A failed GATT operation reports the device's ATT error code in the exception message, for example
  `protocol error code: 0x0F (Insufficient Encryption)`.

**Cache Modes:**
```csharp
// Windows supports cache modes for GATT operations
// Plugin.Bluetooth defaults to Uncached for fresh data
// Cached mode uses Windows-maintained cache (may be stale)
```

#### 4. MTU Reading
```csharp
// MTU negotiated automatically by Windows
var currentMtu = device.Mtu;

// Also available via GattSession
if (gattSession != null)
{
    var maxPduSize = gattSession.MaxPduSize; // Includes ATT overhead
}
```

**MTU Characteristics:**
- Automatically negotiated during connection
- Typical values: 23-512 bytes
- Cannot be requested/changed programmatically
- Updates available via `GattSession.MaxPduSizeChanged` event

#### 5. Signal Strength (RSSI) - During Scanning Only
```csharp
// RSSI available during scanning
scanner.DeviceListChanged += (sender, args) =>
{
    foreach (var device in scanner.Devices)
    {
        // Valid RSSI from advertisement
        Console.WriteLine($"RSSI: {device.SignalStrengthInDbm} dBm");
    }
};
```

⚠️ **Important**: RSSI **NOT available after connection** on Windows.

#### 6. Service Discovery
```csharp
// Discover all services
await device.ExploreServicesAsync();

// Access discovered services
foreach (var service in device.Services)
{
    Console.WriteLine($"Service: {service.Id}");

    // Discover characteristics
    await service.ExploreCharacteristicsAsync();

    foreach (var characteristic in service.Characteristics)
    {
        Console.WriteLine($"  Characteristic: {characteristic.Id}");
        Console.WriteLine($"    Properties: {characteristic.Properties}");
    }
}
```

#### 7. Broadcasting (Peripheral Mode)
```csharp
var broadcaster = serviceProvider.GetRequiredService<IBluetoothBroadcaster>();

var service = await broadcaster.CreateServiceAsync(serviceId);
await service.CreateCharacteristicAsync(
    characteristicId,
    BluetoothCharacteristicProperties.Read | BluetoothCharacteristicProperties.Notify,
    BluetoothCharacteristicPermissions.Read);

await broadcaster.StartBroadcastingAsync(new BroadcastingOptions
{
    LocalDeviceName = "My Windows Peripheral",
    IncludeDeviceName = true
});
```

`BroadcastingOptions.ManufacturerData` (company identifier, least significant byte first, then the data) is advertised as a manufacturer-specific data section. See [Broadcasting Options](../Configuration/Broadcasting-Options.md#manufacturer-data).

**Backed by**: `Windows.Devices.Bluetooth.GenericAttributeProfile.GattServiceProvider` and `BluetoothLEAdvertisementPublisher` — a full GATT server implementation, not a stub. One narrow gap: Windows exposes no API for a peripheral to force-disconnect a specific subscribed client (see Platform Limitations below); the client must disconnect itself. Sending notifications/indications from the peripheral side is not yet implemented in this library (tracked as a TODO on `IBluetoothLocalCharacteristic`), independent of the Windows platform.

### ⚠️ Limited/Automatic Features

#### 1. MTU Negotiation
```csharp
// Cannot request specific MTU on Windows
// await device.RequestMtuAsync(512); // Throws NotSupportedException

// MTU is automatically negotiated and can only be read
var mtu = device.Mtu;
```

**Explanation**: Windows negotiates MTU during connection establishment. No API to request specific MTU value.

#### 2. Connection Priority
```csharp
// Cannot set connection priority on Windows
// await device.RequestConnectionPriorityAsync(priority); // Throws NotSupportedException
```

**Explanation**: Windows manages connection parameters automatically based on system state and power profile.

#### 3. Force-Disconnecting a Broadcaster's Subscribed Client
```csharp
// Cannot force-disconnect a subscribed GATT client from the peripheral side on Windows
// await connectedDevice.DisconnectAsync(); // Throws NotSupportedException
```

**Explanation**: Windows exposes no WinRT API for a GATT server to disconnect a specific subscribed central; the central must initiate the disconnect itself.

### ❌ Not Supported Features

#### 1. PHY Configuration
```csharp
// PHY cannot be read or set on Windows
// await device.SetPreferredPhyAsync(PhyMode.Le2M, PhyMode.Le2M); // Throws NotSupportedException
```

**Reason**: WinRT Bluetooth APIs do not expose PHY layer control.

#### 2. L2CAP Channels
```csharp
// L2CAP channels not supported on Windows
// await device.OpenL2CapChannelAsync(psm); // Throws NotSupportedException
```

**Reason**: `Windows.Devices.Bluetooth` does not provide L2CAP socket APIs. GATT characteristic streaming only option.

#### 3. RSSI After Connection
```csharp
// Cannot read RSSI after connection established
// await device.ReadSignalStrengthAsync(); // Throws NotSupportedException
```

**Reason**: WinRT only provides RSSI during advertisement scanning, not from connected devices.

## Scan-Response Handling

Android and iOS deliver one `IBluetoothAdvertisement` per advertising interval, with the OS/library
already merging the primary advertisement (ADV) and scan-response (SCAN_RSP) payloads into a single
`ManufacturerData` byte array before this plugin ever sees it. Windows is the exception:
`BluetoothLEAdvertisementWatcher.Received` fires once **per PDU**, so a device sending both a
scannable ADV and a SCAN_RSP produces two separate native events instead of one merged snapshot —
each carrying only what that specific PDU contains. See ADR 0003
(`Docs/Architecture/ADR/0003-windows-scan-response-handling.md`) for the full background.

`WindowsScanningOptions.MergeScanResponses` controls how this plugin bridges that gap:

```csharp
await scanner.StartScanningAsync(new ScanningOptions
{
    Windows = new WindowsScanningOptions
    {
        MergeScanResponses = true,                                // default: false
        ScanResponseMergeWindow = TimeSpan.FromMilliseconds(500)   // default; tune per hardware
    }
});
```

| Mode | Behavior |
| --- | --- |
| `MergeScanResponses = false` (default) | Every PDU, advertisements and scan responses alike, dispatches immediately through the normal `AdvertisementReceived` path, exactly as before this option existed — no buffering, no added latency. A scan response additionally raises `WindowsBluetoothRemoteDevice.ScanResponseReceived` and sets `.LastScanResponse`. |
| `MergeScanResponses = true` | Each ADV PDU is buffered for up to `ScanResponseMergeWindow` waiting for its matching SCAN_RSP. Once resolved (scan response arrived, or the window elapsed), it dispatches through the normal `AdvertisementReceived` path — merged (manufacturer data and service data) if a scan response arrived. If none did, it is merged with the last scan response received from that address when that one is younger than `ScanResponseMaxAge` (default 10 s, `TimeSpan.Zero` to turn off), ADV-only otherwise. `ScanResponseReceived`/`LastScanResponse` still fire afterward whenever a scan response was actually received, in both modes. |

**With `MergeScanResponses = true`, a device is never created from a scan response alone** — a
SCAN_RSP PDU for an address with no previously-seen ADV is silently dropped. With the default, every
PDU is dispatched as before, so a device can be created from whichever PDU is seen first.

**The advertisement filters do not apply to `ScanResponseReceived` and `LastScanResponse`.** That
channel belongs to a device that already exists, and a filter judges each PDU on its own: a scan
response may omit a field that the filter requires and that the primary advertisement carried (the
manufacturer data, the name), even when that advertisement passed. Applying the filters there would
then cut the raw scan responses off from the devices the filter accepted. The scanner's `AdvertisementFilter`, `ScanningOptions.IgnoreNamelessAdvertisements` and
`ScanningOptions.AdvertisementFilter` decide whether a PDU goes through the normal
`AdvertisementReceived` path and whether a device is created from it; a scan response for a device that
exists is still delivered. Only the service UUID filter (`ScanningOptions.ServiceUuids`) applies to it.
This holds in both modes: with `MergeScanResponses = true` the filters judge the merged advertisement,
and the scan response itself is still delivered to the device.

**Requires active scanning.** Passive scanning never solicits a scan response from the peripheral
at all, so then neither merging nor `ScanResponseReceived` will ever have anything to report,
regardless of `MergeScanResponses`. The scanning mode is `WindowsScanningOptions.ScanningMode` when
it is set (`Passive` or `Active`). When it is `null`, the cross-platform `ScanningOptions.ScanMode`
decides: `BluetoothScanMode.LowPower` scans passively, every other value actively. So an explicit
`ScanningMode = Active` keeps scan responses coming even with `LowPower`.

```csharp
scanner.DeviceListChanged += (sender, args) =>
{
    // Only the devices that were just added: subscribing every known device again would add duplicate handlers.
    foreach (var added in args.AddedItems ?? [])
    {
        if (added.UnderlyingPlatformDevice is not WindowsBluetoothRemoteDevice device)
        {
            continue;
        }

        device.ScanResponseReceived += (s, scanResponseArgs) =>
        {
            Console.WriteLine($"Scan response from {device.Id}: "
                + $"{BitConverter.ToString(scanResponseArgs.Advertisement.ManufacturerData.ToArray())}");
        };
    }
};
```

## Platform Limitations

### 1. No Post-Connection RSSI
**Impact**: Cannot monitor connection quality after establishing connection

**Workaround**:
- Monitor connection stability via connection state changes
- Use GATT operation success/failure as proxy for connection quality
- Re-scan device periodically (requires disconnection)

### 2. No MTU Control
**Impact**: Cannot optimize MTU for specific use cases

**Workaround**:
- Accept system-negotiated MTU (usually adequate)
- Chunk large writes based on actual MTU value
- Windows typically negotiates reasonable MTU (185-512 bytes)

### 3. No L2CAP Support
**Impact**: Cannot use high-throughput direct socket connections

**Workaround**:
- Use batch writes to characteristics
- Request larger MTU (automatic, cannot control)
- Consider alternative connection methods (USB, network) for bulk transfers

### 4. Limited Background Support
**Impact**: Background BLE operations limited compared to mobile platforms

**Characteristics**:
- App must be running (foreground or background)
- No wake-on-BLE advertising
- Background tasks available but limited

**Workaround**:
- Use Windows services for persistent BLE operations
- Minimize background scanning
- Keep app running when BLE connectivity required

### 5. Driver Dependency
**Impact**: BLE behavior varies by Bluetooth adapter and driver

**Considerations**:
- Intel, Broadcom, Realtek drivers have different characteristics
- Some cheap USB dongles have poor Windows 10/11 support
- Update drivers for best compatibility

**Recommendation**: Test with built-in laptop Bluetooth and quality USB dongles (TP-Link, ASUS, Plugable).

### 6. Pairing Complexity
**Impact**: Pairing behavior varies by adapter and Windows version

**Notes**:
- Some devices auto-pair on first connection
- Some require explicit pairing via Windows Settings
- `DeviceInformationPairing` API available but complex
- Plugin.Bluetooth doesn't explicitly handle pairing (rely on Windows)

## Best Practices

### 1. Target Appropriate Windows Version
✅ **Minimum**: Windows 10 version 1809 (17763)
```xml
<TargetPlatformMinVersion>10.0.17763.0</TargetPlatformMinVersion>
```

✅ **Recommended**: Windows 11 or Windows 10 22H2
```xml
<TargetPlatformVersion>10.0.22621.0</TargetPlatformVersion>
```

### 2. Handle Connection State Carefully
✅ **Monitor connection state changes**
```csharp
device.ConnectionStateChanged += async (sender, args) =>
{
    if (args.ConnectionState == ConnectionState.Disconnected)
    {
        // Connection lost - attempt reconnection
        await Task.Delay(1000); // Brief delay
        await device.ConnectAsync(connectionOptions);
    }
};
```

✅ **Maintain GattSession**
The `GattSession` maintains the active connection state. Plugin.Bluetooth manages this automatically.

### 3. Use Uncached Reads for Fresh Data
```csharp
// Plugin.Bluetooth defaults to uncached mode
var value = await characteristic.ReadValueAsync();
// Always gets fresh value from device, not Windows cache
```

### 4. Adapt to MTU Limitations
✅ **Chunk large writes based on actual MTU**
```csharp
var mtu = device.Mtu;
var maxChunkSize = mtu - 3; // Subtract ATT overhead

foreach (var chunk in data.Chunk(maxChunkSize))
{
    await characteristic.WriteValueAsync(chunk);
    await Task.Delay(10); // Brief delay between writes
}
```

### 5. Scan Efficiently
✅ **Stop scanning when not needed**
```csharp
// Don't scan continuously in background
await scanner.StartScanningAsync();
// ... find device ...
await scanner.StopScanningAsync();
```

### 6. Handle Missing Features Gracefully
✅ **Check platform before using advanced features**
```csharp
if (DeviceInfo.Platform == DevicePlatform.WinUI)
{
    // Don't attempt L2CAP, PHY control, or post-connection RSSI
    // Use GATT characteristics only
}
```

### 7. Test on Real Hardware
⚠️ **Virtual machines & emulators**:
- Bluetooth often doesn't work in VMs
- Hyper-V may conflict with Bluetooth drivers
- Always test on physical Windows 10/11 hardware

### 8. Keep Drivers Updated
✅ **Update Bluetooth drivers**
- Windows Update usually handles this
- OEM websites (Intel, Dell, HP) for specific drivers
- Generic Microsoft Bluetooth drivers usually work well

## Troubleshooting

### Device Not Found During Scan
**Problem**: Known device not appearing in scan results

**Solutions:**
1. Verify device is advertising (check with phone app like nRF Connect)
2. Ensure device not already connected to another central
3. Check Windows Bluetooth is enabled (Settings → Bluetooth & devices)
4. Restart Bluetooth service: `services.msc` → Bluetooth Support Service → Restart
5. Try different Bluetooth adapter (if using USB dongle)

### Connection Fails Immediately
**Problem**: `ConnectAsync()` throws exception or connection immediately drops

**Solutions:**
1. Verify device is in range (RSSI > -85 dBm during scan)
2. Check device access permissions (should prompt automatically)
3. Ensure device not paired to another system
4. Try removing device from Windows paired devices list
5. Restart Bluetooth service
6. Reboot Windows (clears stale Bluetooth stack state)

### Services Not Found After Connection
**Problem**: `ExploreServicesAsync()` returns empty or incomplete list

**Solutions:**
1. Wait 1-2 seconds after connection before discovering services
2. Use uncached mode (Plugin.Bluetooth default)
3. Verify device GATT database is correct (test with phone app)
4. Disconnect and reconnect
5. Remove from paired devices and reconnect

### Writes Don't Reach Device
**Problem**: Write appears successful but device doesn't respond

**Solutions:**
1. Verify characteristic has write property
2. Check MTU accommodates data size
3. Add small delay between writes (10-50ms)
4. Verify device GATT server is functioning
5. Try write-with-response instead of write-without-response

### Notifications Not Received
**Problem**: Subscribed to notifications but not receiving data

**Solutions:**
1. Verify characteristic has Notify or Indicate property
2. Check CCCD was written (automatic in Plugin.Bluetooth)
3. Confirm device is sending notifications (test with phone app)
4. Verify connection is active
5. Re-subscribe: `StopListeningAsync()` then `StartListeningAsync()`

### High CPU Usage
**Problem**: App using excessive CPU during BLE operations

**Solutions:**
1. Stop scanning when not needed
2. Reduce notification rate from peripheral
3. Don't poll characteristics in tight loop
4. Use appropriate delays between operations

### Bluetooth Adapter Not Found
**Problem**: `IBluetoothAdapter` reports no adapter available

**Solutions:**
1. Check Bluetooth is enabled in Windows Settings
2. Verify hardware Bluetooth adapter present (Device Manager)
3. Update/reinstall Bluetooth drivers
4. Disable conflicting software (some VPN or security software)
5. Check for Windows Update pending

### Permission Denied
**Problem**: Access denied when connecting to device

**Solutions:**
1. Grant Bluetooth permission in consent dialog
2. Check Settings → Privacy → Bluetooth (ensure app has access)
3. Run app as administrator (temporary test, not production solution)
4. Verify `bluetooth` DeviceCapability in manifest (packaged apps)

### Pairing Issues
**Problem**: Device requires pairing but pairing fails or doesn't prompt

**Solutions:**
1. Manually pair via Windows Settings → Bluetooth & devices
2. Remove device and re-pair
3. Check device doesn't require specific pairing method (Just Works, PIN, etc.)
4. Some devices auto-pair on connection (no user prompt)

### Works on Android/iOS but Not Windows
**Problem**: Same code works mobile but fails on Windows

**Likely Causes:**
1. Using L2CAP (not supported on Windows)
2. Relying on post-connection RSSI (not supported)
3. Requesting MTU or PHY changes (not supported)
4. Force-disconnecting a broadcaster's subscribed client (not supported — client must disconnect itself)

**Solution**: Implement platform-specific fallbacks:
```csharp
if (DeviceInfo.Platform == DevicePlatform.WinUI)
{
    // Use GATT characteristics only
    // Accept system MTU
    // Skip RSSI monitoring after connection
}
```

## Additional Resources

### Microsoft Documentation
- [Bluetooth Low Energy Overview](https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/bluetooth-low-energy-overview)
- [BluetoothLEDevice Class](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.bluetoothledevice)
- [GattDeviceService Class](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.genericattributeprofile.gattdeviceservice)
- [GattCharacteristic Class](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.genericattributeprofile.gattcharacteristic)
- [GattSession Class](https://learn.microsoft.com/en-us/uwp/api/windows.devices.bluetooth.genericattributeprofile.gattsession)

### Related Documentation
- [Platform Comparison](Comparison.md)
- [iOS Platform Guide](iOS-macOS.md)
- [Android Platform Guide](Android.md)

### Tools
- **Bluetooth LE Explorer** - Microsoft Store app for testing BLE devices on Windows
- **Device Manager** - Check Bluetooth adapter status and drivers
- **Event Viewer** - Windows logs for Bluetooth errors

### Common Windows Bluetooth Adapters
- **Intel Wireless Bluetooth** - Common in laptops, generally reliable
- **Broadcom Bluetooth** - Good compatibility
- **Realtek Bluetooth** - Variable quality, update drivers
- **USB Dongles**: TP-Link, ASUS USB-BT400/500, Plugable USB-BT4LE
