using System.Linq;
using System.Net.Mail;

namespace FunctionalCore.Examples;

// These normalization and validation rules belong to the example workshop.
public sealed record CustomerName
{
    private CustomerName(string value) => Value = value;
    public string Value { get; }

    public static Result<CustomerName, DomainError> Create(string? input) =>
        string.IsNullOrWhiteSpace(input)
            ? Result<CustomerName, DomainError>.Failure(new DomainError("name", "Enter a display name."))
            : Result<CustomerName, DomainError>.Success(new CustomerName(input.Trim()));
}

public sealed record EmailAddress
{
    private EmailAddress(string value) => Value = value;
    public string Value { get; }

    public static Result<EmailAddress, DomainError> Create(string? input) =>
        input is not null && MailAddress.TryCreate(input, out var address)
            ? Result<EmailAddress, DomainError>.Success(new EmailAddress(address.Address))
            : Result<EmailAddress, DomainError>.Failure(new DomainError("email", "Enter an email address."));
}

public sealed record PhoneNumber
{
    private PhoneNumber(string value) => Value = value;
    public string Value { get; }

    public static Result<PhoneNumber, DomainError> Create(string? input)
    {
        var digits = input?.Trim();
        return digits is { Length: >= 7 and <= 15 } && digits.All(char.IsAsciiDigit)
            ? Result<PhoneNumber, DomainError>.Success(new PhoneNumber(digits))
            : Result<PhoneNumber, DomainError>.Failure(new DomainError("phone", "Use 7 to 15 digits."));
    }
}
