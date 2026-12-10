using CasCap.AgentRuntime.Contracts.V1;
using Microsoft.Identity.Client;
using System.Text.Json;

namespace CasCap.Services;

/// <summary>Polls runtime-owned metadata while a call is active; failures are visible without interrupting voice.</summary>
public sealed class ToolActivityMonitor(ToolActivityLog log, TimeProvider timeProvider)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private CancellationTokenSource? _cancellation;
    private Task _observation = Task.CompletedTask;

    /// <summary>Starts an owned observation whose resources are released when the call ends.</summary>
    public void Start(Func<CancellationToken, Task<RealtimeToolActivityResponse?>> read)
    {
        if (_cancellation is not null)
            throw new InvalidOperationException("Tool activity is already being observed.");
        _cancellation = new CancellationTokenSource();
        _observation = FollowAsync(read, _cancellation.Token);
    }

    /// <summary>
    /// Releases the observer and attempts hang-up once, even when observation failed unexpectedly.
    /// Unexpected observer failures still propagate after the hang-up attempt.
    /// </summary>
    public async Task<RealtimeCallSummaryResponse?> EndAsync(Func<Task<RealtimeCallSummaryResponse?>> hangUp)
    {
        var cancellation = _cancellation;
        var observation = _observation;
        _cancellation = null;
        _observation = Task.CompletedTask;
        RealtimeCallSummaryResponse? summary;
        try
        {
            if (cancellation is not null)
            {
                try
                {
                    await cancellation.CancelAsync();
                }
                finally
                {
                    try
                    {
                        await observation;
                    }
                    finally
                    {
                        cancellation.Dispose();
                    }
                }
            }
        }
        finally
        {
            summary = await hangUp();
        }
        return summary;
    }

    /// <summary>Observes the current call until completion, cancellation or an explicitly reported diagnostic failure.</summary>
    public async Task FollowAsync(
        Func<CancellationToken, Task<RealtimeToolActivityResponse?>> read, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var response = await ReadAsync(read, cancellationToken);
                if (response is null || response.Completed)
                    return;
                await Task.Delay(PollInterval, timeProvider, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Ending the call cancels and awaits monitoring before fetching its final snapshot.
        }
    }

    /// <summary>Fetches a final snapshot after hang-up with the same bounded request and visible failures.</summary>
    public async Task<RealtimeToolActivityResponse?> ReadAsync(
        Func<CancellationToken, Task<RealtimeToolActivityResponse?>> read, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            var response = await read(timeout.Token);
            if (response is null)
                log.SetStatus("Tool activity is unavailable, expired, or not owned by this login. No execution outcome is inferred.");
            else
                log.Apply(response);
            return response;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            log.SetStatus("Tool activity request timed out. Voice is unaffected; activity may be incomplete.");
            return null;
        }
        catch (MsalException)
        {
            log.SetStatus("Tool activity authentication failed. Voice is unaffected; activity may be incomplete.");
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException)
        {
            log.SetStatus("Could not read runtime tool activity. Voice is unaffected; activity may be incomplete.");
            return null;
        }
    }
}
