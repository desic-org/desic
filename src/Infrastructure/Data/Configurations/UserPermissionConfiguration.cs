using Desic.Domain.Authorization;
using Desic.Domain.UserPermissions;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class UserPermissionConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<UserPermission>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<UserPermission> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.UserPermissions), schema);
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.UserId).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Permission).IsRequired().HasMaxLength(Permissions.MaxLength).UseCollation(_databaseFacade.CaseSensitiveCollation()).HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.UserId); // also has the deleted ones, which the version of the access of a user counts too
        builder.HasIndex(x => new { x.UserId, x.Permission }).IsUnique().HasFilter(EntityTypeBuilderExtensions.NotDeletedIndexFilter);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
    }
}
