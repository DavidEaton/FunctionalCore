using System;
using System.Diagnostics.CodeAnalysis;

namespace FunctionalCore;

/// <summary>Observes and composes typed results.</summary>
/// <remarks>Each operation validates the receiver and required delegates at invocation.
/// Selected callbacks run once. For asynchronous operations the returned task carries callback
/// exceptions and cancellation. Cancellation takes precedence at entry, after awaiting the
/// source and before EnsureAsync constructs an error. Canceling a wait leaves the upstream
/// operation under its caller's control. A callback in progress can still complete successfully.</remarks>
public static partial class ResultExtensions
{
    /// <summary>Returns true and the value for a success, otherwise false and the type default.</summary>
    /// <exception cref="ArgumentNullException">The result is null.</exception>
    public static bool TryGetValue<T, E>(this Result<T, E> result, [MaybeNullWhen(false)] out T value)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result is Result<T, E>.SuccessCase active)
        {
            value = active.Value;
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>Returns true and the error for a failure, otherwise false and the type default.</summary>
    /// <exception cref="ArgumentNullException">The result is null.</exception>
    public static bool TryGetError<T, E>(this Result<T, E> result, [MaybeNullWhen(false)] out E error)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result is Result<T, E>.FailureCase active)
        {
            error = active.Error;
            return true;
        }

        error = default;
        return false;
    }

    /// <summary>Transforms a success value once or carries the original failure error forward.</summary>
    /// <exception cref="ArgumentNullException">The result or transform is null.</exception>
    /// <exception cref="InvalidOperationException">The transform returns null.</exception>
    public static Result<U, E> Map<T, E, U>(this Result<T, E> result, Func<T, U> transform)
        where T : notnull where E : notnull where U : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(transform);
        return result switch
        {
            Result<T, E>.SuccessCase success => Result<U, E>.Success(Callback.RequireOutput(transform(success.Value))),
            Result<T, E>.FailureCase failure => Result<U, E>.Failure(failure.Error)
        };
    }

    /// <summary>Returns the next computation's result on success or carries the original failure error forward.</summary>
    /// <exception cref="ArgumentNullException">The result or next function is null.</exception>
    /// <exception cref="InvalidOperationException">The next function returns null.</exception>
    public static Result<U, E> Bind<T, E, U>(this Result<T, E> result, Func<T, Result<U, E>> next)
        where T : notnull where E : notnull where U : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(next);
        return result switch
        {
            Result<T, E>.SuccessCase success => Callback.RequireOutput(next(success.Value)),
            Result<T, E>.FailureCase failure => Result<U, E>.Failure(failure.Error)
        };
    }

    /// <summary>Transforms a failure error once or carries the original success value forward.</summary>
    /// <exception cref="ArgumentNullException">The result or transform is null.</exception>
    /// <exception cref="InvalidOperationException">The transform returns null.</exception>
    public static Result<T, F> MapError<T, E, F>(this Result<T, E> result, Func<E, F> transform)
        where T : notnull where E : notnull where F : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(transform);
        return result switch
        {
            Result<T, E>.SuccessCase success => Result<T, F>.Success(success.Value),
            Result<T, E>.FailureCase failure => Result<T, F>.Failure(Callback.RequireOutput(transform(failure.Error)))
        };
    }

    /// <summary>Checks a success value and creates an error only when the predicate rejects it.
    /// A prior failure skips both callbacks.</summary>
    /// <exception cref="ArgumentNullException">The result, predicate or error factory is null.</exception>
    /// <exception cref="InvalidOperationException">The invoked error factory returns null.</exception>
    public static Result<T, E> Ensure<T, E>(this Result<T, E> result, Func<T, bool> predicate, Func<T, E> errorFactory)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);
        if (result is Result<T, E>.SuccessCase success && !predicate(success.Value))
            return Result<T, E>.Failure(Callback.RequireOutput(errorFactory(success.Value)));

        return result;
    }

    /// <summary>Returns the output of the single callback selected by the case.</summary>
    /// <exception cref="ArgumentNullException">The result or either callback is null.</exception>
    /// <exception cref="InvalidOperationException">The selected callback returns null.</exception>
    public static U Match<T, E, U>(this Result<T, E> result, Func<T, U> success, Func<E, U> failure)
        where T : notnull where E : notnull where U : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(success);
        ArgumentNullException.ThrowIfNull(failure);
        return Callback.RequireOutput(result switch
        {
            Result<T, E>.SuccessCase present => success(present.Value),
            Result<T, E>.FailureCase failed => failure(failed.Error)
        });
    }

    /// <summary>Observes a success value once and preserves the outcome. The caller owns any side effects.</summary>
    /// <exception cref="ArgumentNullException">The result or action is null.</exception>
    public static Result<T, E> Tap<T, E>(this Result<T, E> result, Action<T> action)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(action);
        if (result is Result<T, E>.SuccessCase success)
            action(success.Value);

        return result;
    }

    /// <summary>Observes a failure error once and preserves the outcome. The caller owns any side effects.</summary>
    /// <exception cref="ArgumentNullException">The result or action is null.</exception>
    public static Result<T, E> TapError<T, E>(this Result<T, E> result, Action<E> action)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(action);
        if (result is Result<T, E>.FailureCase failure)
            action(failure.Error);

        return result;
    }

    /// <summary>Keeps a success or invokes recovery with the original error. A recovery failure supplies its own error.</summary>
    /// <exception cref="ArgumentNullException">The result or alternative is null.</exception>
    /// <exception cref="InvalidOperationException">The alternative returns null.</exception>
    public static Result<T, E> OrElse<T, E>(this Result<T, E> result, Func<E, Result<T, E>> alternative)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(alternative);
        return result is Result<T, E>.FailureCase failure ? Callback.RequireOutput(alternative(failure.Error)) : result;
    }

    /// <summary>Returns Some with the success value, or None for a failure, discarding its error.</summary>
    /// <exception cref="ArgumentNullException">The result is null.</exception>
    public static Maybe<T> ToMaybe<T, E>(this Result<T, E> result) where T : notnull where E : notnull =>
        result.TryGetValue(out var value) ? Maybe<T>.Some(value) : Maybe<T>.None;
}
