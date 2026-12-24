using System;
using System.Linq;
using System.Net.Mail;

namespace FunctionalCore.Examples;

public sealed record DomainError(string Field, string Message);

// EX-03. These field rules and the display-name policy belong to this example.
public sealed class Customer
{
    private Customer(int number, string name, string email, string phone)
    {
        Number = number;
        Name = name;
        Email = email;
        Phone = phone;
    }

    public int Number { get; }
    public string Name { get; }
    public string Email { get; }
    public string Phone { get; }

    public static Result<Customer, NonEmptyErrors<DomainError>> Create(
        string? name, string? email, string? phone, Func<int> allocateNumber)
    {
        ArgumentNullException.ThrowIfNull(allocateNumber);
        var checkedName = Trimmed(name)
            .Where(value => value.Length > 0)
            .ToResult(() => new DomainError("name", "Enter a display name."));

        var checkedEmail = ParseEmail(email).MapError(message => new DomainError("email", message));

        var checkedPhone = Trimmed(phone)
            .Where(value => value.Length is >= 7 and <= 15 && value.All(char.IsAsciiDigit))
            .ToResult(() => new DomainError("phone", "Use 7 to 15 digits."));

        return Results.Combine(checkedName, checkedEmail, checkedPhone)
            .Bind(fields => CreateFromFields(fields.First, fields.Second, fields.Third, allocateNumber)
                .MapError(error => NonEmptyErrors<DomainError>.Create(error)));
    }

    private static Maybe<string> Trimmed(string? input) =>
        Maybe.FromNullableReference(input).Map(value => value.Trim());

    private static Result<string, string> ParseEmail(string? email) =>
        email is not null && MailAddress.TryCreate(email, out var address)
            ? Result<string, string>.Success(address.Address)
            : Result<string, string>.Failure("Enter an email address.");

    private static Result<Customer, DomainError> CreateFromFields(string name, string email, string phone, Func<int> allocateNumber)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(name, email))
            return Result<Customer, DomainError>.Failure(new DomainError("contact", "Choose a display name different from the email address."));

        return Result<Customer, DomainError>.Success(new Customer(allocateNumber(), name, email, phone));
    }
}
