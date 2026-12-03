using System.Text;
using Bizcord.Messaging.Domain;
using Bizcord.Messaging.GraphQL;
using Bizcord.Messaging.Infrastructure;
using Bizcord.Messaging.Saga;
using MessageClient.Configuration;
using MessageClient.Extension;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.IdentityModel.Tokens;
using Shared.Contracts.Sagas.FileAttachment;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHealthChecks();

var rabbitMqHost = builder.Configuration["RABBITMQ_HOST"] ?? "localhost";
builder.Services.AddRabbitMqMessageClient(
    new RabbitMqClientOptions { ConnectionString = $"host={rabbitMqHost}" },
    new MessageHandlerOptions { SubscriptionPrefix = "messaging" });

builder.Services.AddSingleton<IMessageRepository, InMemoryMessageRepository>();
builder.Services.AddSingleton<IFileAttachmentSagaStateRepository, InMemoryFileAttachmentSagaStateRepository>();
builder.Services.AddScoped<MessageService>();

builder.Services
    .AddGraphQLServer()
    .AddQueryType<MessageQueries>()
    .AddMutationType<MessageMutations>();


// File-attachment saga (week 46): orchestrator + simulated File/Quota/Channel collaborators.
builder.Services.AddMessageHandler<InitiateFileAttachmentSaga, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<TemporaryFileStored, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<TemporaryFileStoreFailed, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<QuotaReserved, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<QuotaRejected, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<AttachmentMessageCreated, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<AttachmentMessageFailed, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<ChannelActivityBumped, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<ChannelActivityBumpFailed, FileAttachmentSagaOrchestrator>();
builder.Services.AddMessageHandler<StoreTemporaryFile, SimulatedFileSharingHandler>();
builder.Services.AddMessageHandler<DeleteTemporaryFile, SimulatedFileSharingHandler>();
builder.Services.AddMessageHandler<ReserveQuota, SimulatedQuotaHandler>();
builder.Services.AddMessageHandler<ReleaseQuota, SimulatedQuotaHandler>();
builder.Services.AddMessageHandler<CreateAttachmentMessage, SimulatedMessagingStepHandler>();
builder.Services.AddMessageHandler<DeleteAttachmentMessage, SimulatedMessagingStepHandler>();
builder.Services.AddMessageHandler<BumpChannelActivity, SimulatedChannelActivityHandler>();
builder.Services.AddMessageHandler<RevertChannelActivity, SimulatedChannelActivityHandler>();

// Local Bizcord demo key shared with the local api-gateway clone. Not for real deployments.
var signingKey = builder.Configuration["AuthenticationProviderKey"]
    ?? "local-bizcord-demo-key-only-change-before-any-real-deployment-2026";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            NameClaimType = "sub",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();

using var startupLoggerFactory = LoggerFactory.Create(b => b.AddConsole());
var startupLogger = startupLoggerFactory.CreateLogger("VaultApiKeyLoader");
var channelApiKey = await VaultApiKeyLoader.ResolveApiKeyAsync(builder.Configuration, startupLogger);
builder.Services.AddSingleton(new ChannelClientSecrets { ApiKey = channelApiKey });

// Optional channel check (ChannelService:BaseUrl / ChannelService__BaseUrl).
// Timeouts, retries and the circuit breaker live on this HttpClient — not in the controller.
builder.Services.AddHttpClient(nameof(HttpChannelDirectory))
    .ConfigureHttpClient(client =>
    {
        // Let the resilience pipeline own timeouts (avoid fighting HttpClient.Timeout).
        client.Timeout = Timeout.InfiniteTimeSpan;
    })
    .AddStandardResilienceHandler(options =>
    {
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
        options.Retry.MaxRetryAttempts = 2;
        options.Retry.Delay = TimeSpan.FromMilliseconds(100);
        options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
        options.CircuitBreaker.FailureRatio = 0.5;
        options.CircuitBreaker.MinimumThroughput = 5;
        options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(15);
    });

builder.Services.AddSingleton<IChannelDirectory>(sp =>
{
    var baseUrl = sp.GetRequiredService<IConfiguration>()["ChannelService:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl))
        return new AllowAllChannelDirectory();

    var http = sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(HttpChannelDirectory));
    http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    var secrets = sp.GetRequiredService<ChannelClientSecrets>();
    return new HttpChannelDirectory(http, secrets);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapGraphQL();

app.Run();

public partial class Program { }
