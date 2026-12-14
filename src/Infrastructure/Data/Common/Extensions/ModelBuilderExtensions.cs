using Desic.Domain.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Desic.Infrastructure.Data.Common.Extensions;

internal static class ModelBuilderExtensions
{
    // makes saving a versioned entity fail (DbUpdateConcurrencyException) if it was changed by someone else since it was loaded
    public static void SetConcurrencyTokenForAllVersionedEntities(this ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(x => x.ClrType.IsAssignableTo(typeof(IVersioned))))
        {
            entityType.GetProperty(nameof(IVersioned.Version)).IsConcurrencyToken = true;
        }
    }

    private static DateTime RequireUtc(DateTime value) => value.Kind == DateTimeKind.Utc ? value : throw new InvalidOperationException($"A date with a time must be in UTC, but its kind is {value.Kind}");

    public static void SetUtcValueConverterForAllDateTimeProperties(this ModelBuilder modelBuilder)
    {
        var utcConverter = new ValueConverter<DateTime, DateTime>(
            v => RequireUtc(v), // when saving or filtering: only utc
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc) // when loading: specify date as utc
        );

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(utcConverter);
                }
            }
        }
    }
}
