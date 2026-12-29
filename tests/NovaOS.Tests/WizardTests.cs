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
