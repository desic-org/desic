using Desic.Domain.Common.Interfaces;

namespace Desic.Domain.Iso3166Countries;

public interface IReadOnlyIso3166CountryEntity : IReadOnlyIso3166Country, IReadOnlySoftDeletableEntity
{
}
