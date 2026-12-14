using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NubArca.Api.Domain;
using NubArca.Api.Party;
using NubArca.Api.Tests.Endpoints;
using NubArca.Api.Tests.Metadata;
using NubArca.Api.Tv;
using static NubArca.Api.Tests.Party.PartyCrewTestKit;
using static NubArca.Api.Tests.Party.PartyInvitationTestKit;

namespace NubArca.Api.Tests.Party;

// Media sent from the invitation BEFORE the party: a per-guest budget set by
// the host, always waiting for approval, kept in the party album's "sent
// before" subalbum, and played by the slideshow the way the regia chose.
public sealed class PartyPreSubmissionTests : IDisposable
{
    private readonly SqliteWebApplicationFactory _factory = NewFactory();

    public void Dispose() => _factory.Dispose();

    private sealed record Setup(HttpClient Owner, Guid PartyId, Guid AlbumId, string ViewToken);

    private async Task<Setup> AnnouncedPartyAsync(int maxPerGuest)
    {
        var (_, owner) = await _factory.CreatePermissionClientAsync(
            $"host-{Guid.NewGuid():N}@example.com",
            [.. EveryPartyPermission, NubArca.Api.Access.Permissions.TvManage]);
        var partyId = await CreatePartyAsync(owner);
        var (albumId, viewToken, _) = await OpenPublicQrAsync(owner, partyId);
        (await owner.PatchAsJsonAsync($"/api/albums/{albumId}/tv-settings", new { showOnTv = true })).EnsureSuccessStatusCode();
        if (maxPerGuest > 0)
        {
            (await owner.PatchAsJsonAsync($"/api/albums/{albumId}/party-presubmission-settings",
                new { maxPerGuest })).EnsureSuccessStatusCode();
        }
        return new Setup(owner, partyId, albumId, viewToken);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string url, int count)
    {
        var multipart = new MultipartFormDataContent();
        for (var i = 0; i < count; i++)
        {
            var part = new ByteArrayContent(ImageFixtures.JpegWithExif());
            part.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            multipart.Add(part, "file", $"ricordo-{i}.jpg");
        }
        return client.PostAsync(url, multipart);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement[]> UploadsAsync(HttpClient owner, Guid albumId) =>
        (await owner.GetFromJsonAsync<JsonElement>($"/api/albums/{albumId}/party-uploads"))
            .GetProperty("items").EnumerateArray().ToArray();

    [Fact]
    public async Task Without_A_Budget_The_Invitation_Offers_Nothing()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 0);
        var guest = _factory.CreateClient();
        var status = await guest.GetFromJsonAsync<JsonElement>($"/api/party/{setup.ViewToken}/presubmissions");
        Assert.False(status.GetProperty("open").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(guest, $"/api/party/{setup.ViewToken}/presubmissions", 1)).StatusCode);
    }

    [Fact]
    public async Task The_Party_Link_Takes_Up_To_The_Budget_All_Pending_In_The_Sent_Before_Subalbum()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 2);
        var guest = _factory.CreateClient();

        var status = await guest.GetFromJsonAsync<JsonElement>($"/api/party/{setup.ViewToken}/presubmissions");
        Assert.True(status.GetProperty("open").GetBoolean());
        Assert.Equal(2, status.GetProperty("remaining").GetInt32());

        var result = await JsonAsync(await SendAsync(guest, $"/api/party/{setup.ViewToken}/presubmissions", 3));
        Assert.Equal(2, result.GetProperty("accepted").GetInt32());
        Assert.Equal(1, result.GetProperty("quotaRejected").GetInt32());
        Assert.Equal(0, result.GetProperty("remaining").GetInt32());

        // The same browser has nothing left; another browser has its own budget.
        var again = await guest.GetFromJsonAsync<JsonElement>($"/api/party/{setup.ViewToken}/presubmissions");
        Assert.Equal(0, again.GetProperty("remaining").GetInt32());
        var other = await _factory.CreateClient()
            .GetFromJsonAsync<JsonElement>($"/api/party/{setup.ViewToken}/presubmissions");
        Assert.Equal(2, other.GetProperty("remaining").GetInt32());

        var uploads = await UploadsAsync(setup.Owner, setup.AlbumId);
        Assert.Equal(2, uploads.Length);
        Assert.All(uploads, u =>
        {
            Assert.Equal("pending", u.GetProperty("status").GetString());
            Assert.True(u.GetProperty("isPreSubmission").GetBoolean());
        });

        var sections = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/albums/{setup.AlbumId}/sections");
        var section = Assert.Single(sections.GetProperty("sections").EnumerateArray().ToArray());
        Assert.True(section.GetProperty("isSystem").GetBoolean());
        Assert.Equal(PartyPreSubmissionLimits.DefaultSectionName, section.GetProperty("name").GetString());
        Assert.Equal(2, section.GetProperty("itemCount").GetInt32());

        var settings = await setup.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/albums/{setup.AlbumId}/party-presubmission-settings");
        Assert.Equal(2, settings.GetProperty("pendingCount").GetInt32());
        Assert.Equal(0, settings.GetProperty("approvedCount").GetInt32());
    }

    [Fact]
    public async Task A_Personal_Invitation_Has_Its_Own_Budget_And_Shows_Its_Label_To_The_Host()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 1);
        var group = await AddGroupAsync(setup.Owner, setup.PartyId, "Famiglia Rossi", "rossi@example.com", 0, "Mario");
        var token = CurrentToken(_factory, group.GetProperty("id").GetGuid());
        var guest = _factory.CreateClient();

        var status = await guest.GetFromJsonAsync<JsonElement>($"/api/party-invitations/{token}/presubmissions");
        Assert.True(status.GetProperty("open").GetBoolean());
        var result = await JsonAsync(await SendAsync(guest, $"/api/party-invitations/{token}/presubmissions", 2));
        Assert.Equal(1, result.GetProperty("accepted").GetInt32());
        Assert.Equal(1, result.GetProperty("quotaRejected").GetInt32());

        // The budget follows the invitation, not the browser.
        var elsewhere = await _factory.CreateClient()
            .GetFromJsonAsync<JsonElement>($"/api/party-invitations/{token}/presubmissions");
        Assert.Equal(0, elsewhere.GetProperty("remaining").GetInt32());

        var upload = Assert.Single(await UploadsAsync(setup.Owner, setup.AlbumId));
        Assert.Equal("Famiglia Rossi", upload.GetProperty("invitationLabel").GetString());
    }

    [Fact]
    public async Task Once_The_Party_Is_Live_The_Invitation_Takes_No_More()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 3);
        await PartyTestHost.StartAsync(setup.Owner, setup.PartyId);
        var guest = _factory.CreateClient();
        var status = await guest.GetFromJsonAsync<JsonElement>($"/api/party/{setup.ViewToken}/presubmissions");
        Assert.False(status.GetProperty("open").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendAsync(guest, $"/api/party/{setup.ViewToken}/presubmissions", 1)).StatusCode);
    }

    [Fact]
    public async Task Settings_Are_Validated()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 0);
        Assert.Equal(HttpStatusCode.BadRequest, (await setup.Owner.PatchAsJsonAsync(
            $"/api/albums/{setup.AlbumId}/party-presubmission-settings", new { maxPerGuest = 51 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await setup.Owner.PatchAsJsonAsync(
            $"/api/albums/{setup.AlbumId}/party-presubmission-settings", new { slideshowSource = "random" })).StatusCode);
        var (_, stranger) = await NewHostAsync(_factory);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PatchAsJsonAsync(
            $"/api/albums/{setup.AlbumId}/party-presubmission-settings", new { maxPerGuest = 2 })).StatusCode);
    }

    [Fact]
    public async Task The_Slideshow_Plays_The_Pool_The_Regia_Chose_Only_Once_Approved()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 4);
        var guest = _factory.CreateClient();
        await JsonAsync(await SendAsync(guest, $"/api/party/{setup.ViewToken}/presubmissions", 4));
        var pending = await UploadsAsync(setup.Owner, setup.AlbumId);
        var preIds = pending.Select(u => u.GetProperty("fileItemId").GetGuid()).ToHashSet();

        // One photograph of the party itself.
        var liveId = await UploadPhotoAsync(setup.Owner, "festa.png");
        (await setup.Owner.PostAsJsonAsync($"/api/albums/{setup.AlbumId}/items", new { fileItemId = liveId }))
            .EnsureSuccessStatusCode();
        await PartyTestHost.StartAsync(setup.Owner, setup.PartyId);
        var tv = await PairTvAsync(setup.Owner);

        // Nothing sent before is shown until the host approves it.
        Assert.Equal(new[] { liveId }, await TvItemIdsAsync(tv, setup.AlbumId));
        foreach (var id in preIds)
        {
            (await setup.Owner.PostAsync($"/api/albums/{setup.AlbumId}/party-uploads/{id}/approve", null))
                .EnsureSuccessStatusCode();
        }

        // Mixed (the default): 4 + 1 in proportion — the party's one in the middle.
        var mixed = await TvItemIdsAsync(tv, setup.AlbumId);
        Assert.Equal(5, mixed.Length);
        Assert.Equal(liveId, mixed[2]);

        await SetSourceAsync(setup, PartySlideshowSources.PreSubmitted);
        Assert.Equal(preIds, (await TvItemIdsAsync(tv, setup.AlbumId)).ToHashSet());

        await SetSourceAsync(setup, PartySlideshowSources.Live);
        Assert.Equal(new[] { liveId }, await TvItemIdsAsync(tv, setup.AlbumId));
    }

    [Fact]
    public async Task Sent_Before_Is_Provenance_Not_Subalbum_Membership()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 2);
        var guest = _factory.CreateClient();
        await JsonAsync(await SendAsync(guest, $"/api/party/{setup.ViewToken}/presubmissions", 2));
        var preIds = (await UploadsAsync(setup.Owner, setup.AlbumId))
            .Select(u => u.GetProperty("fileItemId").GetGuid()).ToArray();
        foreach (var id in preIds)
        {
            (await setup.Owner.PostAsync($"/api/albums/{setup.AlbumId}/party-uploads/{id}/approve", null))
                .EnsureSuccessStatusCode();
        }
        var liveId = await UploadPhotoAsync(setup.Owner, "festa.png");
        (await setup.Owner.PostAsJsonAsync($"/api/albums/{setup.AlbumId}/items", new { fileItemId = liveId }))
            .EnsureSuccessStatusCode();

        var sections = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/albums/{setup.AlbumId}/sections");
        var system = sections.GetProperty("sections").EnumerateArray().Single().GetProperty("id").GetGuid();

        // An ordinary photograph cannot be moved INTO "sent before"...
        var into = await setup.Owner.PostAsJsonAsync($"/api/albums/{setup.AlbumId}/sections/assign",
            new { sectionId = system, fileItemIds = new[] { liveId } });
        Assert.Equal(HttpStatusCode.Conflict, into.StatusCode);
        // ...but the host may file what was sent elsewhere, and even delete the subalbum.
        (await setup.Owner.PostAsJsonAsync($"/api/albums/{setup.AlbumId}/sections/assign",
            new { sectionId = (Guid?)null, fileItemIds = new[] { preIds[0] } })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent,
            (await setup.Owner.DeleteAsync($"/api/albums/{setup.AlbumId}/sections/{system}")).StatusCode);

        // The slideshow still knows what was sent before: it reads provenance.
        await PartyTestHost.StartAsync(setup.Owner, setup.PartyId);
        var tv = await PairTvAsync(setup.Owner);
        await SetSourceAsync(setup, PartySlideshowSources.PreSubmitted);
        Assert.Equal(preIds.ToHashSet(), (await TvItemIdsAsync(tv, setup.AlbumId)).ToHashSet());
        await SetSourceAsync(setup, PartySlideshowSources.Live);
        Assert.Equal(new[] { liveId }, await TvItemIdsAsync(tv, setup.AlbumId));
        var settings = await setup.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/albums/{setup.AlbumId}/party-presubmission-settings");
        Assert.Equal(2, settings.GetProperty("approvedCount").GetInt32());

        // Taken out of the album and approved again, it returns to a (re-made)
        // "sent before" subalbum.
        (await setup.Owner.DeleteAsync($"/api/albums/{setup.AlbumId}/items/{preIds[1]}")).EnsureSuccessStatusCode();
        (await setup.Owner.PostAsync($"/api/albums/{setup.AlbumId}/party-uploads/{preIds[1]}/approve", null))
            .EnsureSuccessStatusCode();
        var after = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/albums/{setup.AlbumId}/sections");
        var remade = Assert.Single(after.GetProperty("sections").EnumerateArray().ToArray());
        Assert.True(remade.GetProperty("isSystem").GetBoolean());
        Assert.Equal(1, remade.GetProperty("itemCount").GetInt32());
    }

    [Fact]
    public async Task A_Duplicated_Party_Keeps_The_Settings_And_The_Hosts_Subalbums_Not_What_Was_Sent()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 3);
        await SetSourceAsync(setup, PartySlideshowSources.Live);
        await JsonAsync(await SendAsync(_factory.CreateClient(), $"/api/party/{setup.ViewToken}/presubmissions", 1));
        (await setup.Owner.PostAsJsonAsync($"/api/albums/{setup.AlbumId}/sections", new { name = "Torta" }))
            .EnsureSuccessStatusCode();

        var dup = await setup.Owner.PostAsJsonAsync($"/api/parties/{setup.PartyId}/duplicate", new { title = "Bis" });
        Assert.Equal(HttpStatusCode.Created, dup.StatusCode);
        var copy = await dup.Content.ReadFromJsonAsync<JsonElement>();
        var copyAlbum = copy.GetProperty("mediaSources").EnumerateArray().Single().GetProperty("albumId").GetGuid();

        var sections = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/albums/{copyAlbum}/sections");
        var names = sections.GetProperty("sections").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToArray();
        Assert.Equal(new[] { "Torta" }, names);

        var settings = await setup.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/albums/{copyAlbum}/party-presubmission-settings");
        Assert.Equal(3, settings.GetProperty("maxPerGuest").GetInt32());
        Assert.Equal(PartySlideshowSources.Live, settings.GetProperty("slideshowSource").GetString());
        Assert.Equal(0, settings.GetProperty("pendingCount").GetInt32());
    }

    [Fact]
    public async Task The_Delegated_Regia_Chooses_What_The_Slideshow_Plays_But_Not_The_Budget()
    {
        var setup = await AnnouncedPartyAsync(maxPerGuest: 2);
        var (_, directorInvite) = await AddCollaboratorAsync(
            setup.Owner, setup.PartyId, "Regista", "regista@example.com", PartyCrewRoles.Director);
        var director = await PairAsync(_factory, directorInvite);
        var url = $"/api/party-crew/parties/{setup.PartyId}/presubmission-settings";

        var read = await director.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(2, read.GetProperty("maxPerGuest").GetInt32());

        // What plays on the screen in the room: the director's (screens.manage).
        var changed = await JsonAsync(await director.PatchAsJsonAsync(url, new { slideshowSource = "live" }));
        Assert.Equal("live", changed.GetProperty("slideshowSource").GetString());
        var hostView = await setup.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/albums/{setup.AlbumId}/party-presubmission-settings");
        Assert.Equal("live", hostView.GetProperty("slideshowSource").GetString());

        // How many photographs a guest may send is a contributions setting: not theirs.
        AssertRefused(await director.PatchAsJsonAsync(url, new { maxPerGuest = 10 }));
        AssertRefused(await director.PatchAsJsonAsync(url, new { maxPerGuest = 10, slideshowSource = "mixed" }));
        Assert.Equal(400, (int)(await director.PatchAsJsonAsync(url, new { slideshowSource = "random" })).StatusCode);
    }

    [Fact]
    public void Proportional_Interleave_Spreads_The_Smaller_Pool_Evenly()
    {
        var before = Enumerable.Range(0, 50).Select(i => $"b{i}").ToList();
        var during = new List<string> { "d0" };
        var order = PartySlideshowOrder.Interleave(before, during);
        Assert.Equal(51, order.Count);
        Assert.Equal(25, order.ToList().IndexOf("d0"));

        var two = PartySlideshowOrder.Interleave(new[] { "a0", "a1", "a2", "a3" }, new[] { "x0", "x1" });
        Assert.Equal(new[] { "a0", "x0", "a1", "a2", "x1", "a3" }, two);

        Assert.Equal(new[] { "x" }, PartySlideshowOrder.Interleave(Array.Empty<string>(), new[] { "x" }));
        Assert.Equal(new[] { "a" }, PartySlideshowOrder.Arrange(new[] { "a", "x" }, s => s == "a", PartySlideshowSources.PreSubmitted));
        Assert.Equal(new[] { "x" }, PartySlideshowOrder.Arrange(new[] { "a", "x" }, s => s == "a", PartySlideshowSources.Live));
    }

    private static async Task SetSourceAsync(Setup setup, string source) =>
        (await setup.Owner.PatchAsJsonAsync($"/api/albums/{setup.AlbumId}/party-presubmission-settings",
            new { slideshowSource = source })).EnsureSuccessStatusCode();

    private async Task<Guid[]> TvItemIdsAsync(string setCookie, Guid albumId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/tv/albums/{albumId}/items");
        var value = setCookie.Split(';', 2)[0];
        request.Headers.Add("Cookie", $"{TvPairingService.CookieName}={value[(value.IndexOf('=') + 1)..]}");
        var response = await _factory.CreateClient().SendAsync(request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray();
    }

    private async Task<string> PairTvAsync(HttpClient owner)
    {
        var tvClient = _factory.CreateClient();
        var start = await tvClient.PostAsync("/api/tv/pairing/start", null);
        start.EnsureSuccessStatusCode();
        var started = (await start.Content.ReadFromJsonAsync<TvPairingStartedDto>())!;
        (await owner.PostAsJsonAsync(
            $"/api/tv/pairing/{started.PublicCode}/approve",
            new
            {
                pairingSecret = started.PairingSecret,
                personalCode = "URDLSUDLR",
                personalCodeConfirmation = "URDLSUDLR",
            })).EnsureSuccessStatusCode();
        var pollRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/tv/pairing/{started.PublicCode}/status");
        pollRequest.Headers.Add(TvPairingService.PairingSecretHeader, started.PairingSecret);
        var poll = await tvClient.SendAsync(pollRequest);
        poll.EnsureSuccessStatusCode();
        return poll.Headers.GetValues("Set-Cookie").Single();
    }
}
