using Reconciliation.Core;
using Xunit;

namespace Reconciliation.Tests;

public class ReconcilerTests
{
    private static readonly DateOnly Day = new(2026, 11, 2);

    [Fact]
    public void MatchesEqualDateAndAmountAcrossDifferentIds()
    {
        var report = Reconciler.Compare(
            [new Transaction("s-101", Day, -42.00m, "Refund from bank")],
            [new Transaction("l-801", Day, -42m, "Internal refund")]);

        var group = Assert.Single(report.Groups);
        Assert.Equal(GroupStatus.Matched, group.Status);
        Assert.Equal("s-101", Assert.Single(group.Statement).Id);
        Assert.Equal("l-801", Assert.Single(group.Ledger).Id);
        Assert.Equal(new ReconciliationSummary(1, 1, 1, 0, 0, 0), report.Summary);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void LeavesAnyCollisionOpenForReview(int statementCount, int ledgerCount)
    {
        var statement = Enumerable.Range(1, statementCount)
            .Select(id => new Transaction($"s-{id}", Day, 85.50m, "")).ToArray();
        var ledger = Enumerable.Range(1, ledgerCount)
            .Select(id => new Transaction($"l-{id}", Day, 85.50m, "")).ToArray();

        var report = Reconciler.Compare(statement, ledger);

        var group = Assert.Single(report.Groups);
        Assert.Equal(GroupStatus.NeedsReview, group.Status);
        Assert.Equal(statementCount, group.Statement.Count);
        Assert.Equal(ledgerCount, group.Ledger.Count);
        Assert.Equal(new ReconciliationSummary(statementCount, ledgerCount, 0, 1, 0, 0), report.Summary);
    }

    [Fact]
    public void SeparatesDifferentDatesAndSignsAndCountsAllUnmatchedRows()
    {
        var report = Reconciler.Compare(
            [new Transaction("s-1", Day, 30m, ""), new Transaction("s-2", Day, 30m, "")],
            [new Transaction("l-2", Day.AddDays(1), 30m, ""), new Transaction("l-1", Day, -30m, "")]);

        Assert.Collection(report.Groups,
            group => Assert.Equal(GroupStatus.LedgerOnly, group.Status),
            group => Assert.Equal(GroupStatus.StatementOnly, group.Status),
            group => Assert.Equal(GroupStatus.LedgerOnly, group.Status));
        Assert.Equal(new ReconciliationSummary(2, 2, 0, 0, 2, 2), report.Summary);
    }

    [Fact]
    public void ReturnsEmptyReportForTwoEmptyInputs()
    {
        var report = Reconciler.Compare([], []);

        Assert.Empty(report.Groups);
        Assert.Equal(new ReconciliationSummary(0, 0, 0, 0, 0, 0), report.Summary);
    }
}
