using Desic.Domain.UserListPreferences;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class UserListPreferenceConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<UserListPreference>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<UserListPreference> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.UserListPreferences), schema);
        var columnOrder = builder.ConfigureBaseEntity();
        builder.Property(x => x.UserId).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.List).IsRequired().HasMaxLength(UserListPreference.MaxLengthList).HasColumnOrder(++columnOrder);
        builder.Property(x => x.PageSize).HasColumnOrder(++columnOrder);
        // lists of names, each stored as json in one column; no maximum length, since json can make a name longer
        builder.Property(x => x.AddedColumns).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.HiddenColumns).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => new { x.UserId, x.List }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
    }
}
