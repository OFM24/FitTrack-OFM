using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Running;
using FitTrack.Domain.Workouts;

namespace FitTrack.Tests;

/// <summary>Datos de partida de los tests.</summary>
internal static class Make
{
    public static readonly CoreUserId Ana = new(Guid.Parse("11111111-1111-4111-8111-111111111111"));
    public static readonly CoreUserId Luis = new(Guid.Parse("22222222-2222-4222-8222-222222222222"));
    public static readonly DateTime Now = new(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);

    public static Exercise Exercise(
        LoadType load = LoadType.Barbell,
        MovementPattern pattern = MovementPattern.HorizontalPush,
        string name = "Press",
        MuscleGroup muscle = MuscleGroup.Chest,
        CoreUserId? owner = null
    ) => Domain.Exercises.Exercise.CreateCustom(owner ?? Ana, new(name, muscle, [], Equipment.Barbell, pattern, load));

    /// <summary>Un global solo nace en el script SQL: aquí se imita quitándole el dueño.</summary>
    public static Exercise Global()
    {
        var exercise = Exercise();
        typeof(Exercise).GetProperty(nameof(Domain.Exercises.Exercise.OwnerId))!.SetValue(exercise, null);
        return exercise;
    }

    public static SetData Set(decimal? kg, int reps, SetType type = SetType.Working, decimal? rir = null) =>
        new(
            type,
            kg is { } w ? new Weight(w, WeightUnit.Kg) : null,
            new Repetitions(reps),
            null,
            rir is { } r ? new Rpe(r, EffortScale.Rir) : null
        );

    public static SetData Hold(int seconds, decimal? rir = null) =>
        new(SetType.Working, null, null, new Duration(seconds), rir is { } r ? new Rpe(r, EffortScale.Rir) : null);

    public static WorkoutSession Session(Exercise exercise, DateTime? at = null, params SetData[] sets)
    {
        var start = at ?? Now.AddHours(-1);
        var session = WorkoutSession.StartFree(Ana, "Sesión", start, Now);
        var entry = session.AddExercise(exercise);
        foreach (var set in sets)
            session.AddSet(entry.Id, set);
        return session;
    }

    public static WorkoutSession Completed(Exercise exercise, DateTime at, params SetData[] sets)
    {
        var session = Session(exercise, at, sets);
        session.Complete(at.AddHours(1), Now);
        return session;
    }

    public static RunningActivity Run(decimal kilometers, int seconds, DateTime? at = null, params SplitData[] splits) =>
        RunningActivity.LogManual(
            Ana,
            null,
            RunType.Easy,
            new(at ?? Now.AddHours(-2), Distance.FromKilometers(kilometers), new Duration(seconds)),
            splits,
            null,
            Now
        );
}
