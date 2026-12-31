# Decisions

The choices that shape this solution, why they were made, and what they cost. When you start your own solution with this template, these are the ones to agree with or change first, because most of them are hard to change later.

When you change a decision, change its text here in the same commit.

## Signing In

### Users sign in at an external identity provider
The Api only checks access tokens. Passwords, a second factor and recovering an account are never built here, because an established provider does that better. The provider is a setting, so no package of a specific one is used.

- There is no setting to turn authentication off, because it could end up turned on in production. Development and tests use real tokens that they create themselves.
- One provider for each deployment. If you need several ways to sign in, let the provider combine them.
- The cost: every environment needs a provider that issues access tokens (JWT) for your own api. Signing in with Google or GitHub directly doesn't do that.

### A login is found by its issuer and subject, never by email address
Someone who can register your email address at the identity provider would otherwise get your account. OpenID Connect also says that only the issuer and subject together identify someone.

- The cost: someone who gets another login has to be connected to their user again, and nothing does that yet.

### The browser never gets a token
The [Bff](../src/Bff/README.md) keeps the tokens in an encrypted cookie that scripts can't read, so a malicious script in the page can't steal them.

- The cost: one more application to deploy, with keys that all its instances share. Other systems don't need it and call the Api directly.

## Access

### Permissions are in the code, roles are data
A permission only means something when code checks it, so it is a constant in the code. Which role has which permission is up to the administrators, who can change that without a new version. Endpoints therefore check permissions and never roles.

### Permissions only add up
A user has everything from their roles and everything that they got directly. Nothing can be denied. So there are no rules about what comes first, and an exception is a role with less in it.

### Every endpoint says who can call it
A test fails for an endpoint that doesn't. Someone who forgets it finds out from the test, and not when a stranger uses the endpoint.

### Nobody can give what they don't have
Someone who may change access can only give permissions that they have themselves. Otherwise they could make themselves, or a friend, an administrator. The last administrator who can sign in can't be removed. The first one comes from the settings, so that it isn't simply the first person who registers.

## Data

### The code doesn't depend on one database provider
Sqlite and SQL Server both work, and most tests can run with either. See [Adding a Database Provider](architecture.md#adding-a-database-provider).

- The cost: every migration exists twice, and what only one provider can do is made in the code for both, e.g. the versions of items.

### Text counts capitals, except where the code says otherwise
SQL Server ignores capitals by default, and Sqlite doesn't. The model therefore sets this for every column, so both give the same answers. Filters that search always ignore capitals, and so do usernames and role names, so that `Alice` and `alice` can't both exist.

- It is in the model and not a setting of the database, because then it also works in a database that someone else created, e.g. in Azure.

### Ids are sequential Guids
The code creates an id itself, before saving. They are in order of time, which keeps the indexes fast. SQL Server doesn't sort UUIDv7 correctly, so it gets the same kind of ids that EF Core creates for it. All other databases get UUIDv7.

- The cost: most ids created for SQL Server aren't valid according to the standard (RFC 9562), so a client that checks this refuses them.

### Deleting marks an item as deleted
Users, people, roles and who had which access stay in the database after they are deleted. So the records are also the history, and no separate table is needed for it.

- **Every query leaves out the deleted items itself.** EF Core can do it with a global filter, but that also changes every join. It makes lists slow, and an item can disappear from a list because something that it refers to was deleted.
- The cost: someone can forget it, and then deleted items show up or even give access. So a query that doesn't say what to do with them is refused when it runs, and a test has a list of every place that asks for deleted ones. Usernames of deleted users stay reserved. Deleting a user also doesn't erase their personal data.

### An outdated change is refused
Someone who saves an item has to send the version that they looked at (`ETag` and `If-Match`). If someone else changed it first, they get an error instead of undoing that change without knowing. The code sets the version, because Sqlite can't do it. See [Preventing Lost Updates](../src/Api/README.md#preventing-lost-updates).

### A separate tool migrates the database
The Api never does it, so its database user needs no rights to change tables. The [DbUpdater](../src/Infrastructure.Tools.DbUpdater/README.md) is our own tool and not the one of EF Core (a migration bundle), because that one has no step to create the database and its users. With a bundle there would be two things to deploy instead of one.

## Code

### The mediator is only for use cases
Seeding and preparing the database used it too, and that only made the code harder to follow. They are plain services. Logging and validation in the pipeline are for use cases.

### The mode of the system is checked while saving
While the system is read-only, the save itself refuses changes, not each endpoint. So a new endpoint or background job is refused without anyone thinking of it. The mode is read in the same transaction, so after the switch nothing is saved anymore, by any instance of the Api.

- The cost: commands that skip `SaveChanges` also skip the check. A test has a list of them.

### Only versions with long-term support
.NET and Node.js only move to a version with long-term support (LTS). So .NET 11 is skipped, with the packages that need it. See [Updating Packages](development.md#updating-packages).

## Running

### Limiting requests is left to the gateway
Neither the Api nor the Bff does it, so requests over the limit never reach them. See [Rate Limiting](../src/Api/README.md#rate-limiting).

- The cost: don't deploy without something in front that does it.

### Only the files of the site are compressed
Answers of the Api never are, because the size of a compressed answer can reveal secrets in it. The scripts and styles use gzip and not Brotli: the best level of Brotli needed about 10 MB of memory for each download at the same time, and the files weren't smaller.
