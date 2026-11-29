# Transaction Reconciliation

A small ASP.NET Core app for comparing a bank statement with an internal ledger. Upload two fictional CSV exports to see matches, one-sided transactions, and groups that need review.

## Run the demo

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run this from the repository root.

```sh
dotnet run --project src/Reconciliation.Web -- --urls http://localhost:5080
```

Open [localhost:5080](http://localhost:5080) and select **Try sample data**. The sample includes a refund, two same-day payments for the same amount, and an entry present on each side only.

You can also run it with Docker.

```sh
docker build -t transaction-reconciliation .
docker run --rm -p 127.0.0.1:5080:8080 transaction-reconciliation
```

## How matching works

The app groups entries by exact calendar date and signed `decimal` amount. Both files use the same currency and sign convention. IDs identify rows within their source file. Each upload calculates a fresh report from those two files.

| Result | Rule | Included sample |
| --- | --- | --- |
| Matched | One entry on each side has the same date and amount | Two pairs |
| Needs review | The key appears on both sides and one side has multiple entries | One group |
| Statement only | The key appears only in the statement | One row |
| Ledger only | The key appears only in the ledger | One row |

For example, two statement payments of 85.50 on the same date could both match one ledger entry. The report preserves all three records together for review. The rule assumes that a unique date and amount on each side is sufficient for a match in this demo.

## API

`POST /api/reconcile` accepts two multipart files named `statement` and `ledger`. Send UTF-8 CSVs with the header `id,date,amount,description` in that order. Dates use `yyyy-mm-dd`. Amounts accept a leading sign, up to 12 whole digits and up to two decimal digits. Use a unique ID for each row within a file. Descriptions can be blank or quoted. Each file can contain up to 2,000 data rows and occupy at most 256 KiB.

```sh
curl --fail-with-body -F 'statement=@src/Reconciliation.Web/wwwroot/samples/statement.csv' -F 'ledger=@src/Reconciliation.Web/wwwroot/samples/ledger.csv' http://localhost:5080/api/reconcile
```

The response includes `summary` counts and `groups` containing the original rows on each side. Invalid CSVs return field-specific errors with HTTP 400. Files over the limit return HTTP 413.

## Code and tests

| Location | Responsibility |
| --- | --- |
| `src/Reconciliation.Core` | CSV validation, matching rules, and report model |
| `src/Reconciliation.Web` | ASP.NET Core endpoints and the browser demo |
| `tests/Reconciliation.Tests` | xUnit tests for matching, ambiguity, and CSV validation |
| `tests/smoke.py` | HTTP checks against a running app using Python 3 |

```sh
dotnet test Reconciliation.slnx --configuration Release
python3 tests/smoke.py http://localhost:5080
```

GitHub Actions runs the unit tests, builds the Docker image, and runs the HTTP checks against that image. Start with `CsvTransactions.Read`, then follow `Reconciler.Compare` to see how a parsed row becomes part of the report.

A useful first extension is to try matching on a shared payment reference within a group that needs review. Add a test where two same-date payments have equal amounts and only one reference appears on both sides.

Initial prototype prepared with AI assistance.
