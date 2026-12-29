using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NovaOS.Infrastructure;

// WDDM counters across all adapters. Engines are grouped by physical engine, not by process.
[SupportedOSPlatform("windows")]
public sealed class GpuCounters : IDisposable
{
    private nint query, engine, memory;
    private const uint FormatDouble=0x200;
    [DllImport("pdh.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    private static extern uint PdhOpenQueryW(string? source, nuint data, out nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode, ExactSpelling=true)]
    private static extern uint PdhAddEnglishCounterW(nint query,string path,nuint data,out nint counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(nint query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode, ExactSpelling=true)]
    private static extern uint PdhGetFormattedCounterArrayW(nint counter,uint format,ref uint bytes,out uint count,nint data);
    [StructLayout(LayoutKind.Sequential)]
    private struct Entry { public nint Name; public uint Status; public double Value; }

    public GpuCounters()
    {
        if(PdhOpenQueryW(null,0,out query)!=0){query=0;return;}
        if(PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",0,out engine)!=0)engine=0;
        if(PdhAddEnglishCounterW(query,@"\GPU Adapter Memory(*)\Dedicated Usage",0,out memory)!=0)memory=0;
        PdhCollectQueryData(query);
    }
    private static List<(string Name,double Value)> Values(nint counter)
    {
        var result=new List<(string,double)>();
        uint bytes=0;
        if(counter==0 || PdhGetFormattedCounterArrayW(counter,FormatDouble,ref bytes,out _,0)!=0x800007D2 ||
           bytes==0 || bytes>16777216)return result;
        var capacity=bytes;
        var buffer=Marshal.AllocHGlobal((int)bytes);
        try{
            int stride=Marshal.SizeOf<Entry>();
            if(PdhGetFormattedCounterArrayW(counter,FormatDouble,ref bytes,out var count,buffer)!=0 || count>capacity/stride)return result;
            for(int i=0;i<count;i++){
                var item=Marshal.PtrToStructure<Entry>(buffer+i*stride);
                if(item.Status>1 || !double.IsFinite(item.Value) || item.Value<0)continue;
                var name=Marshal.PtrToStringUni(item.Name);
                if(!string.IsNullOrEmpty(name) && name!="_Total")result.Add((name,item.Value));
            }
        }finally{Marshal.FreeHGlobal(buffer);}
        return result;
    }
    public (double? Busy,double? Dedicated) Read()
    {
        if(query==0 || PdhCollectQueryData(query)!=0)return default;
        var busy=TelemetrySummary.Busiest(Values(engine));
        var used=Values(memory);
        return (busy,used.Count==0?null:used.Sum(x=>x.Value));
    }
    public void Dispose(){if(query!=0)PdhCloseQuery(query);query=0;}
}
