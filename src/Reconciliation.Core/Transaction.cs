namespace Reconciliation.Core;

public sealed record Transaction(string Id, DateOnly Date, decimal Amount, string Description);
