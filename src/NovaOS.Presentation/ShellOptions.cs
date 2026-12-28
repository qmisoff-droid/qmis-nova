namespace NovaOS.Presentation;

public sealed record ShellOptions(string Language = "", int Theme = 0, int Accent = 0,
    bool Motion = true, bool Materials = true)
{
    public ShellOptions Normalize() => this with
    {
        Language = Language is "ru" or "en" ? Language : "",
        Theme = Theme is >= 0 and <= 2 ? Theme : 0,
        Accent = Accent is >= 0 and <= 4 ? Accent : 0
    };
}

public sealed class History
{
    private readonly List<(DateTimeOffset Time, double? Value)> _points = [];
    public IReadOnlyList<(DateTimeOffset Time, double? Value)> Points => _points.AsReadOnly();

    public void Add(DateTimeOffset time, double? percent)
    {
        if (_points.Count > 0 && time < _points[^1].Time) _points.Clear();
        if (_points.Count > 0 && time == _points[^1].Time) _points.RemoveAt(_points.Count - 1);
        _points.RemoveAll(p => (time - p.Time).TotalSeconds > 60);
        _points.Add((time, percent is >= 0 and <= 100 ? percent : null));
    }
}
