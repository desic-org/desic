using Desic.Domain.Roles;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class RoleConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<Role>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<Role> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.Roles), schema);
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(Role.MaxLengthName).UseCollation(_databaseFacade.CaseInsensitiveCollation()).HasColumnOrder(++columnOrder);
        builder.Property(x => x.Version).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.Name).IsUnique().HasFilter(EntityTypeBuilderExtensions.NotDeletedIndexFilter);
    }
}
