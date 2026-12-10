namespace CasCap;

public static partial class AppHost
{
    private static void AddFeatures(
        WebApplicationBuilder builder,
        HashSet<string> enabledFeatures
    )
    {
        if (!enabledFeatures.Contains(FeatureNames.Comms))
            return;

        builder.Services.AddComms(builder.Configuration);
        builder.Services.AddCommsAgent().AddAgentRuntimeAzureAuthentication(builder.Configuration);
    }

    private static void AddBackgroundFeatures(
        WebApplicationBuilder builder,
        HashSet<string> enabledFeatures
    ) =>
        builder.Services.AddFeatureFlagService(enabledFeatures, addApplicationMetadataService: true);
}
