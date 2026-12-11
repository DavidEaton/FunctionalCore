using System;
using System.Collections.Generic;

namespace FunctionalCore;

/// <summary>Lookup operations for sequences of non-null elements.</summary>
public static class EnumerableExtensions
{
    /// <summary>Finds the first matching element in encounter order, or returns None.
    /// An encountered null element raises InvalidOperationException before predicate evaluation.</summary>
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
}
