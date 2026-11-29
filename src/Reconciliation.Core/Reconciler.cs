namespace Reconciliation.Core;

public enum GroupStatus
{
    Matched,
    NeedsReview,
    StatementOnly,
    LedgerOnly
}

public sealed record ReconciliationGroup(
    DateOnly Date,
    decimal Amount,
    GroupStatus Status,
    IReadOnlyList<Transaction> Statement,
    IReadOnlyList<Transaction> Ledger);

public sealed record ReconciliationSummary(
    int StatementRows,
    int LedgerRows,
    int MatchedPairs,
    int ReviewGroups,
    int StatementOnlyRows,
    int LedgerOnlyRows);

public sealed record ReconciliationReport(
    ReconciliationSummary Summary,
    IReadOnlyList<ReconciliationGroup> Groups);

public static class Reconciler
{
    public static ReconciliationReport Compare(
        IReadOnlyList<Transaction> statement,
        IReadOnlyList<Transaction> ledger)
    {
        var statementByKey = statement.ToLookup(transaction => (transaction.Date, transaction.Amount));
        var ledgerByKey = ledger.ToLookup(transaction => (transaction.Date, transaction.Amount));

        var groups = statementByKey.Select(group => group.Key)
            .Union(ledgerByKey.Select(group => group.Key))
            .OrderBy(key => key.Date)
            .ThenBy(key => key.Amount)
            .Select(key =>
            {
                var statementRows = statementByKey[key].ToArray();
                var ledgerRows = ledgerByKey[key].ToArray();
                return new ReconciliationGroup(key.Date, key.Amount,
                    GetStatus(statementRows.Length, ledgerRows.Length), statementRows, ledgerRows);
            })
            .ToArray();

        var summary = new ReconciliationSummary(
            statement.Count,
            ledger.Count,
            groups.Count(group => group.Status is GroupStatus.Matched),
            groups.Count(group => group.Status is GroupStatus.NeedsReview),
            groups.Where(group => group.Status is GroupStatus.StatementOnly).Sum(group => group.Statement.Count),
            groups.Where(group => group.Status is GroupStatus.LedgerOnly).Sum(group => group.Ledger.Count));

        return new ReconciliationReport(summary, groups);
    }

    private static GroupStatus GetStatus(int statementCount, int ledgerCount) =>
        (statementCount, ledgerCount) switch
        {
            (0, _) => GroupStatus.LedgerOnly,
            (_, 0) => GroupStatus.StatementOnly,
            (1, 1) => GroupStatus.Matched,
            _ => GroupStatus.NeedsReview
        };
}
