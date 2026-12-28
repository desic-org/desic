using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Desic.Api.Common;

// documents that the operations require an access token, which also adds the "Authorize" button to Swagger UI
internal sealed class OpenApiBearerSecurity : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        const string schemeId = JwtBearerDefaults.AuthenticationScheme;
        document.AddComponent<IOpenApiSecurityScheme>(schemeId, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "An access token (JWT) of the identity provider. See Signing in.",
        });
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(schemeId, document)] = [] });
        return Task.CompletedTask;
    }
}
