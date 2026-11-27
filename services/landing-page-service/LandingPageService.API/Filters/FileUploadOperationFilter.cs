// filepath: LandingPageService.API/Filters/FileUploadOperationFilter.cs
// layer:    API / Filters
// purpose:  Swagger operation filter to handle file uploads (IFormFile)

using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace LandingPageService.API.Filters;

/// <summary>
/// Operation filter to properly document file upload endpoints in Swagger.
/// Handles IFormFile parameters by converting them to multipart/form-data schema.
/// </summary>
public class FileUploadOperationFilter : IOperationFilter
{
    /// <summary>
    /// Applies the filter to the specified operation.
    /// </summary>
    /// <param name="operation">The operation being filtered.</param>
    /// <param name="context">The operation filter context.</param>
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var actionDescriptor = context.ApiDescription.ActionDescriptor as ControllerActionDescriptor;
        if (actionDescriptor == null)
        {
            return;
        }

        // Check if any parameter is IFormFile
        var hasFileParameter = actionDescriptor.MethodInfo.GetParameters()
            .Any(p => p.ParameterType == typeof(IFormFile) || p.ParameterType == typeof(IFormFileCollection));

        if (!hasFileParameter)
        {
            return;
        }

        // Remove existing parameters (they'll be replaced with form data)
        operation.Parameters?.Clear();

        // Set request body to multipart/form-data
        operation.RequestBody = new OpenApiRequestBody
        {
            Required = true,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["multipart/form-data"] = new OpenApiMediaType
                {
                    Schema = new OpenApiSchema
                    {
                        Type = "object",
                        Properties = new Dictionary<string, OpenApiSchema>
                        {
                            ["file"] = new OpenApiSchema
                            {
                                Type = "string",
                                Format = "binary",
                                Description = "The file to upload"
                            },
                            ["category"] = new OpenApiSchema
                            {
                                Type = "string",
                                Description = "Category of the media (image, video, document)",
                                Default = new Microsoft.OpenApi.Any.OpenApiString("image")
                            },
                            ["altText"] = new OpenApiSchema
                            {
                                Type = "string",
                                Description = "Alternative text for accessibility",
                                Nullable = true
                            }
                        },
                        Required = new HashSet<string> { "file" }
                    }
                }
            }
        };
    }
}
