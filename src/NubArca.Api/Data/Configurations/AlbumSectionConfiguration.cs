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
        builder.Property(s => s.SystemKey).HasMaxLength(64);
        builder.Property(s => s.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(s => s.UpdatedAt).HasColumnType("timestamp with time zone");

        // One name per album; the service also compares case-insensitively.
        builder.HasIndex(s => new { s.AlbumId, s.Name })
            .IsUnique()
            .HasDatabaseName("ux_album_sections_album_name");

        // At most one subalbum per product purpose per album.
        builder.HasIndex(s => new { s.AlbumId, s.SystemKey })
            .IsUnique()
            .HasFilter("\"SystemKey\" IS NOT NULL")
            .HasDatabaseName("ux_album_sections_album_system_key");

        // Restrict, like every other album child: the album delete removes its
        // subalbums explicitly, in the order its foreign keys demand.
        builder.HasOne<Album>()
            .WithMany()
            .HasForeignKey(s => s.AlbumId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
