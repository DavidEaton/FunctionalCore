using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-020–025, FC-500–502
public class AsyncCompositionTests
{
    public enum Form { ImmediateAsync, TaskAsync, TaskSync }

    [Theory]
    [InlineData(Form.ImmediateAsync, true, true)]
    [InlineData(Form.ImmediateAsync, true, false)]
    [InlineData(Form.ImmediateAsync, false, false)]
    [InlineData(Form.TaskAsync, true, true)]
    [InlineData(Form.TaskAsync, true, false)]
    [InlineData(Form.TaskAsync, false, false)]
    [InlineData(Form.TaskSync, true, true)]
    [InlineData(Form.TaskSync, true, false)]
    [InlineData(Form.TaskSync, false, false)]
    public async Task EveryFormPreservesCasesPayloadsAndInvocationCounts(Form form, bool succeeded, bool accepted)
    {
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var payload = new object();
        var priorError = new object();
        var newError = new object();
        var result = succeeded ? Result<object, object>.Success(payload) : Result<object, object>.Failure(priorError);
        var source = Task.FromResult(result);
        var next = accepted ? Result<int, object>.Success(0) : Result<int, object>.Failure(newError);
        var calls = new List<string>();

        void Visit(string callback, object value)
        {
            value.ShouldBeSameAs(payload);
            calls.Add(callback);
        }

        int Map(object value) { Visit("map", value); return 0; }
        Result<int, object> Bind(object value) { Visit("bind", value); return next; }
        bool Predicate(object value) { Visit("predicate", value); return accepted; }
        object Error(object value) { Visit("error", value); return newError; }
        void Tap(object value) => Visit("tap", value);

        Task<int> MapAsync(object value, CancellationToken ct) { ct.ShouldBe(token); return Task.FromResult(Map(value)); }
        Task<Result<int, object>> BindAsync(object value, CancellationToken ct) { ct.ShouldBe(token); return Task.FromResult(Bind(value)); }
        Task<bool> PredicateAsync(object value, CancellationToken ct) { ct.ShouldBe(token); return Task.FromResult(Predicate(value)); }
        Task TapAsync(object value, CancellationToken ct) { ct.ShouldBe(token); Tap(value); return Task.CompletedTask; }

        var mapped = await (form switch
        {
            Form.ImmediateAsync => result.MapAsync(MapAsync, token),
            Form.TaskAsync => source.MapAsync(MapAsync, token),
            _ => source.MapAsync(Map, token)
        });
        var bound = await (form switch
        {
            Form.ImmediateAsync => result.BindAsync(BindAsync, token),
            Form.TaskAsync => source.BindAsync(BindAsync, token),
            _ => source.BindAsync(Bind, token)
        });
        var ensured = await (form switch
        {
            Form.ImmediateAsync => result.EnsureAsync(PredicateAsync, Error, token),
            Form.TaskAsync => source.EnsureAsync(PredicateAsync, Error, token),
            _ => source.EnsureAsync(Predicate, Error, token)
        });
        var tapped = await (form switch
        {
            Form.ImmediateAsync => result.TapAsync(TapAsync, token),
            Form.TaskAsync => source.TapAsync(TapAsync, token),
            _ => source.TapAsync(Tap, token)
        });

        if (!succeeded)
        {
            calls.ShouldBeEmpty();
            Failure(mapped).ShouldBeSameAs(priorError);
            Failure(bound).ShouldBeSameAs(priorError);
            Failure(ensured).ShouldBeSameAs(priorError);
            Failure(tapped).ShouldBeSameAs(priorError);
            return;
        }

        mapped.ShouldBe(Result<int, object>.Success(0));
        bound.ShouldBeSameAs(next);
        tapped.TryGetValue(out var observed).ShouldBeTrue();
        observed.ShouldBeSameAs(payload);
        if (accepted)
        {
            ensured.TryGetValue(out var kept).ShouldBeTrue();
            kept.ShouldBeSameAs(payload);
            calls.ToArray().ShouldBe(new[] { "map", "bind", "predicate", "tap" });
        }
        else
        {
            Failure(ensured).ShouldBeSameAs(newError);
            calls.ToArray().ShouldBe(new[] { "map", "bind", "predicate", "error", "tap" });
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ATaskReceiverDispatchesOnlyAfterTheSourceCompletes(bool succeeded)
    {
        var gate = AsyncCalls.Gate<Result<string, string>>();
        var visits = 0;
        var pending = AsyncCalls.FromTask(gate.Task, () => Interlocked.Increment(ref visits), default);
        foreach (var task in pending)
            task.IsCompleted.ShouldBeFalse();
        visits.ShouldBe(0);

        var result = succeeded ? Result<string, string>.Success("ready") : Result<string, string>.Failure("prior");
        gate.SetResult(result);
        foreach (var task in pending)
            (await task).ShouldBe(result);
        visits.ShouldBe(succeeded ? pending.Length : 0);
    }

    private static object Failure<T>(Result<T, object> result) where T : notnull =>
        result.Match(_ => throw new Exception("Expected a failure."), error => error);
}
