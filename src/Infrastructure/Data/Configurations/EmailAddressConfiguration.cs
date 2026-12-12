using Desic.Domain.EmailAddresses;
using Desic.Domain.People;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class EmailAddressConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<EmailAddress>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<EmailAddress> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.EmailAddresses), schema);
        var columnOrder = builder.ConfigureSoftDeletableEntity(_databaseFacade);
        builder.Property(x => x.PersonId).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Address).IsRequired().HasMaxLength(EmailAddress.MaxLengthAddress).HasColumnOrder(++columnOrder);
        builder.Property(x => x.IsPrimary).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.IsVerified).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Source).IsRequired().HasColumnOrder(++columnOrder);
        builder.HasIndex(x => x.PersonId).IsUnique(false);
        builder.HasOne<Person>().WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
    }
}
