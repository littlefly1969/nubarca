using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NubArca.Api.Domain;

namespace NubArca.Api.Data.Configurations;

public class AlbumSectionConfiguration : IEntityTypeConfiguration<AlbumSection>
{
    public void Configure(EntityTypeBuilder<AlbumSection> builder)
    {
        builder.ToTable("album_sections");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(AlbumSectionLimits.MaxNameLength);
        builder.Property(s => s.NameKey).IsRequired().HasMaxLength(AlbumSectionLimits.MaxNameLength);
        builder.Property(s => s.SystemKey).HasMaxLength(64);
        builder.Property(s => s.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(s => s.UpdatedAt).HasColumnType("timestamp with time zone");

        // One name per album, compared case-insensitively BY THE DATABASE
        // (NameKey is the case-folded name), so a race cannot create two.
        builder.HasIndex(s => new { s.AlbumId, s.NameKey })
            .IsUnique()
            .HasDatabaseName("ux_album_sections_album_name");

        // At most one subalbum per product purpose per album.
        builder.HasIndex(s => new { s.AlbumId, s.SystemKey })
            .IsUnique()
            .HasFilter("\"SystemKey\" IS NOT NULL")
            .HasDatabaseName("ux_album_sections_album_system_key");

        // (AlbumId, Id) is what album_items' composite key points at, so a
        // membership can only name a subalbum of its OWN album.
        builder.HasAlternateKey(s => new { s.AlbumId, s.Id })
            .HasName("ak_album_sections_album_id");

        // Cascade, unlike other album children, ON PURPOSE: a subalbum is only
        // a name, and an application that predates subalbums (a rollback to
        // the previous release) deletes an album's items and then the album,
        // knowing nothing of this table. The current album delete still
        // removes them explicitly.
        builder.HasOne<Album>()
            .WithMany()
            .HasForeignKey(s => s.AlbumId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
