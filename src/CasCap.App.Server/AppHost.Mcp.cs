using Microsoft.Net.Http.Headers;
using ModelContextProtocol.AspNetCore;

namespace CasCap;

public static partial class AppHost
{
    /// <summary>Registers learner and optional messaging tools for the MCP role.</summary>
    /// <param name="builder">Application builder.</param>
    /// <param name="enabledFeatures">Validated effective roles.</param>
    internal static void AddMcp(WebApplicationBuilder builder, HashSet<string> enabledFeatures)
    {
        if (!enabledFeatures.Contains(FeatureNames.Mcp))
            return;

        builder.Services.AddCasCapConfiguration<TutorConfig>();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<LearnerMcpContext>();
        builder.Services.AddScoped<ILearnerStore, RedisLearnerStore>();

        // Only explicitly listed tool types are exposed; stateless sessions need no affinity.
        var mcpBuilder = builder.Services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithTools<TutorMcpQueryService>();

        // The poll tools post to the chat group, so they exist only where Comms owns that group.
        if (enabledFeatures.Contains(FeatureNames.Comms))
            mcpBuilder.WithTools<MessagingMcpQueryService>();
    }

    /// <summary>Maps the enabled MCP endpoint with authorization and browser Origin rejection.</summary>
    /// <param name="app">Built application.</param>
    /// <param name="appConfig">Application route configuration.</param>
    /// <param name="enabledFeatures">Validated effective roles.</param>
    internal static void MapMcp(
        WebApplication app,
        AppConfig appConfig,
        HashSet<string> enabledFeatures
    )
    {
        if (!enabledFeatures.Contains(FeatureNames.Mcp))
            return;

        // Editor and runtime clients send no Origin; the SDK does not validate browser origins.
        app.MapGroup(appConfig.McpUrl)
            .AddEndpointFilter(async (context, next) =>
                context.HttpContext.Request.Headers.ContainsKey(HeaderNames.Origin)
                    ? Results.StatusCode(StatusCodes.Status403Forbidden)
                    : await next(context))
            .RequireAuthorization()
            .MapMcp();
    }
}
