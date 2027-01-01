using Microsoft.Identity.Client;
using System.Net.Http.Headers;

namespace CasCap.Services;

/// <summary>Adds the learner's delegated Agent Runtime token to each request.</summary>
/// <param name="tokenProvider">The learner's token provider.</param>
public sealed class BearerTokenHandler(MsalAccessTokenProvider tokenProvider) : DelegatingHandler
{
    private const string SignInUnreachable = "sign_in_unreachable";

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await tokenProvider.GetAccessTokenAsync(cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            // Otherwise callers would report an unreachable sign-in service as an unreachable runtime.
            throw new MsalClientException(SignInUnreachable, "The sign-in service could not be reached.", ex);
        }
    }
}
