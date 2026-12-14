namespace NubArca.Api.Domain;

/// <summary>
/// A SUBALBUM: a named group of photographs INSIDE one album.
///
/// <para>It belongs to the album and to nothing else. It is not a tag: a tag
/// lives on the file (<see cref="FileItemUserMetadata.TagsJson"/>), is its
/// owner's, and is found by every search of the library. A subalbum lives on
/// the album membership (<see cref="AlbumItem.SectionId"/>), so the same
/// photograph can sit in "Natale" in one album and somewhere else in another,
/// a contributor's or a party guest's photograph can be grouped by the album's
/// curator, and a global search for "Natale" never finds the subalbum of
/// somebody's album.</para>
///
/// <para>Sharing, permissions, links and QR codes stay on the album. Whoever
/// sees the album sees all of its subalbums; whoever may curate it may create,
/// rename and delete them and move photographs between them. A photograph is
/// in at most one subalbum of an album. Deleting a subalbum deletes no
/// photograph: its members return to the album with no subalbum.</para>
/// </summary>
public class AlbumSection
{
    public Guid Id { get; set; }
    public Guid AlbumId { get; set; }
    public string Name { get; set; } = string.Empty;

    // Name's uniqueness key: the name as a person reads it, case folded
    // (AlbumSectionService.NameKeyOf). The database's unique index is on this,
    // so "Natale" and "natale" cannot both exist even when created at once.
    public string NameKey { get; set; } = string.Empty;

    /// <summary>
    /// What the PRODUCT uses this subalbum for, when it made it — null for every
    /// subalbum a person made. A party finds its "sent before the party"
    /// subalbum by this key, never by its name, so the host may rename it.
    /// </summary>
    public string? SystemKey { get; set; }

    /// <summary>Presentation order; new subalbums are appended.</summary>
    public int SortOrder { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public static class AlbumSectionSystemKeys
{
    /// <summary>Media guests sent from the invitation before the party.</summary>
    public const string PartyPreSubmissions = "party-presubmissions";
}

public static class AlbumSectionLimits
{
    public const int MaxNameLength = 80;
    public const int MaxSectionsPerAlbum = 100;
}
