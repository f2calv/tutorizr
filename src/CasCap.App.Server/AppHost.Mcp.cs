using ModelContextProtocol.AspNetCore;

namespace CasCap;

public static partial class AppHost
{
    private static void AddMcp(WebApplicationBuilder builder, HashSet<string> enabledFeatures)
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
}
