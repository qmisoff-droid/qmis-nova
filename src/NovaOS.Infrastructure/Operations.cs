using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace NovaOS.Infrastructure;

public static class Operations
{
    private static readonly string[] Catalog =
    [
        "Mozilla.Firefox", "Google.Chrome", "7zip.7zip", "Discord.Discord",
        "Valve.Steam", "OBSProject.OBSStudio", "VideoLAN.VLC", "Microsoft.VCRedist.2015+.x64"
    ];

    public static string[] Ids => (string[])Catalog.Clone();
    private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    internal sealed record Setting(string Path, string Name, int On, int Off)
    {
        public bool? Decode(int? value) => value == On ? true : value == Off ? false : null;
    }
    private static readonly Dictionary<string, Setting> Settings = new(StringComparer.Ordinal)
    {
        ["ShowExtensions"] = new(Explorer, "HideFileExt", 0, 1),
        ["ShowHidden"] = new(Explorer, "Hidden", 1, 2),
        ["Transparency"] = new(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1, 0),
        ["TaskbarAnimations"] = new(Explorer, "TaskbarAnimations", 1, 0),
        ["DragContents"] = new("", "SPI_SETDRAGFULLWINDOWS", 1, 0),
        ["TooltipMotion"] = new("", "SPI_SETTOOLTIPANIMATION", 1, 0),
        ["HideComputer"] = new("", "HideComputer", 1, 0),
        ["NovaStartup"] = new("", "NovaStartup", 1, 0),
        ["MenuMotion"] = new("", "SPI_SETMENUANIMATION", 1, 0),
        ["ComboMotion"] = new("", "SPI_SETCOMBOBOXANIMATION", 1, 0),
        ["GameMode"] = new(@"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, 0)
    };
    public static int[] AvailablePlans()=>NativeSettings.AvailablePlans();
    public static int ActivePlan()=>NativeSettings.Read("PowerPlan");
    public static Task<string> SelectPlan(int plan,int expected,CancellationToken token)
    {
        if(plan is <0 or >2)throw new ArgumentOutOfRangeException(nameof(plan));
        return ChangeAsync("PowerPlan",plan,token,expected);
    }
    public static string[] Keys => Settings.Keys.ToArray();
    internal static Setting Resolve(string key) => key=="PowerPlan" ? new Setting("", "PowerSetActiveScheme",1,0) : Settings.TryGetValue(key, out var setting)
        ? setting : throw new ArgumentOutOfRangeException(nameof(key));

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static long? checkpoint;
    private static Guid pointId;
    internal static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NovaOS", "Changes");
    private static string Journal => Path.Combine(DirectoryPath, "changes.json");

    internal sealed record Change(DateTimeOffset Time, string Key, int? Original, int Applied, string State);

    private static List<Change> Load()
    {
        if (!File.Exists(Journal)) return [];
        var entries = JsonSerializer.Deserialize<List<Change>>(File.ReadAllText(Journal)) ?? throw new InvalidDataException();
        foreach (var item in entries)
        {
            var setting = Resolve(item.Key);
            bool Valid(int? n)=>item.Key=="PowerPlan" ? n is 0 or 1 or 2 :
                n==null ? setting.Path.Length>0 : setting.Decode(n)!=null;
            if (!Valid(item.Applied) || !Valid(item.Original) ||
                item.State is not ("pending" or "applied" or "undone"))
                throw new InvalidDataException("Invalid change history.");
        }
        return entries;
    }

    private static void Save(List<Change> history)
    {
        var temp = Path.Combine(DirectoryPath, Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, history);
                stream.Flush(true);
            }
            File.Move(temp, Journal, true);
        }
        finally { File.Delete(temp); }
    }

    public static string History() => string.Join(Environment.NewLine, Load().AsEnumerable().Reverse().Select(
        entry => $"{entry.Time.ToLocalTime():g} · {entry.Key} · {entry.Original?.ToString() ?? "∅"} → {entry.Applied} · {entry.State}"));

    [SupportedOSPlatform("windows")]
    private static int? Raw(RegistryKey key, Setting setting)
    {
        var value = key.GetValue(setting.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is null) return null;
        if (value is int n && setting.Decode(n).HasValue && key.GetValueKind(setting.Name) == RegistryValueKind.DWord)
            return n;
        throw new InvalidDataException("Unsupported registry value.");
    }

    public static bool? Read(string key)
    {
        var setting = Resolve(key);
        if (!OperatingSystem.IsWindows()) return null;
        if(setting.Path.Length==0)return setting.Decode(NativeSettings.Read(key));
        using var sub = Registry.CurrentUser.OpenSubKey(setting.Path);
        return sub is null ? null : setting.Decode(Raw(sub, setting));
    }

    public static Task<string> Apply(string key, bool enabled, CancellationToken token) =>
        Settings.ContainsKey(key) ? ChangeAsync(key, enabled ? Resolve(key).On : Resolve(key).Off, token)
            : throw new ArgumentOutOfRangeException(nameof(key));
    public static Task<string> Undo(string key, CancellationToken token) => ChangeAsync(key, null, token);

    internal static int UndoIndex(List<Change> history, string key, int? current)
    {
        var index = history.FindLastIndex(item => item.Key == key && item.State != "undone");
        if (index < 0) throw new InvalidOperationException("No recorded change.");
        var item = history[index];
        if (current != item.Applied && current != item.Original)
            throw new InvalidOperationException("Value changed outside NOVA.");
        return index;
    }

    public static bool? PreviousFlag(string key)=>Resolve(key).Decode(UndoTarget(key));
    public static int? UndoTarget(string key)
    {
        Resolve(key);
        return (Load().LastOrDefault(x=>x.Key==key && x.State!="undone")
            ?? throw new InvalidOperationException("No recorded change.")).Original;
    }

    internal static async Task<string> ExecuteChange(string key,int? requested,Func<int?> read,Action<int?> write,
        List<Change> history,Action<List<Change>> save,Func<Task> checkpointAction,CancellationToken token,int? expected=null)
    {
        var current=read();
        if(expected.HasValue && current!=expected)throw new InvalidOperationException("The setting changed.");
        int index;
        int? target;
        if(requested.HasValue){
            if(history.Any(x=>x.Key==key && x.State=="pending"))throw new InvalidOperationException("Undo the interrupted change first.");
            target=requested;
            if(current==target)return "OK";
            index=history.Count;
            history.Add(new(DateTimeOffset.UtcNow,key,current,target.Value,"pending"));
        }else{
            index=UndoIndex(history,key,current);
            target=history[index].Original;
        }
        if(target!=current){
            await checkpointAction();
            token.ThrowIfCancellationRequested();
            if(read()!=current)throw new InvalidOperationException("The setting changed.");
            if(requested.HasValue)save(history);
            write(target);
            if(read()!=target)throw new IOException("Verification failed.");
        }
        history[index]=history[index] with { State=requested.HasValue?"applied":"undone" };
        save(history);
        return "OK";
    }

    private static Task<string> ChangeAsync(string key, int? requested, CancellationToken token,int? expected=null)
    {
        var setting = Resolve(key);
        return Serialized(async () =>
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            Directory.CreateDirectory(DirectoryPath);
            using var lease = new FileStream(Path.Combine(DirectoryPath, "lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            using var sub = setting.Path.Length==0 ? null : Registry.CurrentUser.OpenSubKey(setting.Path, writable: true)
                ?? throw new UnauthorizedAccessException("The selected registry key is unavailable.");
            int? ReadCurrent(){
                if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
                return sub is null ? NativeSettings.Read(key) : Raw(sub,setting);
            }
            void WriteCurrent(int? n){
                if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
                if(sub is null)NativeSettings.Write(key,n);
                else if(n.HasValue)sub.SetValue(setting.Name,n.Value,RegistryValueKind.DWord);
                else sub.DeleteValue(setting.Name,false);
            }
            return await ExecuteChange(key,requested,ReadCurrent,WriteCurrent,Load(),Save,
                ()=>EnsurePoint(token),token,expected);
        }, token);
    }

    private static Task<string> Serialized(Func<Task<string>> action, CancellationToken token) =>
        Task.Run(async () =>
        {
            await Gate.WaitAsync(token);
            try { token.ThrowIfCancellationRequested(); return await action(); }
            finally { Gate.Release(); }
        }, token);

    public static Task<string> RestorePoint(CancellationToken token) =>
        Serialized(() => EnsurePoint(token, true), token);

    private static async Task<string> EnsurePoint(CancellationToken token, bool force = false)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        token.ThrowIfCancellationRequested();
        bool reuse=!force && checkpoint is long start && Stopwatch.GetElapsedTime(start)<TimeSpan.FromMinutes(30);
        Guid id=reuse ? pointId : Guid.NewGuid();
        // Only a locally generated GUID in fixed hexadecimal format enters this constant script.
        var script="$id='NOVA "+id.ToString("N")+"'\n"+"""
            $ErrorActionPreference = 'Stop'
            $sr = [wmiclass]'\\.\root\default:SystemRestore'
            foreach ($point in $sr.GetInstances()) {
                if ($point.Description -eq $id) { exit 0 }
            }
            $r = $sr.CreateRestorePoint($id, 12, 100)
            if ($r.ReturnValue -ne 0) { exit 2 }
            for ($i=0; $i -lt 10; $i++) {
                foreach ($point in $sr.GetInstances()) {
                    if ($point.Description -eq $id) { exit 0 }
                }
                [Threading.Thread]::Sleep(1000)
            }
            exit 3
            """;
        var startInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
            @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.SystemDirectory,
            ArgumentList = { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script }
        };
        using var process = Process.Start(startInfo) ?? throw new IOException("PowerShell unavailable.");
        await process.WaitForExitAsync(); // Never interrupt the Windows checkpoint operation.
        if (process.ExitCode != 0)
            throw new InvalidOperationException("Restore point not verified. Check System Protection and Windows frequency limits.");
        pointId=id;
        if(!reuse)checkpoint = Stopwatch.GetTimestamp();
        token.ThrowIfCancellationRequested();
        return "OK";
    }

    internal static string[] InstallArguments(string id)
    {
        if (!Catalog.Contains(id, StringComparer.Ordinal)) throw new ArgumentOutOfRangeException(nameof(id));
        return ["install", "--id", id, "--exact", "--source", "winget", "--no-upgrade", "--disable-interactivity"];
    }

    public static Task<string> Install(string id, CancellationToken token)
    {
        var args = InstallArguments(id);
        return Serialized(async () =>
        {
            var path = await VerifiedClient(token);
            await EnsurePoint(token);
            await Run(path, args, token, installing: true);
            return "OK";
        }, token);
    }

    public static Task<string> ListApps(CancellationToken token) => Serialized(async () =>
        await Run(await VerifiedClient(token), ["list", "--source", "winget", "--disable-interactivity"], token), token);

    private static async Task<string> VerifiedClient(CancellationToken token)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var client = ClientPath();
        var source = await Run(client, ["source", "export", "--name", "winget"], token);
        if (!OfficialSource(source)) throw new InvalidOperationException("Official WinGet source unavailable.");
        return client;
    }

    internal static bool OfficialSource(string json)
    {
        using var doc = JsonDocument.Parse(json.Trim().TrimStart('\ufeff'));
        var root = doc.RootElement;
        return root.TryGetProperty("Name", out var name) && name.GetString() == "winget" &&
            root.TryGetProperty("Arg", out var arg) && arg.GetString()?.TrimEnd('/') == "https://cdn.winget.microsoft.com/cache" &&
            root.TryGetProperty("Type", out var type) && type.GetString() == "Microsoft.PreIndexed.Package";
    }

    // Resolve the current user's registered Desktop App Installer package, never PATH or a writable alias.
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names,
        ref uint length, IntPtr buffer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetPackagePathByFullName(string name, ref uint length, StringBuilder? path);

    private static string ClientPath()
    {
        const string family = "Microsoft.DesktopAppInstaller_8wekyb3d8bbwe";
        uint count = 0, length = 0;
        if (GetPackagesByPackageFamily(family, ref count, IntPtr.Zero, ref length, IntPtr.Zero) != 122 ||
            count is 0 or > 100 || length is 0 or > 100000)
            throw new FileNotFoundException("Install Microsoft App Installer.");
        var names = Marshal.AllocHGlobal(checked((int)count * IntPtr.Size));
        var buffer = Marshal.AllocHGlobal(checked((int)length * 2));
        try
        {
            if (GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) == 0)
            {
                for (int i = 0; i < count; ++i)
                {
                    var name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(names, i * IntPtr.Size))!;
                    uint size = 0;
                    if (GetPackagePathByFullName(name, ref size, null) != 122 || size > 32768) continue;
                    var path = new StringBuilder((int)size);
                    if (GetPackagePathByFullName(name, ref size, path) != 0) continue;
                    var client = Path.Combine(path.ToString(), "winget.exe");
                    if (File.Exists(client)) return client;
                }
            }
        }
        finally { Marshal.FreeHGlobal(buffer); Marshal.FreeHGlobal(names); }
        throw new FileNotFoundException("WinGet unavailable.");
    }

    private static async Task<string> Run(string client, string[] args, CancellationToken token, bool installing = false)
    {
        var info = new ProcessStartInfo(client)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = Environment.SystemDirectory
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(info) ?? throw new IOException("Cannot start WinGet.");
        var output = process.StandardOutput.ReadToEndAsync();
        try { await process.WaitForExitAsync(installing ? CancellationToken.None : token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            throw;
        }
        var result = await output;
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"WinGet 0x{process.ExitCode:X8}");
        return result.Trim();
    }
}
