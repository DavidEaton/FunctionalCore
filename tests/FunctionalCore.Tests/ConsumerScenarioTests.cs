using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FunctionalCore.Examples;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

public class ConsumerScenarioTests
{
    [Fact] // EX-01
    public void FirstZeroSurvivesIdentityMappingAndStopsEnumeration()
    {
        static IEnumerable<int> Balances()
        {
            yield return 9;
            yield return 0;
            throw new InvalidOperationException("The search passed the first zero.");
        }
        BalanceSearch.First(Balances(), n => n == 0).ShouldBe(Maybe<int>.Some(0));
        BalanceSearch.First([9, 0], n => n < 0).ShouldBe(Maybe<int>.None);
        BalanceSearch.First([], _ => true).ShouldBe(Maybe<int>.None);
    }

    [Theory] // EX-02
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void InvalidNameReturnsOnlyTheFieldError(string? raw)
    {
        var result = CustomerName.Create(raw);
        result.TryGetValue(out var value).ShouldBeFalse();
        value.ShouldBeNull();
        result.TryGetError(out var error).ShouldBeTrue();
        error!.Field.ShouldBe("name");
    }

    [Fact]
    public void NamesUseTrimmedOrdinalValueEqualityAndHaveNoWritableValue()
    {
        var name = Value(CustomerName.Create("  Mary Ann  "));
        name.Value.ShouldBe("Mary Ann");
        (name with { }).ShouldBe(Value(CustomerName.Create("Mary Ann")));
        typeof(CustomerName).GetConstructors().ShouldBeEmpty();
        typeof(CustomerName).GetProperty(nameof(CustomerName.Value))!.CanWrite.ShouldBeFalse();
    }

    [Theory] // EX-04 and EX-06
    [InlineData("bad", false, 9, 1, "identifier", 0, 0, 0)]
    [InlineData("8", false, 8, 1, "customer", 1, 0, 0)]
    [InlineData("8", true, 9, 1, "vehicle", 1, 1, 0)]
    [InlineData("8", true, 8, 0, "order", 1, 1, 1)]
    [InlineData("8", true, 8, 35, "", 1, 1, 1)]
    public void OpenRunsOnlyReachableSteps(string id, bool found, int owner, int number,
        string field, int lookups, int vehicles, int allocations)
    {
        int searched = 0, loaded = 0, allocated = 0;
        var result = RepairOrder.Open(id, key =>
        {
            searched++;
            key.ShouldBe(8);
            return found ? Maybe<Customer>.Some(CustomerEight()) : Maybe<Customer>.None;
        }, () => { loaded++; return new Vehicle("Van", owner); }, () => { allocated++; return number; });
        (searched, loaded, allocated).ShouldBe((lookups, vehicles, allocations));
        var receipt = RepairDesk.Number(result);
        if (field.Length == 0)
        {
            Value(receipt).ShouldBe(number);
            RepairDesk.OptionalReceipt(receipt).ShouldBe(Maybe<int>.Some(number));
            RepairDesk.Describe(receipt).ShouldBe("Completed");
        }
        else
        {
            result.TryGetError(out var error).ShouldBeTrue();
            DomainError expected = field switch
            {
                "identifier" => new DomainError(field, "Enter a positive customer number."),
                "customer" => new CustomerNotFound(8),
                "vehicle" => new DomainError(field, "Vehicle belongs to another customer."),
                "order" => new DomainError(field, "No valid order number was allocated."),
                _ => throw new ArgumentOutOfRangeException(nameof(field))
            };
            error.ShouldBe(expected);
            receipt.TryGetError(out var carried).ShouldBeTrue();
            carried.ShouldBeSameAs(error);
            RepairDesk.OptionalReceipt(receipt).ShouldBe(Maybe<int>.None);
            RepairDesk.Describe(receipt).ShouldBe(field == "customer" ? "MissingCustomer" : "Rejected");
        }
    }

    [Theory] // EX-05 and EX-06
    [InlineData(true, false, 0, 0)]
    [InlineData(false, false, 1, 0)]
    [InlineData(false, true, 1, 1)]
    public async Task AuthorizationOwnsItsInvariantAndSaveOwnsItsOutcome(bool canceled, bool saved,
        int expectedSaves, int expectedLogs)
    {
        var order = Value(RepairOrder.Open("8", _ => Maybe<Customer>.Some(CustomerEight()),
            () => new Vehicle("Van", 8), () => 35));
        if (canceled) order.Cancel();
        int saves = 0, logs = 0;
        var storeError = new DomainError("store", "Revision changed.");
        using var cancellation = new CancellationTokenSource();
        var result = await RepairDesk.AuthorizeAndSave(order, (changed, token) =>
        {
            changed.ShouldBeSameAs(order);
            changed.State.ShouldBe(OrderState.Authorized);
            token.ShouldBe(cancellation.Token);
            saves++;
            return Task.FromResult(saved ? Result<Unit, DomainError>.Success(Unit.Value)
                : Result<Unit, DomainError>.Failure(storeError));
        }, () => logs++, cancellation.Token);
        (saves, logs).ShouldBe((expectedSaves, expectedLogs));
        order.State.ShouldBe(canceled ? OrderState.Canceled : OrderState.Authorized);
        if (canceled)
            RepairDesk.Describe(result).ShouldBe("Conflict");
        else if (!saved)
        {
            result.TryGetError(out var error).ShouldBeTrue();
            error.ShouldBeSameAs(storeError);
        }
        else
            Value(result).ShouldBe(Unit.Value);
        order.Authorize().IsFailure.ShouldBeTrue();
    }

    [Fact] // EX-06
    public void InterpretationUsesErrorTypesAndPreservesASuccessfulPayload()
    {
        var customer = CustomerEight();
        var success = Result<Customer, DomainError>.Success(customer);
        Value(RepairDesk.Translate(success)).ShouldBeSameAs(customer);

        var missing = new CustomerNotFound(8);
        var sameText = new DomainError("customer", missing.Message);
        var translated = RepairDesk.Translate(Result<int, DomainError>.Failure(missing));
        translated.ShouldBe(Result<int, DeskError>.Failure(DeskError.MissingCustomer));
        RepairDesk.Describe(Result<int, DomainError>.Failure(sameText)).ShouldBe("Rejected");
    }

    [Fact] // EX-07
    public async Task ImportLookupCanCancelItsWaitWhileTheSourceFinishes()
    {
        var lookup = new TaskCompletionSource<Result<ValidatedRow, RowError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        var waiting = ImportLookup.Quantity(lookup.Task, cancellation.Token);
        waiting.IsCompleted.ShouldBeFalse();
        cancellation.Cancel();
        var exception = await Record.ExceptionAsync(() => waiting);
        waiting.IsCanceled.ShouldBeTrue();
        exception.ShouldBeAssignableTo<OperationCanceledException>().CancellationToken.ShouldBe(cancellation.Token);
        lookup.Task.IsCompleted.ShouldBeFalse();
        lookup.SetResult(ValidatedRow.Create(new ImportRow(4, "0")));
        Value(await ImportLookup.Quantity(lookup.Task, default)).ShouldBe(0);
    }

    private static Customer CustomerEight() => Value(Customer.Create("Ada", "ada@example.org", "5550102", () => 8));
    private static T Value<T, E>(Result<T, E> result) where T : notnull where E : notnull =>
        result.Match(value => value, error => throw new InvalidOperationException(error.ToString()));
}
