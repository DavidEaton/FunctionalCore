using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FunctionalCore;
using FunctionalCore.Examples;

int[] balances = [10, 0, 4];
foreach (var match in new[] { BalanceSearch.First(balances, n => n == 0), BalanceSearch.First(balances, n => n < 0) })
    Console.WriteLine(match.Match(n => $"Found balance {n}.", () => "Balance absent."));

Console.WriteLine(CustomerName.Create(" Ada ").Match(name => $"Normalized name is {name.Value}.", error => error.Message));
var issuedNumbers = 0;
var customer = Customer.Create("", "invalid@", "12", () => ++issuedNumbers);
Console.WriteLine(customer.Match(
    value => $"Created customer {value.Number}.",
    errors => $"Customer validation failed for {string.Join(", ", errors.Select(e => e.Field))}."));
Console.WriteLine($"{issuedNumbers} customer numbers issued.");

var registered = Customer.Create("Ada", "ada@example.org", "5550102", () => 8)
    .Match(person => person, errors => throw new InvalidOperationException(errors[0].Message));
Maybe<Customer> Lookup(int number) => number == registered.Number ? Maybe<Customer>.Some(registered) : Maybe<Customer>.None;
Result<RepairOrder, DomainError> Open(string id) =>
    RepairOrder.Open(id, Lookup, () => new Vehicle("Shop van", 8), () => 35);

var opened = Open("8");
Console.WriteLine(RepairDesk.OptionalReceipt(RepairDesk.Number(opened)).Match(n => $"Receipt for order {n}.", () => "No receipt."));
Console.WriteLine($"Missing customer outcome is {RepairDesk.Describe(Open("9"))}.");
if (opened.TryGetValue(out var order))
{
    var savedOrder = await RepairDesk.AuthorizeAndSave(order, (_, _) =>
        Task.FromResult(Result<Unit, DomainError>.Failure(new DomainError("store", "Revision changed."))),
        () => Console.WriteLine("Saved authorization."), default);
    Console.WriteLine($"Save outcome is {RepairDesk.Describe(savedOrder)}. In-memory state is {order.State}.");
    Console.WriteLine($"Second authorization outcome is {RepairDesk.Describe(order.Authorize())}.");
}

ImportRow[] rows = [new(10, "3"), new(8, "bad"), new(5, "0"), new(3, "-2")];
var saved = new List<IReadOnlyList<ValidatedRow>>();
var first = ImportBatch.FailFast(rows, saved.Add);
var all = ImportBatch.CollectAll(rows, saved.Add);
Console.WriteLine(first.Match(_ => "All rows passed.", e => $"Traverse stopped at row {e.RowNumber}."));
Console.WriteLine(all.Match(_ => "All rows passed.",
    errors => $"TraverseAll reported rows {string.Join(", ", errors.Select(e => e.RowNumber))}."));
Console.WriteLine($"{saved.Count} import batches saved.");

var lookup = new TaskCompletionSource<Result<ValidatedRow, RowError>>(TaskCreationOptions.RunContinuationsAsynchronously);
using var cancellation = new CancellationTokenSource();
var waiting = ImportLookup.Quantity(lookup.Task, cancellation.Token);
cancellation.Cancel();
try
{
    await waiting;
}
catch (OperationCanceledException) when (waiting.IsCanceled)
{
    Console.WriteLine("Import lookup wait canceled.");
}
lookup.SetResult(ValidatedRow.Create(rows[0]));
Console.WriteLine($"Upstream lookup completed with quantity {(await ImportLookup.Quantity(lookup.Task, default)).Match(n => n.ToString(), e => e.Message)}.");
