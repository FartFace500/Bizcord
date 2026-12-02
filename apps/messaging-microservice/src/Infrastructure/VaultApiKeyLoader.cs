using System.Net;
using System.Text.Json;

namespace Bizcord.Messaging.Infrastructure;

/// <summary>
/// Loads <c>ApiKey</c> from Vault KV v2 (<c>secret/messaging</c>) when <c>VAULT_TOKEN</c> is set.
/// Falls back to <c>ChannelService:ApiKey</c> for local runs and tests without Vault.
/// </summary>
public static class VaultApiKeyLoader
{
    public static async Task<string?> ResolveApiKeyAsync(IConfiguration configuration, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        var fromConfig = configuration["ChannelService:ApiKey"];
        var address = configuration["VAULT_ADDR"] ?? configuration["Vault:Address"];
        var token = configuration["VAULT_TOKEN"] ?? configuration["Vault:Token"];

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(address))
        {
            logger?.LogInformation("Vault is not configured; using ChannelService:ApiKey from configuration if present.");
            return string.IsNullOrWhiteSpace(fromConfig) ? null : fromConfig;
        }

        var secretPath = configuration["Vault:SecretPath"] ?? "secret/data/messaging";

        using var client = new HttpClient
        {
            BaseAddress = new Uri(address.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(5)
        };
        client.DefaultRequestHeaders.Add("X-Vault-Token", token);

        using var response = await client.GetAsync($"v1/{secretPath.TrimStart('/')}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.Forbidden)
            throw new InvalidOperationException("Vault denied access: check token, TTL and policy.");

        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var apiKey = document.RootElement
            .GetProperty("data").GetProperty("data")
            .GetProperty("ApiKey").GetString();

        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Vault secret ApiKey is missing or empty.");

        logger?.LogInformation("Vault secret ApiKey loaded successfully (value not logged).");
        return apiKey;
    }
}
