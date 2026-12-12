using Desic.Domain.Roles;
using Desic.Domain.UserIdentities;
using Desic.Domain.UserRoles;
using Desic.Infrastructure.Data;
using Desic.Infrastructure.Data.Providers;
using Desic.Infrastructure.Data.TestData.Users;
using Desic.Testing.Integration.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Data.Common;
using System.Net.Http.Headers;

namespace Desic.Testing.Integration.Hosting;

public class TestWebApplicationFactory<TProgram>(string connectionString, DbProvider dbProvider) : WebApplicationFactory<TProgram> where TProgram : class
{
    private readonly string _connectionString = connectionString;

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        LinkTestLogins(host.Services);
        return host;
    }

    // clients are authenticated (as TestUsers.User01Active, an administrator) by default
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Constants.TestEnvironmentName);

        foreach (var (key, value) in TestTokens.Configuration) builder.UseSetting(key, value);

        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.Single(d => d.ServiceType == typeof(IDbContextOptionsConfiguration<ApplicationDbContext>));

            services.Remove(dbContextDescriptor);

            var dbConnectionDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbConnection));
            if (dbConnectionDescriptor != null)
            {
                services.Remove(dbConnectionDescriptor);
            }

            services.AddApplicationDbContext(dbProvider: dbProvider.ToString(), connectionString: _connectionString);

            services.AddFakeLogging(); // lets tests read what the api logged (Services.GetFakeLogCollector())
        });
    }

    private static void LinkTestLogins(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (dbContext.UserIdentities.Any(x => x.Subject == TestTokens.SubjectActiveUser)) return; // the database is shared by the tests of a class
        dbContext.UserIdentities.AddRange(
            NewUserIdentity(TestTokens.SubjectActiveUser, TestUsers.User01Active.Id),
            NewUserIdentity(TestTokens.SubjectInactiveUser, TestUsers.User02Inactive.Id),
            NewUserIdentity(TestTokens.SubjectDeletedUser, TestUsers.User03DeletedInactive.Id));
        dbContext.UserRoles.Add(new UserRole { Id = dbContext.CreateSequentialGuid(), RoleId = SystemRoles.Administrator.Id, UserId = TestUsers.User01Active.Id });
        dbContext.SaveChanges();

        UserIdentity NewUserIdentity(string subject, Guid userId) => new() { Id = dbContext.CreateSequentialGuid(), Issuer = TestTokens.Issuer, Subject = subject, UserId = userId };
    }
}
