using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.ComponentModel;

namespace NovaOS.Infrastructure;

// No arbitrary action codes, paths or values from UI or disk.
internal static class NativeSettings
{
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", ExactSpelling=true, SetLastError=true)]
    private static extern bool GetFlag(uint action,uint unused,out int value,uint flags);
    [DllImport("user32.dll", EntryPoint="SystemParametersInfoW", ExactSpelling=true, SetLastError=true)]
    private static extern bool SetFlag(uint action,uint unused,nint value,uint flags);
    [DllImport("powrprof.dll")] private static extern uint PowerGetActiveScheme(nint root,out nint active);
    [DllImport("powrprof.dll")] private static extern uint PowerSetActiveScheme(nint root,ref Guid active);
    [DllImport("kernel32.dll")] private static extern nint LocalFree(nint ptr);
    private static readonly Guid[] Plans=[
        new("381b4222-f694-41f0-9685-ff5bb260df2e"),
        new("a1841308-3541-4fab-bc81-f71556f20b4a"),
        new("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")];
    [DllImport("powrprof.dll")]
    private static extern uint PowerEnumerate(nint root,nint scheme,nint subgroup,uint access,uint index,out Guid id,ref uint bytes);
    internal static int[] AvailablePlans()
    {
        var result=new List<int>();
        for(uint i=0;i<256;i++){
            uint size=16;
            uint error=PowerEnumerate(0,0,0,16,i,out Guid id,ref size);
            if(error==259)break;
            if(error!=0 || size!=16)throw new Win32Exception((int)error);
            int plan=Array.IndexOf(Plans,id);
            if(plan>=0)result.Add(plan);
        }
        return result.ToArray();
    }
    private static uint Getter(string key)=>key switch{
        "DragContents"=>0x26, "TooltipMotion"=>0x1016, "MenuMotion"=>0x1002, "ComboMotion"=>0x1004, _=>throw new ArgumentOutOfRangeException(nameof(key))};
    private static string PrivacyFile => Path.Combine(Operations.DirectoryPath,"hide-computer");
    internal static int StartupState(object? raw,string command) =>
        raw is null ? 0 : raw is string value && value==command ? 1 : throw new InvalidDataException();

    private static int Startup(int? target=null)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs","NOVA OS Toolkit","NovaOS.App.exe");
        var command="\""+exe+"\"";
        if(command.Length>=260 || !string.Equals(exe,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))
            throw new NotSupportedException();
        using var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",target.HasValue)
            ?? throw new UnauthorizedAccessException();
        const string name="NovaOS.Toolkit";
        var raw=run.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        if(raw!=null && run.GetValueKind(name)!=RegistryValueKind.String)throw new InvalidDataException();
        int current=StartupState(raw,command);
        if(target==1 && current==0)run.SetValue(name,command,RegistryValueKind.String);
        if(target==0 && current==1)run.DeleteValue(name);
        return current;
    }

    internal static int Read(string key)
    {
        if(key=="NovaStartup")return Startup();
        if(key=="HideComputer"){
            try{return File.ReadAllText(PrivacyFile)=="1"?1:throw new InvalidDataException();}
            catch(FileNotFoundException){return 0;}
            catch(DirectoryNotFoundException){return 0;}
        }
        if(key=="PowerPlan"){
            uint code=PowerGetActiveScheme(0,out var ptr);
            if(code!=0)throw new Win32Exception((int)code);
            try{
                var id=Array.IndexOf(Plans,Marshal.PtrToStructure<Guid>(ptr));
                return id>=0?id:throw new NotSupportedException("Custom power scheme");
            }finally{LocalFree(ptr);}
        }
        if(!GetFlag(Getter(key),0,out int value,0))throw new Win32Exception();
        return value==0?0:1;
    }
    internal static void Write(string key,int? value)
    {
        if(key=="PowerPlan"){
            if(value is not (0 or 1 or 2))throw new InvalidDataException();
            Guid id=Plans[value.Value];
            var code=PowerSetActiveScheme(0,ref id);
            if(code!=0)throw new Win32Exception((int)code);
            return;
        }
        if(value is not (0 or 1))throw new InvalidDataException();
        if(key=="NovaStartup"){Startup(value);return;}
        if(key=="HideComputer"){
            if(value==0)File.Delete(PrivacyFile);
            else {using var file=new FileStream(PrivacyFile,FileMode.CreateNew);file.WriteByte(49);}
            return;
        }
        bool success=key=="DragContents" ? SetFlag(0x25,(uint)value.Value,0,3)
            : SetFlag(Getter(key)+1,0,value.Value,3);
        if(!success)throw new Win32Exception();
    }
}
