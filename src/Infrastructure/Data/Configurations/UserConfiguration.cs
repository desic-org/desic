using Desic.Domain.People;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class UserConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<User>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<User> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.Users), schema);
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.Username).IsRequired().HasMaxLength(User.MaxLengthUsername).UseCollation(_databaseFacade.CaseInsensitiveCollation()).HasColumnOrder(++columnOrder);
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Version).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.PersonId).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.Username).IsUnique();
        // no filter on the index: a deleted user's person is deleted with it
        builder.HasOne<Person>().WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
        builder.HasIndex(x => x.PersonId).IsUnique();
    }
}
