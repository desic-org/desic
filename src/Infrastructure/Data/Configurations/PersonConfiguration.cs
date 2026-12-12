using Desic.Domain.People;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class PersonConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<Person>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<Person> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.People), schema);
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.DisplayName).HasMaxLength(Person.MaxLengthDisplayName).HasColumnOrder(++columnOrder);
        builder.Property(x => x.DisplayNameSource).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.GivenName).HasMaxLength(Person.MaxLengthGivenName).HasColumnOrder(++columnOrder);
        builder.Property(x => x.GivenNameSource).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.FamilyName).HasMaxLength(Person.MaxLengthFamilyName).HasColumnOrder(++columnOrder);
        builder.Property(x => x.FamilyNameSource).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Locale).HasMaxLength(Person.MaxLengthLocale).HasColumnOrder(++columnOrder);
        builder.Property(x => x.LocaleSource).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.TimeZone).HasMaxLength(Person.MaxLengthTimeZone).HasColumnOrder(++columnOrder);
        builder.Property(x => x.TimeZoneSource).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Version).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.DisplayName).IsUnique(false);
        builder.HasIndex(x => x.FamilyName).IsUnique(false);
        builder.HasIndex(x => x.GivenName).IsUnique(false);
    }
}
