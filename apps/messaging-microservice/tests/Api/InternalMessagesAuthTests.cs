using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Bizcord.Messaging.Controllers;
using Bizcord.Messaging.Tests.Support;

namespace Bizcord.Messaging.Tests.Api;

public class InternalMessagesAuthTests : IClassFixture<MessagingApiFactory>
{
    private readonly MessagingApiFactory _factory;
    private readonly HttpClient _client;

    public InternalMessagesAuthTests(MessagingApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task InternalGet_Returns401_WithoutToken()
    {
        var id = await PostMessageAsync();

        var response = await _client.GetAsync($"/api/internal/messages/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task InternalGet_Returns403_WithMemberRole()
    {
        var id = await PostMessageAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/internal/messages/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.Member());

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task InternalGet_Returns200_WithInternalServiceRole()
    {
        var id = await PostMessageAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/internal/messages/{id}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.InternalService());

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<MessageDto>();
        body!.MessageId.Should().Be(id);
    }

    private async Task<Guid> PostMessageAsync()
    {
        var response = await _client.PostAsJsonAsync("/api/messages", new
        {
            ChannelId = Guid.NewGuid(),
            AuthorId = Guid.NewGuid(),
            Content = "internal auth fixture"
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<MessageDto>();
        return body!.MessageId;
    }
}
