using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Core;
using NovaOS.Presentation;

namespace NovaOS.Tests;

[TestClass]
public sealed class ViewModelTests
{
    private static MainViewModel Create(TestReader reader, string culture = "en-US",
        ILogger<MainViewModel>? logger = null) =>
        new(new InstallationCheck(reader), logger ?? NullLogger<MainViewModel>.Instance,
            CultureInfo.GetCultureInfo(culture));

    [TestMethod]
    public async Task SuccessfulCheckUpdatesTheResultAndLanguageWithoutRereading()
    {
        int calls = 0;
        var model = Create(new TestReader((_, _) => Task.FromResult(++calls > 0)), "ru-RU");
        Assert.AreEqual("Проверить файлы", model.CheckLabel);
        await model.CheckCommand.ExecuteAsync(null);
        Assert.AreEqual(CheckState.Passed, model.State);
        StringAssert.Contains(model.Status, "4 из 4");
        model.LanguageCommand.Execute(null);
        Assert.AreEqual("Check files", model.CheckLabel);
        StringAssert.Contains(model.Status, "4 of 4");
        Assert.AreEqual(4, calls);
    }

    [TestMethod]
    public async Task UnavailableLibraryIsNamedAndUnknownCultureFallsBackToEnglish()
    {
        var model = Create(new TestReader((part, _) => Task.FromResult(part != Component.App)), "de-DE");
        Assert.AreEqual("Application files", model.Heading);
        await model.CheckCommand.ExecuteAsync(null);
        Assert.AreEqual(CheckState.Incomplete, model.State);
        StringAssert.Contains(model.Status, "NovaOS.App.dll");
        Assert.IsFalse(model.Status.Contains("NovaOS.Core.dll", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ActiveCommandRejectsReentryAndCooperativelyCancels()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var model = Create(new TestReader(async (_, token) =>
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            return true;
        }));

        var running = model.CheckCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.AreEqual(CheckState.Running, model.State);
        Assert.IsFalse(model.CheckCommand.CanExecute(null));
        Assert.IsTrue(model.CancelCommand.CanExecute(null));
        model.CancelCommand.Execute(null);
        await running.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(CheckState.Cancelled, model.State);
        Assert.IsTrue(model.CheckCommand.CanExecute(null));
        Assert.IsFalse(model.CancelCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task ErrorsAreSanitizedAndRetryWorks()
    {
        const string sentinel = "test-private-exception-payload";
        var log = new TestLog();
        bool fail = true;
        var model = Create(new TestReader((_, _) => fail
            ? throw new IOException(sentinel) : Task.FromResult(true)), logger: log);

        await model.CheckCommand.ExecuteAsync(null);
        Assert.AreEqual(CheckState.Failed, model.State);
        Assert.IsFalse(model.Status.Contains(sentinel, StringComparison.Ordinal));
        Assert.IsTrue(log.Events.Any(e => e.Id == 103));
        Assert.IsFalse(log.Events.Any(e => e.Text.Contains(sentinel, StringComparison.Ordinal)));
        fail = false;
        await model.CheckCommand.ExecuteAsync(null);
        Assert.AreEqual(CheckState.Passed, model.State);
    }

    private sealed class TestLog : ILogger<MainViewModel>
    {
        public List<(int Id, string Text)> Events { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter) =>
            Events.Add((eventId.Id, formatter(state, exception) + exception));
    }
}
