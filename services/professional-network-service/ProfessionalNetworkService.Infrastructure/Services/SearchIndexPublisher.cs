// File: ProfessionalNetworkService.Infrastructure/Services/SearchIndexPublisher.cs
// layer:    Infrastructure / Services
// purpose:  HTTP publisher that pushes index events to search-service
//           POST /api/v1/index/events (X-Api-Key). Disabled when
//           SEARCH_SERVICE_URL or INTER_SERVICE_API_KEY is unset.

using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using ProfessionalNetworkService.Application.Interfaces;

namespace ProfessionalNetworkService.Infrastructure.Services;

public sealed class SearchIndexPublisher : ISearchIndexPublisher
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<SearchIndexPublisher> _logger;
    private readonly string? _baseUrl;
    private readonly string? _apiKey;

    public SearchIndexPublisher(IHttpClientFactory httpClientFactory, ILogger<SearchIndexPublisher> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _baseUrl = Environment.GetEnvironmentVariable("SEARCH_SERVICE_URL");
        _apiKey = Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY");
    }

    public async Task PublishAsync(string operation, string entityType, Guid entityId, object? payload, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_baseUrl) || string.IsNullOrWhiteSpace(_apiKey))
        {
            return; // search indexing disabled
        }

        try
        {
            var client = _httpClientFactory.CreateClient("search-service");
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl.TrimEnd('/')}/api/v1/index/events")
            {
                Content = JsonContent.Create(new
                {
                    entityType,
                    entityId,
                    operation,
                    payloadVersion = 1,
                    payload
                }, options: JsonOpts)
            };
            request.Headers.Add("X-Api-Key", _apiKey);

            var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Search index publish failed: {Operation} {EntityType}/{EntityId} -> {StatusCode}",
                    operation, entityType, entityId, (int)response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Search index publish error: {Operation} {EntityType}/{EntityId}",
                operation, entityType, entityId);
        }
    }
}
