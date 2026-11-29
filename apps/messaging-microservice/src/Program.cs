using Bizcord.Messaging.Domain;
using Bizcord.Messaging.Infrastructure;
using MessageClient.Configuration;
using MessageClient.Extension;
using Microsoft.Extensions.Http.Resilience;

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
    return new HttpChannelDirectory(http);
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program { }
