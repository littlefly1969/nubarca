using Microsoft.AspNetCore.Mvc;
using NubArca.Api.Albums;
using NubArca.Api.Audit;
using NubArca.Api.Http;

namespace NubArca.Api.Endpoints;

// Subalbums: album-local groups of photographs. One set of routes for the owner
// and the album's members alike — who may read and who may curate is the
// album's own rule, asked by IAlbumSectionService. A missing or foreign album
// is a 404; a member who may see but not curate gets a 403.
public static class AlbumSectionEndpoints
{
    public static IEndpointRouteBuilder MapAlbumSectionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/albums/{albumId:guid}/sections", async (
            Guid albumId,
            HttpContext httpContext,
            [FromServices] IAlbumSectionService sections,
            CancellationToken cancellationToken) =>
        {
            var actor = httpContext.GetCurrentUserId()!.Value;
            return Map(await sections.ListAsync(albumId, actor, cancellationToken), Results.Ok);
        }).WithName("ListAlbumSections").RequireAuthorization();

        app.MapPost("/api/albums/{albumId:guid}/sections", async (
            Guid albumId,
            HttpContext httpContext,
            [FromServices] IAlbumSectionService sections,
            [FromServices] IAuditLogger audit,
            [FromBody] CreateAlbumSectionRequest? body,
            CancellationToken cancellationToken) =>
        {
            var actor = httpContext.GetCurrentUserId()!.Value;
            var result = await sections.CreateAsync(albumId, actor, body?.Name, cancellationToken);
            if (result.Outcome == AlbumSectionOutcome.Ok)
            {
                await audit.LogAsync(actor, AuditActions.AlbumSectionCreate, AuditEntityTypes.Album, albumId,
                    httpContext.Connection.RemoteIpAddress?.ToString(), new { sectionId = result.Value!.Id }, cancellationToken);
            }
            return Map(result, v => Results.Created($"/api/albums/{albumId}/sections/{v.Id}", v));
        }).WithName("CreateAlbumSection").RequireAuthorization();

        app.MapMethods("/api/albums/{albumId:guid}/sections/{sectionId:guid}", ["PATCH"], async (
            Guid albumId,
            Guid sectionId,
            HttpContext httpContext,
            [FromServices] IAlbumSectionService sections,
            [FromServices] IAuditLogger audit,
            [FromBody] RenameAlbumSectionRequest? body,
            CancellationToken cancellationToken) =>
        {
            var actor = httpContext.GetCurrentUserId()!.Value;
            var result = await sections.RenameAsync(albumId, sectionId, actor, body?.Name, cancellationToken);
            if (result.Outcome == AlbumSectionOutcome.Ok)
            {
                await audit.LogAsync(actor, AuditActions.AlbumSectionUpdate, AuditEntityTypes.Album, albumId,
                    httpContext.Connection.RemoteIpAddress?.ToString(), new { sectionId }, cancellationToken);
            }
            return Map(result, Results.Ok);
        }).WithName("RenameAlbumSection").RequireAuthorization();

        app.MapDelete("/api/albums/{albumId:guid}/sections/{sectionId:guid}", async (
            Guid albumId,
            Guid sectionId,
            HttpContext httpContext,
            [FromServices] IAlbumSectionService sections,
            [FromServices] IAuditLogger audit,
            CancellationToken cancellationToken) =>
        {
            var actor = httpContext.GetCurrentUserId()!.Value;
            var result = await sections.DeleteAsync(albumId, sectionId, actor, cancellationToken);
            if (result.Outcome == AlbumSectionOutcome.Ok)
            {
                await audit.LogAsync(actor, AuditActions.AlbumSectionDelete, AuditEntityTypes.Album, albumId,
                    httpContext.Connection.RemoteIpAddress?.ToString(), new { sectionId }, cancellationToken);
            }
            return Map(result, _ => Results.NoContent());
        }).WithName("DeleteAlbumSection").RequireAuthorization();

        app.MapPost("/api/albums/{albumId:guid}/sections/assign", async (
            Guid albumId,
            HttpContext httpContext,
            [FromServices] IAlbumSectionService sections,
            [FromServices] IAuditLogger audit,
            [FromBody] AssignAlbumSectionRequest? body,
            CancellationToken cancellationToken) =>
        {
            var actor = httpContext.GetCurrentUserId()!.Value;
            if (body?.FileItemIds is null) return Results.BadRequest(new { error = "invalid_items" });
            var result = await sections.AssignAsync(albumId, actor, body.SectionId, body.FileItemIds, cancellationToken);
            if (result.Outcome == AlbumSectionOutcome.Ok)
            {
                await audit.LogAsync(actor, AuditActions.AlbumSectionAssign, AuditEntityTypes.Album, albumId,
                    httpContext.Connection.RemoteIpAddress?.ToString(),
                    new { sectionId = body.SectionId, result.Value!.Requested, result.Value.Moved }, cancellationToken);
            }
            return Map(result, Results.Ok);
        }).WithName("AssignAlbumSection").RequireAuthorization();

        return app;
    }

    private static IResult Map<T>(AlbumSectionResult<T> result, Func<T, IResult> ok) => result.Outcome switch
    {
        AlbumSectionOutcome.Ok => ok(result.Value!),
        AlbumSectionOutcome.Forbidden => Results.Json(new { error = "forbidden" }, statusCode: StatusCodes.Status403Forbidden),
        AlbumSectionOutcome.Invalid => Results.BadRequest(new { error = result.Error ?? "invalid" }),
        AlbumSectionOutcome.DuplicateName => Results.Conflict(new { error = "duplicate_name" }),
        AlbumSectionOutcome.TooMany => Results.Conflict(new { error = "too_many_sections" }),
        AlbumSectionOutcome.SystemSection => Results.Conflict(new { error = "system_section" }),
        _ => Results.NotFound(),
    };
}
