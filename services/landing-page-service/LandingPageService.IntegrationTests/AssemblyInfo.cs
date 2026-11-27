// filepath: LandingPageService.IntegrationTests/AssemblyInfo.cs
// purpose:  Disables xUnit test parallelization - integration tests share process env vars

using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
