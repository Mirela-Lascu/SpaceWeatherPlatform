using Assessment.Api.Messaging;
using Assessment.Api.Observations;
using Assessment.Api.Persistence;
using Assessment.Api.Security;
using Assessment.Core;
using Assessment.Core.Prediction;
using Assessment.Core.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SpaceWeather.Contracts;
using SpaceWeather.Contracts.Events;
using SpaceWeather.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(json => ContractJson.Configure(json.JsonSerializerOptions));
builder.Services.AddHealthChecks();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddOptions<AdminOptions>()
    .Bind(builder.Configuration.GetSection("Admin"))
    .Validate(options => !string.IsNullOrWhiteSpace(options.Key), "The setting Admin:Key is missing.")
    .ValidateOnStart();
builder.Services.AddScoped<AdminKeyFilter>();

builder.Services.AddDbContext<AssessmentDbContext>(
    options => options.UseNpgsql(builder.Configuration.GetConnectionString("Assessment")));
builder.Services.AddScoped<IAssessmentRepository, AssessmentRepository>();

builder.Services.AddOptions<ObservationOptions>()
    .Bind(builder.Configuration.GetSection("Observation"))
    .Validate(options => options.IsValid(), "The setting Observation:BaseUrl must be a full http or https address.")
    .ValidateOnStart();
builder.Services.AddHttpClient<IObservationClient, ObservationApiClient>(
        (provider, http) => http.BaseAddress = provider.GetRequiredService<IOptions<ObservationOptions>>().Value.BaseUrl)
    .AddStandardResilienceHandler();

// The storm rules. Another prediction model would replace only the predictor.
builder.Services.AddOptions<SolarWindLimits>()
    .Bind(builder.Configuration.GetSection("SolarWindRule"))
    .Validate(limits => limits.IsValid(), "The settings in SolarWindRule are not valid.")
    .ValidateOnStart();
builder.Services.AddSingleton(provider => provider.GetRequiredService<IOptions<SolarWindLimits>>().Value);
builder.Services.AddSingleton<IStormPredictor, NoaaForecastPredictor>();
builder.Services.AddSingleton<IStormRule, ObservedKpRule>();
builder.Services.AddSingleton<IStormRule, PredictedKpRule>();
builder.Services.AddSingleton<IStormRule, SolarWindRule>();
builder.Services.AddSingleton<IStormRule, NoaaWarningRule>();
builder.Services.AddSingleton<StormAssessor>();
builder.Services.AddScoped<AssessmentService>();
builder.Services.AddScoped<DrillService>();

// Hosted services start in this order, so the tables exist before the workers use them.
builder.Services.AddHostedService<DatabaseMigrator>();
builder.Services.AddMessaging<AssessmentDbContext>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddMessageConsumer(
    "assessment", handlers => handlers.Handle<ObservationsRecorded, ObservationsRecordedHandler>());

var app = builder.Build();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
