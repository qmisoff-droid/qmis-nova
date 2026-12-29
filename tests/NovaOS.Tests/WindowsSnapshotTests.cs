using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Infrastructure;

namespace NovaOS.Tests;

[TestClass]
public sealed class WindowsSnapshotTests
{
    [TestMethod]
    public void MissingDiffersFromNoPendingUpdates()
    {
        var unavailable=WindowsSnapshot.Parse("{}");
        Assert.IsNull(unavailable.Updates);
        Assert.IsNull(unavailable.Licensed);
        var result=WindowsSnapshot.Parse("""{"Updates":0,"Drivers":0,"Licensed":true,"Temperature":900}""");
        Assert.AreEqual(0,result.Updates);
        Assert.IsTrue(result.Licensed==true);
        Assert.IsNull(result.Temperature);
    }

    [TestMethod]
    public void RejectsInconsistentUpdateCounts()
    {
        Assert.ThrowsExactly<InvalidDataException>(()=>WindowsSnapshot.Parse("""{"Updates":1,"Drivers":2}"""));
        Assert.ThrowsExactly<InvalidDataException>(()=>WindowsSnapshot.Parse("""{"Devices":-1}"""));
    }
}
