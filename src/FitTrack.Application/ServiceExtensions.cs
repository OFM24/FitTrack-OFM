using FitTrack.Domain.Ports;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FitTrack.Application;

public static class ServiceExtensions
{
    /// <summary>Registra los casos de uso. Quien llama aporta los adaptadores de los puertos.</summary>
    public static IServiceCollection AddFitTrackApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        return services
            .AddScoped<AthleteProfiles>()
            .AddScoped<ExerciseCatalog>()
            .AddScoped<WorkoutTemplates>()
            .AddScoped<WorkoutTracking>()
            .AddScoped<WorkoutViews>()
            .AddScoped<Progress>()
            .AddScoped<RunningLog>()
            .AddScoped<StravaSync>()
            .AddScoped<Sessions>()
            .AddScoped<IDomainEventDispatcher, DomainEventDispatcher>()
            .AddScoped<IDomainEventHandler, UpdatePersonalRecords>()
            .AddScoped<IDomainEventHandler, LogDomainEvents>();
    }
}
