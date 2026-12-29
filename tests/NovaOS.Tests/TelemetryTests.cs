using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Infrastructure;

namespace NovaOS.Tests;

[TestClass]
public sealed class TelemetryTests
{
    [TestMethod]
    public void SeparatesEnginesAndCombinesProcesses()
    {
        Assert.AreEqual(55d, TelemetrySummary.Busiest([
            ("pid_1_luid_a_eng_0",22), ("pid_2_luid_a_eng_0",33),
            ("pid_3_luid_b_eng_0",47), ("pid_1_luid_a_eng_1",40)]));
    }
    [TestMethod]
    public void MissingCountersAreDifferentFromIdle()
    {
        Assert.IsNull(TelemetrySummary.Busiest([]));
        Assert.IsNull(TelemetrySummary.Busiest([("_Total",80), ("luid_2",double.NaN), ("luid_3",-1)]));
        Assert.AreEqual(0d, TelemetrySummary.Busiest([("pid_1_luid_a_eng_0",0)]));
    }
}
