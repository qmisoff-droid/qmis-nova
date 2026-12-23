using NovaOS.Core;

namespace NovaOS.Infrastructure;

public sealed class ComponentReader : IComponentReader
{
    private readonly string _directory;

    public ComponentReader() : this(AppContext.BaseDirectory) { }

    internal ComponentReader(string directory) => _directory = directory;

    public async Task<bool> IsReadableAsync(Component component, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(component))
            throw new ArgumentOutOfRangeException(nameof(component));

        // No path from the UI. A successful read proves availability, not authenticity.
        var path = Path.Combine(_directory, $"NovaOS.{component}.dll");
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, 4096, FileOptions.Asynchronous);
            return await stream.ReadAsync(new byte[1], cancellationToken).ConfigureAwait(false) == 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
