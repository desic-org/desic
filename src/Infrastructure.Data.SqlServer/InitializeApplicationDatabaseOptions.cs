namespace Desic.Infrastructure.Data.SqlServer;

// not a record, because its text would have the passwords
public sealed class InitializeApplicationDatabaseOptions
{
    public string? ApiPassword { get; init; } // null: the user of the api has to exist
    public required string ApiUserId { get; init; }
    public string? ConnectionStringInitialization { get; init; } // of the administrator of the server; null: the database and the user of the migrations have to exist
    public required string ConnectionStringMigrations { get; init; }
    public bool Contained { get; init; } = true; // only for a new database, an existing one never changes
}
