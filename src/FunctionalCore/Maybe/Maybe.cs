using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace FunctionalCore;

/// <summary>A present, non-null value or absence. Zero initialization represents absence.</summary>
/// <remarks>Payloads are held by value or reference as supplied. Mutating a reference payload
/// can affect equality and hashing when its own comparer observes those mutations.</remarks>
public readonly record struct Maybe<T> where T : notnull
{
    // The default field is read as a payload only when HasValue is true.
    private readonly T value;

    private Maybe(T value)
    {
        this.value = value;
        HasValue = true;
    }

    /// <summary>Gets the absent value.</summary>
    public static Maybe<T> None => default;

    /// <summary>Creates a present value, rejecting null.</summary>
    public static Maybe<T> Some(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Maybe<T>(value);
    }

    /// <summary>Gets whether a payload is present.</summary>
    public bool HasValue { get; }

    /// <summary>Gets whether the payload is absent.</summary>
    public bool HasNoValue => !HasValue;

    /// <summary>Returns true and the payload when present, otherwise false and the type default.</summary>
    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = this.value;
        return HasValue;
    }

    /// <summary>Transforms a present payload once.</summary>
    public Maybe<U> Map<U>(Func<T, U> transform) where U : notnull
    {
        ArgumentNullException.ThrowIfNull(transform);
        return HasValue ? Maybe<U>.Some(Callback.RequireOutput(transform(value))) : Maybe<U>.None;
    }

    /// <summary>Applies a Maybe-returning function to a present payload.</summary>
    public Maybe<U> Bind<U>(Func<T, Maybe<U>> next) where U : notnull
    {
        ArgumentNullException.ThrowIfNull(next);
        return HasValue ? next(value) : Maybe<U>.None;
    }

    /// <summary>Keeps a present payload when it satisfies the predicate.</summary>
    public Maybe<T> Where(Func<T, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return HasValue && predicate(value) ? this : None;
    }

    /// <summary>Evaluates exactly the branch corresponding to this case.</summary>
    public U Match<U>(Func<T, U> some, Func<U> none) where U : notnull
    {
        ArgumentNullException.ThrowIfNull(some);
        ArgumentNullException.ThrowIfNull(none);
        return Callback.RequireOutput(HasValue ? some(value) : none());
    }

    /// <summary>Invokes an action on a present payload and preserves the original outcome.</summary>
    public Maybe<T> Tap(Action<T> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (HasValue)
            action(value);
        return this;
    }

    /// <summary>Evaluates the alternative only for absence.</summary>
    public Maybe<T> OrElse(Func<Maybe<T>> alternative)
    {
        ArgumentNullException.ThrowIfNull(alternative);
        return HasValue ? this : alternative();
    }

    /// <summary>Returns the payload when present, otherwise the non-null fallback.</summary>
    public T GetValueOrDefault(T fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        return HasValue ? value : fallback;
    }

    /// <summary>Returns the payload when present, otherwise invokes the fallback once.</summary>
    public T GetValueOrDefault(Func<T> fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        return HasValue ? value : Callback.RequireOutput(fallback());
    }

    /// <summary>Returns a success with the present value, or creates a failure by invoking the error factory once.</summary>
    /// <exception cref="ArgumentNullException">The error factory is null.</exception>
    /// <exception cref="InvalidOperationException">The invoked error factory returns null.</exception>
    public Result<T, E> ToResult<E>(Func<E> errorFactory) where E : notnull
    {
        ArgumentNullException.ThrowIfNull(errorFactory);
        return HasValue ? Result<T, E>.Success(value) : Result<T, E>.Failure(Callback.RequireOutput(errorFactory()));
    }

    /// <summary>Compares cases and uses the default payload comparer for two present values.</summary>
    public bool Equals(Maybe<T> other) =>
        HasValue == other.HasValue && (!HasValue || EqualityComparer<T>.Default.Equals(value, other.value));

    /// <inheritdoc/>
    public override int GetHashCode() => HasValue ? HashCode.Combine(true, value) : 0;
}

/// <summary>Explicit conversions at nullable input boundaries.</summary>
public static class Maybe
{
    /// <summary>Converts a nullable reference to a present value or absence.</summary>
    public static Maybe<T> FromNullableReference<T>(T? value) where T : class =>
        value is null ? Maybe<T>.None : Maybe<T>.Some(value);

    /// <summary>Converts a nullable value type to a present value or absence.</summary>
    public static Maybe<T> FromNullableValue<T>(T? value) where T : struct =>
        value.HasValue ? Maybe<T>.Some(value.Value) : Maybe<T>.None;
}
