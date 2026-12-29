using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Infrastructure;

namespace NovaOS.Tests;

[TestClass]
public sealed class OperationsTests
{
    [TestMethod]
    public void CatalogIsImmutableAndInstallUsesExactSource()
    {
        var ids = Operations.Ids;
        ids[0] = "--override";
        Assert.AreEqual(8, Operations.Ids.Distinct().Count());
        foreach (var id in Operations.Ids)
        {
            CollectionAssert.AreEqual(new[] { "install", "--id", id, "--exact", "--source", "winget",
                "--no-upgrade", "--disable-interactivity" }, Operations.InstallArguments(id));
        }
        foreach (var id in new[] { "Mozilla.Firefox --force", "Mozilla.Firefox\n", "--override", "a;b", " " })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Operations.InstallArguments(id));
    }

    [TestMethod]
    public void SourceMustMatchMicrosoftRepository()
    {
        const string official = """
            {"Name":"winget","Type":"Microsoft.PreIndexed.Package","Arg":"https://cdn.winget.microsoft.com/cache"}
            """;
        Assert.IsTrue(Operations.OfficialSource(official));
        Assert.IsFalse(Operations.OfficialSource(official.Replace(".com/", ".com.example/")));
        Assert.IsFalse(Operations.OfficialSource(official.Replace("https:", "http:")));
        Assert.IsFalse(Operations.OfficialSource(official.Replace("PreIndexed", "Other")));
    }

    [TestMethod]
    public void OnlyKnownSettingsCanBeChanged()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Operations.Resolve(@"Software\Unknown"));
        foreach (var key in Operations.Keys)
        {
            var setting = Operations.Resolve(key);
            Assert.IsTrue(setting.Decode(setting.On) == true);
            Assert.IsTrue(setting.Decode(setting.Off) == false);
            Assert.IsNull(setting.Decode(null));
            Assert.IsNull(setting.Decode(-1));
        }
        Assert.AreEqual(0, Operations.Resolve("ShowExtensions").On);
        Assert.AreEqual(2, Operations.Resolve("ShowHidden").Off);
    }

    [TestMethod]
    public void UndoTargetsLatestChangeForOneSettingAndRefusesDrift()
    {
        List<Operations.Change> history =
        [
            new(default, "ShowExtensions", null, 0, "applied"),
            new(default, "ShowHidden", 1, 2, "pending"),
            new(default, "ShowExtensions", 0, 1, "undone")
        ];
        Assert.AreEqual(0, Operations.UndoIndex(history, "ShowExtensions", 0));
        Assert.AreEqual(1, Operations.UndoIndex(history, "ShowHidden", 2));
        Assert.ThrowsExactly<InvalidOperationException>(() => Operations.UndoIndex(history, "ShowExtensions", 1));
        Assert.ThrowsExactly<InvalidOperationException>(() => Operations.UndoIndex(history, "Transparency", 1));
    }
}

[TestClass]
public sealed class GroupTests
{
    [TestMethod]
    public void EveryControlHasACategoryAndSensitiveControlsStayManual()
    {
        foreach(string key in Operations.Keys.Append("PowerPlan")){
            Assert.AreNotEqual(NovaOS.Presentation.SettingGroup.All,NovaOS.Presentation.SettingGroups.For(key));
            Assert.AreEqual(key is not ("PowerPlan" or "HideComputer" or "NovaStartup"),NovaOS.Presentation.SettingGroups.InProfile(key));
        }
    }
}
