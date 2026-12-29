using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Presentation;

namespace NovaOS.Tests;

[TestClass]
public sealed class WizardTests
{
    [TestMethod]
    public void EverySelectionSupportsForwardAndBackwardTraversal()
    {
        for(int mask=0;mask<32;mask++){
            var chosen=Enumerable.Range(0,5).Select(i=>(mask & (1<<i))!=0).ToArray();
            int previous=-1;
            foreach(int next in Enumerable.Range(0,5).Where(i=>chosen[i]).Append(5)){
                Assert.AreEqual(next,WizardRoute.Move(chosen,previous,1));
                Assert.AreEqual(previous,WizardRoute.Move(chosen,next,-1));
                previous=next;
            }
        }
    }
}

[TestClass]
public sealed class PackageQueueTests
{
    [TestMethod]
    public async Task FailurePreservesFailedAndUnstartedPackages()
    {
        Dictionary<string,PackageStage> stages=[];
        await Assert.ThrowsExactlyAsync<IOException>(()=>PackageQueue.Run(["a","b","c"],
            (id,_)=>id=="b"?Task.FromException(new IOException()):Task.CompletedTask,
            (id,state)=>stages[id]=state,default));
        Assert.AreEqual(PackageStage.Succeeded,stages["a"]);
        Assert.AreEqual(PackageStage.Failed,stages["b"]);
        Assert.AreEqual(PackageStage.Waiting,stages["c"]);
    }

    [TestMethod]
    public async Task CancellationKeepsCurrentSuccessAndStopsNextLaunch()
    {
        using var cancel=new CancellationTokenSource();
        var completed=new List<string>();
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(()=>PackageQueue.Run(["a","b"],
            (id,_)=>{cancel.Cancel();return Task.CompletedTask;},
            (id,state)=>{if(state==PackageStage.Succeeded)completed.Add(id);},cancel.Token));
        CollectionAssert.AreEqual(new[]{"a"},completed);
    }
}
