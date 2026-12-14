using Microsoft.AspNetCore.Mvc;
using NubArca.Api.Access;
using NubArca.Api.Audit;
using NubArca.Api.Domain;
using NubArca.Api.Http;
using NubArca.Api.Party;

namespace NubArca.Api.Endpoints;

// MEDIA SENT FROM THE INVITATION, BEFORE THE PARTY.
//
// Two public doors, one rule: the party's own link (the QR's view token, whose
// guest is a browser) and a personal invitation (whose guest is the
// invitation). Both answer only while the party is announced and not yet
// happening, only when the host set a budget, and only when the host's role
// permits guest contributions; otherwise the same generic 404 as an unknown
// token. Nothing sent here is visible anywhere until the host approves it.
//
// The host's side is one small settings route: the per-guest budget and what
// the slideshow plays.
public static class PartyPreSubmissionEndpoints
{
    private const string PartyUploadRateLimitPolicy = "party-upload";
    private const string PartyPublicRateLimitPolicy = "party-public";

    public static IEndpointRouteBuilder MapPartyPreSubmissionEndpoints(this IEndpointRouteBuilder app)
    {
        // --- the party's own link ----------------------------------------------
        app.MapGet("/api/party/{token}/presubmissions", async (
            string token,
            HttpContext httpContext,
            [FromServices] IPartyLinkService party,
            [FromServices] IPartyParticipantService participants,
            [FromServices] IPartyPreSubmissionService presubmissions,
            CancellationToken cancellationToken) =>
        {
            SetNoStore(httpContext);
            var access = await party.ResolvePublicAsync(token, cancellationToken);
            if (access is null) return Results.NotFound();
            var participant = await PartyGuestSession.ResolveAsync(
                httpContext, participants, access.PartyAlbumLinkId, cancellationToken);
            var target = await presubmissions.ResolveForLinkAsync(access, participant, cancellationToken);
            return Results.Ok(target is null
                ? Closed
                : await presubmissions.StatusAsync(target, cancellationToken));
        }).WithName("GetPartyPreSubmissions").RequireRateLimiting(PartyPublicRateLimitPolicy);

        app.MapPost("/api/party/{token}/presubmissions", async (
            string token,
            HttpContext httpContext,
            [FromServices] IPartyLinkService party,
            [FromServices] IPartyParticipantService participants,
            [FromServices] IPartyPreSubmissionService presubmissions,
            [FromServices] IAuditLogger audit,
            CancellationToken cancellationToken) =>
        {
            SetNoStore(httpContext);
            var access = await party.ResolvePublicAsync(token, cancellationToken);
            if (access is null) return Results.NotFound();
            // Checked before a participant is minted: a closed door creates nothing.
            if (await presubmissions.ResolveForLinkAsync(access, null, cancellationToken) is null)
            {
                return Results.NotFound();
            }
            var files = await ReadFilesAsync(httpContext, cancellationToken);
            if (files is null) return Results.BadRequest(new { error = "no_files" });

            var participant = await PartyGuestSession.ResolveOrCreateAsync(
                httpContext, participants, access.PartyAlbumLinkId, cancellationToken);
            var target = await presubmissions.ResolveForLinkAsync(access, participant, cancellationToken);
            if (target is null || participant is null) return Results.NotFound();

            var result = await presubmissions.SubmitAsync(target, files, async ct =>
            {
                var now = await party.ResolvePublicAsync(token, ct);
                return now is null ? null : await presubmissions.ResolveForLinkAsync(now, participant, ct);
            }, cancellationToken);
            await AuditAsync(audit, httpContext, access.MainAlbumId, result, cancellationToken);
            return Results.Ok(result);
        }).WithName("SubmitPartyPreSubmissions").RequireRateLimiting(PartyUploadRateLimitPolicy).DisableAntiforgery();

        // --- a personal invitation ---------------------------------------------
        app.MapGet("/api/party-invitations/{token}/presubmissions", async (
            string token,
            HttpContext httpContext,
            [FromServices] IPartyRsvpService rsvp,
            [FromServices] IPartyPreSubmissionService presubmissions,
            CancellationToken cancellationToken) =>
        {
            SetNoStore(httpContext);
            var access = await rsvp.ResolveAsync(token, cancellationToken);
            if (access is null) return Results.NotFound();
            var target = await presubmissions.ResolveForInvitationAsync(access, cancellationToken);
            return Results.Ok(target is null
                ? Closed
                : await presubmissions.StatusAsync(target, cancellationToken));
        }).WithName("GetPartyInvitationPreSubmissions").RequireRateLimiting(PartyPublicRateLimitPolicy);

        app.MapPost("/api/party-invitations/{token}/presubmissions", async (
            string token,
            HttpContext httpContext,
            [FromServices] IPartyRsvpService rsvp,
            [FromServices] IPartyPreSubmissionService presubmissions,
            [FromServices] IAuditLogger audit,
            CancellationToken cancellationToken) =>
        {
            SetNoStore(httpContext);
            var access = await rsvp.ResolveAsync(token, cancellationToken);
            if (access is null) return Results.NotFound();
            var target = await presubmissions.ResolveForInvitationAsync(access, cancellationToken);
            if (target is null) return Results.NotFound();
            var files = await ReadFilesAsync(httpContext, cancellationToken);
            if (files is null) return Results.BadRequest(new { error = "no_files" });

            var result = await presubmissions.SubmitAsync(target, files, async ct =>
            {
                var now = await rsvp.ResolveAsync(token, ct);
                return now is null ? null : await presubmissions.ResolveForInvitationAsync(now, ct);
            }, cancellationToken);
            await AuditAsync(audit, httpContext, target.AlbumId, result, cancellationToken);
            return Results.Ok(result);
        }).WithName("SubmitPartyInvitationPreSubmissions").RequireRateLimiting(PartyUploadRateLimitPolicy).DisableAntiforgery();

        // --- the host ----------------------------------------------------------
        app.MapGet("/api/albums/{albumId:guid}/party-presubmission-settings", async (
            Guid albumId,
            HttpContext httpContext,
            [FromServices] IPartyPreSubmissionService presubmissions,
            CancellationToken cancellationToken) =>
        {
            var owner = httpContext.GetCurrentUserId()!.Value;
            var settings = await presubmissions.GetSettingsAsync(owner, albumId, cancellationToken);
            return settings is null ? Results.NotFound() : Results.Ok(settings);
        }).WithName("GetPartyPreSubmissionSettings").RequirePermission(Permissions.PartyAccess);

        app.MapMethods("/api/albums/{albumId:guid}/party-presubmission-settings", ["PATCH"], async (
            Guid albumId,
            HttpContext httpContext,
            [FromServices] IPartyPreSubmissionService presubmissions,
            [FromServices] IAuditLogger audit,
            [FromBody] PartyPreSubmissionSettingsRequest? body,
            CancellationToken cancellationToken) =>
        {
            var owner = httpContext.GetCurrentUserId()!.Value;
            return await SetSettingsAsync(presubmissions, audit, owner, AuditActor.User(owner), albumId, body,
                httpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);
        }).WithName("SetPartyPreSubmissionSettings").RequirePermission(Permissions.PartyAccess);

        return app;
    }

    /// <summary>
    /// Changes the budget and/or the slideshow source of the owner's party
    /// album, for the host and for the Party Crew alike: the caller has
    /// already decided which of the two fields this actor may change.
    /// </summary>
    internal static async Task<IResult> SetSettingsAsync(
        IPartyPreSubmissionService presubmissions, IAuditLogger audit,
        Guid ownerUserId, AuditActor actor, Guid albumId, PartyPreSubmissionSettingsRequest? body,
        string? ip, CancellationToken cancellationToken)
    {
        if (body is null) return Results.BadRequest(new { error = "Missing request body." });
        if (body.MaxPerGuest is int max && !PartyPreSubmissionLimits.IsValidMax(max))
            return Results.BadRequest(new { error = "maxPerGuest out of range." });
        if (body.SlideshowSource is not null && !PartySlideshowSources.IsKnown(body.SlideshowSource))
            return Results.BadRequest(new { error = "slideshowSource must be mixed, presubmitted or live." });

        var settings = await presubmissions.UpdateSettingsAsync(
            ownerUserId, albumId, body.MaxPerGuest, body.SlideshowSource, cancellationToken);
        if (settings is null) return Results.NotFound();
        await audit.LogAsync(actor, AuditActions.PartyPreSubmissionSettings, AuditEntityTypes.PartyAlbum, albumId,
            ip, new { settings.MaxPerGuest, settings.SlideshowSource }, cancellationToken);
        return Results.Ok(settings);
    }

    private static readonly PartyPreSubmissionStatusDto Closed = new(false, 0, 0, 0);

    private static async Task<IReadOnlyList<IFormFile>?> ReadFilesAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        if (!httpContext.Request.HasFormContentType) return null;
        var form = await httpContext.Request.ReadFormAsync(cancellationToken);
        return form.Files.Count > 0 ? form.Files.ToList() : null;
    }

    // Aggregate-only, like every party upload: no token, file name or guest.
    private static Task AuditAsync(
        IAuditLogger audit, HttpContext httpContext, Guid albumId, PartyPreSubmissionResultDto result,
        CancellationToken cancellationToken) =>
        audit.LogAsync(
            actor: null,
            action: AuditActions.PartyPreSubmission,
            entityType: AuditEntityTypes.PartyAlbum,
            entityId: albumId,
            ipAddress: httpContext.Connection.RemoteIpAddress?.ToString(),
            metadata: new { result.Accepted, result.Rejected, result.QuotaRejected },
            cancellationToken: cancellationToken);

    private static void SetNoStore(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Pragma = "no-cache";
    }
}
