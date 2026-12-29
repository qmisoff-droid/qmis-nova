using System.Runtime.Versioning;
using System.Text.Json;

namespace NovaOS.Infrastructure;

public sealed record WindowsSnapshot(int? Updates, int? Drivers, int? Devices, bool? Licensed,
    string? Storage, double? Temperature)
{
    internal static WindowsSnapshot Parse(string json)
    {
        var value=JsonSerializer.Deserialize<WindowsSnapshot>(json) ?? throw new InvalidDataException();
        if (value.Updates < 0 || value.Drivers < 0 || value.Devices < 0 || value.Drivers > value.Updates)
            throw new InvalidDataException();
        return value.Temperature is < -100 or > 200 ? value with { Temperature=null } : value;
    }

    [SupportedOSPlatform("windows")]
    public static async Task<WindowsSnapshot> Read(CancellationToken token)
    {
        // No online search, product key, serial number or commands supplied by the UI.
        return Parse(await Inspection.ReadStatus(token));
    }
}
