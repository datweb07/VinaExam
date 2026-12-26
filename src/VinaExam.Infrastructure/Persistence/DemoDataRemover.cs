using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Operations;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// Starts from the marked records and follows every reference to them. What hangs on the sample (an attempt of a sample
/// student, their sign-in sessions) goes with it. A main record, or anything about a real person, stops the whole removal.
/// Rows are deleted for good, because soft-deleted ones would keep their codes and fill the trash.
/// </summary>
internal sealed class DemoDataRemover(AppDbContext dbContext, ITenantContext tenantContext) : IDemoDataRemover
{
    /// <summary>Records people make on purpose. One that is not marked is real, whatever it refers to.</summary>
    private static readonly HashSet<Type> MainRecords =
    [
        typeof(User), typeof(Course), typeof(Classroom), typeof(ClassGroup), typeof(AcademicTerm), typeof(Subject), typeof(Topic),
        typeof(Question), typeof(QuestionPassage), typeof(Exam), typeof(Branch), typeof(AdmissionLead), typeof(Invoice), typeof(LedgerEntry),
        typeof(PayrollPeriod), typeof(TeacherPayRate), typeof(PayrollAdjustment), typeof(CashVoucher), typeof(FileAsset),
        typeof(CourseCertificate), typeof(PlacementTest), typeof(RecurringBillingSchedule),
    ];

    /// <summary>The history of who did what stays, also for sample accounts.</summary>
    private static readonly HashSet<Type> Ignored = [typeof(AuditLog), typeof(DemoDataItem)];

    public async Task<DemoRemovalResult> RemoveAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        return await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
            var result = await RemoveAsync(tenantId, transaction.GetDbTransaction(), cancellationToken);
            if (result.Blockers.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        });
    }

    private async Task<DemoRemovalResult> RemoveAsync(Guid tenantId, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var marked = await dbContext.DemoDataItems.AsNoTracking().Select(d => d.EntityId).ToListAsync(cancellationToken);
        if (marked.Count == 0)
        {
            return new DemoRemovalResult(0, []);
        }

        var tables = dbContext.Model.GetEntityTypes().Select(Table.From).OfType<Table>().Where(t => !Ignored.Contains(t.Type)).ToList();
        var realPeople = (await dbContext.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.Role != UserRole.Admin && !marked.Contains(u.Id))
            .Select(u => u.Id).ToListAsync(cancellationToken)).ToHashSet();
        var known = marked.ToHashSet();
        var blockers = new SortedSet<string>(StringComparer.Ordinal);

        for (var frontier = marked; frontier.Count > 0;)
        {
            var found = new List<Guid>();
            foreach (var table in tables.Where(t => t.References.Count > 0))
            {
                foreach (var (id, references) in await ReadAsync(table, tenantId, frontier, transaction, cancellationToken))
                {
                    if (known.Contains(id))
                    {
                        continue;
                    }

                    if (MainRecords.Contains(table.Type) || references.Exists(realPeople.Contains))
                    {
                        blockers.Add(table.Type.Name);
                    }
                    else if (known.Add(id))
                    {
                        found.Add(id);
                    }
                }
            }

            frontier = blockers.Count > 0 ? [] : found;
        }

        if (blockers.Count > 0)
        {
            return new DemoRemovalResult(0, [.. blockers]);
        }

        var ids = known.ToArray();
        var deleted = 0;
        foreach (var table in DependentsFirst(tables))
        {
            deleted += await ExecuteAsync(
                $"DELETE FROM {table.Name} WHERE {table.IdColumn} = ANY(@ids){table.TenantClause}", tenantId, ids, transaction, cancellationToken);
        }

        await dbContext.DemoDataItems.ExecuteDeleteAsync(cancellationToken);
        return new DemoRemovalResult(deleted, []);
    }

    private async Task<List<(Guid Id, List<Guid> References)>> ReadAsync(
        Table table, Guid tenantId, List<Guid> ids, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = Command(
            $"SELECT {table.IdColumn}, {string.Join(", ", table.References)} FROM {table.Name} " +
            $"WHERE ({string.Join(" OR ", table.References.Select(c => $"{c} = ANY(@ids)"))}){table.TenantClause}",
            tenantId, ids.ToArray(), transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<(Guid, List<Guid>)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add((reader.GetGuid(0), Enumerable.Range(1, table.References.Count).Where(i => !reader.IsDBNull(i)).Select(reader.GetGuid).ToList()));
        }

        return rows;
    }

    private async Task<int> ExecuteAsync(string sql, Guid tenantId, Guid[] ids, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = Command(sql, tenantId, ids, transaction);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

#pragma warning disable CA2100 // Table and column names come from the EF model, never from a request.
    private NpgsqlCommand Command(string sql, Guid tenantId, Guid[] ids, DbTransaction transaction)
    {
        var command = new NpgsqlCommand(sql, (NpgsqlConnection)dbContext.Database.GetDbConnection(), (NpgsqlTransaction)transaction);
        command.Parameters.AddWithValue("ids", ids);
        command.Parameters.AddWithValue("tenant", tenantId);
        return command;
    }
#pragma warning restore CA2100

    /// <summary>Rows that point at others are deleted before the rows they point at.</summary>
    private static List<Table> DependentsFirst(List<Table> tables)
    {
        var byType = tables.ToDictionary(t => t.Type);
        var ordered = new List<Table>();
        var seen = new HashSet<Type>();
        void Visit(Table table)
        {
            if (!seen.Add(table.Type))
            {
                return;
            }

            foreach (var principal in table.Principals.Where(byType.ContainsKey))
            {
                Visit(byType[principal]);
            }

            ordered.Add(table);
        }

        tables.ForEach(Visit);
        ordered.Reverse();
        return ordered;
    }

    private sealed record Table(Type Type, string Name, string IdColumn, string TenantClause, List<string> References, List<Type> Principals)
    {
        public static Table? From(IEntityType entity)
        {
            if (entity.GetTableName() is not { } name || entity.IsOwned() || entity.FindProperty("Id") is not { } id || id.ClrType != typeof(Guid))
            {
                return null;
            }

            var store = StoreObjectIdentifier.Table(name, entity.GetSchema());
            string Quote(IProperty property) => string.Create(CultureInfo.InvariantCulture, $"\"{property.GetColumnName(store)}\"");
            var references = entity.GetProperties()
                .Where(p => (p.ClrType == typeof(Guid) || p.ClrType == typeof(Guid?))
                    && p.Name is not ("Id" or "TenantId")
                    && (p.Name.EndsWith("Id", StringComparison.Ordinal) || p.IsForeignKey()))
                .Select(Quote).ToList();
            var tenantClause = entity.FindProperty("TenantId") is { } tenant ? $" AND {Quote(tenant)} = @tenant" : string.Empty;
            return new Table(
                entity.ClrType, $"\"{name}\"", Quote(id), tenantClause, references,
                entity.GetForeignKeys().Select(f => f.PrincipalEntityType.ClrType).Where(t => t != entity.ClrType).ToList());
        }
    }
}
