using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Observation.Api.Noaa;
using Observation.Api.Persistence;
using Observation.Api.Polling;
using Observation.Core;
using SpaceWeather.Contracts;
using SpaceWeather.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(json => ContractJson.Configure(json.JsonSerializerOptions));
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<ObservationDbContext>(
    options => options.UseNpgsql(builder.Configuration.GetConnectionString("Observation")));
builder.Services.AddScoped<IObservationRepository, ObservationRepository>();

builder.Services.AddOptions<NoaaOptions>()
    .Bind(builder.Configuration.GetSection("Noaa"))
    .Validate(options => options.IsValid(), "Noaa settings are not valid: BaseUrl must be a full address and the intervals positive.")
    .ValidateOnStart();
builder.Services.AddHttpClient<INoaaClient, NoaaSwpcClient>(
        (provider, http) => http.BaseAddress = provider.GetRequiredService<IOptions<NoaaOptions>>().Value.BaseUrl)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
    .AddStandardResilienceHandler();
builder.Services.AddScoped<ObservationIngestionService>();

// Hosted services start in this order, so the tables exist before the workers use them.
builder.Services.AddHostedService<DatabaseMigrator>();
builder.Services.AddMessaging<ObservationDbContext>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddHostedService<NoaaPollingWorker>();

var app = builder.Build();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
