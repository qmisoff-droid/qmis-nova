using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace NovaOS.Infrastructure;

public sealed record Sample(double? Cpu, double? Memory, ulong Total, ulong Available,
    (double Rx,double Tx)? Rates,string LinkState,int Interfaces, string? Processor, string? Board, string? Bios, string? Graphics,
    string? Frequency, IReadOnlyList<(string Name, long Free, long Size)> Drives);

[SupportedOSPlatform("windows")]
public sealed class LocalMonitor
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Size, Load;
        public ulong Total, Free, Page, AvailablePage, Virtual, AvailableVirtual, Extended;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

    private (ulong Idle, ulong Total)? _cpu;
    private readonly LinkRates _net=new();

    public Sample Read()
    {
        double? cpu = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            ulong total = kernel + user;
            if (_cpu is { } old && total > old.Total && idle >= old.Idle)
                cpu = Math.Clamp(100 * (1 - (idle - old.Idle) / (double)(total - old.Total)), 0, 100);
            _cpu = (idle, total);
        }
        var ram = new MemoryStatus { Size = (uint)Marshal.SizeOf<MemoryStatus>() };
        bool valid = GlobalMemoryStatusEx(ref ram) && ram.Total > 0;
        (double Rx,double Tx)? rates=null;
        int count=0;
        string linkState;
        try{
            var links=NetworkInterface.GetAllNetworkInterfaces().Where(n=>
                n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
                .ToDictionary(n=>n.Id,n=>{var stats=n.GetIPStatistics();return (stats.BytesReceived,stats.BytesSent);});
            count=links.Count;
            rates=_net.Next(Environment.TickCount64,links);
            linkState=count==0?"Offline":rates==null?"Sampling":"Ready";
        }catch(Exception e) when(e is NetworkInformationException or UnauthorizedAccessException or NotSupportedException){
            linkState=e is UnauthorizedAccessException?"Denied":"Unavailable";
            _net.Next(Environment.TickCount64,new());
        }

        List<(string, long, long)> drives = [];
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady && drive.TotalSize > 0)
                    drives.Add((drive.Name, drive.TotalFreeSpace, drive.TotalSize));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        const string processor = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";
        const string firmware = @"HARDWARE\DESCRIPTION\System\BIOS";
        return new(cpu, valid ? 100d * (ram.Total - ram.Free) / ram.Total : null, ram.Total, ram.Free,
            rates, linkState, count, ReadValue(processor, "ProcessorNameString"), ReadValue(firmware, "BaseBoardProduct"),
            ReadValue(firmware, "BIOSVersion"),
            ReadValue(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000", "DriverDesc"),
            ReadValue(processor, "~MHz"), drives);
    }

    private static string? ReadValue(string path, string name)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(path, writable: false);
            var value = key?.GetValue(name);
            return value is string[] values ? string.Join(" ", values) : value?.ToString()?.Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
