using Microsoft.VisualStudio.TestTools.UnitTesting;
using NovaOS.Presentation;

namespace NovaOS.Tests;

[TestClass]
public sealed class ShellTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void HistoryKeepsTheInclusiveSixtySecondWindow()
    {
        var history = new History();
        var oldestIncluded = Start.AddTicks(1);
        var latest = oldestIncluded.AddSeconds(60);

        history.Add(Start, 10);
        history.Add(oldestIncluded, 0);
        history.Add(latest, 100);

        Assert.AreEqual(2, history.Points.Count);
        Assert.AreEqual((oldestIncluded, (double?)0), history.Points[0]);
        Assert.AreEqual((latest, (double?)100), history.Points[1]);
    }

    [TestMethod]
    [DataRow(-0.01)]
    [DataRow(100.01)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void HistoryPreservesInvalidReadingsAsGaps(double reading)
    {
        var history = new History();
        var missing = Start.AddSeconds(1);
        var invalid = Start.AddSeconds(2);
        var latest = Start.AddSeconds(3);

        history.Add(Start, 10);
        history.Add(missing, null);
        history.Add(invalid, reading);
        history.Add(latest, 25.5);

        Assert.AreEqual(4, history.Points.Count);
        Assert.AreEqual((Start, (double?)10), history.Points[0]);
        Assert.AreEqual((missing, (double?)null), history.Points[1]);
        Assert.AreEqual((invalid, (double?)null), history.Points[2]);
        Assert.AreEqual((latest, (double?)25.5), history.Points[3]);
    }

    [TestMethod]
    public void HistoryReplacesTheLatestPointAtTheSameTimestamp()
    {
        var history = new History();
        var latest = Start.AddSeconds(1);

        history.Add(Start, 10);
        history.Add(latest, 20);
        history.Add(latest, null);

        Assert.AreEqual(2, history.Points.Count);
        Assert.AreEqual((Start, (double?)10), history.Points[0]);
        Assert.AreEqual((latest, (double?)null), history.Points[1]);
    }

    [TestMethod]
    public void EarlierTimestampClearsHistoryAndStartsANewSeries()
    {
        var history = new History();
        var replacement = Start.AddSeconds(1);
        var next = replacement.AddTicks(1);

        history.Add(Start, 10);
        history.Add(Start.AddSeconds(2), 20);
        history.Add(replacement, 30);
        history.Add(next, 40);

        Assert.AreEqual(2, history.Points.Count);
        Assert.AreEqual((replacement, (double?)30), history.Points[0]);
        Assert.AreEqual((next, (double?)40), history.Points[1]);
    }

    [TestMethod]
    [DataRow("", 0, 0, true, true)]
    [DataRow("ru", 1, 1, false, true)]
    [DataRow("en", 2, 2, true, false)]
    [DataRow("ru", 1, 3, false, false)]
    [DataRow("en", 2, 4, true, true)]
    public void ShellOptionsPreserveSupportedValues(
        string language, int theme, int accent, bool motion, bool materials)
    {
        var options = new ShellOptions(language, theme, accent, motion, materials);

        Assert.AreEqual(options, options.Normalize());
    }

    [TestMethod]
    [DataRow("de", 1, 3, 1, 3)]
    [DataRow("de", -1, 4, 0, 4)]
    [DataRow("de", 3, 3, 0, 3)]
    [DataRow("de", 2, -1, 2, 0)]
    [DataRow("de", 1, 5, 1, 0)]
    public void ShellOptionsResetUnsupportedValuesIndependently(
        string language, int theme, int accent, int expectedTheme, int expectedAccent)
    {
        var options = new ShellOptions(language, theme, accent, Motion: false, Materials: true);
        var expected = new ShellOptions("", expectedTheme, expectedAccent, Motion: false, Materials: true);

        Assert.AreEqual(expected, options.Normalize());
    }
}
