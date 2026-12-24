using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace FunctionalCore;

/// <summary>Lookup, selection and validation of sequences.</summary>
public static class EnumerableExtensions
{
    /// <summary>Finds the first matching element in encounter order, or returns None.</summary>
    /// <remarks>The search stops at the first match. The enumerator is disposed on completion,
    /// early return, or exception. This behavior is provisional pending owner decision D-10.</remarks>
    /// <exception cref="ArgumentNullException">The source or predicate is null.</exception>
    /// <exception cref="InvalidOperationException">The source yields a null element before
    /// the search completes. The predicate never receives that element.</exception>
    public static Maybe<T> Find<T>(this IEnumerable<T> source, Func<T, bool> predicate) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);
        foreach (var element in source)
        {
            if (element is null)
                throw new InvalidOperationException("The sequence yielded a null element.");
            if (predicate(element))
                return Maybe<T>.Some(element);
        }

        return Maybe<T>.None;
    }

    /// <summary>Yields each present value in source order, including default-valued payloads.</summary>
    /// <remarks>Each enumeration reads the source anew. Early exit and exceptions dispose the
    /// active source enumerator. Source exceptions propagate during enumeration.</remarks>
    /// <exception cref="ArgumentNullException">The source is null at the time of the call.</exception>
    public static IEnumerable<T> Choose<T>(this IEnumerable<Maybe<T>> source) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        return PresentValues(source);

        static IEnumerable<T> PresentValues(IEnumerable<Maybe<T>> items)
        {
            foreach (var item in items)
            {
                if (item.TryGetValue(out var value))
                    yield return value;
            }
        }
    }

    /// <summary>Collects success values in order into a read-only snapshot. Stops at the first failure.</summary>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidOperationException">An encountered result is null.</exception>
    public static Result<IReadOnlyList<T>, E> Sequence<T, E>(this IEnumerable<Result<T, E>> source)
        where T : notnull where E : notnull => source.Traverse(static result => result);

    /// <summary>Applies the transform once per visited input and stops at the first failure.
    /// Complete success produces a read-only snapshot in encounter order, including for empty input.</summary>
    /// <exception cref="ArgumentNullException">The source or transform is null.</exception>
    /// <exception cref="InvalidOperationException">An encountered input or a transform result is null.</exception>
    public static Result<IReadOnlyList<U>, E> Traverse<T, U, E>(
        this IEnumerable<T> source, Func<T, Result<U, E>> transform)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(transform);
        var values = new List<U>();
        foreach (var item in source)
        {
            switch (TransformItem(item, transform))
            {
                case Result<U, E>.SuccessCase success:
                    values.Add(success.Value);
                    break;
                case Result<U, E>.FailureCase failure:
                    return Result<IReadOnlyList<U>, E>.Failure(failure.Error);
            }
        }
        return Result<IReadOnlyList<U>, E>.Success(values.ToImmutableList());
    }

    /// <summary>Reads a finite sequence once. Returns all values on success or all errors on failure,
    /// preserving order and duplicates.</summary>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="InvalidOperationException">An encountered result is null.</exception>
    public static Result<IReadOnlyList<T>, NonEmptyErrors<E>> SequenceAll<T, E>(this IEnumerable<Result<T, E>> source)
        where T : notnull where E : notnull => source.TraverseAll(static result => result);

    /// <summary>Transforms every element of a finite source once, sequentially. Returns a read-only snapshot
    /// of all values when every transform succeeds, otherwise all failure errors in encounter order.</summary>
    /// <remarks>Exceptions from enumeration or the transform propagate even after an earlier failure.</remarks>
    /// <exception cref="ArgumentNullException">The source or transform is null.</exception>
    /// <exception cref="InvalidOperationException">An encountered input or a transform result is null.</exception>
    public static Result<IReadOnlyList<U>, NonEmptyErrors<E>> TraverseAll<T, U, E>(
        this IEnumerable<T> source, Func<T, Result<U, E>> transform)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(transform);
        List<U>? values = [];
        var errors = new List<E>();
        foreach (var item in source)
        {
            switch (TransformItem(item, transform))
            {
                case Result<U, E>.SuccessCase success:
                    values?.Add(success.Value);
                    break;
                case Result<U, E>.FailureCase failure:
                    values = null;
                    errors.Add(failure.Error);
                    break;
            }
        }
        return values is null
            ? Result<IReadOnlyList<U>, NonEmptyErrors<E>>.Failure(NonEmptyErrors<E>.FromFailures(errors))
            : Result<IReadOnlyList<U>, NonEmptyErrors<E>>.Success(values.ToImmutableList());
    }

    private static Result<U, E> TransformItem<T, U, E>(T item, Func<T, Result<U, E>> transform)
        where T : notnull where U : notnull where E : notnull
    {
        if (item is null)
            throw new InvalidOperationException("The sequence yielded a null element.");
        return Callback.RequireOutput(transform(item));
    }
}
