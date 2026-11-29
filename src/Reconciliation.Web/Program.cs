using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Features;
using Reconciliation.Core;

const int maxFileBytes = 256 * 1024;
const int maxRequestBytes = 2 * maxFileBytes + 8 * 1024;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxRequestBytes);
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxRequestBytes;
    options.MemoryBufferThreshold = maxRequestBytes;
    options.ValueCountLimit = 4;
});
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<GroupStatus>(JsonNamingPolicy.CamelCase));
});

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/api/reconcile", Reconcile);

app.Run();

static async Task<IResult> Reconcile(HttpRequest request, CancellationToken cancellationToken)
{
    if (!request.HasFormContentType ||
        request.ContentType?.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase) != true)
    {
        return Results.Problem("Send the statement and ledger as multipart form files.",
            statusCode: StatusCodes.Status415UnsupportedMediaType);
    }

    // A result can contain the submitted records. Keep it out of intermediary and browser caches.
    request.HttpContext.Response.Headers.CacheControl = "no-store";

    IFormCollection form;
    try
    {
        form = await request.ReadFormAsync(cancellationToken);
    }
    catch (InvalidDataException)
    {
        return Results.Problem("The upload could not be read. Choose two CSV files and try again.",
            statusCode: StatusCodes.Status400BadRequest);
    }
    catch (BadHttpRequestException ex)
    {
        return Results.Problem("The upload could not be read. Use two CSV files under 256 KiB each.",
            statusCode: ex.StatusCode);
    }

    var statementFile = form.Files.GetFile("statement");
    var ledgerFile = form.Files.GetFile("ledger");
    if (form.Files.Count != 2 || statementFile is null || ledgerFile is null)
    {
        return Results.Problem("Choose one statement CSV and one ledger CSV.",
            statusCode: StatusCodes.Status400BadRequest);
    }

    if (statementFile.Length > maxFileBytes || ledgerFile.Length > maxFileBytes)
    {
        return Results.Problem("Each CSV file must be at most 256 KiB.",
            statusCode: StatusCodes.Status413PayloadTooLarge);
    }

    var errors = new Dictionary<string, string[]>();
    var statement = ReadFile(statementFile, "statement", errors);
    var ledger = ReadFile(ledgerFile, "ledger", errors);

    if (errors.Count > 0)
    {
        return Results.ValidationProblem(errors);
    }

    return Results.Ok(Reconciler.Compare(statement, ledger));
}

static IReadOnlyList<Transaction> ReadFile(IFormFile file, string fieldName, Dictionary<string, string[]> errors)
{
    try
    {
        using var stream = file.OpenReadStream();
        return CsvTransactions.Read(stream);
    }
    catch (CsvInputException ex)
    {
        errors.Add(fieldName, [ex.Message]);
        return [];
    }
}
