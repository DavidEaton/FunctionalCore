using System;
using System.Collections.Generic;
using System.Linq;
using FunctionalCore;
using FunctionalCore.Examples;

var issuedNumbers = 0;
var customer = Customer.Create("", "invalid@", "12", () => ++issuedNumbers);
Console.WriteLine(customer.Match(
    value => $"Created customer {value.Number}.",
    errors => $"Customer validation failed for {string.Join(", ", errors.Select(e => e.Field))}."));
Console.WriteLine($"{issuedNumbers} customer numbers issued.");

ImportRow[] rows = [new(10, "3"), new(8, "bad"), new(5, "0"), new(3, "-2")];
var saved = new List<IReadOnlyList<ValidatedRow>>();
var first = rows.Traverse(ValidatedRow.Create).Tap(saved.Add);
var all = rows.TraverseAll(ValidatedRow.Create).Tap(saved.Add);
Console.WriteLine(first.Match(_ => "All rows passed.", e => $"Traverse stopped at row {e.RowNumber}."));
Console.WriteLine(all.Match(_ => "All rows passed.",
    errors => $"TraverseAll reported rows {string.Join(", ", errors.Select(e => e.RowNumber))}."));
Console.WriteLine($"{saved.Count} import batches saved.");
