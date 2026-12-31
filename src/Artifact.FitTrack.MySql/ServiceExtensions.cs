using Artifact.FitTrack.MySql.Context;
using Artifact.FitTrack.MySql.Migrations;
using Artifact.FitTrack.MySql.Repositories;
using FitTrack.Domain.Ports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MySqlConnector;

namespace Artifact.FitTrack.MySql;

public static class ServiceExtensions
{
    public const string ConnectionName = "FitTrack";

    /// <summary>
    /// Adaptadores de persistencia. Lee <c>ConnectionStrings:FitTrack</c> y, opcionalmente, <c>FitTrack:MySqlVersion</c>.
    /// </summary>
    public static IServiceCollection AddFitTrackMySql(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString(ConnectionName);
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException($"Falta la cadena de conexión 'ConnectionStrings:{ConnectionName}'.");

        // Versión fija en lugar de AutoDetect: así el arranque no depende de que la BD responda.
        var version = new MySqlServerVersion(configuration["FitTrack:MySqlVersion"] ?? "8.4.0");
        services.AddDbContext<FitTrackDbContext>(o =>
            o.UseMySql(connection, version, m => m.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery))
        );
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services
            .AddScoped<IAthleteRepository, AthleteRepository>()
            .AddScoped<IExerciseRepository, ExerciseRepository>()
            .AddScoped<ITemplateRepository, TemplateRepository>()
            .AddScoped<IWorkoutRepository, WorkoutRepository>()
            .AddScoped<IRunRepository, RunRepository>()
            .AddScoped<IRecordRepository, RecordRepository>()
            .AddScoped<IStravaConnectionRepository, StravaConnectionRepository>()
            .AddScoped<IAccessSessionRepository, AccessSessionRepository>();
        services.AddSingleton(new DataBaseInitializer(connection));

        // El driver no atiende a la cancelación mientras negocia la conexión: el límite va en la cadena.
        var health = new MySqlConnectionStringBuilder(connection)
        {
            ConnectionTimeout = 3,
            DefaultCommandTimeout = 3,
            MaximumPoolSize = 2,
        }.ConnectionString;
        services.AddHealthChecks().AddAsyncCheck("mysql", ct => CheckAsync(health, ct));
        return services;
    }

    private static async Task<HealthCheckResult> CheckAsync(string connection, CancellationToken ct)
    {
        try
        {
            await using var mysql = new MySqlConnection(connection);
            await mysql.OpenAsync(ct);
            await using var command = new MySqlCommand("SELECT 1", mysql);
            await command.ExecuteScalarAsync(ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is MySqlException or TimeoutException)
        {
            return HealthCheckResult.Unhealthy("MySQL no responde.", ex);
        }
    }
}
