using Desic.Domain.Roles;
using Desic.Domain.UserRoles;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class UserRoleConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<UserRole>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.UserRoles), schema);
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.UserId).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.RoleId).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.UserId); // also has the deleted ones, which the version of the access of a user counts too
        builder.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique().HasFilter(EntityTypeBuilderExtensions.NotDeletedIndexFilter);
        builder.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
    }
}
