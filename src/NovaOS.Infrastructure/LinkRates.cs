namespace NovaOS.Infrastructure;

internal sealed class LinkRates
{
    private Dictionary<string,(long Rx,long Tx)> previous=new();
    private long time;
    internal (double Rx,double Tx)? Next(long now,Dictionary<string,(long Rx,long Tx)> current)
    {
        var old=previous;
        var elapsed=now-time;
        previous=current;
        time=now;
        if(elapsed<=0 || elapsed>10000 || old.Count!=current.Count || current.Count==0)return null;
        double rx=0,tx=0;
        foreach(var (id,value) in current){
            if(!old.TryGetValue(id,out var before) || value.Rx<before.Rx || value.Tx<before.Tx)return null;
            rx+=value.Rx-before.Rx;
            tx+=value.Tx-before.Tx;
        }
        return (rx*1000/elapsed,tx*1000/elapsed);
    }
}
