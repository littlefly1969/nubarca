using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NubArca.Api.Domain;

namespace NubArca.Api.Data.Configurations;

public class AlbumItemConfiguration : IEntityTypeConfiguration<AlbumItem>
{
    public void Configure(EntityTypeBuilder<AlbumItem> builder)
    {
        builder.ToTable("album_items");
        builder.HasKey(ai => new { ai.AlbumId, ai.FileItemId });

        // SHARE-ALBUM-03: stable surrogate identity for the membership row, used
        // by the curation routes (remove, withdraw). An ALTERNATE key — the composite primary key
        // above still enforces one row per file per album.
        builder.Property(ai => ai.Id).ValueGeneratedNever();
        builder.HasAlternateKey(ai => ai.Id);
        builder.Property(ai => ai.AddedAt).HasColumnType("timestamp with time zone");
        builder.Property(ai => ai.PhotoText).HasMaxLength(600);
        builder.Property(ai => ai.PhotoTextVersion).HasDefaultValue(0L).IsConcurrencyToken();
        builder.Property(ai => ai.PhotoTextLayout).HasColumnType("text").HasConversion(
            value => value == null ? null : System.Text.Json.JsonSerializer.Serialize(value, (System.Text.Json.JsonSerializerOptions?)null),
            value => value == null ? null : System.Text.Json.JsonSerializer.Deserialize<NubArca.Api.Print.PhotoTextLayout>(value, (System.Text.Json.JsonSerializerOptions?)null));

        // Reverse lookup "which albums is this file in" — the index behind the
        // albumMembership=assigned/unassigned EXISTS / NOT EXISTS predicates on
        // the photo and video galleries. Declared explicitly because a gallery
        // filter now depends on it; EF already materialises the same index from
        // the FileItemId foreign key below (IX_album_items_FileItemId, created
        // by the AddAlbums migration), so this is documentation, not a schema
        // change — it produces no new migration.
        builder.HasIndex(ai => ai.FileItemId);

        // SHARE-ALBUM-02 provenance. "Which items did this user contribute" is
        // the predicate behind withdraw-my-contribution and behind the automatic
        // withdrawal that a membership revocation performs, so it is indexed
        // per album rather than globally.
        builder.HasIndex(ai => new { ai.AlbumId, ai.AddedByUserId })
            .HasDatabaseName("ix_album_items_album_added_by");

        // The append order (max + 1 on add, compacted on removal). It no longer
        // sequences any listing: an album is shown by its photographs' date
        // taken, read through the (AlbumId, FileItemId) primary key and the
        // file's own key, then sorted per album. Kept for the append path.
        builder.HasIndex(ai => new { ai.AlbumId, ai.SortOrder })
            .HasDatabaseName("ix_album_items_album_sort_order");

        // FK Restrict, like every other user reference here: a user row cannot
        // vanish while it still explains why an album item exists.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(ai => ai.AddedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Subalbum membership. The key is COMPOSITE — (AlbumId, SectionId) to
        // the subalbum's (AlbumId, Id) — so the database itself refuses a
        // membership naming another album's subalbum. NO ACTION: deleting a
        // subalbum first returns its photographs to the album with no
        // subalbum (AlbumSectionService.DeleteAsync), and never removes them.
        builder.HasIndex(ai => new { ai.AlbumId, ai.SectionId })
            .HasDatabaseName("ix_album_items_album_section");
        builder.HasOne<AlbumSection>()
            .WithMany()
            .HasForeignKey(ai => new { ai.AlbumId, ai.SectionId })
            .HasPrincipalKey(s => new { s.AlbumId, s.Id })
            .HasConstraintName("fk_album_items_album_sections")
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<Album>()
            .WithMany()
            .HasForeignKey(ai => ai.AlbumId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<FileItem>()
            .WithMany()
            .HasForeignKey(ai => ai.FileItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
