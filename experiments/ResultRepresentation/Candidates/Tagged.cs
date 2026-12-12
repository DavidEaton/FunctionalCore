using System;
using System.Collections.Generic;

namespace Candidates.Tagged;

public sealed class Outcome<T, E> : IEquatable<Outcome<T, E>> where T : notnull where E : notnull
{
    private Outcome(bool succeeded, object payload)
    {
        IsSuccess = succeeded;
        Payload = payload;
    }

    public bool IsSuccess { get; }
    public object Payload { get; }

    public static Outcome<T, E> Success(T value) =>
        new(true, value ?? throw new ArgumentNullException(nameof(value)));

    public static Outcome<T, E> Failure(E error) =>
        new(false, error ?? throw new ArgumentNullException(nameof(error)));

    public bool Equals(Outcome<T, E>? other) =>
        other is not null && IsSuccess == other.IsSuccess &&
        (IsSuccess
            ? EqualityComparer<T>.Default.Equals((T)Payload, (T)other.Payload)
            : EqualityComparer<E>.Default.Equals((E)Payload, (E)other.Payload));

    public override bool Equals(object? other) => Equals(other as Outcome<T, E>);

    public override int GetHashCode() => IsSuccess
        ? HashCode.Combine(true, (T)Payload)
        : HashCode.Combine(false, (E)Payload);
}
