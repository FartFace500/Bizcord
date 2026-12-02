using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Bizcord.Messaging.Tests.Support;

namespace Bizcord.Messaging.Tests.Api;

public class GraphQlMessageTests : IClassFixture<MessagingApiFactory>
{
    private readonly HttpClient _client;

    public GraphQlMessageTests(MessagingApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task PostMessage_ThenMessageAndMessages_Work()
    {
        var channelId = Guid.NewGuid();
        var authorId = Guid.NewGuid();

        var post = await SendGraphQl("""
            mutation($channelId: UUID!, $authorId: UUID!, $content: String!) {
              postMessage(input: { channelId: $channelId, authorId: $authorId, content: $content }) {
                messageId
                content
              }
            }
            """, new { channelId, authorId, content = "Hello GraphQL" });

        post.StatusCode.Should().Be(HttpStatusCode.OK);
        using var postDoc = JsonDocument.Parse(await post.Content.ReadAsStringAsync());
        postDoc.RootElement.TryGetProperty("errors", out _).Should().BeFalse();
        var messageId = postDoc.RootElement.GetProperty("data").GetProperty("postMessage").GetProperty("messageId").GetGuid();

        var getOne = await SendGraphQl("""
            query($id: UUID!) {
              message(id: $id) { messageId content }
            }
            """, new { id = messageId });

        getOne.StatusCode.Should().Be(HttpStatusCode.OK);
        using var getDoc = JsonDocument.Parse(await getOne.Content.ReadAsStringAsync());
        getDoc.RootElement.GetProperty("data").GetProperty("message").GetProperty("content").GetString()
            .Should().Be("Hello GraphQL");

        var list = await SendGraphQl("""
            query {
              messages { messageId content }
            }
            """);

        list.StatusCode.Should().Be(HttpStatusCode.OK);
        using var listDoc = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        listDoc.RootElement.GetProperty("data").GetProperty("messages").EnumerateArray()
            .Select(e => e.GetProperty("messageId").GetGuid())
            .Should().Contain(messageId);
    }

    private Task<HttpResponseMessage> SendGraphQl(string query, object? variables = null)
    {
        var payload = variables is null
            ? JsonSerializer.Serialize(new { query })
            : JsonSerializer.Serialize(new { query, variables });
        var content = new StringContent(payload, Encoding.UTF8, "application/json");
        return _client.PostAsync("/graphql", content);
    }
}
