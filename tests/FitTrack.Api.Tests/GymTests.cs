using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static System.Net.HttpStatusCode;
using static FitTrack.Api.Tests.HttpExtensions;

namespace FitTrack.Api.Tests;

[Collection(ApiCollection.Name)]
public class GymTests(ApiFactory api)
{
    private const string Bench = "Press de banca con barra",
        Row = "Remo con barra";

    private static object Own(string name, string load = "Dumbbell") =>
        new
        {
            name,
            primaryMuscle = "Shoulders",
            secondaryMuscles = new[] { "Triceps" },
            equipment = "Dumbbell",
            pattern = "VerticalPush",
            loadType = load,
        };

    private static string Entry(JsonNode session, int index = 0) => session["entries"]![index]!.Text("id");

    /// <summary>Una sesión pasada y terminada, con una serie de banca.</summary>
    private static async Task<JsonNode> BenchDayAsync(HttpClient http, int daysAgo, decimal kg, int reps = 5)
    {
        var start = DateTime.UtcNow.AddDays(-daysAgo);
        var session = await http.SendAsync("/sesiones", new { startedAt = start });
        session = await http.SendAsync($"/sesiones/{session.Text("id")}/ejercicios", new { exerciseId = await http.ExerciseAsync(Bench) });
        await http.SendAsync(
            $"/sesiones/{session.Text("id")}/ejercicios/{Entry(session)}/series",
            new
            {
                type = "Working",
                weight = Kg(kg),
                reps,
            }
        );
        return await http.SendAsync($"/sesiones/{session.Text("id")}/terminar", new { finishedAt = start.AddHours(1) });
    }

    [Fact]
    public async Task El_catalogo_trae_los_50_ejercicios_y_los_scripts_se_pueden_repetir()
    {
        var http = await api.AthleteAsync();
        var catalog = (await http.ReadAsync("/ejercicios")).AsArray();
        Assert.Equal(50, catalog.Count(e => e!["global"]!.GetValue<bool>()));
        var assembly = typeof(Artifact.FitTrack.MySql.ServiceExtensions).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.EndsWith(".sql")).Order())
        {
            using var script = new StreamReader(assembly.GetManifestResourceStream(name)!);
            await using var connection = new MySqlConnector.MySqlConnection(api.Connection);
            await connection.OpenAsync();
            await using var command = new MySqlConnector.MySqlCommand(await script.ReadToEndAsync(), connection);
            await command.ExecuteNonQueryAsync();
        }
        Assert.Equal(50, await api.QueryAsync<long>("SELECT COUNT(*) FROM exercises WHERE owner_id IS NULL"));
        Assert.Equal(
            0,
            await api.QueryAsync<long>("SELECT COUNT(*) FROM exercises WHERE JSON_CONTAINS(secondary_muscles, JSON_QUOTE(primary_muscle))")
        );
    }

    [Fact]
    public async Task Un_ejercicio_que_esta_en_una_rutina_no_pasa_de_repeticiones_a_tiempo()
    {
        var ana = await api.AthleteAsync();
        var id = (await ana.SendAsync("/ejercicios", Own("Plancha con lastre"))).Text("id");
        var routine = await ana.SendAsync(
            "/rutinas",
            new
            {
                name = "Core",
                exercises = new[]
                {
                    new
                    {
                        exerciseId = id,
                        target = new
                        {
                            sets = 3,
                            repMin = 8,
                            repMax = 12,
                            restSeconds = 60,
                        },
                    },
                },
            }
        );
        Assert.Equal(BadRequest, await ana.PutAsJsonAsync($"/api/ejercicios/{id}", Own("Plancha con lastre", "Time")).StatusAsync());
        Assert.Equal(OK, await ana.PutAsJsonAsync($"/api/ejercicios/{id}", Own("Plancha con lastre", "Machine")).StatusAsync()); // Siguen siendo repeticiones.
        Assert.Equal(NoContent, await ana.DeleteAsync("/api/rutinas/" + routine.Text("id")).StatusAsync());
        Assert.Equal(OK, await ana.PutAsJsonAsync($"/api/ejercicios/{id}", Own("Plancha con lastre", "Time")).StatusAsync());
    }

    [Fact]
    public async Task Los_ejercicios_propios_son_privados_y_se_archivan_sin_perder_historial()
    {
        var (ana, luis) = (await api.AthleteAsync(), await api.AthleteAsync());
        var mine = await ana.SendAsync("/ejercicios", Own("Press Arnold"));
        var id = mine.Text("id");
        Assert.Equal(Conflict, await ana.PostAsJsonAsync("/api/ejercicios", Own("press arnold")).StatusAsync());
        await luis.SendAsync("/ejercicios", Own("Press Arnold")); // Cada uno con los suyos.
        Assert.DoesNotContain((await luis.ReadAsync("/ejercicios")).AsArray(), e => e!.Text("id") == id);
        Assert.Equal(NotFound, await luis.PutAsJsonAsync($"/api/ejercicios/{id}", Own("Mío")).StatusAsync());
        Assert.Equal(NotFound, await luis.PostAsJsonAsync($"/api/ejercicios/{id}/archivar", new { }).StatusAsync());
        var global = await ana.ExerciseAsync(Bench);
        Assert.Equal(Forbidden, await ana.PutAsJsonAsync($"/api/ejercicios/{global}", Own("Mío")).StatusAsync());
        Assert.Equal(Forbidden, await ana.PostAsJsonAsync($"/api/ejercicios/{global}/archivar", new { }).StatusAsync());

        var session = await ana.SendAsync("/sesiones");
        var path = $"/sesiones/{session.Text("id")}";
        Assert.Equal(NotFound, await luis.PostAsJsonAsync($"/api{path}/ejercicios", new { exerciseId = global }).StatusAsync());
        session = await ana.SendAsync(path + "/ejercicios", new { exerciseId = id });
        await ana.SendAsync(
            $"{path}/ejercicios/{Entry(session)}/series",
            new
            {
                type = "Working",
                weight = Kg(20),
                reps = 10,
            }
        );
        await ana.SendAsync(path + "/terminar");
        Assert.Equal(BadRequest, await ana.PutAsJsonAsync($"/api/ejercicios/{id}", Own("Press Arnold", "Time")).StatusAsync());
        await ana.SendAsync($"/ejercicios/{id}/archivar");
        Assert.DoesNotContain((await ana.ReadAsync("/ejercicios")).AsArray(), e => e!.Text("id") == id);
        Assert.Equal("Press Arnold", (await ana.ReadAsync(path))["entries"]![0]!.Text("name"));
        await ana.SendAsync($"/ejercicios/{id}/recuperar");
        Assert.Contains((await ana.ReadAsync("/ejercicios")).AsArray(), e => e!.Text("id") == id);
    }

    [Fact]
    public async Task De_la_rutina_al_record()
    {
        var http = await api.AthleteAsync();
        var (bench, row) = (await http.ExerciseAsync(Bench), await http.ExerciseAsync(Row));
        object Target(int sets) =>
            new
            {
                sets,
                restSeconds = 120,
                repMin = 8,
                repMax = 10,
            };
        object Items(int sets) =>
            new[]
            {
                new
                {
                    exerciseId = bench,
                    target = Target(sets),
                    superset = 1,
                },
                new
                {
                    exerciseId = row,
                    target = Target(sets),
                    superset = 1,
                },
            };
        var template = await http.SendAsync("/rutinas", new { name = "Torso", exercises = Items(3) });
        template = await http.PutAsJsonAsync($"/api/rutinas/{template.Text("id")}", new { name = "Torso A", exercises = Items(4) })
            .JsonAsync();
        Assert.Equal((2, 4m), (template["exercises"]!.AsArray().Count, template["exercises"]![0]!["target"]!.Number("sets")));

        await BenchDayAsync(http, 7, 80, 10);
        var session = await http.SendAsync("/sesiones", new { templateId = template.Text("id") });
        var path = $"/sesiones/{session.Text("id")}";
        Assert.Equal(
            ("Torso A", "IncreaseWeight", 82.5m),
            (
                session.Text("name"),
                session["entries"]![0]!["suggestion"]!.Text("advice"),
                session["entries"]![0]!["suggestion"]!["weight"]!.Number("value")
            )
        );
        Assert.Equal(session["entries"]![0]!.Number("superset"), session["entries"]![1]!.Number("superset"));
        Assert.Equal(Conflict, await http.PostAsJsonAsync("/api/sesiones", new { }).StatusAsync()); // Una sola en curso.

        var sets = $"{path}/ejercicios/{Entry(session)}/series";
        await http.SendAsync(
            sets,
            new
            {
                type = "Warmup",
                weight = Kg(100),
                reps = 5,
            }
        ); // El calentamiento no cuenta, por mucho que pese.
        await http.SendAsync(
            sets,
            new
            {
                type = "Working",
                weight = Kg(82.5m),
                reps = 9,
                effort = new { value = 8.5, scale = "Rpe" },
                notes = "Bien",
            }
        );
        session = await http.SendAsync(
            sets,
            new
            {
                type = "DropSet",
                weight = new { value = 100, unit = "Lb" },
                reps = 10,
                effort = new { value = 0, scale = "Rir" },
            }
        );
        Assert.Equal(1196.1m, session.Number("volume")); // 82,5 × 9 + 45,359 × 10
        var set = session["entries"]![0]!["sets"]![2]!.Text("id");
        session = await http.PutAsJsonAsync(
                $"/api{sets}/{set}",
                new
                {
                    type = "Working",
                    weight = Kg(80),
                    reps = 8,
                }
            )
            .JsonAsync();
        Assert.Equal(1382.5m, session.Number("volume"));
        Assert.Equal(BadRequest, await http.PostAsJsonAsync($"/api{sets}", new { weight = Kg(80), reps = 8 }).StatusAsync()); // Falta el tipo.
        Assert.Equal(
            BadRequest,
            await http.PostAsJsonAsync(
                    $"/api{sets}",
                    new
                    {
                        type = "Working",
                        weight = Kg(-1),
                        reps = 8,
                    }
                )
                .StatusAsync()
        );

        session = await http.SendAsync(path + "/terminar");
        var records = session["records"]!.AsArray();
        Assert.Equal(
            (82.5m, 80m),
            records.Where(r => r!.Text("kind") == "MaxWeight").Select(r => (r!.Number("value"), r!.Number("previous"))).Single()
        );
        Assert.DoesNotContain(records, r => r!.Text("kind") == "BestSetVolume"); // 742,5 no supera los 800 de la semana pasada.
        Assert.Equal(
            BadRequest,
            await http.PostAsJsonAsync(
                    $"/api{sets}",
                    new
                    {
                        type = "Working",
                        weight = Kg(80),
                        reps = 8,
                    }
                )
                .StatusAsync()
        );

        var progress = await http.ReadAsync($"/ejercicios/{bench}/evolucion");
        Assert.Equal([80m, 82.5m], progress["points"]!.AsArray().Select(p => p!.Number("maxWeight")));
        var overview = await http.ReadAsync("/resumen?zona=Europe/Madrid");
        Assert.Equal(
            (8, 2182.5m, "Chest"),
            (
                overview["weeks"]!.AsArray().Count,
                overview["weeks"]!.AsArray().Sum(w => w!.Number("volume")),
                overview["muscles"]![0]!.Text("muscle")
            )
        );

        await http.DeleteAsync($"/api/rutinas/{template.Text("id")}").JsonAsync(); // Borrar la rutina conserva lo entrenado.
        Assert.Equal("Torso A", (await http.ReadAsync(path)).Text("name"));
        Assert.Equal(2, (await http.ReadAsync("/sesiones")).AsArray().Count);
    }

    [Fact]
    public async Task Las_consultas_de_la_sesion_en_curso_no_crecen_con_los_ejercicios()
    {
        var http = await api.AthleteAsync();
        string[] exercises =
        [
            .. (await http.ReadAsync("/ejercicios"))
                .AsArray()
                .Where(e => e!.Text("loadType") == "Barbell")
                .Take(6)
                .Select(e => e!.Text("id")),
        ];
        Assert.Equal(6, exercises.Length);
        for (var day = 3; day > 0; day--)
            await DayAsync(day, [.. exercises.Select(id => (id, new[] { 50m + day }))], http);

        async Task<(int Change, int Read)> MeasureAsync(int count)
        {
            var session = await http.SendAsync("/sesiones");
            var path = $"/sesiones/{session.Text("id")}";
            foreach (var id in exercises[..count])
                session = await http.SendAsync(path + "/ejercicios", new { exerciseId = id });
            Assert.All(session["entries"]!.AsArray(), e => Assert.Equal(51, e!["last"]![0]!["weight"]!.Number("value")));
            var change = await api.Queries.DuringAsync(() =>
                http.SendAsync(
                    $"{path}/ejercicios/{Entry(session)}/series",
                    new
                    {
                        type = "Working",
                        weight = Kg(60),
                        reps = 5,
                    }
                )
            );
            var read = await api.Queries.DuringAsync(() => http.ReadAsync("/sesiones/activa"));
            await http.SendAsync(path + "/cancelar");
            return (change, read);
        }

        var one = await MeasureAsync(1);
        Assert.True(one is { Change: > 0, Read: > 0 });
        Assert.Equal(one, await MeasureAsync(6));
    }

    [Fact]
    public async Task La_ultima_vez_de_un_ejercicio_es_la_mas_reciente_con_series()
    {
        var (http, other) = (await api.AthleteAsync(), await api.AthleteAsync());
        var (bench, row) = (await http.ExerciseAsync(Bench), await http.ExerciseAsync(Row));
        await DayAsync(1, [(bench, [999m])], other);
        await DayAsync(2, [(bench, []), (row, [70m])], http); // Añadido, pero sin hacer.
        await DayAsync(4, [(bench, [60m]), (row, [40m]), (bench, [80m, 82.5m]), (bench, [])], http); // Dos veces en la misma sesión.
        await DayAsync(6, [(bench, [50m])], http);

        var session = await http.SendAsync("/sesiones");
        foreach (var id in new[] { bench, row, bench, await http.ExerciseAsync("Plancha frontal") })
            session = await http.SendAsync($"/sesiones/{session.Text("id")}/ejercicios", new { exerciseId = id });
        var last = session["entries"]!.AsArray().Select(e => e!["last"]?.AsArray().Select(s => s!["weight"]!.Number("value")));
        Assert.Equal(
            [
                [80m, 82.5m],
                [70m],
                [80m, 82.5m],
                null,
            ],
            last
        );
        Assert.Equal([true, true, true, false], session["entries"]!.AsArray().Select(e => e!["suggestion"] is not null));
    }

    /// <summary>Una sesión pasada y terminada: por cada ejercicio, el peso de sus series.</summary>
    private static async Task DayAsync(int daysAgo, (string Exercise, decimal[] Kilos)[] entries, HttpClient http)
    {
        var start = DateTime.UtcNow.AddDays(-daysAgo);
        var session = await http.SendAsync("/sesiones", new { startedAt = start });
        var path = $"/sesiones/{session.Text("id")}";
        foreach (var (exercise, kilos) in entries)
        {
            session = await http.SendAsync(path + "/ejercicios", new { exerciseId = exercise });
            var entry = Entry(session, session["entries"]!.AsArray().Count - 1);
            foreach (var kg in kilos)
                await http.SendAsync(
                    $"{path}/ejercicios/{entry}/series",
                    new
                    {
                        type = "Working",
                        weight = Kg(kg),
                        reps = 5,
                    }
                );
        }
        await http.SendAsync(path + "/terminar", new { finishedAt = start.AddHours(1) });
    }

    [Fact]
    public async Task Reabrir_y_corregir_recalcula_los_records()
    {
        var http = await api.AthleteAsync();
        await BenchDayAsync(http, 10, 80);
        var wrong = await BenchDayAsync(http, 5, 800); // Un cero de más.
        async Task<decimal[]> Weights() =>
            [
                .. (await http.ReadAsync("/records"))["history"]!
                    .AsArray()
                    .Where(r => r!.Text("kind") == "MaxWeight")
                    .Select(r => r!.Number("value")),
            ];
        Assert.Equal([800m, 80m], await Weights());

        var path = $"/sesiones/{wrong.Text("id")}";
        Assert.Equal(BadRequest, await http.PostAsJsonAsync($"/api{path}/reabrir", new { reason = "" }).StatusAsync());
        wrong = await http.SendAsync(path + "/reabrir", new { reason = "Un cero de más" });
        Assert.Equal([80m], await Weights());
        var entry = wrong["entries"]![0]!;
        await http.PutAsJsonAsync(
                $"/api{path}/ejercicios/{entry.Text("id")}/series/{entry["sets"]![0]!.Text("id")}",
                new
                {
                    type = "Working",
                    weight = Kg(82),
                    reps = 5,
                }
            )
            .JsonAsync();
        await http.SendAsync(path + "/terminar", new { finishedAt = DateTime.UtcNow.AddDays(-5).AddHours(1) });
        Assert.Equal([82m, 80m], await Weights());
        var ids = await api.QueryAsync<string>(
            $"SELECT GROUP_CONCAT(id ORDER BY id) FROM personal_records WHERE source_id = '{wrong.Text("id")}'"
        );

        // Algo posterior que no mejora nada no toca los récords anteriores.
        await BenchDayAsync(http, 1, 60);
        Assert.Equal(
            ids,
            await api.QueryAsync<string>(
                $"SELECT GROUP_CONCAT(id ORDER BY id) FROM personal_records WHERE source_id = '{wrong.Text("id")}'"
            )
        );
        Assert.Equal(
            82m,
            (await http.ReadAsync("/records"))["current"]!.AsArray().Single(r => r!.Text("kind") == "MaxWeight")!.Number("value")
        );
    }

    [Fact]
    public async Task Los_basicos_dan_el_peso_maximo_de_cada_sesion()
    {
        var http = await api.AthleteAsync();
        Assert.Empty((await http.ReadAsync("/basicos"))["lifts"]!.AsArray());
        foreach (var (days, kg) in new[] { (30, 80m), (20, 90m), (10, 85m), (5, 95m) })
            await BenchDayAsync(http, days, kg);
        var bench = Assert.Single((await http.ReadAsync("/basicos"))["lifts"]!.AsArray())!;
        Assert.Equal(Bench, bench.Text("name"));
        Assert.Equal(
            [(80m, true), (90m, true), (85m, false), (95m, true)],
            bench["points"]!.AsArray().Select(p => (p!.Number("weight"), p!["isRecord"]!.GetValue<bool>()))
        );
        var ids = string.Join(',', Domain.Exercises.BasicLifts.All.Select(id => $"'{id}'"));
        const string Names =
            "'Sentadilla trasera con barra', 'Press de banca con barra', 'Peso muerto convencional', 'Press militar con barra', 'Remo con barra'";
        Assert.Equal(5, await api.QueryAsync<long>($"SELECT COUNT(*) FROM exercises WHERE id IN ({ids}) AND name IN ({Names})"));
    }

    [Fact]
    public async Task Superseries_orden_y_notas_desde_la_api()
    {
        var http = await api.AthleteAsync();
        var session = await http.SendAsync("/sesiones", new { name = "Libre" });
        var path = $"/sesiones/{session.Text("id")}";
        foreach (var name in new[] { Bench, Row, "Plancha frontal" })
            session = await http.SendAsync(path + "/ejercicios", new { exerciseId = await http.ExerciseAsync(name) });
        var ids = session["entries"]!.AsArray().Select(e => e!.Text("id")).ToArray();
        session = await http.SendAsync(path + "/superseries", new { entries = ids[..2] });
        Assert.Equal([1, 1, null], session["entries"]!.AsArray().Select(e => (int?)e!["superset"]));
        session = await http.PutAsJsonAsync($"/api{path}/ejercicios/{ids[2]}/posicion", new { position = 1 }).JsonAsync();
        Assert.Equal([ids[2], ids[0], ids[1]], session["entries"]!.AsArray().Select(e => e!.Text("id")));
        await http.PutAsJsonAsync($"/api{path}/ejercicios/{ids[0]}/notas", new { notes = "Banco 3" }).JsonAsync();
        await http.SendAsync($"{path}/ejercicios/{ids[2]}/series", new { type = "Working", seconds = 60 });
        session = await http.DeleteAsync($"/api{path}/ejercicios/{ids[1]}").JsonAsync();
        Assert.Equal(
            (2, "Banco 3", null),
            (session["entries"]!.AsArray().Count, session["entries"]![1]!.Text("notes"), session["entries"]![1]!["superset"])
        );
        await http.SendAsync(path + "/cancelar");
        Assert.Equal("Cancelled", (await http.ReadAsync("/sesiones"))[0]!.Text("status"));
        Assert.Equal(NoContent, await http.GetAsync("/api/sesiones/activa").StatusAsync());
        Assert.Empty((await http.ReadAsync("/records"))["history"]!.AsArray()); // Lo cancelado no cuenta.
    }

    [Fact]
    public async Task Dos_cambios_a_la_vez_no_se_pisan_y_solo_se_abre_una_sesion()
    {
        var http = await api.AthleteAsync();
        var starts = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => http.PostAsJsonAsync("/api/sesiones", new { }).StatusAsync()));
        Assert.Single(starts, Created);
        Assert.All(starts.Where(s => s != Created), s => Assert.Equal(Conflict, s));

        var session = await http.ReadAsync("/sesiones/activa");
        var path = $"/sesiones/{session.Text("id")}";
        session = await http.SendAsync(path + "/ejercicios", new { exerciseId = await http.ExerciseAsync(Bench) });
        var sets = await Task.WhenAll(
            Enumerable
                .Range(0, 6)
                .Select(_ =>
                    http.PostAsJsonAsync(
                            $"/api{path}/ejercicios/{Entry(session)}/series",
                            new
                            {
                                type = "Working",
                                weight = Kg(80),
                                reps = 8,
                            }
                        )
                        .StatusAsync()
                )
        );
        Assert.All(sets, s => Assert.True(s is OK or Conflict, s.ToString()));
        var saved = (await http.ReadAsync(path))["entries"]![0]!["sets"]!.AsArray();
        Assert.Equal(sets.Count(s => s == OK), saved.Count); // Ni se pierde ni se duplica ninguna.
        Assert.Equal(Enumerable.Range(1, saved.Count), saved.Select(s => (int)s!["position"]!));
    }
}
