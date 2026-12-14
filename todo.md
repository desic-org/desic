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