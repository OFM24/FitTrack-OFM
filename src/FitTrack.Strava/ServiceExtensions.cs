using FitTrack.Application.Ports;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Strava;

public class StravaOptions
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    /// <summary>Datos inventados en lugar de Strava, para trabajar en local sin credenciales.</summary>
    public bool Simulated { get; set; }

    /// <summary>Strava la cambia a https://api-v3.strava.com/ a partir del 4 de enero de 2027.</summary>
    public Uri ApiUrl { get; set; } = new("https://www.strava.com/api/v3/");
    public Uri OAuthUrl { get; set; } = new("https://www.strava.com/oauth/");
}

public static class ServiceExtensions
{
    /// <summary>Adaptador de Strava. Lee <c>FitTrack:Strava</c>.</summary>
    public static IServiceCollection AddFitTrackStrava(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("FitTrack:Strava");
        services.Configure<StravaOptions>(section);
        if (section.GetValue<bool>(nameof(StravaOptions.Simulated)))
            services.AddSingleton<IStravaGateway, SimulatedStrava>();
        else
            services.AddHttpClient<IStravaGateway, StravaClient>(http => http.Timeout = TimeSpan.FromSeconds(20));
        return services;
    }
}
