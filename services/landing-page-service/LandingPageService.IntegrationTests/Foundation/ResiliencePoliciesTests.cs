// filepath: LandingPageService.IntegrationTests/Foundation/ResiliencePoliciesTests.cs
// purpose:  0T.4 - verifies the three Portfolio.Resilience policies are registered

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Resilience.Abstractions;

namespace LandingPageService.IntegrationTests.Foundation;

/// <summary>0T.4 - the three named resilience policies resolve from DI.</summary>
public sealed class ResiliencePoliciesTests : IntegrationTestBase
{
    [Fact]
    public void Executor_resolves()
    {
        var executor = Factory.Services.GetService<IResilienceExecutor>();

        executor.Should().NotBeNull();
    }

    [Fact]
    public void Registry_contains_the_three_named_policies()
    {
        var registry = Factory.Services.GetRequiredService<IResiliencePolicyRegistry>();

        registry.KnownPolicies.Should().Contain("neon-database");
        registry.KnownPolicies.Should().Contain("notification-outbox");
        registry.KnownPolicies.Should().Contain("imagekit-api");
    }
}
