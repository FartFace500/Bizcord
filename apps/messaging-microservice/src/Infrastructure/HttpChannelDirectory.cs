using System.Net;
using Bizcord.Messaging.Domain;

namespace Bizcord.Messaging.Infrastructure;

/// <summary>Checks channels with <c>GET {baseUrl}/api/channels/{id}</c> on the Channel Management service.</summary>
public class HttpChannelDirectory : IChannelDirectory
{
    private readonly HttpClient _http;

    public HttpChannelDirectory(HttpClient http, ChannelClientSecrets? secrets = null)
    {
        _http = http;
        if (!string.IsNullOrWhiteSpace(secrets?.ApiKey))
            _http.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", secrets.ApiKey);
    }

    public async Task<bool> ExistsAsync(Guid channelId, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync($"api/channels/{channelId}", cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Covers HttpRequestException, attempt timeouts, retries exhausted, and open circuit breaker.
            throw new ChannelServiceUnavailableException("The channel service could not be reached.", ex);
        }

        using (response)
        {
            return response.StatusCode switch
            {
                HttpStatusCode.OK => true,
                HttpStatusCode.NotFound => false,
                _ => throw new ChannelServiceUnavailableException(
                    $"The channel service answered {(int)response.StatusCode}.")
            };
        }
    }
}
