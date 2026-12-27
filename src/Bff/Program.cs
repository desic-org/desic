using Desic.Bff;

var builder = WebApplication.CreateBuilder(args);

var httpsRedirectionEnabled = builder.Configuration.GetValue("HttpsRedirection:Enabled", true);

builder.AddServiceDefaults();

builder.Services.AddProblemDetails();
builder.Services.AddHttpForwarder();
builder.Services.AddBffAuthentication();
builder.Services.AddFrontendCompression();

var app = builder.Build();

app.UseSecurityHeaders();

app.UseExceptionHandler();

app.UseStatusCodePages(); // problem details body for otherwise empty error responses, as in the api

app.MapDefaultEndpoints();

if (httpsRedirectionEnabled) // disable when tls is terminated before the app (e.g. reverse proxy / ingress)
{
    app.UseHttpsRedirection();
}

app.UseFrontendFiles();

app.UseAuthentication(); // also handles the requests coming back from the identity provider, which are cross-site and so must not reach the next check

app.UseCrossSiteRequestProtection();

app.UseAuthorization();

app.MapSessionEndpoints();

app.MapApi();

app.MapFrontend();

await app.RunAsync();
