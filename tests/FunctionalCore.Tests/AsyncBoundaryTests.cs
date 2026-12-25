using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Shouldly;
using Xunit;
using Outcome = FunctionalCore.Result<string, string>;

namespace FunctionalCore.Tests;

// FC-020–022, FC-501–502
public class AsyncBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryOverloadValidatesDirectArgumentsSynchronouslyInOrder(bool missingSource)
    {
        var token = new CancellationToken(canceled: true);
        Outcome result = missingSource ? null! : Outcome.Failure("prior");
        Task<Outcome> task = missingSource ? null! : Task.FromResult(result);
        Func<string, CancellationToken, Task<string>> map = null!;
        Func<string, CancellationToken, Task<Outcome>> bind = null!;
        Func<string, CancellationToken, Task<bool>> predicate = null!;
        Func<string, CancellationToken, Task> tap = null!;

        void Reject(string parameter, Action call) =>
            Should.Throw<ArgumentNullException>(call).ParamName.ShouldBe(missingSource ? "source" : parameter);

        Reject("transform", () => { _ = result.MapAsync(map, token); });
        Reject("transform", () => { _ = task.MapAsync(map, token); });
        Reject("transform", () => { _ = task.MapAsync((Func<string, string>)null!, token); });
        Reject("next", () => { _ = result.BindAsync(bind, token); });
        Reject("next", () => { _ = task.BindAsync(bind, token); });
        Reject("next", () => { _ = task.BindAsync((Func<string, Outcome>)null!, token); });
        Reject("predicate", () => { _ = result.EnsureAsync(predicate, null!, token); });
        Reject("predicate", () => { _ = task.EnsureAsync(predicate, null!, token); });
        Reject("predicate", () => { _ = task.EnsureAsync((Func<string, bool>)null!, null!, token); });
        Reject("errorFactory", () => { _ = result.EnsureAsync((_, _) => throw new Exception(), null!, token); });
        Reject("errorFactory", () => { _ = task.EnsureAsync((_, _) => throw new Exception(), null!, token); });
        Reject("errorFactory", () => { _ = task.EnsureAsync(_ => throw new Exception(), null!, token); });
        Reject("action", () => { _ = result.TapAsync(tap, token); });
        Reject("action", () => { _ = task.TapAsync(tap, token); });
        Reject("action", () => { _ = task.TapAsync((Action<string>)null!, token); });
    }

    [Fact]
    public async Task NullUpstreamResultFaultsEveryTaskFormWithoutInvokingCallbacks()
    {
        var calls = 0;
        var gate = AsyncCalls.Gate<Outcome>();
        var pending = AsyncCalls.FromTask(gate.Task, () => calls++, default);
        gate.SetResult(null!);
        foreach (var task in pending)
            await AssertNullFault(task);
        calls.ShouldBe(0);
    }

    [Fact]
    public async Task NullCallbackTasksAndOutputsFaultTheReturnedTask()
    {
        var result = Outcome.Success("ok");
        var task = Task.FromResult(result);
        Func<string, CancellationToken, Task<string>> missingMapTask = (_, _) => null!;
        Func<string, CancellationToken, Task<Outcome>> missingBindTask = (_, _) => null!;
        Func<string, CancellationToken, Task<string>> missingValue = (_, _) => Task.FromResult<string>(null!);
        Func<string, CancellationToken, Task<Outcome>> missingResult = (_, _) => Task.FromResult<Outcome>(null!);
        Func<string, CancellationToken, Task<bool>> missingPredicateTask = (_, _) => null!;
        Func<string, CancellationToken, Task> missingActionTask = (_, _) => null!;
        Func<string, string> missingError = _ => null!;

        Task[] operations = [
            result.MapAsync(missingMapTask), task.MapAsync(missingMapTask),
            result.MapAsync(missingValue), task.MapAsync(missingValue), task.MapAsync((string _) => (string)null!),
            result.BindAsync(missingBindTask), task.BindAsync(missingBindTask),
            result.BindAsync(missingResult), task.BindAsync(missingResult), task.BindAsync(_ => (Outcome)null!),
            result.EnsureAsync(missingPredicateTask, _ => "err"), task.EnsureAsync(missingPredicateTask, _ => "err"),
            result.EnsureAsync((_, _) => Task.FromResult(false), missingError),
            task.EnsureAsync((_, _) => Task.FromResult(false), missingError), task.EnsureAsync(_ => false, missingError),
            result.TapAsync(missingActionTask), task.TapAsync(missingActionTask)
        ];
        foreach (var operation in operations)
            await AssertNullFault(operation);
    }

    [Fact]
    public async Task EveryTaskFormPropagatesUpstreamFaultOrCancellation()
    {
        var error = new FormatException();
        var upstreamToken = new CancellationToken(canceled: true);
        var calls = 0;
        var fault = AsyncCalls.Gate<Outcome>();
        var canceled = AsyncCalls.Gate<Outcome>();
        var faultedTasks = AsyncCalls.FromTask(fault.Task, () => calls++, default);
        var canceledTasks = AsyncCalls.FromTask(canceled.Task, () => calls++, default);
        fault.SetException(error);
        canceled.SetCanceled(upstreamToken);

        foreach (var task in faultedTasks)
        {
            (await Record.ExceptionAsync(() => task)).ShouldBeSameAs(error);
            task.IsFaulted.ShouldBeTrue();
        }
        foreach (var task in canceledTasks)
        {
            var exception = (await Record.ExceptionAsync(() => task)).ShouldBeAssignableTo<OperationCanceledException>();
            exception.CancellationToken.ShouldBe(upstreamToken);
            task.IsCanceled.ShouldBeTrue();
        }
        calls.ShouldBe(0);
    }

    [Fact]
    public async Task ExceptionsThrownDuringInvocationFaultEveryFormWithoutRetry()
    {
        var error = new FormatException();
        var calls = 0;
        void Throw() { calls++; throw error; }

        var result = Outcome.Success("ok");
        var operations = AsyncCalls.FromResult(result, Throw, default)
            .Concat(AsyncCalls.FromTask(Task.FromResult(result), Throw, default)).ToArray();
        foreach (var operation in operations)
        {
            (await Record.ExceptionAsync(() => operation)).ShouldBeSameAs(error);
            operation.IsFaulted.ShouldBeTrue();
        }
        calls.ShouldBe(12);
    }

    [Fact]
    public async Task ExceptionsFromPendingCallbacksAndFromErrorFactoriesRetainTheirIdentity()
    {
        var error = new FormatException();
        var result = Outcome.Success("ok");
        var source = Task.FromResult(result);
        var map = AsyncCalls.Gate<string>();
        var bind = AsyncCalls.Gate<Outcome>();
        var predicate = AsyncCalls.Gate<bool>();
        var tap = AsyncCalls.Gate();
        string Error(string _) => throw error;

        Task[] operations = [
            result.MapAsync((_, _) => map.Task), source.MapAsync((_, _) => map.Task),
            result.BindAsync((_, _) => bind.Task), source.BindAsync((_, _) => bind.Task),
            result.EnsureAsync((_, _) => predicate.Task, Error), source.EnsureAsync((_, _) => predicate.Task, Error),
            result.TapAsync((_, _) => tap.Task), source.TapAsync((_, _) => tap.Task),
            result.EnsureAsync((_, _) => Task.FromResult(false), Error),
            source.EnsureAsync((_, _) => Task.FromResult(false), Error), source.EnsureAsync(_ => false, Error)
        ];
        map.SetException(error);
        bind.SetException(error);
        predicate.SetException(error);
        tap.SetException(error);
        foreach (var operation in operations)
        {
            (await Record.ExceptionAsync(() => operation)).ShouldBeSameAs(error);
            operation.IsFaulted.ShouldBeTrue();
        }
    }

    private static async Task AssertNullFault(Task task)
    {
        (await Record.ExceptionAsync(() => task)).ShouldBeOfType<InvalidOperationException>();
        task.IsFaulted.ShouldBeTrue();
    }
}
