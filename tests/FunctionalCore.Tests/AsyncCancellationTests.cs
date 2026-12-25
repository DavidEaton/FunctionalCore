using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using Xunit;
using Outcome = FunctionalCore.Result<string, string>;

namespace FunctionalCore.Tests;

// FC-501, D-11
public class AsyncCancellationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EntryCancellationWinsBeforeReturningEitherCase(bool succeeded)
    {
        var token = new CancellationToken(canceled: true);
        var source = succeeded ? Outcome.Success("ok") : Outcome.Failure("prior");
        var calls = 0;
        var tasks = AsyncCalls.FromResult(source, () => calls++, token)
            .Concat(AsyncCalls.FromTask(Task.FromResult(source), () => calls++, token));
        foreach (var task in tasks)
            await AssertCanceled(task, token);
        calls.ShouldBe(0);
    }

    [Fact]
    public async Task CancelingAnUpstreamWaitLeavesTheSourceFreeToComplete()
    {
        using var cancellation = new CancellationTokenSource();
        var source = AsyncCalls.Gate<Outcome>();
        var calls = 0;
        var tasks = AsyncCalls.FromTask(source.Task, () => calls++, cancellation.Token);
        cancellation.Cancel();
        foreach (var task in tasks)
            await AssertCanceled(task, cancellation.Token);

        source.Task.IsCompleted.ShouldBeFalse();
        var late = Outcome.Success("later");
        source.SetResult(late);
        (await source.Task).ShouldBeSameAs(late);
        calls.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationOnResumingFromACompletedSourcePrecedesCaseDispatch(bool succeeded)
    {
        using var cancellation = new CancellationTokenSource();
        var source = AsyncCalls.Gate<Outcome>();
        var calls = 0;
        // ExecutionContext flows across await. Cancel as the source continuation enters
        // its captured context, independently of when the thread pool schedules it.
        var onResume = new AsyncLocal<bool>(change =>
        {
            if (change.ThreadContextChanged && change.CurrentValue && source.Task.IsCompletedSuccessfully &&
                !cancellation.IsCancellationRequested)
                cancellation.Cancel();
        });
        onResume.Value = true;
        Task<Outcome> pending;
        try
        {
            pending = source.Task.TapAsync(_ => calls++, cancellation.Token);
        }
        finally
        {
            onResume.Value = false;
        }
        source.SetResult(succeeded ? Outcome.Success("ok") : Outcome.Failure("prior"));
        await AssertCanceled(pending, cancellation.Token);
        calls.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunningCallbacksCanCooperateWithTheSuppliedToken(bool taskReceiver)
    {
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var entered = AsyncCalls.Gate();
        var release = AsyncCalls.Gate();
        var calls = 0;
        async Task<T> Work<T>(T output, CancellationToken supplied)
        {
            supplied.ShouldBe(token);
            if (Interlocked.Increment(ref calls) == 4)
                entered.SetResult();
            await release.Task.WaitAsync(supplied);
            return output;
        }

        var result = Outcome.Success("ok");
        var source = Task.FromResult(result);
        Task[] running = taskReceiver
            ? [source.MapAsync(Work<string>, token), source.BindAsync((v, ct) => Work(Outcome.Success(v), ct), token),
               source.EnsureAsync((_, ct) => Work(false, ct), _ => throw new Exception(), token),
               source.TapAsync((v, ct) => Work(v, ct), token)]
            : [result.MapAsync(Work<string>, token), result.BindAsync((v, ct) => Work(Outcome.Success(v), ct), token),
               result.EnsureAsync((_, ct) => Work(false, ct), _ => throw new Exception(), token),
               result.TapAsync((v, ct) => Work(v, ct), token)];

        await ExpectCallbackEntry(entered.Task, running);
        cancellation.Cancel();
        release.SetResult();
        foreach (var task in running)
            await AssertCanceled(task, token);
        calls.ShouldBe(4);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompletedCallbacksKeepTheirOutcomesAfterCancellation(bool taskReceiver)
    {
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var entered = AsyncCalls.Gate();
        var release = AsyncCalls.Gate();
        var started = 0;
        var finished = 0;
        async Task<T> Finish<T>(T output, CancellationToken supplied)
        {
            supplied.ShouldBe(token);
            if (Interlocked.Increment(ref started) == 4)
                entered.SetResult();
            await release.Task;
            Interlocked.Increment(ref finished);
            return output;
        }

        var result = Outcome.Success("original");
        var next = Outcome.Failure("from callback");
        var source = Task.FromResult(result);
        Task<Outcome> map = taskReceiver ? source.MapAsync((_, ct) => Finish("mapped", ct), token)
            : result.MapAsync((_, ct) => Finish("mapped", ct), token);
        Task<Outcome> bind = taskReceiver ? source.BindAsync((_, ct) => Finish(next, ct), token)
            : result.BindAsync((_, ct) => Finish(next, ct), token);
        Task<Outcome> ensure = taskReceiver ? source.EnsureAsync((_, ct) => Finish(true, ct), _ => throw new Exception(), token)
            : result.EnsureAsync((_, ct) => Finish(true, ct), _ => throw new Exception(), token);
        Task<Outcome> tap = taskReceiver ? source.TapAsync((v, ct) => Finish(v, ct), token)
            : result.TapAsync((v, ct) => Finish(v, ct), token);

        await ExpectCallbackEntry(entered.Task, map, bind, ensure, tap);
        cancellation.Cancel();
        release.SetResult();
        (await map).ShouldBe(Outcome.Success("mapped"));
        (await bind).ShouldBeSameAs(next);
        (await ensure).ShouldBe(result);
        (await tap).ShouldBe(result);
        finished.ShouldBe(4);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancellationBetweenAsyncPredicateAndErrorFactorySkipsConstruction(bool taskReceiver)
    {
        using var cancellation = new CancellationTokenSource();
        var entered = AsyncCalls.Gate();
        var predicate = AsyncCalls.Gate<bool>();
        var factoryCalls = 0;
        Task<bool> Check(string _, CancellationToken token) { entered.SetResult(); return predicate.Task; }
        string Error(string _) { factoryCalls++; return "rejected"; }
        var result = Outcome.Success("ok");
        var task = taskReceiver ? Task.FromResult(result).EnsureAsync(Check, Error, cancellation.Token)
            : result.EnsureAsync(Check, Error, cancellation.Token);
        await ExpectCallbackEntry(entered.Task, task);
        cancellation.Cancel();
        predicate.SetResult(false);
        await AssertCanceled(task, cancellation.Token);
        factoryCalls.ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SynchronousPredicateChecksCancellationOnlyWhenItNeedsAnError(bool accepted)
    {
        using var cancellation = new CancellationTokenSource();
        var result = Outcome.Success("ok");
        var task = Task.FromResult(result).EnsureAsync(_ => { cancellation.Cancel(); return accepted; },
            _ => throw new Exception("Factory ran after cancellation."), cancellation.Token);
        if (accepted)
            (await task).ShouldBe(result);
        else
            await AssertCanceled(task, cancellation.Token);
    }

    [Fact]
    public async Task SuccessfulSynchronousEffectKeepsItsOutcome()
    {
        using var cancellation = new CancellationTokenSource();
        var result = Outcome.Success("ok");
        var calls = 0;
        var observed = await Task.FromResult(result).TapAsync(_ => { calls++; cancellation.Cancel(); }, cancellation.Token);
        observed.ShouldBe(result);
        calls.ShouldBe(1);
    }

    // An overload that skips or faults a callback should fail the test without leaving it waiting for entry.
    private static async Task ExpectCallbackEntry(Task entered, params Task[] operations)
    {
        var first = await Task.WhenAny(operations.Append(entered));
        first.ShouldBeSameAs(entered);
    }

    private static async Task AssertCanceled(Task task, CancellationToken token)
    {
        var exception = await Record.ExceptionAsync(() => task);
        task.IsCanceled.ShouldBeTrue();
        exception.ShouldBeAssignableTo<OperationCanceledException>().CancellationToken.ShouldBe(token);
    }
}
