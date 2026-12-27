using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Net.Http.Headers;
using System.IO.Compression;
using Yarp.ReverseProxy.Transforms;

namespace Desic.Bff;

// during development the frontend comes from the vite dev server (when its address is set), otherwise from the built files in wwwroot
internal static class Frontend
{
    internal const string ConfigKeyAddress = "Frontend:Address";

    private const string AssetsPath = "/assets"; // the scripts and styles, nearly everything that is downloaded

    private static readonly StaticFileOptions _fileOptions = new() { OnPrepareResponse = context => SetCacheHeaders(context.Context) };

    internal static bool UsesFrontendDevServer(this WebApplication app) => GetDevServerAddress(app) != null;

    // EnableForHttps stays off, so that nothing else is compressed with https; static files are anyway (StaticFileOptions.HttpsCompression)
    internal static void AddFrontendCompression(this IServiceCollection services)
    {
        services.AddResponseCompression(options => options.Providers.Add<GzipCompressionProvider>()); // not brotli: at this level it isn't smaller, and needs about 10 MB of memory for each download
        services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Optimal);
    }

    // the files are public, so add this before authentication
    internal static void UseFrontendFiles(this WebApplication app)
    {
        if (app.UsesFrontendDevServer()) return;

        // only this path, which has nothing but public files: the size of a compressed answer can reveal secrets in it (https://breachattack.com), so never compress the answers of the api
        app.UseWhen(context => context.Request.Path.StartsWithSegments(AssetsPath), assets => assets.UseResponseCompression());
        app.UseStaticFiles(_fileOptions);
    }

    internal static void MapFrontend(this WebApplication app)
    {
        if (GetDevServerAddress(app) is { } address)
        {
            app.MapForwarder("/{**path}", address, context => context.AddRequestHeaderRemove(HeaderNames.Cookie));
        }
        else
        {
            app.MapFallbackToFile("index.html", _fileOptions); // any path without a file extension, so the frontend can have its own paths
        }
    }

    private static string? GetDevServerAddress(WebApplication app) => app.Configuration[ConfigKeyAddress] is { } address && !string.IsNullOrWhiteSpace(address) ? address : null;

    private static void SetCacheHeaders(HttpContext context)
    {
        var headers = context.Response.Headers;
        // vite puts a hash of the content in the file names in assets, so these never change; the browser has to check the others (e.g. index.html) for a new version
        var isAsset = context.Request.Path.StartsWithSegments(AssetsPath);
        headers.CacheControl = isAsset ? "public, max-age=31536000, immutable" : "no-cache";
        if (isAsset) headers.Vary = HeaderNames.AcceptEncoding; // also when not compressed, otherwise a cache in between keeps that one for everyone
    }
}
