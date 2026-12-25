using System;
using System.Threading;
using System.Threading.Tasks;
using Outcome = FunctionalCore.Result<string, string>;

namespace FunctionalCore.Tests;

// Exercise each public shape with the same observable callback.
internal static class AsyncCalls
{
    internal static Task<Outcome>[] FromResult(Outcome source, Action visit, CancellationToken token)
    {
        T Visit<T>(T output) { visit(); return output; }
        return [
            source.MapAsync((value, _) => Task.FromResult(Visit(value)), token),
            source.BindAsync((value, _) => Task.FromResult(Outcome.Success(Visit(value))), token),
            source.EnsureAsync((_, _) => Task.FromResult(Visit(true)), _ => "rejected", token),
            source.TapAsync((_, _) => Visit(Task.CompletedTask), token)
        ];
    }

    internal static Task<Outcome>[] FromTask(Task<Outcome> source, Action visit, CancellationToken token)
    {
        T Visit<T>(T output) { visit(); return output; }
        return [
            source.MapAsync((value, _) => Task.FromResult(Visit(value)), token),
            source.MapAsync(value => Visit(value), token),
            source.BindAsync((value, _) => Task.FromResult(Outcome.Success(Visit(value))), token),
            source.BindAsync(value => Outcome.Success(Visit(value)), token),
            source.EnsureAsync((_, _) => Task.FromResult(Visit(true)), _ => "rejected", token),
            source.EnsureAsync(_ => Visit(true), _ => "rejected", token),
            source.TapAsync((_, _) => Visit(Task.CompletedTask), token),
            source.TapAsync(_ => visit(), token)
        ];
    }

    internal static TaskCompletionSource<T> Gate<T>() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal static TaskCompletionSource Gate() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
