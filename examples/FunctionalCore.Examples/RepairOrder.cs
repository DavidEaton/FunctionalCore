using System;
using System.Globalization;

namespace FunctionalCore.Examples;

public enum OrderState { Draft, Authorized, Canceled }

public sealed record Vehicle(string Registration, int CustomerNumber)
{
    internal Result<Vehicle, DomainError> ForCustomer(Customer customer) =>
        customer.Number == CustomerNumber
            ? Result<Vehicle, DomainError>.Success(this)
            : Result<Vehicle, DomainError>.Failure(new DomainError("vehicle", "Vehicle belongs to another customer."));
}

public sealed class RepairOrder
{
    private RepairOrder(int number, Customer customer, Vehicle vehicle)
    {
        Number = number;
        Customer = customer;
        Vehicle = vehicle;
    }

    public int Number { get; }
    public Customer Customer { get; }
    public Vehicle Vehicle { get; }
    public OrderState State { get; private set; } = OrderState.Draft;

    public static Result<RepairOrder, DomainError> Open(string? customerId, Func<int, Maybe<Customer>> lookup,
        Func<Vehicle> loadVehicle, Func<int> allocateNumber)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentNullException.ThrowIfNull(loadVehicle);
        ArgumentNullException.ThrowIfNull(allocateNumber);
        var id = int.TryParse(customerId, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
            ? Result<int, DomainError>.Success(number)
            : Result<int, DomainError>.Failure(new DomainError("identifier", "Enter a positive customer number."));

        return id.Bind(key => lookup(key).ToResult<DomainError>(() => new CustomerNotFound(key)))
            .Bind(customer => loadVehicle().ForCustomer(customer)
                .Bind(vehicle => Create(allocateNumber(), customer, vehicle)));
    }

    private static Result<RepairOrder, DomainError> Create(int number, Customer customer, Vehicle vehicle) =>
        number > 0
            ? Result<RepairOrder, DomainError>.Success(new RepairOrder(number, customer, vehicle))
            : Result<RepairOrder, DomainError>.Failure(new DomainError("order", "No valid order number was allocated."));

    public void Cancel() => State = OrderState.Canceled;

    public Result<Unit, DomainError> Authorize()
    {
        if (State != OrderState.Draft)
            return Result<Unit, DomainError>.Failure(new AuthorizationConflict(State));

        State = OrderState.Authorized;
        return Result<Unit, DomainError>.Success(Unit.Value);
    }
}
