namespace CasCap.Tests.Integration;

/// <summary>Exercises full application bootstrap only with explicit operator authorization for its providers.</summary>
[Trait("Category", "Integration")]
[Trait("Category", "Live")]
public sealed class AppHostTests
{
    /// <summary>Gets whether the operator has opted into configuration loading and possible live provider access.</summary>
    public static bool LiveBootstrapEnabled =>
        string.Equals(Environment.GetEnvironmentVariable("TUTORIZR_RUN_LIVE_BOOTSTRAP_TESTS"), "1", StringComparison.Ordinal);

    [Fact(Skip = "Live bootstrap requires explicit provider authorization and TUTORIZR_RUN_LIVE_BOOTSTRAP_TESTS=1.",
        SkipUnless = nameof(LiveBootstrapEnabled))]
    [Trait("Category", "Hosting")]
    public async Task RunAsync_InvalidRemoteCacheReturnsFailure()
    {
        const string connectionStringVariable = "CasCap__CachingConfig__RemoteCacheConnectionString";
        var previousConnectionString = Environment.GetEnvironmentVariable(connectionStringVariable);
        Environment.SetEnvironmentVariable(connectionStringVariable, " ");

        try
        {
            var result = await AppHost.RunAsync([], typeof(AppHost).Assembly);

            Assert.Equal(1, result);
        }
        finally
        {
            Environment.SetEnvironmentVariable(connectionStringVariable, previousConnectionString);
        }
    }
}
