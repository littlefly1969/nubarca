using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NubArca.Api.Albums;
using NubArca.Api.Data;
using NubArca.Api.Domain;
using NubArca.Api.Files;
using NubArca.Api.Tests.Endpoints;
using NubArca.Api.Tests.Metadata;
using Xunit;

namespace NubArca.Api.Tests.Albums;

// Subalbums: album-local groups (AlbumSection on the album membership). They are
// curated by the album's owner and Editors, narrow the album's own wall, never
// touch the file (no tag), and deleting one keeps every photograph in the album.
public sealed class AlbumSectionTests : IDisposable
{
    private readonly SqliteWebApplicationFactory _factory;

    public AlbumSectionTests()
    {
        _factory = new SqliteWebApplicationFactory();
        _factory.EnsureDatabaseCreated();
    }

    public void Dispose() => _factory.Dispose();

    private async Task<Guid> UploadAsync(Guid ownerId, string name)
    {
        using var scope = _factory.Services.CreateScope();
        var files = scope.ServiceProvider.GetRequiredService<IFileItemService>();
        var f = await files.CreateAsync(ownerId, null, name, "image/jpeg", new MemoryStream(ImageFixtures.JpegWithExif()));
        return f.Id;
    }

    private async Task<Guid> CreateAlbumWithAsync(Guid ownerId, params Guid[] fileItemIds)
    {
        using var scope = _factory.Services.CreateScope();
        var albums = scope.ServiceProvider.GetRequiredService<IAlbumService>();
        var album = await albums.CreateAsync(ownerId, $"Album {Guid.NewGuid():N}", null);
        await albums.AddItemsAsync(album.Id, ownerId, fileItemIds, default);
        return album.Id;
    }

    private async Task AddMemberAsync(Guid albumId, Guid ownerId, Guid memberId, string role)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AlbumMemberships.Add(new AlbumMembership
        {
            Id = Guid.NewGuid(), AlbumId = albumId, MemberUserId = memberId, Role = role,
            State = AlbumMembershipStates.Accepted, InvitedByUserId = ownerId,
            InvitedAt = DateTime.UtcNow, AcceptedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private static async Task<AlbumSectionDto> CreateSectionAsync(HttpClient client, Guid albumId, string name)
    {
        var resp = await client.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AlbumSectionDto>())!;
    }

    private static async Task<HashSet<Guid>> WallAsync(HttpClient client, Guid albumId, string section)
    {
        var page = await client.GetFromJsonAsync<MediaListResponse>($"/api/albums/{albumId}/media?section={section}");
        return page!.Items.Select(i => i.Id).ToHashSet();
    }

    [Fact]
    public async Task Owner_Creates_Assigns_And_Filters_The_Album_Wall()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var a = await UploadAsync(owner, "a.jpg");
        var b = await UploadAsync(owner, "b.jpg");
        var c = await UploadAsync(owner, "c.jpg");
        var albumId = await CreateAlbumWithAsync(owner, a, b, c);

        var natale = await CreateSectionAsync(client, albumId, "Natale");
        var assign = await client.PostAsJsonAsync($"/api/albums/{albumId}/sections/assign",
            new { sectionId = natale.Id, fileItemIds = new[] { a, b } });
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        var moved = await assign.Content.ReadFromJsonAsync<AssignAlbumSectionResult>();
        Assert.Equal(2, moved!.Moved);

        Assert.Equal(new HashSet<Guid> { a, b }, await WallAsync(client, albumId, natale.Id.ToString()));
        Assert.Equal(new HashSet<Guid> { c }, await WallAsync(client, albumId, "none"));
        Assert.Equal(3, (await client.GetFromJsonAsync<MediaListResponse>($"/api/albums/{albumId}/media"))!.Items.Count);

        var list = await client.GetFromJsonAsync<AlbumSectionListDto>($"/api/albums/{albumId}/sections");
        Assert.True(list!.CanEdit);
        var only = Assert.Single(list.Sections);
        Assert.Equal("Natale", only.Name);
        Assert.Equal(2, only.ItemCount);
        Assert.Equal(1, list.UnsectionedCount);

        // Moving one photograph out of every subalbum.
        await client.PostAsJsonAsync($"/api/albums/{albumId}/sections/assign",
            new { sectionId = (Guid?)null, fileItemIds = new[] { b } });
        Assert.Equal(new HashSet<Guid> { b, c }, await WallAsync(client, albumId, "none"));
    }

    [Fact]
    public async Task A_Subalbum_Is_Not_A_Tag_And_Belongs_To_One_Album()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var a = await UploadAsync(owner, "a.jpg");
        var first = await CreateAlbumWithAsync(owner, a);
        var second = await CreateAlbumWithAsync(owner, a);
        var natale = await CreateSectionAsync(client, first, "Natale");
        await client.PostAsJsonAsync($"/api/albums/{first}/sections/assign",
            new { sectionId = natale.Id, fileItemIds = new[] { a } });

        // The same photograph in the other album is in no subalbum there…
        Assert.Equal(new HashSet<Guid> { a }, await WallAsync(client, second, "none"));
        // …a subalbum of one album cannot be targeted from another…
        var foreign = await client.PostAsJsonAsync($"/api/albums/{second}/sections/assign",
            new { sectionId = natale.Id, fileItemIds = new[] { a } });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        // …and a library search for its name finds nothing: no tag was written.
        var search = await client.GetFromJsonAsync<MediaListResponse>("/api/media?q=Natale");
        Assert.Empty(search!.Items);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.FileItemUserMetadata.AnyAsync(m => m.FileItemId == a && m.TagsJson != null));
    }

    [Fact]
    public async Task Names_Are_Unique_Per_Album_And_Validated()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var albumId = await CreateAlbumWithAsync(owner);
        await CreateSectionAsync(client, albumId, "Natale");

        var dup = await client.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name = "  natale " });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        var empty = await client.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name = "  " });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        var tooLong = await client.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name = new string('x', 81) });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        var other = await CreateSectionAsync(client, albumId, "Capodanno");
        var rename = await client.PatchAsJsonAsync($"/api/albums/{albumId}/sections/{other.Id}", new { name = "NATALE" });
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);
        var ok = await client.PatchAsJsonAsync($"/api/albums/{albumId}/sections/{other.Id}", new { name = "Capodanno 2027" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("Capodanno 2027", (await ok.Content.ReadFromJsonAsync<AlbumSectionDto>())!.Name);
    }

    [Fact]
    public async Task The_Database_Refuses_A_Membership_In_Another_Albums_Subalbum()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var a = await UploadAsync(owner, "a.jpg");
        var first = await CreateAlbumWithAsync(owner, a);
        var second = await CreateAlbumWithAsync(owner);
        var foreign = await CreateSectionAsync(client, second, "Altrove");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON");
        await Assert.ThrowsAnyAsync<Exception>(() => db.AlbumItems
            .Where(ai => ai.AlbumId == first && ai.FileItemId == a)
            .ExecuteUpdateAsync(u => u.SetProperty(ai => ai.SectionId, foreign.Id)));
    }

    [Fact]
    public async Task Visual_Search_And_Similar_Stay_Inside_The_Open_Subalbum()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var a = await UploadAsync(owner, "a.jpg");
        var b = await UploadAsync(owner, "b.jpg");
        var albumId = await CreateAlbumWithAsync(owner, a, b);
        var natale = await CreateSectionAsync(client, albumId, "Natale");
        (await client.PostAsJsonAsync($"/api/albums/{albumId}/sections/assign",
            new { sectionId = natale.Id, fileItemIds = new[] { a } })).EnsureSuccessStatusCode();

        // The images path (used by visual search and "similar") narrows like the wall.
        var inside = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(
            $"/api/images?albumId={albumId}&section={natale.Id}");
        var ids = inside.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray();
        Assert.Equal(new[] { a }, ids);
        var none = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(
            $"/api/images?albumId={albumId}&section=none");
        Assert.Equal(new[] { b },
            none.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray());

        // A subalbum means nothing without its album.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/images?section={natale.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/media/semantic?q=neve&section={natale.Id}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_A_Subalbum_Keeps_Its_Photographs_In_The_Album()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var a = await UploadAsync(owner, "a.jpg");
        var albumId = await CreateAlbumWithAsync(owner, a);
        var natale = await CreateSectionAsync(client, albumId, "Natale");
        await client.PostAsJsonAsync($"/api/albums/{albumId}/sections/assign",
            new { sectionId = natale.Id, fileItemIds = new[] { a } });

        var del = await client.DeleteAsync($"/api/albums/{albumId}/sections/{natale.Id}");
        Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
        Assert.Equal(new HashSet<Guid> { a }, await WallAsync(client, albumId, "none"));

        // And an album with subalbums can still be deleted.
        await CreateSectionAsync(client, albumId, "Capodanno");
        var albumDelete = await client.DeleteAsync($"/api/albums/{albumId}");
        Assert.Equal(HttpStatusCode.NoContent, albumDelete.StatusCode);
    }

    [Fact]
    public async Task Members_See_Subalbums_Only_Editors_Curate_Strangers_Get_404()
    {
        var (owner, ownerClient) = await _factory.CreateAuthenticatedClientAsync("owner-sec@example.com");
        var a = await UploadAsync(owner, "a.jpg");
        var albumId = await CreateAlbumWithAsync(owner, a);
        var natale = await CreateSectionAsync(ownerClient, albumId, "Natale");
        await ownerClient.PostAsJsonAsync($"/api/albums/{albumId}/sections/assign",
            new { sectionId = natale.Id, fileItemIds = new[] { a } });

        var (viewerId, viewer) = await _factory.CreateAuthenticatedClientAsync("viewer-sec@example.com");
        var (editorId, editor) = await _factory.CreateAuthenticatedClientAsync("editor-sec@example.com");
        var (_, stranger) = await _factory.CreateAuthenticatedClientAsync("stranger-sec@example.com");
        await AddMemberAsync(albumId, owner, viewerId, AlbumRoles.Viewer);
        await AddMemberAsync(albumId, owner, editorId, AlbumRoles.Editor);

        var seen = await viewer.GetFromJsonAsync<AlbumSectionListDto>($"/api/albums/{albumId}/sections");
        Assert.False(seen!.CanEdit);
        Assert.Equal(1, Assert.Single(seen.Sections).ItemCount);
        var denied = await viewer.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name = "Mio" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // The shared wall narrows by subalbum too.
        var shared = await viewer.GetFromJsonAsync<System.Text.Json.JsonElement>(
            $"/api/shared-albums/{albumId}/items?section={natale.Id}");
        Assert.Equal(1, shared.GetProperty("items").GetArrayLength());
        var none = await viewer.GetFromJsonAsync<System.Text.Json.JsonElement>(
            $"/api/shared-albums/{albumId}/items?section=none");
        Assert.Equal(0, none.GetProperty("items").GetArrayLength());

        Assert.Equal(HttpStatusCode.Created,
            (await editor.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name = "Dell'editor" })).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/albums/{albumId}/sections")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.PostAsJsonAsync($"/api/albums/{albumId}/sections", new { name = "X" })).StatusCode);
    }

    [Fact]
    public async Task A_Malformed_Section_Filter_Is_A_400()
    {
        var (owner, client) = await _factory.CreateAuthenticatedClientAsync();
        var albumId = await CreateAlbumWithAsync(owner);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/albums/{albumId}/media?section=xyz")).StatusCode);
    }
}
