using System.Collections.Frozen;

namespace NovaOS.Privileged;

/// <summary>Stage 0 has no elevated operations, executable, IPC endpoint or process launcher.</summary>
public static class PrivilegePolicy
{
    public static IReadOnlySet<string> SupportedOperations { get; } = FrozenSet<string>.Empty;
}
