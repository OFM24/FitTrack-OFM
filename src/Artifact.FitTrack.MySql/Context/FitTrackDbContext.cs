using System.Linq.Expressions;
using System.Text.Json;
using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Records;
using FitTrack.Domain.Running;
using FitTrack.Domain.Templates;
using FitTrack.Domain.Workouts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Artifact.FitTrack.MySql.Context;

/// <summary>El esquema lo crean los scripts de Migrations/Scripts, no las migraciones de EF.</summary>
public class FitTrackDbContext(DbContextOptions<FitTrackDbContext> options) : DbContext(options)
{
    public DbSet<AthleteProfile> Athletes => Set<AthleteProfile>();
    public DbSet<AccessSession> AccessSessions => Set<AccessSession>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<WorkoutTemplate> Templates => Set<WorkoutTemplate>();
    public DbSet<WorkoutSession> Workouts => Set<WorkoutSession>();
    public DbSet<RunningActivity> Runs => Set<RunningActivity>();
    public DbSet<PersonalRecord> Records => Set<PersonalRecord>();
    public DbSet<StravaConnection> StravaConnections => Set<StravaConnection>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<DateTime>().HaveConversion<UtcConverter>();
        builder.Properties<Enum>().HaveConversion<string>();
        builder.Properties<CoreUserId>().HaveConversion<CoreUserIdConverter>();
        builder.Properties<Repetitions>().HaveConversion<RepetitionsConverter>();
        builder.Properties<Distance>().HaveConversion<DistanceConverter>();
        builder.Properties<Duration>().HaveConversion<DurationConverter>();
        builder.Properties<HeartRateZones>().HaveConversion<HeartRateZonesConverter>();
        builder.Properties<PaceZones>().HaveConversion<PaceZonesConverter>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<AthleteProfile>(e =>
        {
            Root(e, "athlete_profiles");
            Column(e, x => x.UserId, "core_user_id");
            Column(e, x => x.PreferredUnit, "preferred_unit");
            Column(e, x => x.HeartRateZones, "heart_rate_zones");
            Column(e, x => x.PaceZones, "pace_zones");
            Column(e, x => x.CreatedAt, "created_at");
            e.OwnsOne(x => x.BodyWeight, w => MapWeight(w, "body_weight"));
        });
        model.Entity<AccessSession>(e =>
        {
            e.ToTable("access_sessions").HasKey(x => x.Hash);
            Column(e, x => x.Hash, "hash");
            Column(e, x => x.UserId, "core_user_id");
            Column(e, x => x.SsoSession, "sso_session");
            Column(e, x => x.ExpiresAt, "expires_at");
        });
        model.Entity<Exercise>(e =>
        {
            Root(e, "exercises");
            Column(e, x => x.OwnerId, "owner_id");
            Column(e, x => x.Name, "name");
            Column(e, x => x.PrimaryMuscle, "primary_muscle");
            Column(e, x => x.Equipment, "equipment");
            Column(e, x => x.Pattern, "pattern");
            Column(e, x => x.LoadType, "load_type");
            Column(e, x => x.ArchivedAt, "archived_at");
            e.Property(x => x.SecondaryMuscles)
                .HasField("_secondaryMuscles")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .HasColumnName("secondary_muscles")
                .HasColumnType("json")
                .HasConversion(
                    m => JsonSerializer.Serialize(m.Select(x => x.ToString()), JsonSerializerOptions.Default),
                    json =>
                        JsonSerializer
                            .Deserialize<List<string>>(json, JsonSerializerOptions.Default)!
                            .Select(Enum.Parse<MuscleGroup>)
                            .ToList(),
                    new ValueComparer<IReadOnlyList<MuscleGroup>>(
                        (a, b) => a!.SequenceEqual(b!),
                        m => m.Aggregate(0, HashCode.Combine),
                        m => m.ToList()
                    )
                );
        });
        model.Entity<WorkoutTemplate>(e =>
        {
            Root(e, "workout_templates");
            Column(e, x => x.OwnerId, "owner_id");
            Column(e, x => x.Name, "name");
            Column(e, x => x.Notes, "notes");
            Children(e, x => x.Exercises, "_exercises", "template_id");
        });
        model.Entity<TemplateExercise>(e =>
        {
            Child(e, x => x.Id, "template_exercises");
            Column(e, x => x.Position, "position");
            Column(e, x => x.ExerciseId, "exercise_id");
            Column(e, x => x.Superset, "superset");
            e.OwnsOne(x => x.Target, MapTarget);
            e.Navigation(x => x.Target).IsRequired();
        });
        model.Entity<WorkoutSession>(e =>
        {
            Root(e, "workout_sessions");
            Column(e, x => x.OwnerId, "owner_id");
            Column(e, x => x.Name, "name");
            Column(e, x => x.TemplateId, "template_id");
            Column(e, x => x.StartedAt, "started_at");
            Column(e, x => x.FinishedAt, "finished_at");
            Column(e, x => x.Status, "status");
            Column(e, x => x.Notes, "notes");
            Column(e, x => x.ReopenReason, "reopen_reason");
            Column(e, x => x.Version, "version").IsConcurrencyToken();
            e.Ignore(x => x.Length);
            Children(e, x => x.Entries, "_entries", "session_id");
        });
        model.Entity<ExerciseEntry>(e =>
        {
            Child(e, x => x.Id, "exercise_entries");
            Column(e, x => x.ExerciseId, "exercise_id");
            Column(e, x => x.LoadType, "load_type");
            Column(e, x => x.Position, "position");
            Column(e, x => x.Superset, "superset");
            Column(e, x => x.Notes, "notes");
            e.OwnsOne(x => x.Target, MapTarget);
            Children(e, x => x.Sets, "_sets", "entry_id");
        });
        model.Entity<SetEntry>(e =>
        {
            Child(e, x => x.Id, "set_entries");
            Column(e, x => x.Position, "position");
            Column(e, x => x.Type, "type");
            Column(e, x => x.Reps, "reps");
            Column(e, x => x.Duration, "duration_seconds");
            Column(e, x => x.Notes, "notes");
            e.OwnsOne(x => x.Weight, w => MapWeight(w, "weight"));
            e.OwnsOne(
                x => x.Effort,
                r =>
                {
                    r.Property(x => x.Value).HasColumnName("effort_value").HasColumnType("decimal(3,1)");
                    r.Property(x => x.Scale).HasColumnName("effort_scale");
                    r.Ignore(x => x.InReserve);
                }
            );
        });
        model.Entity<RunningActivity>(e =>
        {
            Root(e, "running_activities");
            Column(e, x => x.OwnerId, "owner_id");
            Column(e, x => x.Source, "source");
            Column(e, x => x.ExternalActivityId, "external_activity_id");
            Column(e, x => x.Title, "title");
            Column(e, x => x.Type, "type");
            Column(e, x => x.StartedAt, "started_at");
            Column(e, x => x.Distance, "distance_m").HasColumnType("decimal(9,1)");
            Column(e, x => x.Duration, "duration_seconds");
            Column(e, x => x.ElevationGainMeters, "elevation_gain_m").HasColumnType("decimal(7,1)");
            Column(e, x => x.AverageHeartRate, "average_heart_rate");
            Column(e, x => x.MaxHeartRate, "max_heart_rate");
            Column(e, x => x.Notes, "notes");
            Column(e, x => x.SplitsRequested, "splits_requested");
            Column(e, x => x.DiscardedAt, "discarded_at");
            e.Ignore(x => x.Pace);
            Children(e, x => x.Splits, "_splits", "activity_id");
        });
        model.Entity<RunSplit>(e =>
        {
            Child(e, x => x.Id, "run_splits");
            Column(e, x => x.Number, "number");
            Column(e, x => x.Distance, "distance_m").HasColumnType("decimal(9,1)");
            Column(e, x => x.Duration, "duration_seconds");
            Column(e, x => x.AverageHeartRate, "average_heart_rate");
            e.Ignore(x => x.Pace);
        });
        model.Entity<PersonalRecord>(e =>
        {
            Root(e, "personal_records");
            Column(e, x => x.OwnerId, "owner_id");
            Column(e, x => x.Kind, "kind");
            Column(e, x => x.ExerciseId, "exercise_id");
            Column(e, x => x.Value, "value").HasColumnType("decimal(12,2)");
            Column(e, x => x.PreviousValue, "previous_value").HasColumnType("decimal(12,2)");
            Column(e, x => x.AchievedAt, "achieved_at");
            Column(e, x => x.SourceId, "source_id");
            e.Ignore(x => x.Mark);
        });
        model.Entity<StravaConnection>(e =>
        {
            Root(e, "strava_connections");
            Column(e, x => x.OwnerId, "owner_id");
            Column(e, x => x.AthleteId, "athlete_id");
            Column(e, x => x.AccessToken, "access_token");
            Column(e, x => x.RefreshToken, "refresh_token");
            Column(e, x => x.ExpiresAt, "expires_at");
            Column(e, x => x.ConnectedAt, "connected_at");
            Column(e, x => x.LastSyncAt, "last_sync_at");
        });
    }

    private static PropertyBuilder<TProperty> Column<T, TProperty>(
        EntityTypeBuilder<T> e,
        Expression<Func<T, TProperty>> property,
        string name
    )
        where T : class => e.Property(property).HasColumnName(name);

    private static void Root<T>(EntityTypeBuilder<T> e, string table)
        where T : AggregateRoot => Child(e, x => x.Id, table);

    private static void Child<T>(EntityTypeBuilder<T> e, Expression<Func<T, Guid>> id, string table)
        where T : class
    {
        e.ToTable(table);
        // El dominio asigna el identificador: así EF distingue una entidad nueva de una ya guardada.
        e.Property(id).HasColumnName("id").ValueGeneratedNever();
    }

    /// <summary>Entidades internas de un agregado: se cargan siempre con él y desaparecen con él.</summary>
    private static void Children<T, TChild>(
        EntityTypeBuilder<T> e,
        Expression<Func<T, IEnumerable<TChild>?>> navigation,
        string field,
        string foreignKey
    )
        where T : class
        where TChild : class
    {
        e.HasMany(navigation).WithOne().HasForeignKey(foreignKey).IsRequired().OnDelete(DeleteBehavior.Cascade);
        var name = ((MemberExpression)navigation.Body).Member.Name;
        e.Navigation(name).HasField(field).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }

    private static void MapWeight<T>(OwnedNavigationBuilder<T, Weight> w, string prefix)
        where T : class
    {
        w.Property(x => x.Value).HasColumnName(prefix + "_value").HasColumnType("decimal(7,2)");
        w.Property(x => x.Unit).HasColumnName(prefix + "_unit");
        w.Ignore(x => x.Kilograms);
    }

    private static void MapTarget<T>(OwnedNavigationBuilder<T, ExerciseTarget> t)
        where T : class
    {
        t.Property(x => x.Sets).HasColumnName("target_sets");
        t.Property(x => x.RepMin).HasColumnName("target_rep_min");
        t.Property(x => x.RepMax).HasColumnName("target_rep_max");
        t.Property(x => x.HoldSeconds).HasColumnName("target_hold_seconds");
        t.Property(x => x.RestSeconds).HasColumnName("target_rest_seconds");
        t.Ignore(x => x.Reps);
    }

    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class CoreUserIdConverter() : ValueConverter<CoreUserId, Guid>(v => v.Value, v => new CoreUserId(v));

    private sealed class RepetitionsConverter() : ValueConverter<Repetitions, int>(v => v.Value, v => new Repetitions(v));

    private sealed class DistanceConverter() : ValueConverter<Distance, decimal>(v => v.Meters, v => new Distance(v));

    private sealed class DurationConverter() : ValueConverter<Duration, int>(v => v.Seconds, v => new Duration(v));

    private sealed class HeartRateZonesConverter()
        : ValueConverter<HeartRateZones, string>(
            v => string.Join(',', v.Limits),
            v => new HeartRateZones(v.Split(',', StringSplitOptions.None).Select(int.Parse).ToList())
        );

    private sealed class PaceZonesConverter()
        : ValueConverter<PaceZones, string>(
            v => string.Join(',', v.Limits),
            v => new PaceZones(v.Split(',', StringSplitOptions.None).Select(int.Parse).ToList())
        );
}
