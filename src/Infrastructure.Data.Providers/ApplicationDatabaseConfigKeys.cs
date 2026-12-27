namespace Desic.Infrastructure.Data.Providers;

public static class ApplicationDatabaseConfigKeys
{
    public static class SqlServer
    {
        public const string Section = "Databases:Application:SqlServer";

        // each application has its own connection string with this name, with its own user
        public const string ConnectionString = $"ConnectionStrings:{DbProviders.SqlServer}";
        // of the administrator of the server, only for the DbUpdater
        public const string ConnectionStringInitialization = $"{ConnectionString}Initialization";

        public const string Contained = $"{Section}:Initialization:Contained"; // only for a new database, true by default

        public const string PasswordApi = $"{Section}:Api:Password";
        public const string PasswordInitialization = $"{Section}:Initialization:Password";
        public const string PasswordMigrations = $"{Section}:Migrations:Password";

        public const string UserIdApi = $"{Section}:Api:UserId"; // the user that gets access, api by default
    }
}
