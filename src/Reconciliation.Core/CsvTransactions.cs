using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

namespace Reconciliation.Core;

public sealed class CsvInputException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}

public static class CsvTransactions
{
    public const int MaxRows = 2_000;

    private static readonly string[] ExpectedHeader = ["id", "date", "amount", "description"];
    private static readonly Regex AmountFormat = new(@"\A[+-]?[0-9]{1,12}(\.[0-9]{1,2})?\z");

    public static IReadOnlyList<Transaction> Read(Stream stream)
    {
        using var parser = new TextFieldParser(stream, new UTF8Encoding(true, true),
            detectEncoding: false, leaveOpen: true);
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;
        parser.TrimWhiteSpace = true;

        try
        {
            var header = parser.ReadFields();
            if (header is null || !header.SequenceEqual(ExpectedHeader, StringComparer.OrdinalIgnoreCase))
            {
                throw new CsvInputException("Use the header id,date,amount,description in that order.");
            }

            var transactions = new List<Transaction>();
            var ids = new HashSet<string>(StringComparer.Ordinal);

            while (parser.ReadFields() is { } fields)
            {
                if (transactions.Count == MaxRows)
                {
                    throw new CsvInputException($"The file can contain up to {MaxRows:N0} transactions.");
                }

                // Count records so quoted fields spanning multiple lines still have one record number.
                var recordNumber = transactions.Count + 1;
                var transaction = ParseRecord(fields, recordNumber);
                if (!ids.Add(transaction.Id))
                {
                    throw new CsvInputException($"Record {recordNumber} repeats an ID from this file.");
                }

                transactions.Add(transaction);
            }

            return transactions;
        }
        catch (MalformedLineException ex)
        {
            throw new CsvInputException($"Check the CSV quoting near line {ex.LineNumber}.", ex);
        }
        catch (DecoderFallbackException ex)
        {
            throw new CsvInputException("Save the CSV with UTF-8 encoding and upload it again.", ex);
        }
    }

    private static Transaction ParseRecord(string[] fields, int recordNumber)
    {
        if (fields.Length != ExpectedHeader.Length)
        {
            throw new CsvInputException($"Record {recordNumber} must contain four fields.");
        }

        var id = fields[0];
        if (id.Length is < 1 or > 80 || id.Any(char.IsControl))
        {
            throw new CsvInputException($"Record {recordNumber} needs a valid ID of up to 80 characters.");
        }

        if (!DateOnly.TryParseExact(fields[1], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date))
        {
            throw new CsvInputException($"Record {recordNumber} needs a date in yyyy-mm-dd format.");
        }

        if (!AmountFormat.IsMatch(fields[2]))
        {
            throw new CsvInputException($"Record {recordNumber} needs a signed or unsigned decimal amount with up to two decimal places.");
        }

        var amount = decimal.Parse(fields[2], NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture);
        var description = fields[3];
        if (description.Length > 160)
        {
            throw new CsvInputException($"Record {recordNumber} has a description longer than 160 characters.");
        }

        return new Transaction(id, date, amount, description);
    }
}
