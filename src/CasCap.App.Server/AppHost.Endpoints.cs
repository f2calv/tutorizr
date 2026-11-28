using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;

namespace CasCap;

public static partial class AppHost
{
    private static void MapEndpoints(WebApplication app, AppConfig appConfig, HashSet<string> enabledFeatures)
    {
        app.UseCasCapRequestLogging();
        app.UseAuthentication();
        app.UseAuthorization();

        MapMcp(app, appConfig, enabledFeatures);

        app.MapHealthChecks("/healthz").AllowAnonymous();
        foreach (var probeType in Enum.GetValues<KubernetesProbeTypes>())
        {
            if (probeType is KubernetesProbeTypes.None)
                continue;

            var tag = probeType.GetDescription();
            app.MapHealthChecks($"/healthz/{tag}", new HealthCheckOptions
            {
                Predicate = healthCheck => healthCheck.Tags.Contains(tag)
            }).AllowAnonymous();
        }
    }
}
