using Desic.Domain.UserIdentities;
using Desic.Domain.Users;
using Desic.Infrastructure.Data.Configurations.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Desic.Infrastructure.Data.Configurations;

internal class UserIdentityConfiguration(DatabaseFacade databaseFacade) : IEntityTypeConfiguration<UserIdentity>
{
    private readonly DatabaseFacade _databaseFacade = databaseFacade;

    public void Configure(EntityTypeBuilder<UserIdentity> builder)
    {
        var schema = _databaseFacade.SupportsSchemas() ? ApplicationDbContext.AppSchema : null;
        builder.ToTable(nameof(ApplicationDbContext.UserIdentities), schema);
        var columnOrder = builder.ConfigureCreatableEntity(_databaseFacade);
        // case-sensitive: otherwise a login whose subject differs only by case from another one would be matched to the wrong user
        var collation = _databaseFacade.CaseSensitiveCollation();
        builder.Property(x => x.UserId).IsRequired().HasColumnOrder(++columnOrder);
        builder.Property(x => x.Issuer).IsRequired().HasMaxLength(UserIdentity.MaxLengthIssuer).UseCollation(collation).HasColumnOrder(++columnOrder);
        builder.Property(x => x.Subject).IsRequired().HasMaxLength(UserIdentity.MaxLengthSubject).UseCollation(collation).HasColumnOrder(++columnOrder);
        builder.Property(x => x.ProfileHash).IsRequired(false).HasMaxLength(UserIdentity.MaxLengthProfileHash).HasColumnOrder(++columnOrder);
        builder.Property(x => x.ProfileTokenIssuedOn).IsRequired(false).HasColumnOrder(++columnOrder);
        builder.HasIndex(x => new { x.Issuer, x.Subject }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.ClientNoAction).IsRequired();
    }
}
