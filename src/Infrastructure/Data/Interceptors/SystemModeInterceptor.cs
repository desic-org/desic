using Desic.Application.SystemStatuses;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.SystemStatuses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using System.Data.Common;
using System.Transactions;

namespace Desic.Infrastructure.Data.Interceptors;

// refuses to save what the mode of the system doesn't allow (SystemModeException), whoever saves it:
// - the mode is read in the transaction of the save, with a lock until its end, so changing the mode waits for the saves that are busy, and once it has changed nothing is saved anymore, by any instance of the api
// - for that every save gets a transaction from its start, also one of a single statement; with sqlite this also lets several saves at the same moment wait for each other instead of failing
// - the setting in the configuration can't be locked like that: each instance only knows its own
// note: bulk operations (ExecuteUpdate/ExecuteDelete) and sql commands bypass the change tracker and therefore this interceptor, see UncheckedChangesTests
internal sealed class SystemModeInterceptor(IOptions<SystemStatusOptions> options, SystemStatusAccessor statusAccessor) : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private readonly SystemStatusOptions _options = options.Value;
    private readonly SystemStatusAccessor _statusAccessor = statusAccessor;

    // the strictest mode that allows the save that is busy, which is checked in every transaction that the save starts; null when there is no such save
    // kept until the save has ended: when EF Core repeats a save after a temporary error, it starts another transaction without calling SavingChanges again
    private SystemMode? _strictestMode;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        var context = eventData.Context!;
        if (PrepareSave(context) is { } strictestMode)
        {
            if (context.Database.CurrentTransaction is { } transaction) Check(context, transaction.GetDbTransaction(), strictestMode);
            else _strictestMode = strictestMode;
        }
        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var context = eventData.Context!;
        if (PrepareSave(context) is { } strictestMode)
        {
            if (context.Database.CurrentTransaction is { } transaction) await CheckAsync(context, transaction.GetDbTransaction(), strictestMode, cancellationToken);
            else _strictestMode = strictestMode;
        }
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
    {
        if (_strictestMode is not { } strictestMode) return result;
        try
        {
            Check(eventData.Context!, result, strictestMode);
        }
        catch
        {
            result.Dispose(); // EF Core doesn't know the transaction yet, so it wouldn't end it; it does close the connection, if it opened it
            throw;
        }
        return result;
    }

    public async ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection, TransactionEndEventData eventData, DbTransaction result, CancellationToken cancellationToken = default)
    {
        if (_strictestMode is not { } strictestMode) return result;
        try
        {
            await CheckAsync(eventData.Context!, result, strictestMode, cancellationToken);
        }
        catch
        {
            await result.DisposeAsync(); // see TransactionStarted
            throw;
        }
        return result;
    }

    #region the save has ended
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        _strictestMode = null;
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        _strictestMode = null;
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _strictestMode = null;
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _strictestMode = null;
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    public override void SaveChangesCanceled(DbContextEventData eventData)
    {
        _strictestMode = null;
        base.SaveChangesCanceled(eventData);
    }

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        _strictestMode = null;
        return base.SaveChangesCanceledAsync(eventData, cancellationToken);
    }
    #endregion

    // returns the strictest mode that allows this save, or null when it is allowed in every mode
    private SystemMode? PrepareSave(DbContext context)
    {
        _strictestMode = null;
        context.Database.AutoTransactionBehavior = AutoTransactionBehavior.Always; // also when only the mode itself is saved, which has to wait for other saves too

        var changedEntities = context.ChangeTracker.Entries()
            .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(x => x.Entity)
            .Where(x => x is not SystemStatus)
            .ToList();
        if (changedEntities.Count == 0) return null;

        // EF Core starts no transaction of its own then, so the mode would never be checked
        if (context.Database.CurrentTransaction == null && (Transaction.Current != null || context.Database.GetEnlistedTransaction() != null))
        {
            throw new NotSupportedException("Saving in a TransactionScope isn't supported, because the mode of the system can't be checked then; use Database.BeginTransaction instead");
        }

        var strictestMode = changedEntities.TrueForAll(x => x is ISavedWhileReadOnly) ? SystemMode.ReadOnly : SystemMode.Normal;
        // usually it is known already that the mode doesn't allow it: this refuses without a transaction, and without EF Core logging it as an error
        ThrowIfStricter(_statusAccessor.Status ?? CurrentSystemStatus.Create(status: null, _options), strictestMode);
        return strictestMode;
    }

    private void Check(DbContext context, DbTransaction transaction, SystemMode strictestMode)
    {
        using var command = NewStatusCommand(context, transaction);
        using var reader = command.ExecuteReader();
        ThrowIfStricter(CurrentSystemStatus.Create(reader.Read() ? ReadStatus(reader) : null, _options), strictestMode);
    }

    private async Task CheckAsync(DbContext context, DbTransaction transaction, SystemMode strictestMode, CancellationToken cancellationToken)
    {
        await using var command = NewStatusCommand(context, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        ThrowIfStricter(CurrentSystemStatus.Create(await reader.ReadAsync(cancellationToken) ? ReadStatus(reader) : null, _options), strictestMode);
    }

    private static void ThrowIfStricter(CurrentSystemStatus status, SystemMode strictestMode)
    {
        if (status.Mode > strictestMode) throw new SystemModeException(status.Mode, status.Message);
    }

    private static SystemStatus ReadStatus(DbDataReader reader) => new() { Mode = (SystemMode)reader.GetInt32(0), Message = reader.IsDBNull(1) ? null : reader.GetString(1) };

    // not a query of EF Core: that can't use a transaction that is still being started
    private static DbCommand NewStatusCommand(DbContext context, DbTransaction transaction)
    {
        var entityType = context.Model.FindEntityType(typeof(SystemStatus))!;
        var sql = context.GetService<ISqlGenerationHelper>();
        var table = sql.DelimitIdentifier(entityType.GetTableName()!, entityType.GetSchema());
        string Column(string property) => sql.DelimitIdentifier(entityType.FindProperty(property)!.GetColumnName());

        var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
#pragma warning disable S2077 // only has names of the model
        command.CommandText = $"SELECT {Column(nameof(SystemStatus.Mode))}, {Column(nameof(SystemStatus.Message))} FROM {table}{context.Database.LockUntilTransactionEndsHint()} WHERE {Column(nameof(SystemStatus.Id))} = @id";
#pragma warning restore S2077
        var id = command.CreateParameter();
        id.ParameterName = "@id";
        id.Value = SystemStatus.SingleId;
        command.Parameters.Add(id);
        return command;
    }
}
