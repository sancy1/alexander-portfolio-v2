// File: AuthService.Infrastructure/Services/EventDispatcher.cs
// Purpose: Dynamic event dispatcher with retry and circuit breaker
// Layer: Infrastructure

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using AuthService.Application.Interfaces.Persistence;
using AuthService.Application.Interfaces.Services;
using AuthService.Domain.Entities;

namespace AuthService.Infrastructure.Services;

public class EventDispatcher : IEventDispatcher
{
    private readonly IEventRouteRepository _routeRepository;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<EventDispatcher> _logger;
    private readonly AsyncRetryPolicy _retryPolicy;
    private readonly ConcurrentDictionary<string, AsyncCircuitBreakerPolicy> _circuitBreakers = new();

    public EventDispatcher(
        IEventRouteRepository routeRepository,
        IHttpClientFactory httpClientFactory,
        ILogger<EventDispatcher> logger)
    {
        _routeRepository = routeRepository;
        _httpClientFactory = httpClientFactory;
        _logger = logger;

        // Retry policy with exponential backoff for network/transient HTTP errors
        _retryPolicy = Policy
            .Handle<HttpRequestException>()
            .Or<TaskCanceledException>()
            .Or<TimeoutException>()
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: retryAttempt => 
                    TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)),
                onRetry: (exception, timeSpan, retryCount, context) =>
                {
                    _logger.LogWarning(
                        "⚠️ Retry {RetryCount} for event after {Delay}s: {Exception}", 
                        retryCount, timeSpan.TotalSeconds, exception.Message);
                });
    }

    private AsyncCircuitBreakerPolicy GetCircuitBreakerForService(string targetService)
    {
        return _circuitBreakers.GetOrAdd(targetService, service =>
            Policy
                .Handle<HttpRequestException>()
                .Or<TaskCanceledException>()
                .Or<TimeoutException>()
                .CircuitBreakerAsync(
                    exceptionsAllowedBeforeBreaking: 5,
                    durationOfBreak: TimeSpan.FromSeconds(30),
                    onBreak: (ex, duration) =>
                    {
                        _logger.LogWarning(
                            "🔌 Circuit breaker opened for {Service} for {Duration}s due to: {Exception}", 
                            service, duration.TotalSeconds, ex.Message);
                    },
                    onReset: () =>
                    {
                        _logger.LogInformation("🔄 Circuit breaker reset for {Service}", service);
                    })
        );
    }

    public async Task<bool> DispatchEventAsync(
        string eventType, 
        string payload, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            var routes = await _routeRepository.GetRoutesForEventAsync(eventType, onlyActive: true, cancellationToken);
            
            if (!routes.Any())
            {
                _logger.LogDebug("No routes found for event type: {EventType}", eventType);
                return true;
            }

            _logger.LogInformation("📤 Dispatching event {EventType} to {Count} targets", 
                eventType, routes.Count);

            var results = new List<bool>();
            
            foreach (var route in routes)
            {
                var result = await DispatchToRouteAsync(route, payload, cancellationToken);
                results.Add(result);
                
                if (!result)
                {
                    _logger.LogWarning("⚠️ Failed to dispatch {EventType} to {TargetService}", 
                        eventType, route.TargetService);
                }
            }

            return results.All(r => r);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error dispatching event {EventType}", eventType);
            return false;
        }
    }

    private async Task<bool> DispatchToRouteAsync(
        EventRoute route, 
        string payload, 
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("EventDispatcher");
            var circuitBreaker = GetCircuitBreakerForService(route.TargetService);

            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(route.TimeoutSeconds));
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var response = await circuitBreaker.ExecuteAsync(async () =>
            {
                return await _retryPolicy.ExecuteAsync(async () =>
                {
                    var reqMessage = CreateHttpRequest(route, payload);
                    EnsureApiKeyHeader(reqMessage);
                    var res = await client.SendAsync(reqMessage, linkedCts.Token);
                    res.EnsureSuccessStatusCode(); // Ensures 5xx/4xx throw HttpRequestException so Polly retries
                    return res;
                });
            });

            _logger.LogDebug(
                "✅ Event dispatched to {Service} ({Endpoint}) - Status: {Status}", 
                route.TargetService, route.TargetEndpoint, response.StatusCode);

            return true;
        }
        catch (BrokenCircuitException)
        {
            _logger.LogWarning(
                "🔌 Circuit breaker open for {Service} - skipping dispatch", 
                route.TargetService);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error dispatching to {Service}", route.TargetService);
            return false;
        }
    }

    /// <summary>
    /// Ensures the request carries an inter-service API key. Route-configured
    /// headers win; otherwise inject AUTH_SERVICE_API_KEY (bound to the
    /// "auth-service" producer identity on receivers), falling back to the
    /// legacy shared INTER_SERVICE_API_KEY during migration.
    /// </summary>
    private static void EnsureApiKeyHeader(HttpRequestMessage request)
    {
        if (request.Headers.Contains("X-Api-Key"))
        {
            return;
        }

        var key = Environment.GetEnvironmentVariable("AUTH_SERVICE_API_KEY")
            ?? Environment.GetEnvironmentVariable("INTER_SERVICE_API_KEY");
        if (!string.IsNullOrWhiteSpace(key))
        {
            request.Headers.TryAddWithoutValidation("X-Api-Key", key);
        }
    }

    private static HttpRequestMessage CreateHttpRequest(EventRoute route, string payload)
    {
        var method = route.HttpMethod.ToUpperInvariant() switch
        {
            "POST" => HttpMethod.Post,
            "PUT" => HttpMethod.Put,
            "PATCH" => HttpMethod.Patch,
            "DELETE" => HttpMethod.Delete,
            "GET" => HttpMethod.Get,
            _ => throw new NotSupportedException($"HTTP method {route.HttpMethod} not supported")
        };

        var request = new HttpRequestMessage(method, route.TargetEndpoint)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json")
        };

        foreach (var header in route.GetHeaders())
        {
            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return request;
    }

    public async Task<int> GetRouteCountAsync(string? eventType = null, CancellationToken cancellationToken = default)
    {
        return await _routeRepository.GetRouteCountAsync(eventType, cancellationToken);
    }

    public async Task RefreshRoutesAsync(CancellationToken cancellationToken = default)
    {
        await _routeRepository.RefreshCacheAsync(cancellationToken);
    }
}