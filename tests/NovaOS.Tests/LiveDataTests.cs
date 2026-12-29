using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Infrastructure;
namespace NovaOS.Tests;
[TestClass]
public sealed class LiveDataTests
{
    [TestMethod]
    public void SeparatesTrafficAndDropsStaleCounters()
    {
        var rates=new LinkRates();
        Assert.IsNull(rates.Next(100,new(){["a"]=(100,50)}));
        var sample=rates.Next(2100,new(){["a"]=(500,150)});
        Assert.AreEqual(200d,sample!.Value.Rx);
        Assert.AreEqual(50d,sample.Value.Tx);
        Assert.IsNull(rates.Next(3100,new(){["b"]=(600,250)}));
        Assert.IsNull(rates.Next(4100,new(){["b"]=(2,300)}));
        Assert.IsNull(rates.Next(44100,new(){["b"]=(12,310)}));
    }
    [TestMethod]
    public void TemperaturesAreValidatedIndependently()
    {
        var sample=WindowsSnapshot.Parse("""{"Temperature":975,"GpuTemperature":61.5,"SensorState":"Ready"}""");
        Assert.IsNull(sample.Temperature);
        Assert.AreEqual(61.5,sample.GpuTemperature);
        Assert.AreEqual("Ready",sample.SensorState);
    }
}
