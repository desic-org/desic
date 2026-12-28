using Desic.Api.BackgroundServices;
using Desic.Api.Common;
using Desic.Api.HealthChecks;
using Desic.Application;
using Desic.Application.SystemStatuses;
using Desic.Domain;
using Desic.Domain.SystemStatuses;
using Desic.Infrastructure;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Providers;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ModelBinding.Binders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using ServiceDefaults = Microsoft.Extensions.Hosting.Extensions;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

var dbProvider = config.GetValue("DbProvider", DbProviders.SqlServer);
var httpLoggingEnabled = config.GetValue("HttpLogging:Enabled", false);
var httpsRedirectionEnabled = config.GetValue("HttpsRedirection:Enabled", true);

builder.AddServiceDefaults();

// source: https://devblogs.microsoft.com/microsoft-frontier-company-engineering/next-level-clean-architecture-boilerplate/
builder.Services
    .AddDomain()
    .AddApplication()
    .AddInfrastructure();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddApiAuthentication();

builder.Services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
{
    // resolved lazily (when the options are first built) so hosts such as the functional tests can replace this registration
    var connectionString = dbProvider switch
    {
        DbProviders.SqlServer => config.GetSqlServerConnectionString(ConnectionStringType.Api),
        _ => config.GetConnectionString(dbProvider),
    };
    options.UseApplicationDbProvider(serviceProvider: serviceProvider, dbProvider: dbProvider, connectionString: connectionString);
    if (config.GetValue("Databases:Application:EnableSensitiveDataLogging", false))
    {
        options.EnableSensitiveDataLogging();
    }
});

builder.Services.AddHostedService<StartupBackgroundService>();
builder.Services.AddSingleton<StartupHealthCheck>();

// also determines the schemas in the OpenAPI document, so keep the options of the controllers (below) the same
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict; // numbers can't be sent as strings (which the OpenAPI document would otherwise allow everywhere)
});

// lowercase kebab-case paths (e.g. /v1/entity-types): the convention converts the route tokens, the option covers the rest of the paths in generated urls and the OpenAPI document
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllers(options =>
    {
        options.Conventions.Add(new RouteTokenTransformerConvention(new KebabCaseParameterTransformer()));
        // just before the one of the framework: first in the list it would also replace the one that reads headers, and a date in a header would be missing
        var index = options.ModelBinderProviders.IndexOf(options.ModelBinderProviders.OfType<DateTimeModelBinderProvider>().Single());
        options.ModelBinderProviders.Insert(index, new UtcDateTimeModelBinderProvider());
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.JsonSerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    });

builder.Services.AddHealthChecks()
    // not while the configuration says that the system is down: the database can be unavailable then, and an orchestrator would restart the api again and again
    .AddDbContextCheck<ApplicationDbContext>(tags: [ServiceDefaults.HealthCheckTagReady], customTestQuery: async (context, cancellationToken) =>
        context.GetService<IOptions<SystemStatusOptions>>().Value.Mode == SystemMode.Down || await context.Database.CanConnectAsync(cancellationToken))
    .AddCheck<StartupHealthCheck>("Startup", tags: [ServiceDefaults.HealthCheckTagReady]);

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.CreateSchemaReferenceId = OpenApiSchemaReferenceIds.Create;
    options.AddDocumentTransformer<OpenApiGeneralInformation>();
    options.AddDocumentTransformer<OpenApiBearerSecurity>();
    options.AddDocumentTransformer<OpenApiRequiredResponseProperties>();
    options.AddSchemaTransformer<OpenApiProblemResponses>();
    options.AddSchemaTransformer<OpenApiUtcDates>();
    options.AddSchemaTransformer<OpenApiValidationRules>();
    options.AddOperationTransformer<OpenApiOperationIds>();
    options.AddOperationTransformer<OpenApiPermissions>();
    options.AddOperationTransformer<OpenApiMediaTypes>();
    options.AddOperationTransformer<OpenApiCreatedResponses>();
    options.AddOperationTransformer<OpenApiETags>();
    options.AddOperationTransformer<OpenApiProblemResponses>();
    options.AddOperationTransformer<OpenApiSystemMode>(); // after the ones that can add responses
    options.AddOperationTransformer<OpenApiResponseOrdering>(); // last, since the others can add responses
});

if (httpLoggingEnabled)
{
    builder.Services.AddHttpLogging(logging =>
    {
        logging.LoggingFields = HttpLoggingFields.RequestPropertiesAndHeaders | HttpLoggingFields.ResponsePropertiesAndHeaders | HttpLoggingFields.Duration;
        logging.CombineLogs = true;
    });
}

var app = builder.Build();

// the configuration driven choices (the framework already logs the environment, content root and listening urls)
// a warning when the mode isn't normal, and always with the mode, since a setting with a misspelled name isn't an error, and maintenance relies on it
var systemMode = app.Services.GetRequiredService<IOptions<SystemStatusOptions>>().Value.Mode;
app.Logger.Log(systemMode == SystemMode.Normal ? LogLevel.Information : LogLevel.Warning, "Startup settings: system mode {SystemMode}, database provider {DbProvider}, http logging {HttpLoggingEnabled}, https redirection {HttpsRedirectionEnabled}", systemMode, dbProvider, httpLoggingEnabled, httpsRedirectionEnabled);

app.UseExceptionHandler();

app.UseStatusCodePages(); // problem details body for otherwise empty error responses (e.g. 401 and 403 from the authentication/authorization middleware)

app.MapDefaultEndpoints();

if (httpLoggingEnabled)
{
    app.UseHttpLogging();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "v1");
        options.EnablePersistAuthorization(); // keep the access token when the page is reloaded
    });
}

if (httpsRedirectionEnabled) // disable when tls is terminated before the app (e.g. reverse proxy / ingress), see the Dockerfile
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();

app.UseMiddleware<SystemModeMiddleware>();

app.UseAuthorization();

// the live and ready health check endpoints are mapped by MapDefaultEndpoints (ServiceDefaults)
app.MapHealthChecks($"{ServiceDefaults.HealthEndpointsBasePath}/report", new HealthCheckOptions
{
    ResponseWriter = ResponseWriter.Write
}).AllowAnonymous();

app.MapControllers();

await app.RunAsync();
