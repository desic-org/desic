using Desic.Domain.UserAppearances;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class UserAppearanceConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<UserAppearance>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<UserAppearance> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.UserAppearances), schema);
        var columnOrder = builder.ConfigureBaseEntity();
        builder.Property(x => x.UserId).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Theme).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.MainColor).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
    }
}
