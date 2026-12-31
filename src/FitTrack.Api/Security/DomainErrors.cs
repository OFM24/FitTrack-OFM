using FitTrack.Application.Ports;
using FitTrack.Domain.Common;

namespace FitTrack.Api.Security;

/// <summary>Traduce las excepciones del dominio a respuestas HTTP. Las demás acaban en el log y en un 500 sin detalles.</summary>
public class DomainErrors(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (DomainException error) when (!http.Response.HasStarted)
        {
            await Results
                .Problem(
                    error.Message,
                    statusCode: error switch
                    {
                        NotFoundException => StatusCodes.Status404NotFound,
                        ForbiddenException => StatusCodes.Status403Forbidden,
                        ConflictException => StatusCodes.Status409Conflict,
                        StravaUnavailableException => StatusCodes.Status503ServiceUnavailable,
                        _ => StatusCodes.Status400BadRequest,
                    }
                )
                .ExecuteAsync(http);
        }
    }
}
