using System;
using System.Collections.Generic;

namespace FunctionalCore;

/// <summary>Lookup and selection operations for sequences.</summary>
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
}
