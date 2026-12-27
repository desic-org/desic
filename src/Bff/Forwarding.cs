using Microsoft.AspNetCore.Authentication;
using Microsoft.Net.Http.Headers;
using System.Net.Http.Headers;
using Yarp.ReverseProxy.Transforms;

namespace Desic.Bff;

internal static class Forwarding
{
    internal const string ConfigKeyApiAddress = "Api:Address";

    // sends requests of signed in users to the api, with their access token instead of the cookie
    internal static void MapApi(this WebApplication app)
    {
        var address = app.Configuration[ConfigKeyApiAddress];
        if (string.IsNullOrWhiteSpace(address)) throw new InvalidOperationException($"Required configuration value is null or empty: {ConfigKeyApiAddress}");

        app.MapForwarder($"{Paths.Api}/{{**path}}", address, context =>
        {
            context.AddPathRemovePrefix(Paths.Api);
            context.AddRequestHeaderRemove(HeaderNames.Cookie);
            context.AddRequestHeaderRemove(HeaderNames.AcceptEncoding); // so that the api doesn't compress its answers either, see Frontend
            context.AddRequestTransform(async transform =>
            {
                var accessToken = await transform.HttpContext.GetTokenAsync(AccessTokenRenewal.AccessTokenName);
                transform.ProxyRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            });
            // the api's links are paths (e.g. /v1/users/{id}), which are below another path here
            context.AddResponseTransform(transform =>
            {
                var headers = transform.HttpContext.Response.Headers;
                if (headers.Location.ToString() is ['/', ..] location) headers.Location = Paths.Api + location;
                return ValueTask.CompletedTask;
            });
        }).RequireAuthorization();
    }
}
