namespace CasCap.Services;

/// <summary>Explains why a request to the Agent Runtime failed.</summary>
public static class RuntimeFailure
{
    /// <summary>Describes the HTTP status, or the kinds of connection error when no response arrived.</summary>
    /// <remarks>Uses error type names only, because their messages can contain addresses or response text.</remarks>
    /// <param name="error">The failed request.</param>
    public static string Describe(HttpRequestException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        if (error.StatusCode is { } status)
            return $"The runtime returned HTTP {(int)status}.";

        var causes = new List<string>();
        if (error.HttpRequestError != HttpRequestError.Unknown)
            causes.Add(error.HttpRequestError.ToString());
        for (var inner = error.InnerException; inner is not null; inner = inner.InnerException)
            causes.Add(inner.GetType().Name);
        var details = causes.Count == 0 ? "unknown cause" : string.Join(" > ", causes.Distinct());
        return $"No response from the runtime ({details}). Check the network, any VPN and the runtime address.";
    }
}
