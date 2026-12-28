namespace NovaOS.Core;

public enum Component { App, Core, Infrastructure, Presentation }

public interface IComponentReader
{
    Task<bool> IsReadableAsync(Component component, CancellationToken cancellationToken);
}

public sealed record CheckResult(int Total, IReadOnlyList<Component> Unavailable)
{
    public bool Succeeded => Total > 0 && Unavailable.Count == 0;
}

public sealed class InstallationCheck(IComponentReader reader)
{
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var components = Enum.GetValues<Component>();
        var unavailable = new List<Component>();

        foreach (var component in components)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await reader.IsReadableAsync(component, cancellationToken).ConfigureAwait(false))
                unavailable.Add(component);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new CheckResult(components.Length, unavailable.AsReadOnly());
    }
}
