using Desic.Application.Common.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Desic.Api.Common;

internal static class AuthenticationExtensions
{
    // for endpoints that need a valid access token but not a registered user (i.e. registering, and the suggestion of a username for it)
    internal const string ValidTokenPolicy = "ValidToken";

    internal const string ConfigurationInvalidMessage = "Authentication is not configured: Authentication:Schemes:Bearer requires at least one audience (ValidAudience or ValidAudiences) and either Authority (the identity provider) or an issuer (ValidIssuer or ValidIssuers)";

    // access tokens (jwt) are issued by an external identity provider and only validated here
    // the framework binds the settings from the configuration section Authentication:Schemes:Bearer, so changing providers is a configuration change
    internal static IServiceCollection AddApiAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false; // keep the token's own claim names (e.g. "sub")
                // the framework's configuration binding turns these off when no issuer/audience is listed, which would accept tokens meant for other apps or tenants
                options.TokenValidationParameters.ValidateAudience = true;
                options.TokenValidationParameters.ValidateIssuer = true;
            });

        // fail at startup instead of rejecting every request
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Validate(HasAudienceAndIssuer, ConfigurationInvalidMessage)
            .ValidateOnStart();

        services.AddOptions<ExternalIdentityOptions>().BindConfiguration(ExternalIdentityOptions.SectionName);
        services.AddSingleton<IExternalIdentityReader, ExternalIdentityReader>();

        services.AddScoped<CurrentUserAccessor>();
        services.Replace(ServiceDescriptor.Scoped<ICurrentActor>(provider => provider.GetRequiredService<CurrentUserAccessor>())); // audit values record the calling user
        services.AddScoped<IAuthorizationHandler, RegisteredUserAuthorizationHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthorizationResultHandler>();

        // everything requires a valid token of a registered user unless it explicitly allows anonymous access or uses another policy;
        // also the default policy, so adding a plain [Authorize] doesn't lower the requirements. named policies replace it, so they need to include RegisteredUserRequirement
        var registeredUserPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().AddRequirements(new RegisteredUserRequirement()).Build();
        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(registeredUserPolicy)
            .SetFallbackPolicy(registeredUserPolicy)
            .AddPolicy(ValidTokenPolicy, policy => policy.RequireAuthenticatedUser());

        return services;
    }

    private static bool HasAudienceAndIssuer(JwtBearerOptions options)
    {
        var parameters = options.TokenValidationParameters;
        return HasValue(parameters.ValidAudience, parameters.ValidAudiences)
            && (!string.IsNullOrWhiteSpace(options.Authority) || HasValue(parameters.ValidIssuer, parameters.ValidIssuers));
    }

    private static bool HasValue(string? value, IEnumerable<string>? values)
        => !string.IsNullOrWhiteSpace(value) || values?.Any(x => !string.IsNullOrWhiteSpace(x)) == true;
}
