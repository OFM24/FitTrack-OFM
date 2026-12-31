using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Templates;
using FitTrack.Domain.Workouts;

namespace FitTrack.Tests;

public class WorkoutTests
{
    [Fact]
    public void Una_sesion_terminada_no_se_puede_cambiar_hasta_reabrirla()
    {
        var press = Make.Exercise();
        var session = Make.Completed(press, Make.Now.AddHours(-2), Make.Set(80, 8));
        var entry = session.Entries[0];
        Action[] changes =
        [
            () => session.AddSet(entry.Id, Make.Set(80, 8)),
            () => session.ChangeSet(entry.Id, entry.Sets[0].Id, Make.Set(90, 8)),
            () => session.RemoveSet(entry.Id, entry.Sets[0].Id),
            () => session.AddExercise(press),
            () => session.RemoveExercise(entry.Id),
            () => session.MoveExercise(entry.Id, 1),
            () => session.Describe("Otra", null),
            () => session.AnnotateExercise(entry.Id, "x"),
            () => session.Ungroup(entry.Id),
            () => session.Cancel(Make.Now),
            () => session.Complete(Make.Now, Make.Now),
        ];
        Assert.All(changes, change => Assert.Throws<DomainException>(change));
        Assert.Single(entry.Sets);

        Assert.Throws<DomainException>(() => session.Reopen("  "));
        session.Reopen("Me equivoqué de peso");
        session.ChangeSet(entry.Id, entry.Sets[0].Id, Make.Set(90, 8));
        Assert.Equal((WorkoutStatus.InProgress, null, 90m), (session.Status, session.FinishedAt, session.Entries[0].Sets[0].Weight!.Value));
    }

    [Fact]
    public void Una_sesion_cancelada_no_se_cambia_ni_se_reabre()
    {
        var session = Make.Session(Make.Exercise(), null, Make.Set(80, 8));
        session.Cancel(Make.Now);
        Assert.Throws<DomainException>(() => session.AddExercise(Make.Exercise()));
        Assert.Throws<DomainException>(() => session.Reopen("Era buena"));
    }

    [Fact]
    public void El_fin_no_puede_ser_anterior_al_inicio_ni_futuro()
    {
        var session = Make.Session(Make.Exercise(), Make.Now.AddHours(-1), Make.Set(80, 8));
        Assert.Throws<DomainException>(() => session.Complete(Make.Now.AddHours(-2), Make.Now));
        Assert.Throws<DomainException>(() => session.Complete(Make.Now.AddHours(1), Make.Now));
        Assert.Throws<DomainException>(() => WorkoutSession.StartFree(Make.Ana, "x", Make.Now.AddHours(1), Make.Now));
        Assert.Equal(WorkoutStatus.InProgress, session.Status);
        session.Complete(Make.Now, Make.Now);
        Assert.Equal(TimeSpan.FromHours(1), session.Length);
    }

    [Fact]
    public void No_se_termina_una_sesion_sin_series() =>
        Assert.Throws<DomainException>(() => Make.Session(Make.Exercise()).Complete(Make.Now, Make.Now));

    [Fact]
    public void Al_terminar_avisa_una_sola_vez_con_sus_ejercicios()
    {
        var press = Make.Exercise();
        var session = Make.Completed(press, Make.Now.AddHours(-2), Make.Set(80, 8));
        var completed = Assert.IsType<WorkoutSessionCompleted>(Assert.Single(session.PullEvents()));
        Assert.Equal((session.Id, Make.Ana, press.Id), (completed.SessionId, completed.OwnerId, Assert.Single(completed.ExerciseIds)));
        Assert.Empty(session.PullEvents());
    }

    [Fact]
    public void Cada_tipo_de_carga_valida_sus_series()
    {
        var bar = Make.Session(Make.Exercise());
        Assert.Throws<DomainException>(() => bar.AddSet(bar.Entries[0].Id, Make.Set(null, 8)));
        Assert.Throws<DomainException>(() => bar.AddSet(bar.Entries[0].Id, Make.Set(0, 8)));
        Assert.Throws<DomainException>(() => bar.AddSet(bar.Entries[0].Id, Make.Hold(30)));

        var pullUps = Make.Session(Make.Exercise(LoadType.Bodyweight), null, Make.Set(null, 8), Make.Set(0, 8), Make.Set(10, 5));
        Assert.Equal(50, VolumeCalculator.Of(pullUps)); // Solo cuenta el lastre.

        var plank = Make.Session(Make.Exercise(LoadType.Time), null, Make.Hold(60));
        Assert.Throws<DomainException>(() => plank.AddSet(plank.Entries[0].Id, Make.Set(null, 8)));
    }

    [Fact]
    public void Quitar_y_mover_mantiene_el_orden_seguido()
    {
        var session = Make.Session(Make.Exercise(name: "A"), null, Make.Set(50, 1), Make.Set(60, 2), Make.Set(70, 3));
        var (b, c) = (session.AddExercise(Make.Exercise(name: "B")), session.AddExercise(Make.Exercise(name: "C")));
        session.MoveExercise(c.Id, 1);
        session.RemoveExercise(b.Id);
        Assert.Equal([c.Id, session.Entries[1].Id], session.Entries.Select(e => e.Id));
        var entry = session.Entries[1];
        session.RemoveSet(entry.Id, entry.Sets[0].Id);
        Assert.Equal([(1, 60m), (2, 70m)], entry.Sets.Select(s => (s.Position, s.Weight!.Value)));
    }

    [Fact]
    public void Una_superserie_tiene_al_menos_dos_ejercicios()
    {
        var session = Make.Session(Make.Exercise(name: "A"));
        var a = session.Entries[0];
        Assert.Throws<DomainException>(() => session.GroupAsSuperset([a.Id, a.Id]));
        var b = session.AddExercise(Make.Exercise(name: "B"));
        session.GroupAsSuperset([a.Id, b.Id]);
        Assert.True(a.Superset is not null && a.Superset == b.Superset);
        session.RemoveExercise(b.Id);
        Assert.Null(a.Superset); // Se ha quedado solo.
    }

    [Fact]
    public void Empezar_desde_una_rutina_copia_los_objetivos_y_omite_lo_archivado()
    {
        var (press, row) = (Make.Exercise(name: "Press"), Make.Exercise(name: "Remo"));
        var template = new WorkoutTemplate(
            Make.Ana,
            "Torso",
            null,
            [new(press.Id, new(4, new(6, 8), null, 120), 1), new(row.Id, new(3, new(8, 12), null, 90), 1)]
        );
        row.Archive(Make.Ana, Make.Now);
        var catalog = new Dictionary<Guid, Exercise> { [press.Id] = press, [row.Id] = row };
        var session = WorkoutSession.StartFrom(template, Make.Ana, catalog, Make.Now, Make.Now);
        var entry = Assert.Single(session.Entries);
        Assert.Equal((4, 6, 8, null), (entry.Target!.Sets, entry.Target.RepMin, entry.Target.RepMax, entry.Superset));
        Assert.Throws<NotFoundException>(() => WorkoutSession.StartFrom(template, Make.Luis, catalog, Make.Now, Make.Now));
    }

    [Fact]
    public void Una_rutina_antigua_con_un_objetivo_que_ya_no_corresponde_empieza_sin_el()
    {
        var (plank, press) = (Make.Exercise(name: "Plancha"), Make.Exercise(name: "Press"));
        var template = new WorkoutTemplate(
            Make.Ana,
            "Core",
            null,
            [new(plank.Id, new(3, new(8, 12), null, 60)), new(press.Id, new(3, new(8, 12), null, 60))]
        );
        // Antes se podía cambiar cómo se mide un ejercicio que ya estaba en una rutina.
        plank.Edit(
            Make.Ana,
            new("Plancha", MuscleGroup.Core, [], Equipment.Bodyweight, MovementPattern.Core, LoadType.Time),
            hasHistory: false,
            inTemplates: false
        );
        var session = WorkoutSession.StartFrom(
            template,
            Make.Ana,
            new Dictionary<Guid, Exercise> { [plank.Id] = plank, [press.Id] = press },
            Make.Now,
            Make.Now
        );
        Assert.Null(session.Entries[0].Target);
        Assert.NotNull(session.Entries[1].Target);
    }

    [Fact]
    public void El_objetivo_corresponde_a_como_se_mide_el_ejercicio()
    {
        Assert.Throws<DomainException>(() => ExerciseTarget.For(LoadType.Time, 3, 8, 12, null, 60));
        Assert.Throws<DomainException>(() => ExerciseTarget.For(LoadType.Barbell, 3, 8, null, 30, 60));
        var (hold, reps) = (ExerciseTarget.For(LoadType.Time, 3, 8, 12, 30, 60), ExerciseTarget.For(LoadType.Bodyweight, 3, 8, 12, 30, 60));
        Assert.Equal((null, 30), (hold.Reps, hold.HoldSeconds)); // Lo de la otra medida se ignora.
        Assert.Equal((new RepRange(8, 12), null), (reps.Reps, reps.HoldSeconds));
        Assert.Equal((true, false), (hold.Suits(LoadType.Time), hold.Suits(LoadType.Barbell)));
        Assert.Equal((false, true), (reps.Suits(LoadType.Time), reps.Suits(LoadType.Barbell)));
    }

    [Fact]
    public void Una_rutina_comprueba_sus_objetivos()
    {
        Assert.Throws<DomainException>(() => new RepRange(12, 8));
        Assert.Throws<DomainException>(() => new ExerciseTarget(0, new(8, 12), null, 60));
        Assert.Throws<DomainException>(() => new ExerciseTarget(3, null, null, 60));
        Assert.Throws<DomainException>(() => new WorkoutTemplate(Make.Ana, "Vacía", null, []));
        Assert.Throws<DomainException>(() =>
            new WorkoutTemplate(Make.Ana, "Coja", null, [new(Guid.NewGuid(), new(3, new(8, 12), null, 60), 1)])
        );
    }

    [Fact]
    public void Los_ejercicios_globales_y_los_ajenos_no_se_tocan()
    {
        var details = new ExerciseDetails("Otro", MuscleGroup.Back, [], Equipment.Cable, MovementPattern.VerticalPull, LoadType.Machine);
        var global = Make.Global();
        Assert.Throws<ForbiddenException>(() => global.Edit(Make.Ana, details, false, false));
        Assert.Throws<ForbiddenException>(() => global.Archive(Make.Ana, Make.Now));
        var own = Make.Exercise();
        Assert.Throws<NotFoundException>(() => own.Edit(Make.Luis, details, false, false));
        Assert.Throws<NotFoundException>(() => own.Archive(Make.Luis, Make.Now));
        Assert.Throws<NotFoundException>(() => own.EnsureUsableBy(Make.Luis));
        Assert.IsType<ExerciseCreated>(Assert.Single(own.PullEvents()));
    }

    [Fact]
    public void Con_historial_no_se_cambia_el_tipo_de_carga_y_archivado_no_se_usa()
    {
        var own = Make.Exercise();
        var details = new ExerciseDetails(
            "Press",
            MuscleGroup.Chest,
            [],
            Equipment.Machine,
            MovementPattern.HorizontalPush,
            LoadType.Machine
        );
        Assert.Throws<DomainException>(() => own.Edit(Make.Ana, details, hasHistory: true, inTemplates: false));
        // De un peso a otro, las repeticiones de la rutina siguen valiendo.
        own.Edit(Make.Ana, details, hasHistory: false, inTemplates: true);
        Assert.Throws<DomainException>(() =>
            own.Edit(Make.Ana, details with { LoadType = LoadType.Time }, hasHistory: false, inTemplates: true)
        );
        own.Archive(Make.Ana, Make.Now);
        Assert.Throws<DomainException>(() => Make.Session(Make.Exercise(name: "x")).AddExercise(own));
        own.Restore(Make.Ana);
        own.EnsureUsableBy(Make.Ana);
    }
}
