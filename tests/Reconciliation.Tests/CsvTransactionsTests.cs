using System.Text;
using Reconciliation.Core;
using Xunit;

namespace Reconciliation.Tests;

public class CsvTransactionsTests
{
    private const string Header = "id,date,amount,description\n";

    [Fact]
    public void ReadsUtf8BomQuotedCommasEscapedQuotesAndNegativeAmounts()
    {
        var transactions = Read("\uFEFF" + Header + "s-1,2026-11-02,-42.05,\"Refund, from \"\"Oak Avenue\"\"\"\n");

        var transaction = Assert.Single(transactions);
        Assert.Equal("s-1", transaction.Id);
        Assert.Equal(new DateOnly(2026, 11, 2), transaction.Date);
        Assert.Equal(-42.05m, transaction.Amount);
        Assert.Equal("Refund, from \"Oak Avenue\"", transaction.Description);
    }

    [Fact]
    public void AcceptsAHeaderOnlyFile()
    {
        Assert.Empty(Read(Header));
    }

    [Fact]
    public void RejectsDuplicateIdsWithinOneFile()
    {
        var error = Assert.Throws<CsvInputException>(() =>
            Read(Header + "s-1,2026-11-02,12.00,First\ns-1,2026-11-03,12.00,Second\n"));

        Assert.Contains("Record 2 repeats an ID", error.Message);
    }

    [Theory]
    [InlineData("s-1,2026-02-30,12.00,Impossible date")]
    [InlineData("s-1,2026-11-02,12.001,Excess precision")]
    [InlineData("s-1,2026-11-02,1e2,Scientific notation")]
    [InlineData("s-1,2026-11-02,1,\"Missing closing quote")]
    [InlineData("s-1,2026-11-02,1")]
    public void RejectsInvalidRecords(string row)
    {
        Assert.Throws<CsvInputException>(() => Read(Header + row));
    }

    [Fact]
    public void RejectsUnexpectedHeader()
    {
        Assert.Throws<CsvInputException>(() => Read("date,id,amount,description\n"));
    }

    private static IReadOnlyList<Transaction> Read(string csv)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        return CsvTransactions.Read(input);
    }
}
