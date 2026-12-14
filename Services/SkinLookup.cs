namespace MegaSkins.Services;

public enum SkinLookupStatus
{
    /// <summary>A source returned a skin.</summary>
    Found,
    /// <summary>Every source answered and none knows the player.</summary>
    NotFound,
    /// <summary>No skin was found and at least one source was rate limited, down or timed out, so "not found" can't be trusted.</summary>
    Unavailable
}

/// <summary>The outcome of a skin lookup. <see cref="Context"/> is set only when <see cref="Status"/> is Found.</summary>
public sealed record SkinLookup(SkinLookupStatus Status, SkinContext? Context = null)
{
    public static SkinLookup NotFound { get; } = new(SkinLookupStatus.NotFound);
    public static SkinLookup Unavailable { get; } = new(SkinLookupStatus.Unavailable);
}

/// <summary>
/// Thrown by a source when it could not answer (rate limited, 5xx, bad gateway).
/// This is different from returning null, which means the source answered and doesn't know the player.
/// </summary>
public sealed class SkinSourceUnavailableException : Exception
{
    public SkinSourceUnavailableException(string message) : base(message) { }
}
