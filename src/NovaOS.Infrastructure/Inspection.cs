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
        var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Environment.SystemDirectory};
        foreach(var arg in new[]{"-NoLogo","-NoProfile","-NonInteractive","-Command",
            "[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ProgressPreference='SilentlyContinue';\n"+hardware+"\n"+(detailed?checks:"")})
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
