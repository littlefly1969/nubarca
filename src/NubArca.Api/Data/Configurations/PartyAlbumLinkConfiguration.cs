using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NubArca.Api.Domain;

namespace NubArca.Api.Data.Configurations;

public class PartyAlbumLinkConfiguration : IEntityTypeConfiguration<PartyAlbumLink>
{
    public void Configure(EntityTypeBuilder<PartyAlbumLink> builder)
    {
        builder.ToTable("party_album_links");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        // SHA-256 hex → 64 chars. Never the raw token.
        builder.Property(p => p.TokenHash).IsRequired().HasMaxLength(64);
        builder.Property(p => p.UploadTokenHash).HasMaxLength(64);
        builder.Property(p => p.PrintTokenHash).HasMaxLength(64);
        builder.Property(p => p.Enabled).HasDefaultValue(false);
        builder.Property(p => p.UploadEnabled).HasDefaultValue(false);
        builder.Property(p => p.RequireUploadApproval).HasDefaultValue(false);
        builder.Property(p => p.GameEnabled).HasDefaultValue(false);

        // THE THREE CONTRIBUTIONS, and the one default that is not false.
        //
        // `SlideshowMessagesEnabled` is TRUE in the database as well as in the
        // C# initialiser, and the second half is what matters: a migration's
        // ADD COLUMN takes its value from the store default, not from a
        // property initialiser EF never sees. Without this line every party
        // that already exists would come back from the upgrade having silently
        // stopped taking greetings — which is exactly what the switch means,
        // applied to hosts who never touched it.
        builder.Property(p => p.SlideshowMessagesEnabled).HasDefaultValue(true);
        // The book is opt-in, including for every party that predates it: a
        // keepsake nobody asked for is clutter on the guest surface.
        builder.Property(p => p.GuestbookEnabled).HasDefaultValue(false);
        builder.Property(p => p.RequireGuestbookApproval).HasDefaultValue(false);
        // The guest book's live controls: both off and a fresh version for every
        // party that predates them, which is exactly "the regia has decided
        // nothing yet".
        builder.Property(p => p.GuestbookViewingEnabled).HasDefaultValue(false);
        builder.Property(p => p.GuestbookTvActive).HasDefaultValue(false);
        builder.Property(p => p.GuestbookControlVersion).HasDefaultValue(0);
        // 0 is unlimited, and it is the migration default: no existing party
        // acquires a message limit it never had.
        builder.Property(p => p.MaxMessagesPerParticipant).HasDefaultValue(0);
        // Same rule for the book's own budget: 0 is unlimited, and it is the
        // column's default, so no existing party acquires a limit on dedications
        // it never had.
        builder.Property(p => p.MaxGuestbookEntriesPerParticipant).HasDefaultValue(0);
        builder.Property(p => p.MaxPreSubmissionsPerGuest).HasDefaultValue(0);
        builder.Property(p => p.SlideshowSource).IsRequired().HasMaxLength(16)
            .HasDefaultValue(PartySlideshowSources.Mixed);
        builder.Property(p => p.MinChallengeIntervalSeconds).HasDefaultValue(PartyChallengeDefaults.MinIntervalSeconds);
        builder.Property(p => p.MaxChallengeIntervalSeconds).HasDefaultValue(PartyChallengeDefaults.MaxIntervalSeconds);
        builder.Property(p => p.VotesPerGuest).HasDefaultValue(PartyChallengeDefaults.VotesPerGuest);
        builder.Property(p => p.CreatedAt).HasColumnType("timestamp with time zone");
        builder.Property(p => p.UpdatedAt).HasColumnType("timestamp with time zone");
        builder.Property(p => p.LastDisplaySeenAt).HasColumnType("timestamp with time zone");
        builder.Property(p => p.RevokedAt).HasColumnType("timestamp with time zone");
        builder.Property(p => p.ExpiresAt).HasColumnType("timestamp with time zone");

        // Public token lookup (validation) is by hash.
        builder.HasIndex(p => p.TokenHash)
            .IsUnique()
            .HasDatabaseName("ux_party_album_links_token_hash");
        // Upload token lookup. Unique; NULLs are distinct (Postgres + SQLite) so
        // view-only links (no upload token) don't collide.
        builder.HasIndex(p => p.UploadTokenHash)
            .IsUnique()
            .HasDatabaseName("ux_party_album_links_upload_token_hash");
        // Print token lookup, same shape: unique, NULLs distinct, so a link with
        // no printing configured never collides with another.
        builder.HasIndex(p => p.PrintTokenHash)
            .IsUnique()
            .HasDatabaseName("ux_party_album_links_print_token_hash");

        // Fast owner-scoped + album-scoped status lookups.
        builder.HasIndex(p => new { p.OwnerUserId, p.AlbumId })
            .HasDatabaseName("ix_party_album_links_owner_album");
        builder.HasIndex(p => p.AlbumId)
            .HasDatabaseName("ix_party_album_links_album");

        // The party this capability belongs to. Restrict, like every other
        // Party foreign key: a party is never deleted out from under its own
        // links, and what an album delete takes with it is stated out loud in
        // AlbumService rather than left to a cascade nobody reads.
        builder.HasIndex(p => p.PartyId)
            .HasDatabaseName("ix_party_album_links_party");

        builder.HasOne<Domain.Party>()
            .WithMany()
            .HasForeignKey(p => p.PartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Album>()
            .WithMany()
            .HasForeignKey(p => p.AlbumId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(p => p.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
