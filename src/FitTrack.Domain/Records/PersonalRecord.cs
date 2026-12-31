using FitTrack.Domain.Common;

namespace FitTrack.Domain.Records;

/// <summary>Las de fuerza van en kilogramos (el volumen, en kg × repeticiones); las de tiempo, en segundos.</summary>
public enum RecordKind
{
    MaxWeight,
    EstimatedOneRepMax,
    BestSetVolume,
    MostReps,
    LongestHold,
    Fastest1K,
    Fastest5K,
    Fastest10K,
    FastestHalfMarathon,
}

/// <param name="Previous">La marca que supera; null en la primera.</param>
public sealed record RecordMark(RecordKind Kind, Guid? ExerciseId, decimal Value, decimal? Previous, DateTime AchievedAt, Guid SourceId);

public sealed record PersonalRecordBroken(
    Guid RecordId,
    CoreUserId OwnerId,
    RecordKind Kind,
    Guid? ExerciseId,
    decimal Value,
    decimal Previous
) : IDomainEvent;

/// <summary>Una mejor marca y cuándo se consiguió. Las superadas se conservan: juntas son la evolución.</summary>
public class PersonalRecord : AggregateRoot
{
    private PersonalRecord() { }

    public PersonalRecord(CoreUserId owner, RecordMark mark)
    {
        (OwnerId, Kind, ExerciseId, Value, PreviousValue, AchievedAt, SourceId) = (
            owner,
            mark.Kind,
            mark.ExerciseId,
            mark.Value,
            mark.Previous,
            mark.AchievedAt,
            mark.SourceId
        );
        if (mark.Previous is { } previous)
            Raise(new PersonalRecordBroken(Id, owner, Kind, ExerciseId, Value, previous));
    }

    public CoreUserId OwnerId { get; private set; } = null!;
    public RecordKind Kind { get; private set; }
    public Guid? ExerciseId { get; private set; }
    public decimal Value { get; private set; }
    public decimal? PreviousValue { get; private set; }
    public DateTime AchievedAt { get; private set; }

    /// <summary>La sesión o la carrera en la que se consiguió.</summary>
    public Guid SourceId { get; private set; }

    public RecordMark Mark => new(Kind, ExerciseId, Value, PreviousValue, AchievedAt, SourceId);
}
