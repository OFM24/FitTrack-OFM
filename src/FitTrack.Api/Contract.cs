using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace FitTrack.Api;

/// <summary>El contrato de la API en OpenAPI. De él salen los tipos del panel (web/src/api.gen.ts).</summary>
public static class Contract
{
    public static IServiceCollection AddContract(this IServiceCollection services) =>
        services.AddOpenApi(o =>
        {
            o.AddDocumentTransformer(
                (document, _, _) =>
                {
                    document.Servers?.Clear();
                    return Task.CompletedTask;
                }
            ); // Depende de dónde se ejecute.
            o.AddSchemaTransformer(
                (schema, context, _) =>
                {
                    var type = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;
                    // Los números también se admiten como texto, pero siempre se envían como números.
                    if (schema.Type is { } kind && (kind & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0)
                        (schema.Type, schema.Pattern) = (kind & ~JsonSchemaType.String, null);
                    // El generador no sabe qué escribe un conversor propio.
                    if (type == typeof(DateTime))
                        (schema.Type, schema.Format) = (
                            JsonSchemaType.String | (type != context.JsonTypeInfo.Type ? JsonSchemaType.Null : 0),
                            "date-time"
                        );
                    return Task.CompletedTask;
                }
            );
        });
}
