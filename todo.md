# To Do List

- [ ] Add some entity types requiring joins / navigation properties to determine if there are any significant gaps with the existing infrastructure
- [ ] Verify and enhance openapi documentation
- [ ] Determine if the Guid generation method for seeded predefined data (e.g. [SystemEntityTypes](src/Domain/EntityTypes/SystemEntityTypes.cs), predefined [TestUsers](src/Infrastructure.Data.TestData/Users/TestUsers.cs)) should be changed to conform with [UUIDv8](https://www.rfc-editor.org/rfc/rfc9562#name-uuid-version-8) (i.e. set the version and variant bits)
  - [ ] If so, implement the generation method
- [ ] Implement some basic github workflows for the repository
  - [ ] CD workflow for deploying to a staging environment
  - [ ] Dependabot for NuGet, npm and GitHub Actions updates (LTS versions only)
- [ ] Add common api filters that entity types with the same base class share, so that a new entity type gets them (almost) for free
  - [ ] Decide which ones, e.g. id, and minimum and maximum created on (and modified on)
  - [ ] Keep other consumers of the api in mind, e.g. integrations: filtering is important for them, and some filters (e.g. id) may only be used by them and not by the frontend
  - [ ] Share the matching filters between the lists of the frontend, e.g. a date (and possibly time) filter with a calendar
  - [ ] The dates of a filter are in UTC, which the frontend converts from the time zone of the user (see [Dates](new-entity.md#dates))
  - [ ] Decide if text filters should ignore case (with Sqlite they currently don't)
- [ ] Consider adding the country of a [PhoneNumber](src/Domain/PhoneNumbers/PhoneNumber.cs), e.g. for reports by country: its prefix isn't enough, because countries share prefixes (+1 is also Canada)
  - [ ] Use an optional foreign key to `Iso3166Countries`, as `CountryId` of [IanaTimeZone](src/Domain/IanaTimeZones/IanaTimeZone.cs): not every number belongs to a country (e.g. +800), and some belong to one that isn't in ISO 3166 (Kosovo, Ascension Island and Tristan da Cunha)
  - [ ] Let the api determine it from the number, also for numbers from the identity provider, which needs a package (e.g. `libphonenumber-csharp`), and fill it in for the numbers that were already saved
- [ ] Compress the files of the frontend that the [Bff](src/Bff/Frontend.cs) serves, which makes them less than a third of the size
  - [ ] Only these files: compressing the answers of `/api` can reveal secrets in them (see [BREACH](https://breachattack.com/))