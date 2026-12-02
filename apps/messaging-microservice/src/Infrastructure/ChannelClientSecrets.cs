namespace Bizcord.Messaging.Infrastructure;

/// <summary>Secrets used when Messaging calls Channel. Prefer loading ApiKey from Vault at startup.</summary>
public sealed class ChannelClientSecrets
{
    public string? ApiKey { get; init; }
}
