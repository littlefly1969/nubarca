namespace NubArca.Api.Domain;

public sealed class LithophaneProject
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public Guid RequestId { get; set; }
    public Guid? FileItemId { get; set; }
    // The photograph the request named. Unlike FileItemId it survives the
    // source's purge, so a retried request stays idempotent afterwards.
    public Guid SourceFileItemId { get; set; }
    public Guid JobId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SettingsJson { get; set; } = "{}";
    // The engine (LithophaneEngine) that draws this project's checkpoints and
    // drew its STL. 1 is every project from before engines were numbered.
    public int EngineVersion { get; set; } = 1;
    public string? PixelMapStorageKey { get; set; }
    // The engine that drew the stored pixel map; meaningful only with a map.
    public int PixelMapEngineVersion { get; set; } = 1;
    public string? ArtifactStorageKey { get; set; }
    // The real numbers of the published STL, read from its own header. Null for
    // legacy STLs until first listed, when they are read once and kept.
    public long? ArtifactSizeBytes { get; set; }
    public int? ArtifactTriangleCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class LithophaneStrip
{
    public Guid ProjectId { get; set; }
    public int FirstRow { get; set; }
    public int EndRow { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    // The engine that drew this strip; an STL joins strips of one engine only.
    public int EngineVersion { get; set; } = 1;
}

// A photograph the owner sent to Lithophanes from the gallery, a list or an
// album, waiting to be turned into a sphere. A reference only: no bytes are
// copied, and generating a lithophane from it (or the source's purge) ends it.
public sealed class LithophaneQueueItem
{
    public Guid OwnerUserId { get; set; }
    public Guid FileItemId { get; set; }
    public DateTime AddedAt { get; set; }
}
