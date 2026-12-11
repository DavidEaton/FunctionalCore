using System;

namespace Candidates.Hierarchy;

public closed record class Outcome<T, E> where T : notnull where E : notnull
{
    private Outcome() { }

    public sealed record SuccessCase : Outcome<T, E>
    {
        internal SuccessCase(T value) => Value = value ?? throw new ArgumentNullException(nameof(value));
        public T Value { get; }
    }

    public sealed record FailureCase : Outcome<T, E>
    {
        internal FailureCase(E error) => Error = error ?? throw new ArgumentNullException(nameof(error));
        public E Error { get; }
    }

    public static Outcome<T, E> Success(T value) => new SuccessCase(value);
    public static Outcome<T, E> Failure(E error) => new FailureCase(error);
}
