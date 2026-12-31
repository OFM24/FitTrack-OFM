namespace FitTrack.Domain.Exercises;

/// <summary>
/// Los levantamientos básicos con barra del catálogo. Sus identificadores son fijos: los define el script de ejercicios.
/// </summary>
public static class BasicLifts
{
    public static readonly Guid Squat = Id(30),
        BenchPress = Id(1),
        Deadlift = Id(38),
        OverheadPress = Id(16),
        BarbellRow = Id(12);
    public static readonly IReadOnlyList<Guid> All = [Squat, BenchPress, Deadlift, OverheadPress, BarbellRow];

    private static Guid Id(int number) => Guid.Parse($"0e000000-0000-4000-8000-{number:D12}");
}
