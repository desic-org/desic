using Desic.AppHost;
using Desic.Infrastructure.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using ApplicationDatabaseConfigKeys = Desic.Infrastructure.Data.Providers.ApplicationDatabaseConfigKeys;

var builder = DistributedApplication.CreateBuilder(args);

var dbProvider = builder.Configuration.GetValue<string>("DbProvider") ?? throw new InvalidOperationException("DbProvider could not be determined from configuration");
IResourceBuilder<IResourceWithConnectionString>? database = null;
Func<CommandLineArgsCallbackContext, Task> callbackArgsDbUpdater;
Func<EnvironmentCallbackContext, Task> callbackEnvironmentApi;

var projectResourceDbUpdater = builder.AddDotnetProject("db-updater", "../Infrastructure.Tools.DbUpdater/Infrastructure.Tools.DbUpdater.csproj", options => options.ExcludeLaunchProfile = true)
    .WithEnvironment("DOTNET_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithEnvironment("DbProvider", dbProvider);

if (dbProvider == DbProviders.SqlServer)
{
    var passwordApi = builder.AddGeneratedSecret("sqlserver-password-api");
    var passwordInitialization = builder.AddGeneratedSecret("sqlserver-password-sa");
    var passwordMigrations = builder.AddGeneratedSecret("sqlserver-password-migrations");
    database = builder.AddSqlServer("sqlserver-resource", password: passwordInitialization);
    const string databaseName = "Desic";

    callbackArgsDbUpdater = async (c) =>
    {
        c.Args.Add($"--{ApplicationDatabaseConfigKeys.SqlServer.ConnectionString}={await GetConnectionString(userId: "migrations", databaseName: databaseName)}");
        c.Args.Add($"--{ApplicationDatabaseConfigKeys.SqlServer.ConnectionStringInitialization}={await GetConnectionString(userId: "sa")}");
    };

    callbackEnvironmentApi = async (c) =>
    {
        c.EnvironmentVariables.Add("ConnectionStrings__SqlServer", await GetConnectionString(userId: "api", databaseName: databaseName));
        c.EnvironmentVariables.Add(ConfigKeys.PasswordApi, passwordApi.Resource);
    };

    // without the password, which is passed as an environment variable of its own
    async Task<string> GetConnectionString(string userId, string databaseName = "")
    {
        var connectionString = await database.Resource.GetConnectionStringAsync().ConfigureAwait(false) ?? throw new InvalidOperationException("Could not resolve database connection string");
        var connectionStringBuilder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = databaseName, UserID = userId };
        connectionStringBuilder.Remove("Password");
        return connectionStringBuilder.ConnectionString;
    }

    projectResourceDbUpdater
        .WithEnvironment(ConfigKeys.PasswordApi, passwordApi)
        .WithEnvironment(ConfigKeys.PasswordInitialization, passwordInitialization)
        .WithEnvironment(ConfigKeys.PasswordMigrations, passwordMigrations)
        .WaitFor(database);
}
else if (dbProvider == DbProviders.Sqlite)
{
    database = builder.AddSqlite(DbProviders.Sqlite, databaseFileName: builder.Configuration.GetValue("Sqlite:DatabaseFileName", "desic.db"));

    callbackArgsDbUpdater = async (c) =>
    {
        var connectionString = await database.Resource.GetConnectionStringAsync().ConfigureAwait(false) ?? throw new InvalidOperationException("Could not resolve database connection string");
        c.Args.Add($"--ConnectionStrings:Sqlite={connectionString}");
    };

    callbackEnvironmentApi = async (c) =>
    {
        var connectionStringApi = await database.Resource.GetConnectionStringAsync().ConfigureAwait(false) ?? throw new InvalidOperationException("Could not resolve database connection string");
        c.EnvironmentVariables.Add("ConnectionStrings__Sqlite", connectionStringApi);
    };

    projectResourceDbUpdater.WaitFor(database);
}
else
{
    throw new InvalidOperationException($"Unsupported database provider: {dbProvider}");
}

projectResourceDbUpdater
    .WithArgs(callbackArgsDbUpdater);

var projectResourceApi = builder.AddDotnetProject("api", "../Api/Api.csproj")
    .WithEnvironment("DbProvider", dbProvider)
    .WithEnvironment(callbackEnvironmentApi)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithHttpHealthCheck("/v1/healthz/ready") // resources waiting for the api (e.g. bff) wait until it reports ready, not just started
    .WaitFor(database)
    .WaitForCompletion(projectResourceDbUpdater);

var projectResourceBff = builder.AddDotnetProject("bff", "../Bff/Bff.csproj")
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
    .WithEnvironment("Api__Address", projectResourceApi.GetEndpoint("https"))
    .WithHttpHealthCheck("/v1/healthz/ready")
    .WaitFor(projectResourceApi);

if (builder.Configuration.GetValue("Frontend:UseBuiltFiles", false)) // as when deployed, used by the end-to-end tests; requires npm run build
{
    projectResourceBff.WithEnvironment("ASPNETCORE_WEBROOT", Path.GetFullPath("../web/dist", builder.AppHostDirectory));
}
else
{
    var webResource = builder.AddViteApp(name: "web-resource", appDirectory: "../web")
        .WithUrlForEndpoint("http", url => url.DisplayLocation = UrlDisplayLocation.DetailsOnly) // open the frontend with the url of the bff, signing in doesn't work otherwise
        .WithNpm();

    projectResourceBff
        .WithEnvironment("Frontend__Address", webResource.GetEndpoint("http"))
        .WaitFor(webResource);
}

// the end-to-end tests choose free ports, so that they can run next to another AppHost
if (builder.Configuration.GetValue<int?>("Bff:Port") is int bffPort)
{
    projectResourceApi.WithEndpoint("https", x => x.Port = null).WithEndpoint("http", x => x.Port = null);
    projectResourceBff.WithEndpoint("https", x => x.Port = bffPort);
}

builder.AddDevelopmentKeycloak(api: projectResourceApi, bff: projectResourceBff, dbUpdater: projectResourceDbUpdater);

await builder.Build().RunAsync();
