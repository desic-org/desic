namespace Desic.Infrastructure.Data;

public sealed class SeedApplicationDatabaseOptions
{
    public SeedApplicationDatabaseAdministratorOptions? Administrator { get; set; }
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseEntityTypesOptions? EntityTypes { get; set; }
    public SeedApplicationDatabaseIanaTimeZonesOptions? IanaTimeZones { get; set; }
    public SeedApplicationDatabaseIso3166CountriesOptions? Iso3166Countries { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
    public SeedApplicationDatabaseLabelsOptions? Labels { get; set; }
    public SeedApplicationDatabaseTestOptions? Test { get; set; }
}

// the login (as in its access token) that becomes an administrator if there is none, see AdministratorSeeder
public sealed class SeedApplicationDatabaseAdministratorOptions
{
    public List<SeedApplicationDatabaseLoginOptions>? AdditionalLogins { get; set; } // also linked to the new user if the login is not registered yet
    public string? Issuer { get; set; }
    public string? Subject { get; set; } // the value of the claim set by Authentication:SubjectClaimType
    public string? Username { get; set; } // for the new user if the login is not registered yet
}

public sealed class SeedApplicationDatabaseLoginOptions
{
    public string? Issuer { get; set; }
    public string? Subject { get; set; }
}

public sealed class SeedApplicationDatabaseEntityTypesOptions
{
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
}

public sealed class SeedApplicationDatabaseIanaTimeZonesOptions
{
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
}

public sealed class SeedApplicationDatabaseIso3166CountriesOptions
{
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
}

public sealed class SeedApplicationDatabaseLabelsOptions
{
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
}

public sealed class SeedApplicationDatabaseTestOptions
{
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
    public ApplicationDatabaseSeedingTestUsersOptions? Users { get; set; }
}

public sealed class ApplicationDatabaseSeedingTestUsersOptions
{
    public int? Count { get; set; }
    public bool? Enabled { get; set; }
    public SeedApplicationDatabaseMethod? Method { get; set; }
}

public enum SeedApplicationDatabaseMethod
{
    Fast,
    Full,
}