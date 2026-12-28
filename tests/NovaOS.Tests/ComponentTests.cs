using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Core;
using NovaOS.Infrastructure;
using NovaOS.Privileged;

namespace NovaOS.Tests;

[TestClass]
public sealed class ComponentTests
{
    [TestMethod]
    public async Task ReportsMissingAndEmptyFilesWithoutChangingTheDirectory()
    {
        var directory = Directory.CreateTempSubdirectory("nova-fixture-");
        try
        {
            var present = Path.Combine(directory.FullName, "NovaOS.App.dll");
            var empty = Path.Combine(directory.FullName, "NovaOS.Presentation.dll");
            await File.WriteAllBytesAsync(present, [1, 2]);
            await File.WriteAllBytesAsync(empty, []);
            var check = new InstallationCheck(new ComponentReader(directory.FullName));
            var result = await check.RunAsync(CancellationToken.None);

            Assert.IsFalse(result.Succeeded);
            Assert.AreEqual(4, result.Total);
            CollectionAssert.AreEqual(
                new[] { Component.Core, Component.Infrastructure, Component.Presentation },
                result.Unavailable.ToArray());
            CollectionAssert.AreEqual(new byte[] { 1, 2 }, await File.ReadAllBytesAsync(present));
            Assert.AreEqual(0L, new FileInfo(empty).Length);
            Assert.AreEqual(2, directory.GetFiles().Length);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task RealOutputLibraryIsReadable()
    {
        var reader = new ComponentReader();
        Assert.IsTrue(await reader.IsReadableAsync(Component.Core, CancellationToken.None));
    }

    [TestMethod]
    public async Task UnknownComponentIsRejected()
    {
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            new ComponentReader().IsReadableAsync((Component)999, CancellationToken.None));
    }

    [TestMethod]
    public async Task PreCancelledCheckNeverOpensAFile()
    {
        var reader = new TestReader((_, _) => throw new AssertFailedException("Unexpected file access"));
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            new InstallationCheck(reader).RunAsync(new CancellationToken(canceled: true)));
    }

    [TestMethod]
    public void NoElevatedOperationsAreAvailable()
    {
        Assert.AreEqual(0, PrivilegePolicy.SupportedOperations.Count);
    }
}

internal sealed class TestReader(Func<Component, CancellationToken, Task<bool>> read) : IComponentReader
{
    public Task<bool> IsReadableAsync(Component component, CancellationToken token) => read(component, token);
}
