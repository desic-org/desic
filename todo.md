# To Do List

- [ ] Add some entity types requiring joins / navigation properties to determine if there are any significant gaps with the existing infrastructure
- [ ] Verify and enhance openapi documentation
- [ ] Determine if the Guid generation method for seeded predefined data (e.g. [SystemEntityTypes](src/Domain/EntityTypes/SystemEntityTypes.cs), predefined [TestUsers](src/Infrastructure.Data.TestData/Users/TestUsers.cs)) should be changed to conform with [UUIDv8](https://www.rfc-editor.org/rfc/rfc9562#name-uuid-version-8) (i.e. set the version and variant bits)
  - [ ] If so, implement the generation method
- [ ] Implement some basic github workflows for the repository
  - [ ] CD workflow for deploying to a staging environment
  - [ ] Dependabot for NuGet, npm and GitHub Actions updates (LTS versions only)
- [ ] Let a list continue after an item, instead of only with `StartIndex` (keyset pagination), so that a deletion between two pages can't hide another item
  - [ ] It has to work with every order of a list, also with several columns, empty values and text
  - [ ] No filters `IdMin` and `IdMax`: ids don't reliably follow the order of creation
- [ ] Consider adding the country of a [PhoneNumber](src/Domain/PhoneNumbers/PhoneNumber.cs), e.g. for reports by country: its prefix isn't enough, because countries share prefixes (+1 is also Canada)
  - [ ] Use an optional foreign key to `Iso3166Countries`, as `CountryId` of [IanaTimeZone](src/Domain/IanaTimeZones/IanaTimeZone.cs): not every number belongs to a country (e.g. +800), and some belong to one that isn't in ISO 3166 (Kosovo, Ascension Island and Tristan da Cunha)
  - [ ] Let the api determine it from the number, also for numbers from the identity provider, which needs a package (e.g. `libphonenumber-csharp`), and fill it in for the numbers that were already saved
- [ ] Compress the files of the frontend that the [Bff](src/Bff/Frontend.cs) serves, which makes them less than a third of the size
  - [ ] Only these files: compressing the answers of `/api` can reveal secrets in them (see [BREACH](https://breachattack.com/))