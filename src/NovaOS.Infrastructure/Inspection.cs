using System.Diagnostics;
using System.Text;
using System.Runtime.Versioning;

namespace NovaOS.Infrastructure;

[SupportedOSPlatform("windows")]
public static class Inspection
{
    // Fixed read-only queries. No path, script or arguments from the UI.
    public static async Task<string> Query(bool detailed,CancellationToken cancel)
    {
        const string hardware = """
            Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion | Format-List
            Get-PhysicalDisk | Select-Object FriendlyName,MediaType,HealthStatus,OperationalStatus,Size | Format-List
            """;
        const string checks = """
            Get-CimInstance Win32_PnPEntity -Filter 'ConfigManagerErrorCode <> 0' | Select-Object Name,ConfigManagerErrorCode | Format-List
            Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL" | Select-Object Name,LicenseStatus | Format-List
            Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 3 HotFixID,InstalledOn | Format-List
            """;
        return await Execute(hardware+"\n"+(detailed?checks:""),cancel);
    }

    internal static Task<string> ReadStatus(CancellationToken token)
    {
        const string query = """
            $ErrorActionPreference='Stop'
            $r=@{Updates=$null;Drivers=$null;Devices=$null;Licensed=$null;Storage=$null;Temperature=$null;SensorState="Missing";GpuTemperature=$null}
            try {
              $s=(New-Object -ComObject Microsoft.Update.Session).CreateUpdateSearcher()
              $s.Online=$false
              $q=$s.Search('IsInstalled=0 and IsHidden=0')
              if ($q.ResultCode -eq 2) {
                $r.Updates=$q.Updates.Count
                $r.Drivers=@($q.Updates | Where-Object { $_.Type -eq 2 }).Count
              }
            } catch {}
            try {
              $r.Devices=@(Get-CimInstance Win32_PnPEntity -Filter 'ConfigManagerErrorCode <> 0').Count
            } catch {}
            try {
              $licenses=@(Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL")
              if ($licenses.Count) { $r.Licensed=(@($licenses | Where-Object LicenseStatus -eq 1).Count -gt 0) }
            } catch {}
            try {
              $r.Storage=(Get-PhysicalDisk | ForEach-Object { "$($_.FriendlyName) · $($_.MediaType) · $($_.HealthStatus)" }) -join [Environment]::NewLine
            } catch {}
            try {
              $all=@(Get-CimInstance -Namespace root/LibreHardwareMonitor -ClassName Sensor -Filter "SensorType='Temperature'")
              $v=$all |
                 Where-Object { $_.Name -in @('CPU Package','CPU Core (Tctl/Tdie)','CPU (Tctl/Tdie)') -and $null -ne $_.Value } |
                 Select-Object -First 1
              $r.SensorState='Ready'
              if ($v) { $r.Temperature=[double]$v.Value }
              $g=$all | Where-Object { $_.Name -eq 'GPU Core' -and $null -ne $_.Value } | Select-Object -First 1
              if ($g) { $r.GpuTemperature=[double]$g.Value }
            } catch {
              $r.SensorState=switch ([string]$_.Exception.StatusCode) {
                'AccessDenied' {'Denied'}
                'InvalidNamespace' {'Missing'}
                'InvalidClass' {'Missing'}
                default {'Error'}
              }
            }
            $r | ConvertTo-Json -Compress
            """;
        return Execute(query,token);
    }

    private static async Task<string> Execute(string query,CancellationToken cancel)
    {
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Environment.SystemDirectory};
        foreach(var arg in new[]{"-NoLogo","-NoProfile","-NonInteractive","-Command",
            "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue';\n"+query})
            start.ArgumentList.Add(arg);
        using var p=Process.Start(start)??throw new InvalidOperationException();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));
        var output=p.StandardOutput.ReadToEndAsync(timeout.Token);
        var errors=p.StandardError.ReadToEndAsync(timeout.Token);
        try{await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false);}
        catch(OperationCanceledException){try{p.Kill(true);}catch(InvalidOperationException){}throw;}
        var report=(await output).Trim();
        if(p.ExitCode!=0 || !string.IsNullOrWhiteSpace(await errors)) report+="\n[Часть данных недоступна / Some queries failed]";
        return report;
    }
}
