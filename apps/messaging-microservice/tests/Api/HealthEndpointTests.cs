using System.Net;
using Bizcord.Messaging.Tests.Support;

namespace Bizcord.Messaging.Tests;

public class HealthEndpointTests : IClassFixture<MessagingApiFactory>
{
    private readonly HttpClient _client;

    public HealthEndpointTests(MessagingApiFactory factory)
        => _client = factory.CreateClient();

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
