using System;
using System.Collections.Generic;

namespace FunctionalCore;

/// <summary>Combines independently evaluated outcomes with a common error type.</summary>
public static class Results
{
    /// <summary>Returns both success values or every failure error in argument order.</summary>
    /// <exception cref="ArgumentNullException">Either result is null.</exception>
    public static Result<(T1 First, T2 Second), NonEmptyErrors<E>> Combine<T1, T2, E>(
        Result<T1, E> first, Result<T2, E> second) where T1 : notnull where T2 : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (first.TryGetValue(out var firstValue) && second.TryGetValue(out var secondValue))
            return Result<(T1, T2), NonEmptyErrors<E>>.Success((firstValue, secondValue));

        var errors = new List<E>(2);
        CollectError(first, errors);
        CollectError(second, errors);
        return Result<(T1, T2), NonEmptyErrors<E>>.Failure(NonEmptyErrors<E>.FromFailures(errors));
    }

    /// <summary>Returns all three success values or every failure error in argument order.</summary>
    /// <exception cref="ArgumentNullException">Any result is null.</exception>
    public static Result<(T1 First, T2 Second, T3 Third), NonEmptyErrors<E>> Combine<T1, T2, T3, E>(
        Result<T1, E> first, Result<T2, E> second, Result<T3, E> third)
        where T1 : notnull where T2 : notnull where T3 : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(third);
        if (first.TryGetValue(out var firstValue) && second.TryGetValue(out var secondValue) &&
            third.TryGetValue(out var thirdValue))
            return Result<(T1, T2, T3), NonEmptyErrors<E>>.Success((firstValue, secondValue, thirdValue));

        var errors = new List<E>(3);
        CollectError(first, errors);
        CollectError(second, errors);
        CollectError(third, errors);
        return Result<(T1, T2, T3), NonEmptyErrors<E>>.Failure(NonEmptyErrors<E>.FromFailures(errors));
    }

    private static void CollectError<T, E>(Result<T, E> result, List<E> errors)
        where T : notnull where E : notnull
    {
        if (result.TryGetError(out var error))
            errors.Add(error);
    }
}
