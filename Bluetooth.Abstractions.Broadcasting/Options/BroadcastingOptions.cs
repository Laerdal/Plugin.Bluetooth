namespace Bluetooth.Abstractions.Broadcasting.Options;

/// <summary>
///     Represents broadcasting configuration options.
/// </summary>
public record BroadcastingOptions
{
    /// <summary>
    ///     Gets the local device name to be included in the advertisement.
    /// </summary>
    /// <platforms>
    ///     <platform>Apple</platform>
    /// </platforms>
    public string? LocalDeviceName { get; init; }

    /// <summary>
    ///     Gets a value indicating whether to include the device name in the advertisement.
    /// </summary>
    /// <platforms>
    ///     <platform>Apple</platform>
    /// </platforms>
    public bool IncludeDeviceName { get; init; }

    /// <summary>
    ///     Gets the list of service UUIDs advertised by the device.
    /// </summary>
    /// <platforms>
    ///     <platform>Apple</platform>
    /// </platforms>
    public IReadOnlyList<Guid>? AdvertisedServiceUuids { get; init; }

    /// <summary>
    ///     Gets the manufacturer-specific data to include in the advertisement, in the layout scanners report it in
    ///     <c>IBluetoothAdvertisement.ManufacturerData</c>: the two-byte company identifier, least significant byte first,
    ///     followed by the data of that manufacturer. Empty means none.
    /// </summary>
    /// <remarks>
    ///     The advertisement is limited in size (31 bytes for a legacy advertisement), shared with every other field that is
    ///     advertised. Platforms that cannot apply this option ignore it.
    /// </remarks>
    /// <platforms>
    ///     <platform>Windows</platform>
    /// </platforms>
    public ReadOnlyMemory<byte> ManufacturerData { get; init; }
}
