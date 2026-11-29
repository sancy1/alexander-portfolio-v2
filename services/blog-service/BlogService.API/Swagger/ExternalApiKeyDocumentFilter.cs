// File: BlogService.API/Swagger/ExternalApiKeyDocumentFilter.cs
// layer:    API / Swagger
// purpose:  S31 — adds the X-API-Key security requirement to /api/v1/external/* operations only.

using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BlogService.API.Swagger;

public sealed class ExternalApiKeyDocumentFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument document, DocumentFilterContext context)
    {
        var requirement = new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey",
                },
            }] = Array.Empty<string>(),
        };
        foreach (var (path, item) in document.Paths)
        {
            if (!path.StartsWith("/api/v1/external", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var op in item.Operations.Values)
            {
                op.Security ??= new List<OpenApiSecurityRequirement>();
                op.Security.Add(requirement);
            }
        }
    }
}
