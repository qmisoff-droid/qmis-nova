using System.Runtime.Versioning;
using System.Text.Json;

namespace NovaOS.Infrastructure;

public sealed record WindowsSnapshot(int? Updates, int? Drivers, int? Devices, bool? Licensed,
    string? Storage, double? Temperature,string? SensorState=null,double? GpuTemperature=null)
{
    internal static WindowsSnapshot Parse(string json)
    {
        var value=JsonSerializer.Deserialize<WindowsSnapshot>(json) ?? throw new InvalidDataException();
        if (value.Updates < 0 || value.Drivers < 0 || value.Devices < 0 || value.Drivers > value.Updates)
            throw new InvalidDataException();
        static double? Valid(double? t)=>t is >=-100 and <=200?t:null;
        return value with {Temperature=Valid(value.Temperature),GpuTemperature=Valid(value.GpuTemperature)};
    }

    [SupportedOSPlatform("windows")]
    public static async Task<WindowsSnapshot> Read(CancellationToken token)
    {
        // No online search, product key, serial number or commands supplied by the UI.
        return Parse(await Inspection.ReadStatus(token));
    }
}
