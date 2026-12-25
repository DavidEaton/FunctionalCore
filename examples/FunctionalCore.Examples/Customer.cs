using System;

namespace FunctionalCore.Examples;

public record DomainError(string Field, string Message);
public sealed record CustomerNotFound(int Number) : DomainError("customer", $"Customer {Number} was not found.");
public sealed record AuthorizationConflict(OrderState State) : DomainError("authorization", $"Cannot authorize a {State} order.");

public sealed class Customer
{
    private Customer(int number, CustomerName name, EmailAddress email, PhoneNumber phone)
    {
        Number = number;
        Name = name.Value;
        Email = email.Value;
        Phone = phone.Value;
    }

    public int Number { get; }
    public string Name { get; }
    public string Email { get; }
    public string Phone { get; }

    public static Result<Customer, NonEmptyErrors<DomainError>> Create(
        string? name, string? email, string? phone, Func<int> allocateNumber)
    {
        ArgumentNullException.ThrowIfNull(allocateNumber);
        var fields = Results.Combine(CustomerName.Create(name), EmailAddress.Create(email), PhoneNumber.Create(phone));
        return fields.Bind(values => CreateFromFields(values.First, values.Second, values.Third, allocateNumber)
            .MapError(error => NonEmptyErrors<DomainError>.Create(error)));
    }

    private static Result<Customer, DomainError> CreateFromFields(CustomerName name, EmailAddress email,
        PhoneNumber phone, Func<int> allocateNumber)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(name.Value, email.Value))
            return Result<Customer, DomainError>.Failure(new DomainError("contact", "Choose a display name different from the email address."));

        return Result<Customer, DomainError>.Success(new Customer(allocateNumber(), name, email, phone));
    }
}
