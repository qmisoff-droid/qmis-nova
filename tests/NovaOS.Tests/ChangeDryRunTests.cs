using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Infrastructure;

namespace NovaOS.Tests;

[TestClass]
public sealed class ChangeDryRunTests
{
    [TestMethod]
    public void StartupRejectsForeignValuesAndArguments()
    {
        const string own="\"C:\\Test NOVA\\NovaOS.App.exe\"";
        Assert.AreEqual(0,NativeSettings.StartupState(null,own));
        Assert.AreEqual(1,NativeSettings.StartupState(own,own));
        Assert.ThrowsExactly<InvalidDataException>(()=>NativeSettings.StartupState(own+" --other",own));
        Assert.ThrowsExactly<InvalidDataException>(()=>NativeSettings.StartupState(1,own));
    }

    [TestMethod]
    public async Task RecordsBeforeWriteAndRestoresEachSetting()
    {
        foreach(var key in new[]{"DragContents","TooltipMotion","HideComputer","NovaStartup","MenuMotion","ComboMotion","PowerPlan"})
        {
            int? value=0;
            List<Operations.Change> disk=[];
            bool point=false;
            Task<string> Run(int? target)=>Operations.ExecuteChange(key,target,()=>value,v=>{
                Assert.IsTrue(point);
                Assert.IsTrue(disk.Count>0);
                Assert.AreEqual(0,disk[0].Original);
                value=v;
            },[..disk],h=>disk=[..h],()=>{point=true;return Task.CompletedTask;},default);
            await Run(1);
            Assert.AreEqual("applied",disk.Single().State);
            point=false;
            await Run(null);
            Assert.AreEqual(0,value);
            Assert.AreEqual("undone",disk.Single().State);
        }
    }

    [TestMethod]
    public async Task FailedCheckpointOrJournalBlocksWrite()
    {
        for(int mode=0;mode<2;mode++)
        {
            int writes=0;
            await Assert.ThrowsExactlyAsync<IOException>(()=>Operations.ExecuteChange("MenuMotion",1,()=>0,
                _=>writes++,[],_=>throw new IOException(),()=>mode==0?Task.FromException(new IOException()):Task.CompletedTask,default));
            Assert.AreEqual(0,writes);
        }
    }

    [TestMethod]
    public async Task RecoverAfterWriteBeforeCommit()
    {
        List<Operations.Change> disk=[];
        int? value=0;
        await Assert.ThrowsExactlyAsync<IOException>(()=>Operations.ExecuteChange("PowerPlan",2,()=>value,
            v=>{value=v;throw new IOException();},[],h=>disk=[..h],()=>Task.CompletedTask,default));
        Assert.AreEqual("pending",disk.Single().State);
        await Operations.ExecuteChange("PowerPlan",null,()=>value,v=>value=v,[..disk],h=>disk=[..h],()=>Task.CompletedTask,default);
        Assert.AreEqual(0,value);
        Assert.AreEqual("undone",disk.Single().State);
    }
    [TestMethod]
    public async Task DriftDuringConfirmationStopsTheTransaction()
    {
        int value=1;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(()=>Operations.ExecuteChange("PowerPlan",2,
            ()=>value,_=>Assert.Fail(),[],_=>Assert.Fail(),()=>{value=0;return Task.CompletedTask;},default));
    }
}
