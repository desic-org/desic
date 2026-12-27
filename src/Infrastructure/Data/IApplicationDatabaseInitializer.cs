namespace Desic.Infrastructure.Data;

// for a database with users: creates it with the user of the migrations, and gives the api access to it; used by the ApplicationDatabaseUpdater
// optional, because only SQL Server has one; both parts can be repeated, and finish what an earlier run didn't
public interface IApplicationDatabaseInitializer
{
    // before migrating: as the administrator of the server, and without one only checks that the user of the migrations can sign in
    Task InitializeAsync(CancellationToken cancellationToken = default);

    // after migrating: as the user of the migrations
    Task GrantAccessAsync(CancellationToken cancellationToken = default);
}
