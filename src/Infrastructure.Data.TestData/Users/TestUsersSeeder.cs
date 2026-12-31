using Desic.Application.Common;
using Desic.Application.Common.Infrastructure;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.People;
using Desic.Infrastructure.Data.Common.Models;
using Desic.Infrastructure.Data.TestData.People;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Desic.Infrastructure.Data.TestData.Users;

public sealed class TestUsersSeeder(ApplicationDbContext context, ILogger<TestUsersSeeder> logger)
{
    private readonly ApplicationDbContext _context = context;
    private readonly ILogger<TestUsersSeeder> _logger = logger;

    private const int BatchSize = 500;
    private const int DefaultCount = 10;
    private const int LogEventId = LogEvents.SeedTestUsers;

    public async Task<SeedResult> SeedAsync(IReadOnlyMinimalEntity by, SeedApplicationDatabaseMethod method, int? count = null, CancellationToken cancellationToken = default)
    {
        var result = new SeedResult();
        var dbSet = _context.Users;
        var query = dbSet.IncludingDeletedUnchecked(); // soft deleted rows are included since they still exist (and occupy keys)
        var tableName = nameof(_context.Users);

        var any = await query.AnyAsync(cancellationToken);
        if (any && method != SeedApplicationDatabaseMethod.Full)
        {
            _logger.LogDebug(LogEventId, "Skipping {TableName} as it already has records", tableName);
            return result;
        }

        var items = await TestUsers.Generate(count ?? DefaultCount, by: by, cancellationToken: cancellationToken).ToListAsync(cancellationToken: cancellationToken);
        var people = items.Select((x, i) => TestUsers.GetPerson(x, sequentialId: i + 1)).ToList(); // Generate returns the users in the order of their sequential ids, starting at 1
        var contacts = TestPeople.Contacts(by).ToList(); // people without a user
        result.ReferenceCount = items.Count;
        if (!any) // fast method
        {
            await AddPeopleAsync(people.Select((x, i) => (x, i + 1)).Concat(contacts.Select((x, i) => (x, TestPeople.FirstContactSequentialId + i))), cancellationToken);
            await dbSet.AddRangeAsync(items, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            result.Inserts = items.Count; // users only (not their people)
        }
        else // full method
        {
            var existingIds = new HashSet<Guid>();
            var existingUsernames = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // as the database compares usernames
            foreach (var batch in items.Chunk(BatchSize)) // SQL Server refuses a list of usernames in a query with more than about 2,000 values, including the ids (see new-entity.md)
            {
                var ids = batch.Select(x => x.Id).ToList();
                var usernames = batch.Select(x => x.Username).ToList();
                var existing = await query.Where(x => ids.Contains(x.Id) || usernames.Contains(x.Username)).Select(x => new { x.Id, x.Username }).ToListAsync(cancellationToken); // single query per batch
                existingIds.UnionWith(existing.Select(x => x.Id));
                existingUsernames.UnionWith(existing.Select(x => x.Username));
            }
            var itemsToAdd = items.Where(x => !existingIds.Contains(x.Id) && !existingUsernames.Contains(x.Username)).ToList();
            result.Inserts = itemsToAdd.Count;
            var personIds = itemsToAdd.Select(x => x.PersonId).ToHashSet();
            var contactIds = contacts.Select(x => x.Id).ToList();
            var existingContactIds = (await _context.People.IncludingDeletedUnchecked().Where(x => contactIds.Contains(x.Id)).Select(x => x.Id).ToListAsync(cancellationToken)).ToHashSet();
            // the contact details are only added for the people that are added, so that each is saved together with its person
            await AddPeopleAsync(people.Select((x, i) => (x, i + 1)).Where(x => personIds.Contains(x.x.Id)).Concat(contacts.Select((x, i) => (x, TestPeople.FirstContactSequentialId + i)).Where(x => !existingContactIds.Contains(x.x.Id))), cancellationToken);
            await dbSet.AddRangeAsync(itemsToAdd, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            // no updates or deletes
        }
        _context.ChangeTracker.Clear(); // no reason to track entities after the changes have been saved

        _logger.LogInformation(LogEventId, "Seeded {TableName}: reference count = {CountReference}, inserts = {CountInserts}, updates = {CountUpdates}, deletes = {CountDeletes}", tableName, result.ReferenceCount, result.Inserts, result.Updates, result.Deletes);
        return result;
    }

    private async Task AddPeopleAsync(IEnumerable<(Person Person, int SequentialId)> people, CancellationToken cancellationToken)
    {
        foreach (var (person, sequentialId) in people)
        {
            await _context.People.AddAsync(person, cancellationToken);
            await _context.EmailAddresses.AddRangeAsync(TestPeople.EmailAddresses(person, sequentialId), cancellationToken);
            await _context.PhoneNumbers.AddRangeAsync(TestPeople.PhoneNumbers(person, sequentialId), cancellationToken);
        }
    }
}
