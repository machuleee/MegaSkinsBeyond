namespace MegaSkins.Services;

/// <summary>A single upstream texture provider (Ely.by, Mojang, ...).</summary>
public interface ISkinSource
{
    /// <summary>Human readable name, used for logging.</summary>
    string Name { get; }

    /// <summary>Number used in <c>?priority=</c>: 1 Mojang, 2 Ely.by, 3 TLauncher, 4 SKMedix.</summary>
    int Id { get; }

    /// <summary>Returns the skin for <paramref name="username"/>, or null if this source doesn't know it.</summary>
    Task<SkinContext?> GetSkinContextAsync(string username, CancellationToken cancellationToken = default);
}

/// <summary>Resolves a skin by trying every configured <see cref="ISkinSource"/> in registration order.</summary>
public interface ISkinService
{
    /// <param name="priority">Optional source order such as "132": those sources are tried first, in that order,
    /// then the rest in their default order. Null uses the default order. Validate it first with <see cref="TryParsePriority"/>.</param>
    Task<byte[]?> GetSkinAsync(string username, string? priority = null, CancellationToken cancellationToken = default);
    Task<SkinContext?> GetSkinContextAsync(string username, string? priority = null, CancellationToken cancellationToken = default);

    /// <summary>Like <see cref="GetSkinContextAsync"/>, but says whether a missing skin means "no such player" or "the sources are having trouble".</summary>
    Task<SkinLookup> LookupAsync(string username, string? priority = null, CancellationToken cancellationToken = default);

    /// <summary>True when <paramref name="priority"/> is empty or lists distinct, known source numbers.</summary>
    bool TryParsePriority(string? priority);

    /// <summary>The skin served when no source knows the username.</summary>
    Task<byte[]?> GetDefaultSkinAsync(CancellationToken cancellationToken = default);
}

public record SkinContext(byte[] SkinBytes, bool IsSlim);
