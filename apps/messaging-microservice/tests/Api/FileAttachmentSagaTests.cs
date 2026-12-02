using System.Net;
using System.Net.Http.Json;
using Bizcord.Messaging.Controllers;
using Bizcord.Messaging.Domain;
using Bizcord.Messaging.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace Bizcord.Messaging.Tests.Api;

public class FileAttachmentSagaTests : IClassFixture<MessagingApiFactory>
{
    private readonly MessagingApiFactory _factory;
    private readonly HttpClient _client;

    public FileAttachmentSagaTests(MessagingApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task WithAttachment_HappyPath_CompletesAndPersistsMessage()
    {
        var response = await _client.PostAsJsonAsync("/api/messages/with-attachment", ValidBody());
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var accepted = await response.Content.ReadFromJsonAsync<FileAttachmentSagaAcceptedDto>();
        var status = await WaitForTerminalAsync(accepted!.SagaId);

        status.IsCompleted.Should().BeTrue();
        status.IsFailed.Should().BeFalse();
        status.FileStored.Should().BeTrue();
        status.QuotaReserved.Should().BeTrue();
        status.MessageCreated.Should().BeTrue();
        status.ChannelUpdated.Should().BeTrue();
        status.MessageId.Should().NotBeNull();

        var get = await _client.GetAsync($"/api/messages/{status.MessageId}");
        get.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WithAttachment_QuotaFailure_CompensatesFileAndLeavesNoMessage()
    {
        var response = await _client.PostAsJsonAsync("/api/messages/with-attachment",
            ValidBody(simulateFailureAt: "quota"));
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var accepted = await response.Content.ReadFromJsonAsync<FileAttachmentSagaAcceptedDto>();
        var status = await WaitForTerminalAsync(accepted!.SagaId);

        status.IsFailed.Should().BeTrue();
        status.IsCompleted.Should().BeFalse();
        status.FileStored.Should().BeTrue();
        status.QuotaReserved.Should().BeFalse();
        status.MessageCreated.Should().BeFalse();
        status.FailureReason.Should().Contain("quota");
        status.MessageId.Should().BeNull();
    }

    [Fact]
    public async Task WithAttachment_ChannelFailure_DeletesCompensatedMessage()
    {
        var response = await _client.PostAsJsonAsync("/api/messages/with-attachment",
            ValidBody(simulateFailureAt: "channel"));
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var accepted = await response.Content.ReadFromJsonAsync<FileAttachmentSagaAcceptedDto>();
        var status = await WaitForTerminalAsync(accepted!.SagaId);

        status.IsFailed.Should().BeTrue();
        status.MessageCreated.Should().BeTrue();
        status.ChannelUpdated.Should().BeFalse();
        status.MessageId.Should().NotBeNull();

        var get = await _client.GetAsync($"/api/messages/{status.MessageId}");
        get.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task WithAttachment_OversizedFile_RejectsQuotaWithoutSimulateFlag()
    {
        var response = await _client.PostAsJsonAsync("/api/messages/with-attachment",
            ValidBody(fileSizeBytes: 6_000_000));
        var accepted = await response.Content.ReadFromJsonAsync<FileAttachmentSagaAcceptedDto>();
        var status = await WaitForTerminalAsync(accepted!.SagaId);

        status.IsFailed.Should().BeTrue();
        status.FailureReason.Should().Contain("quota");
    }

    private static object ValidBody(string? simulateFailureAt = null, long fileSizeBytes = 12_000) => new
    {
        ChannelId = Guid.NewGuid(),
        AuthorId = Guid.NewGuid(),
        Content = "See attached",
        FileName = "notes.pdf",
        FileSizeBytes = fileSizeBytes,
        SimulateFailureAt = simulateFailureAt
    };

    private async Task<FileAttachmentSagaStatusDto> WaitForTerminalAsync(Guid sagaId)
    {
        // FakeMessageClient runs the chain inline; still poll briefly for clarity.
        for (var i = 0; i < 20; i++)
        {
            var response = await _client.GetAsync($"/api/sagas/file-attachment/{sagaId}");
            if (response.StatusCode == HttpStatusCode.OK)
            {
                var status = await response.Content.ReadFromJsonAsync<FileAttachmentSagaStatusDto>();
                if (status is { IsCompleted: true } or { IsFailed: true })
                    return status!;
            }

            await Task.Delay(50);
        }

        using var scope = _factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IFileAttachmentSagaStateRepository>();
        var state = await repo.GetById(sagaId);
        state.Should().NotBeNull("saga should have been created");
        return FileAttachmentSagaStatusDto.From(state!);
    }
}
