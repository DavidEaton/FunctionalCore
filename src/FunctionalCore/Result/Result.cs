using System;

namespace FunctionalCore;

/// <summary>A success containing a value or a failure containing an error.</summary>
/// <remarks>The default reference is null. Copies are shallow. Mutating a payload may
/// change equality and hashing when its default comparer observes those mutations.</remarks>
public closed record class Result<T, E> where T : notnull where E : notnull
{
    private Result() { }

    /// <summary>A successful outcome.</summary>
    public sealed record SuccessCase : Result<T, E>
    {
        internal SuccessCase(T value) => Value = value ?? throw new ArgumentNullException(nameof(value));

        /// <summary>Gets the non-null success payload.</summary>
        public T Value { get; }
    }

    /// <summary>A failed outcome.</summary>
    public sealed record FailureCase : Result<T, E>
    {
        internal FailureCase(E error) => Error = error ?? throw new ArgumentNullException(nameof(error));

        /// <summary>Gets the non-null failure payload.</summary>
        public E Error { get; }
    }

    /// <summary>Creates a successful outcome.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public static Result<T, E> Success(T value) => new SuccessCase(value);

    /// <summary>Creates a failed outcome.</summary>
    /// <exception cref="ArgumentNullException">The error is null.</exception>
    public static Result<T, E> Failure(E error) => new FailureCase(error);

    /// <summary>Gets whether this outcome contains a success payload.</summary>
    public bool IsSuccess => this is SuccessCase;

    /// <summary>Gets whether this outcome contains a failure payload.</summary>
    public bool IsFailure => this is FailureCase;
}
