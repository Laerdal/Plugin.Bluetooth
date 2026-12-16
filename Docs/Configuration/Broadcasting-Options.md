# Broadcasting Options

`BroadcastingOptions` (<xref:Bluetooth.Abstractions.Broadcasting.Options.BroadcastingOptions>) configures the advertisement content used by `IBluetoothBroadcaster.StartBroadcastingAsync()`. It's intentionally small today — exactly four properties (`LocalDeviceName`, `IncludeDeviceName`, `AdvertisedServiceUuids`, `ManufacturerData`). The first three are scoped to Apple platforms by their source XML doc annotations, and `ManufacturerData` to Windows.

Permission handling is a **separate** parameter (`PermissionOptions`), not a property of `BroadcastingOptions` — see [Permission Handling](#permission-handling) below.

## Basic Usage

```csharp
var options = new BroadcastingOptions
{
    LocalDeviceName = "MyDevice",
    IncludeDeviceName = true,
    AdvertisedServiceUuids = new[] { MyServiceUuid }
};

await broadcaster.StartBroadcastingAsync(options, cancellationToken: cancellationToken);
```

## Manufacturer Data

`ManufacturerData` carries manufacturer-specific data (AD type `0xFF`) in the same layout scanners report in `IBluetoothAdvertisement.ManufacturerData`: the two-byte company identifier, least significant byte first, followed by the data of that manufacturer. Empty means none. It is applied on **Windows** only; other platforms ignore it.

```csharp
// Company identifier 0xFFFF (reserved for testing), then three bytes of data
var options = new BroadcastingOptions
{
    ManufacturerData = new byte[] { 0xFF, 0xFF, 0x01, 0x02, 0x03 }
};
```

On Windows a value shorter than the two-byte company identifier throws an `ArgumentException` when broadcasting starts. The advertisement is limited in size (31 bytes for a legacy advertisement) and every advertised field shares that space.

## Permission Handling

Permission behavior is controlled by <xref:Bluetooth.Abstractions.Broadcasting.Options.PermissionOptions>`.PermissionStrategy`, passed as `StartBroadcastingAsync`'s **second** argument — not a property of `BroadcastingOptions`.

```csharp
// Automatic (default if you pass no PermissionOptions at all)
await broadcaster.StartBroadcastingAsync(
    options,
    new PermissionOptions { PermissionStrategy = PermissionRequestStrategy.RequestAutomatically },
    cancellationToken: cancellationToken);

// Custom permission flow
try
{
    await broadcaster.StartBroadcastingAsync(
        options,
        new PermissionOptions { PermissionStrategy = PermissionRequestStrategy.ThrowIfNotGranted },
        cancellationToken: cancellationToken);
}
catch (BluetoothPermissionException)
{
    await RequestPermissionsManually();
}
```

## Platform Support

`BroadcastingOptions` has no cross-platform way to control connectability, TX power, or extended-advertising/PHY settings, and manufacturer data is applied on Windows only — if you need platform-specific advertisement knobs beyond device name, service UUIDs and Windows manufacturer data, check the platform broadcaster implementation directly (`AppleBluetoothBroadcaster`, `AndroidBluetoothBroadcaster`, `WindowsBluetoothBroadcaster`) rather than assuming a documented option exists for it.

**Broadcasting itself is not Apple-only** — Android and Windows both have real, non-stub `IBluetoothBroadcaster` implementations (see [Windows](../Platforms/Windows.md)). Of `BroadcastingOptions`' current four properties, three are Apple-scoped and `ManufacturerData` is Windows-scoped.

## Related Documentation

- [Dependency Injection](./Dependency-Injection.md)
- [Scanning Options](./Scanning-Options.md)
- [Connection Options](./Connection-Options.md)
- [Broadcaster](../Core-Concepts/Broadcaster.md)
