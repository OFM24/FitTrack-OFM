using System.Security.Claims;
using FitTrack.Api.Security;
using FitTrack.Application;
using FitTrack.Domain.Exercises;

namespace FitTrack.Api.Endpoints;

public static class ApiEndpoints
{
    public static void MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").RequireAuthorization(AccessSessions.Scheme);
        // Un formulario de otro sitio no puede enviar cabeceras propias: evita CSRF con la cookie de sesión.
        api.AddEndpointFilter(
            async (context, next) =>
                HttpMethods.IsGet(context.HttpContext.Request.Method) || context.HttpContext.Request.Headers.ContainsKey("X-Requested-With")
                    ? await next(context)
                    : Results.Problem("Falta la cabecera X-Requested-With.", statusCode: StatusCodes.Status400BadRequest)
        );

        api.MapGet("/sesion", async (HttpContext http, ClaimsPrincipal me, AthleteProfiles profiles, CancellationToken ct) =>
            new { Name = http.Request.Cookies[AccessSessions.NameCookie], (await profiles.GetAsync(me.Id(), ct)).PreferredUnit }
        );
        api.MapDelete("/sesion", async (HttpContext http, AccessSessions sessions) =>
        {
            await sessions.CloseAsync(http);
            return Results.NoContent();
        });
        api.MapGet("/perfil", (ClaimsPrincipal me, AthleteProfiles use, CancellationToken ct) => use.GetAsync(me.Id(), ct));
        api.MapPut("/perfil", async (ProfileData data, ClaimsPrincipal me, AthleteProfiles use, CancellationToken ct) =>
        {
            await use.UpdateAsync(me.Id(), data, ct);
            return Results.NoContent();
        });
        api.MapGet("/resumen", (string? zona, ClaimsPrincipal me, Progress use, CancellationToken ct) =>
            use.OverviewAsync(
                me.Id(),
                zona is not null && TimeZoneInfo.TryFindSystemTimeZoneById(zona, out var zone) ? zone : TimeZoneInfo.Utc,
                ct
            )
        );
        api.MapGet("/basicos", (ClaimsPrincipal me, Progress use, CancellationToken ct) => use.LiftsAsync(me.Id(), ct));
        api.MapGet("/records", (ClaimsPrincipal me, Progress use, CancellationToken ct) => use.RecordsAsync(me.Id(), ct));

        MapExercises(api.MapGroup("/ejercicios"));
        MapTemplates(api.MapGroup("/rutinas"));
        MapWorkouts(api.MapGroup("/sesiones"));
        MapRuns(api.MapGroup("/carreras"));
        api.MapStrava();
    }

    private static void MapExercises(RouteGroupBuilder g)
    {
        g.MapGet("/", (bool? archivados, ClaimsPrincipal me, ExerciseCatalog use, CancellationToken ct) =>
            use.ListAsync(me.Id(), archivados == true, ct)
        );
        g.MapPost("/", async (ExerciseDetails data, ClaimsPrincipal me, ExerciseCatalog use, CancellationToken ct) =>
            Results.Created((string?)null, await use.CreateAsync(me.Id(), data, ct))
        );
        g.MapPut("/{id:guid}", (Guid id, ExerciseDetails data, ClaimsPrincipal me, ExerciseCatalog use, CancellationToken ct) =>
            use.EditAsync(me.Id(), id, data, ct)
        );
        g.MapPost("/{id:guid}/archivar", async (Guid id, ClaimsPrincipal me, ExerciseCatalog use, CancellationToken ct) =>
        {
            await use.ArchiveAsync(me.Id(), id, ct);
            return Results.NoContent();
        });
        g.MapPost("/{id:guid}/recuperar", async (Guid id, ClaimsPrincipal me, ExerciseCatalog use, CancellationToken ct) =>
        {
            await use.RestoreAsync(me.Id(), id, ct);
            return Results.NoContent();
        });
        g.MapGet("/{id:guid}/evolucion", (Guid id, ClaimsPrincipal me, Progress use, CancellationToken ct) =>
            use.OfExerciseAsync(me.Id(), id, ct)
        );
    }

    private static void MapTemplates(RouteGroupBuilder g)
    {
        g.MapGet("/", (ClaimsPrincipal me, WorkoutTemplates use, CancellationToken ct) => use.ListAsync(me.Id(), ct));
        g.MapPost("/", async (TemplateData data, ClaimsPrincipal me, WorkoutTemplates use, CancellationToken ct) =>
            Results.Created((string?)null, await use.CreateAsync(me.Id(), data, ct))
        );
        g.MapPut("/{id:guid}", (Guid id, TemplateData data, ClaimsPrincipal me, WorkoutTemplates use, CancellationToken ct) =>
            use.UpdateAsync(me.Id(), id, data, ct)
        );
        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal me, WorkoutTemplates use, CancellationToken ct) =>
        {
            await use.DeleteAsync(me.Id(), id, ct);
            return Results.NoContent();
        });
    }

    private static void MapWorkouts(RouteGroupBuilder g)
    {
        g.MapGet("/", (int? desde, int? cuantas, ClaimsPrincipal me, WorkoutViews use, CancellationToken ct) =>
            use.HistoryAsync(me.Id(), desde ?? 0, cuantas ?? 20, ct)
        );
        g.MapPost("/", async (StartData data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            Results.Created((string?)null, await use.StartAsync(me.Id(), data, ct))
        );
        g.MapGet("/activa", async (ClaimsPrincipal me, WorkoutViews use, CancellationToken ct) =>
            await use.ActiveAsync(me.Id(), ct) is { } active ? Results.Ok(active) : Results.NoContent()
        );
        g.MapGet("/{id:guid}", (Guid id, ClaimsPrincipal me, WorkoutViews use, CancellationToken ct) => use.GetAsync(me.Id(), id, ct));
        g.MapPut("/{id:guid}", (Guid id, DescribeRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.DescribeAsync(me.Id(), id, data.Name, data.Notes, ct)
        );
        g.MapPost("/{id:guid}/terminar", (Guid id, CompleteRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.CompleteAsync(me.Id(), id, data.FinishedAt, ct)
        );
        g.MapPost("/{id:guid}/cancelar", (Guid id, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.CancelAsync(me.Id(), id, ct)
        );
        g.MapPost("/{id:guid}/reabrir", (Guid id, ReopenRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.ReopenAsync(me.Id(), id, data.Reason, ct)
        );
        g.MapPost("/{id:guid}/superseries", (Guid id, GroupRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.GroupAsync(me.Id(), id, data.Entries, ct)
        );
        g.MapPost(
            "/{id:guid}/ejercicios",
            (Guid id, AddExerciseRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
                use.AddExerciseAsync(me.Id(), id, data.ExerciseId, ct)
        );

        var entry = g.MapGroup("/{id:guid}/ejercicios/{entry:guid}");
        entry.MapDelete("/", (Guid id, Guid entry, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.RemoveExerciseAsync(me.Id(), id, entry, ct)
        );
        entry.MapPut("/posicion", (Guid id, Guid entry, MoveRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.MoveExerciseAsync(me.Id(), id, entry, data.Position, ct)
        );
        entry.MapPut("/notas", (Guid id, Guid entry, NotesRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.AnnotateExerciseAsync(me.Id(), id, entry, data.Notes, ct)
        );
        entry.MapDelete("/superserie", (Guid id, Guid entry, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.UngroupAsync(me.Id(), id, entry, ct)
        );
        entry.MapPost("/series", (Guid id, Guid entry, SetRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
            use.AddSetAsync(me.Id(), id, entry, data, ct)
        );
        entry.MapPut(
            "/series/{set:guid}",
            (Guid id, Guid entry, Guid set, SetRequest data, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
                use.ChangeSetAsync(me.Id(), id, entry, set, data, ct)
        );
        entry.MapDelete(
            "/series/{set:guid}",
            (Guid id, Guid entry, Guid set, ClaimsPrincipal me, WorkoutTracking use, CancellationToken ct) =>
                use.RemoveSetAsync(me.Id(), id, entry, set, ct)
        );
    }

    private static void MapRuns(RouteGroupBuilder g)
    {
        g.MapGet("/", (int? desde, int? cuantas, ClaimsPrincipal me, RunningLog use, CancellationToken ct) =>
            use.HistoryAsync(me.Id(), desde ?? 0, cuantas ?? 20, ct)
        );
        g.MapPost("/", async (RunData data, ClaimsPrincipal me, RunningLog use, CancellationToken ct) =>
            Results.Created((string?)null, await use.LogAsync(me.Id(), data, ct))
        );
        g.MapGet("/{id:guid}", (Guid id, ClaimsPrincipal me, RunningLog use, CancellationToken ct) => use.GetAsync(me.Id(), id, ct));
        g.MapPut("/{id:guid}", (Guid id, RunData data, ClaimsPrincipal me, RunningLog use, CancellationToken ct) =>
            use.EditAsync(me.Id(), id, data, ct)
        );
        g.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal me, RunningLog use, CancellationToken ct) =>
        {
            await use.DeleteAsync(me.Id(), id, ct);
            return Results.NoContent();
        });
    }

    private sealed record DescribeRequest(string Name, string? Notes = null);

    private sealed record CompleteRequest(DateTime? FinishedAt = null);

    private sealed record ReopenRequest(string Reason);

    private sealed record GroupRequest(IReadOnlyList<Guid> Entries);

    private sealed record AddExerciseRequest(Guid ExerciseId);

    private sealed record MoveRequest(int Position);

    private sealed record NotesRequest(string? Notes = null);
}
