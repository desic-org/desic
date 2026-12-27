using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Desic.AppHost;

// a local identity provider with predefined users (Keycloak/desic-realm.json), which is recreated every time the AppHost starts
// the users are public and one of them is an administrator, so it must never be deployed
public static class DevelopmentKeycloak
{
    private const int DefaultPort = 8443; // always the same, because it's part of the issuer, which identifies the logins in the database; only the end-to-end tests set another one
    private const string AdministratorSubject = "5f0c3a52-6d0e-4b5b-9a53-0d6f0e5d1a01"; // the id of the developer user in desic-realm.json

    public static void AddDevelopmentKeycloak<TApi, TBff, TDbUpdater>(this IDistributedApplicationBuilder builder, IResourceBuilder<TApi> api, IResourceBuilder<TBff> bff, IResourceBuilder<TDbUpdater> dbUpdater)
        where TApi : IResourceWithEnvironment
        where TBff : IResourceWithEndpoints, IResourceWithEnvironment, IResourceWithWaitSupport
        where TDbUpdater : IResourceWithEnvironment
    {
        if (!builder.ExecutionContext.IsRunMode || !builder.Environment.IsDevelopment()) return;

        var port = builder.Configuration.GetValue("Keycloak:Port", DefaultPort);
        var issuer = $"https://localhost:{port}/realms/desic";

        var bffClientSecret = builder.AddGeneratedSecret("keycloak-bff-client-secret");
        var usersPassword = builder.AddGeneratedSecret("keycloak-users-password");

        var keycloak = builder.AddKeycloak("keycloak", port: port)
            .WithEnvironment("DESIC_BFF_ADDRESS", bff.Resource.GetEndpoint("https", KnownNetworkIdentifiers.LocalhostNetwork)) // as the browser sees it, not the container
            .WithEnvironment("DESIC_BFF_CLIENT_SECRET", bffClientSecret) // these are filled in by keycloak when it imports desic-realm.json
            .WithEnvironment("DESIC_USERS_PASSWORD", usersPassword)
            .WithRealmImport("./Keycloak");

        // tokens of create-dev-token.ps1 remain valid as well; the api doesn't wait for keycloak because those work without it
        api.WithEnvironment("Authentication__Schemes__Bearer__Authority", issuer);

        // the client in desic-realm.json
        bff.WithEnvironment("Authentication__Schemes__OpenIdConnect__Authority", issuer)
            .WithEnvironment("Authentication__Schemes__OpenIdConnect__ClientId", "desic-bff")
            .WithEnvironment("Authentication__Schemes__OpenIdConnect__ClientSecret", bffClientSecret)
            .WaitFor(keycloak);

        // sign in as the same user as with the default token of create-dev-token.ps1
        dbUpdater
            .WithEnvironment("Databases__Application__Seeding__Administrator__AdditionalLogins__0__Issuer", issuer)
            .WithEnvironment("Databases__Application__Seeding__Administrator__AdditionalLogins__0__Subject", AdministratorSubject);
    }
}
