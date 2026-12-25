using System;
using System.Threading;
using System.Threading.Tasks;

namespace FunctionalCore;

public static partial class ResultExtensions
{
    /// <summary>Transforms a success with a token-aware callback. A failure keeps its error.</summary>
    /// <exception cref="ArgumentNullException">The source or transform is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The transform returns a null task or payload. The returned task faults.</exception>
    public static Task<Result<U, E>> MapAsync<T, U, E>(this Result<T, E> source,
        Func<T, CancellationToken, Task<U>> transform, CancellationToken cancellationToken = default)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        return Task.FromResult(source).MapAsync(transform, cancellationToken);
    }

    /// <summary>Awaits the source and transforms a success with the supplied token.</summary>
    /// <exception cref="ArgumentNullException">The source or transform is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result, callback task or mapped payload is null. The returned task faults.</exception>
    public static Task<Result<U, E>> MapAsync<T, U, E>(this Task<Result<T, E>> source,
        Func<T, CancellationToken, Task<U>> transform, CancellationToken cancellationToken = default)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(transform);
        return OnSuccessAsync<T, U, E>(source, async success =>
        {
            var task = Callback.RequireOutput(transform(success.Value, cancellationToken));
            var value = await task.ConfigureAwait(false);
            return Result<U, E>.Success(Callback.RequireOutput(value));
        }, cancellationToken);
    }

    /// <summary>Awaits the source and applies a synchronous transform once on success.</summary>
    /// <exception cref="ArgumentNullException">The source or transform is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result or mapped payload is null. The returned task faults.</exception>
    public static Task<Result<U, E>> MapAsync<T, U, E>(this Task<Result<T, E>> source,
        Func<T, U> transform, CancellationToken cancellationToken = default)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(transform);
        return OnSuccessAsync<T, U, E>(source, success => Task.FromResult(success.Map(transform)), cancellationToken);
    }

    /// <summary>Runs a token-aware continuation on success and returns its result directly.</summary>
    /// <exception cref="ArgumentNullException">The source or next delegate is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The continuation returns a null task or result. The returned task faults.</exception>
    public static Task<Result<U, E>> BindAsync<T, U, E>(this Result<T, E> source,
        Func<T, CancellationToken, Task<Result<U, E>>> next, CancellationToken cancellationToken = default)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        return Task.FromResult(source).BindAsync(next, cancellationToken);
    }

    /// <summary>Awaits the source and, on success, returns the result of the token-aware continuation.</summary>
    /// <exception cref="ArgumentNullException">The source or next delegate is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result, callback task or next result is null. The returned task faults.</exception>
    public static Task<Result<U, E>> BindAsync<T, U, E>(this Task<Result<T, E>> source,
        Func<T, CancellationToken, Task<Result<U, E>>> next, CancellationToken cancellationToken = default)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(next);
        return OnSuccessAsync<T, U, E>(source, async success =>
        {
            var task = Callback.RequireOutput(next(success.Value, cancellationToken));
            return Callback.RequireOutput(await task.ConfigureAwait(false));
        }, cancellationToken);
    }

    /// <summary>Awaits the source and returns the synchronous continuation's result on success.</summary>
    /// <exception cref="ArgumentNullException">The source or next delegate is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result or next result is null. The returned task faults.</exception>
    public static Task<Result<U, E>> BindAsync<T, U, E>(this Task<Result<T, E>> source,
        Func<T, Result<U, E>> next, CancellationToken cancellationToken = default)
        where T : notnull where U : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(next);
        return OnSuccessAsync<T, U, E>(source, success => Task.FromResult(success.Bind(next)), cancellationToken);
    }

    /// <summary>Tests a success with the supplied token. Checks cancellation before constructing an error for a false predicate.</summary>
    /// <exception cref="ArgumentNullException">The source, predicate or error factory is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The predicate task or produced error is null. The returned task faults.</exception>
    public static Task<Result<T, E>> EnsureAsync<T, E>(this Result<T, E> source,
        Func<T, CancellationToken, Task<bool>> predicate, Func<T, E> errorFactory, CancellationToken cancellationToken = default)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        return Task.FromResult(source).EnsureAsync(predicate, errorFactory, cancellationToken);
    }

    /// <summary>Awaits the source and tests a success with the supplied token. Checks cancellation before constructing an error.</summary>
    /// <exception cref="ArgumentNullException">The source, predicate or error factory is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result, predicate task or produced error is null. The returned task faults.</exception>
    public static Task<Result<T, E>> EnsureAsync<T, E>(this Task<Result<T, E>> source,
        Func<T, CancellationToken, Task<bool>> predicate, Func<T, E> errorFactory, CancellationToken cancellationToken = default)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);
        return OnSuccessAsync<T, T, E>(source, async success =>
        {
            var task = Callback.RequireOutput(predicate(success.Value, cancellationToken));
            return await task.ConfigureAwait(false) ? success : Reject(success.Value, errorFactory, cancellationToken);
        }, cancellationToken);
    }

    /// <summary>Awaits the source and tests a success synchronously. Checks cancellation before constructing an error.</summary>
    /// <exception cref="ArgumentNullException">The source, predicate or error factory is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result or produced error is null. The returned task faults.</exception>
    public static Task<Result<T, E>> EnsureAsync<T, E>(this Task<Result<T, E>> source,
        Func<T, bool> predicate, Func<T, E> errorFactory, CancellationToken cancellationToken = default)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);
        ArgumentNullException.ThrowIfNull(errorFactory);
        return OnSuccessAsync<T, T, E>(source, success => Task.FromResult(predicate(success.Value)
            ? success : Reject(success.Value, errorFactory, cancellationToken)), cancellationToken);
    }

    /// <summary>Awaits one token-aware action on success and preserves the outcome when the action completes successfully.</summary>
    /// <exception cref="ArgumentNullException">The source or action is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The action returns a null task. The returned task faults.</exception>
    public static Task<Result<T, E>> TapAsync<T, E>(this Result<T, E> source,
        Func<T, CancellationToken, Task> action, CancellationToken cancellationToken = default)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        return Task.FromResult(source).TapAsync(action, cancellationToken);
    }

    /// <summary>Awaits the source and a token-aware action on success. A completed effect preserves the outcome.</summary>
    /// <exception cref="ArgumentNullException">The source or action is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source result or action task is null. The returned task faults.</exception>
    public static Task<Result<T, E>> TapAsync<T, E>(this Task<Result<T, E>> source,
        Func<T, CancellationToken, Task> action, CancellationToken cancellationToken = default)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(action);
        return OnSuccessAsync<T, T, E>(source, async success =>
        {
            var task = Callback.RequireOutput(action(success.Value, cancellationToken));
            await task.ConfigureAwait(false);
            return success;
        }, cancellationToken);
    }

    /// <summary>Awaits the source, runs a synchronous action once on success and preserves the outcome.</summary>
    /// <exception cref="ArgumentNullException">The source or action is null at invocation.</exception>
    /// <exception cref="InvalidOperationException">The source task produces a null result. The returned task faults.</exception>
    public static Task<Result<T, E>> TapAsync<T, E>(this Task<Result<T, E>> source,
        Action<T> action, CancellationToken cancellationToken = default)
        where T : notnull where E : notnull
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(action);
        return OnSuccessAsync<T, T, E>(source, success => Task.FromResult(success.Tap(action)), cancellationToken);
    }

    private static async Task<Result<U, E>> OnSuccessAsync<T, U, E>(Task<Result<T, E>> source,
        Func<Result<T, E>.SuccessCase, Task<Result<U, E>>> onSuccess, CancellationToken cancellationToken)
        where T : notnull where U : notnull where E : notnull
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await source.WaitAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (result is null)
            throw new InvalidOperationException("The source task returned a null Result.");

        return result switch
        {
            Result<T, E>.SuccessCase success => await onSuccess(success).ConfigureAwait(false),
            Result<T, E>.FailureCase failure => Result<U, E>.Failure(failure.Error)
        };
    }

    private static Result<T, E> Reject<T, E>(T value, Func<T, E> errorFactory, CancellationToken cancellationToken)
        where T : notnull where E : notnull
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Result<T, E>.Failure(Callback.RequireOutput(errorFactory(value)));
    }
}
