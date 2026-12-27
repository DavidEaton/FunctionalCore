using System;
using System.Collections.Generic;
using System.Linq;
using FunctionalCore.Examples;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

public class ValidationScenarioTests
{
    // EX-03. Allocating a customer number marks entry into domain object construction.
    [Theory]
    [InlineData("", "invalid@", "12", "name,email,phone")]
    [InlineData("Ada", "invalid@", "5550102", "email")]
    [InlineData("ada@example.org", "Ada@example.org", "5550102", "contact")]
    [InlineData(" Ada ", "ada@example.org", "5550102", "")]
    public void CustomerConstructionRequiresEveryPrerequisite(string name, string email, string phone, string failedFields)
    {
        var issuedNumbers = 0;
        var result = Customer.Create(name, email, phone, () => ++issuedNumbers);
        if (failedFields.Length == 0)
        {
            var customer = result.Match(value => value, _ => throw new Exception());
            customer.Number.ShouldBe(1);
            customer.Name.ShouldBe("Ada");
            customer.Email.ShouldBe("ada@example.org");
            customer.Phone.ShouldBe("5550102");
            issuedNumbers.ShouldBe(1);
        }
        else
        {
            result.TryGetValue(out var customer).ShouldBeFalse();
            customer.ShouldBeNull();
            result.Match(_ => throw new Exception(), errors => errors.Select(error => error.Field).ToArray())
                .ShouldBe(failedFields.Split(','));
            issuedNumbers.ShouldBe(0);
        }
    }

    // EX-07 synchronous portion. Both modes receive the same rows.
    [Fact]
    public void ImportReportsErrorsInEncounterOrderAndSavesOnlyACompleteValidBatch()
    {
        ImportRow[] rows = [new(10, "3"), new(8, "bad"), new(5, "0"), new(3, "-2")];
        var visited = new List<int>();
        var saved = new List<IReadOnlyList<ValidatedRow>>();
        IEnumerable<ImportRow> Track(IEnumerable<ImportRow> input)
        {
            foreach (var row in input)
            {
                visited.Add(row.Number);
                yield return row;
            }
        }

        var first = ImportBatch.FailFast(Track(rows), saved.Add);
        first.Match(_ => throw new Exception(), error => error.RowNumber).ShouldBe(8);
        visited.ToArray().ShouldBe(new[] { 10, 8 });
        saved.ShouldBeEmpty();

        visited.Clear();
        var all = ImportBatch.CollectAll(Track(rows), saved.Add);
        var errors = all.Match(_ => throw new Exception(), reasons => reasons);
        errors.ToArray().ShouldBe(new[] {
            new RowError(8, "Enter a whole quantity."),
            new RowError(3, "Quantity must be nonnegative.")
        });
        visited.ToArray().ShouldBe(new[] { 10, 8, 5, 3 });
        saved.ShouldBeEmpty();

        ImportRow[] valid = [rows[0], rows[2]];
        visited.Clear();
        ImportBatch.CollectAll(Track(valid), saved.Add).IsSuccess.ShouldBeTrue();
        visited.ToArray().ShouldBe(new[] { 10, 5 });
        saved.Count.ShouldBe(1);
        saved[0].Select(row => (row.Number, row.Quantity)).ToArray().ShouldBe(new[] { (10, 3), (5, 0) });
    }
}
