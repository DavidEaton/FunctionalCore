using System;
using System.Collections;
using System.Collections.Generic;

namespace FunctionalCore;

/// <summary>An ordered, nonempty snapshot of errors. Duplicate errors retain their positions.</summary>
/// <remarks>Equality and hashing use the default element comparer. The snapshot is shallow.
/// Mutating an error can change its equality or hash code.</remarks>
public sealed class NonEmptyErrors<E> : IReadOnlyList<E>, IEquatable<NonEmptyErrors<E>> where E : notnull
{
    private readonly E[] errors;

    private NonEmptyErrors(E[] ownedErrors) => errors = ownedErrors;

    /// <summary>Copies the first error and any additional errors into a new collection.</summary>
    /// <exception cref="ArgumentNullException">The first error or the remaining array is null.</exception>
    /// <exception cref="ArgumentException">An element of the remaining array is null.</exception>
    public static NonEmptyErrors<E> Create(E first, params E[] remaining)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(remaining);
        var snapshot = new E[checked(1 + remaining.Length)];
        snapshot[0] = first;
        for (int i = 0; i < remaining.Length; i++)
        {
            snapshot[i + 1] = remaining[i] ??
                throw new ArgumentException($"remaining[{i}] is null.", nameof(remaining));
        }
        return new NonEmptyErrors<E>(snapshot);
    }

    // The combinators collect only the guarded Error of a FailureCase.
    internal static NonEmptyErrors<E> FromFailures(List<E> failures)
    {
        if (failures.Count == 0)
            throw new InvalidOperationException("At least one failure is required.");
        return new NonEmptyErrors<E>(failures.ToArray());
    }

    /// <summary>Gets the number of errors.</summary>
    public int Count => errors.Length;

    /// <summary>Gets the error at the given zero-based position.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The position is outside the collection.</exception>
    public E this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return errors[index];
        }
    }

    /// <summary>Returns a new collection containing these errors followed by the other errors.</summary>
    /// <exception cref="ArgumentNullException">The other collection is null.</exception>
    public NonEmptyErrors<E> Append(NonEmptyErrors<E> other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new NonEmptyErrors<E>([.. errors, .. other.errors]);
    }

    /// <inheritdoc/>
    public IEnumerator<E> GetEnumerator() => ((IEnumerable<E>)errors).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <inheritdoc/>
    public bool Equals(NonEmptyErrors<E>? other) =>
        ReferenceEquals(this, other) ||
        (other is not null && errors.AsSpan().SequenceEqual(other.errors, EqualityComparer<E>.Default));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NonEmptyErrors<E> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var error in errors)
            hash.Add(error);
        return hash.ToHashCode();
    }

    /// <summary>Tests for equal error sequences.</summary>
    public static bool operator ==(NonEmptyErrors<E>? left, NonEmptyErrors<E>? right) => object.Equals(left, right);

    /// <summary>Tests for unequal error sequences.</summary>
    public static bool operator !=(NonEmptyErrors<E>? left, NonEmptyErrors<E>? right) => !(left == right);
}
