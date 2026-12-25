using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FunctionalCore.Examples;

public static class BalanceSearch
{
    public static Maybe<int> First(IEnumerable<int> balances, Func<int, bool> predicate) =>
        balances.Find(predicate).Map(balance => balance);
}

public enum DeskError { MissingCustomer, Conflict, Rejected }

public static class RepairDesk
{
    public static Result<int, DomainError> Number(Result<RepairOrder, DomainError> opened) =>
        opened.Map(order => order.Number);

    // A receipt badge only needs to know whether an order number is available.
    public static Maybe<int> OptionalReceipt(Result<int, DomainError> number) => number.ToMaybe();

    public static Result<T, DeskError> Translate<T>(Result<T, DomainError> result) where T : notnull =>
        result.MapError(error => error switch
        {
            CustomerNotFound => DeskError.MissingCustomer,
            AuthorizationConflict => DeskError.Conflict,
            _ => DeskError.Rejected
        });

    public static string Describe<T>(Result<T, DomainError> result) where T : notnull =>
        Translate(result).Match(_ => "Completed", error => error.ToString());

    public static async Task<Result<Unit, DomainError>> AuthorizeAndSave(RepairOrder order,
        Func<RepairOrder, CancellationToken, Task<Result<Unit, DomainError>>> save, Action log,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(log);
        cancellationToken.ThrowIfCancellationRequested();
        var saved = await order.Authorize().BindAsync((_, token) => save(order, token), cancellationToken);
        return saved.Tap(_ => log());
    }
}

public static class ImportLookup
{
    public static Task<Result<int, RowError>> Quantity(Task<Result<ValidatedRow, RowError>> lookup,
        CancellationToken cancellationToken) => lookup.MapAsync(row => row.Quantity, cancellationToken);
}
