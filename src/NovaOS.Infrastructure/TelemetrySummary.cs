namespace NovaOS.Infrastructure;

internal static class TelemetrySummary
{
    internal static double? Busiest(IEnumerable<(string Name, double Value)> samples)
    {
        var engines = samples.Where(x => double.IsFinite(x.Value) && x.Value >= 0 &&
                x.Name.Contains("luid_", StringComparison.Ordinal))
            .GroupBy(x => x.Name[x.Name.IndexOf("luid_", StringComparison.Ordinal)..])
            .Select(g => g.Sum(x => x.Value)).ToList();
        return engines.Count == 0 ? null : Math.Min(100d, engines.Max());
    }
}
