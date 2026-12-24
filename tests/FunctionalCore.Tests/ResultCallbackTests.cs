using System;
using Shouldly;
using Xunit;
using Outcome = FunctionalCore.Result<string, string>;

namespace FunctionalCore.Tests;

// FC-020–022, FC-024–025, FC-203–204
public class ResultCallbackTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void RequiredArgumentsAreValidatedInOrderBeforeDispatch(bool? succeeded)
    {
        Outcome result = succeeded switch { true => Outcome.Success("ok"), false => Outcome.Failure("err"), null => null! };

        void Reject(string parameter, Action call) =>
            Should.Throw<ArgumentNullException>(call).ParamName.ShouldBe(succeeded.HasValue ? parameter : "result");

        Reject("transform", () => result.Map((Func<string, int>)null!));
        Reject("next", () => result.Bind((Func<string, Outcome>)null!));
        Reject("transform", () => result.MapError((Func<string, int>)null!));
        Reject("predicate", () => result.Ensure(null!, null!));
        Reject("errorFactory", () => result.Ensure(_ => throw new Exception(), null!));
        Reject("success", () => result.Match((Func<string, int>)null!, null!));
        Reject("failure", () => result.Match(_ => throw new Exception(), (Func<string, int>)null!));
        Reject("action", () => result.Tap(null!));
        Reject("action", () => result.TapError(null!));
        Reject("alternative", () => result.OrElse(null!));
    }

    [Fact]
    public void ConversionsValidateDirectArgumentsEvenWhenTheFactoryWouldBeSkipped()
    {
        Should.Throw<ArgumentNullException>(() => ((Outcome)null!).ToMaybe()).ParamName.ShouldBe("result");
        Should.Throw<ArgumentNullException>(() => Maybe<string>.Some("ok").ToResult<int>(null!)).ParamName.ShouldBe("errorFactory");
        Should.Throw<ArgumentNullException>(() => Maybe<string>.None.ToResult<int>(null!)).ParamName.ShouldBe("errorFactory");
    }

    [Fact]
    public void ActiveCallbacksReturningNullViolateTheOutputContract()
    {
        var success = Outcome.Success("ok");
        var failure = Outcome.Failure("err");
        Func<string, string> nullPayload = _ => null!;
        Func<string, Outcome> nullResult = _ => null!;

        Should.Throw<InvalidOperationException>(() => success.Map(nullPayload));
        Should.Throw<InvalidOperationException>(() => success.Bind(nullResult));
        Should.Throw<InvalidOperationException>(() => failure.MapError(nullPayload));
        Should.Throw<InvalidOperationException>(() => success.Ensure(_ => false, nullPayload));
        Should.Throw<InvalidOperationException>(() => success.Match(nullPayload, e => e));
        Should.Throw<InvalidOperationException>(() => failure.Match(v => v, nullPayload));
        Should.Throw<InvalidOperationException>(() => failure.OrElse(nullResult));
        Should.Throw<InvalidOperationException>(() => Maybe<string>.None.ToResult<string>(() => null!));

        failure.Map(nullPayload).ShouldBe(failure);
        success.Ensure(_ => true, nullPayload).ShouldBe(success);
        success.OrElse(nullResult).ShouldBe(success);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachThrowingCallbackRunsOnceAndItsExceptionPropagates(bool canceled)
    {
        Exception error = canceled ? new OperationCanceledException() : new FormatException();
        var calls = 0;
        T Throw<T>() { calls++; throw error; }

        void Propagates(Action operation)
        {
            var before = calls;
            Record.Exception(operation).ShouldBeSameAs(error);
            calls.ShouldBe(before + 1);
        }

        var success = Outcome.Success("ok");
        var failure = Outcome.Failure("err");
        Propagates(() => success.Map(_ => Throw<int>()));
        Propagates(() => success.Bind(_ => Throw<Outcome>()));
        Propagates(() => failure.MapError(_ => Throw<int>()));
        Propagates(() => success.Ensure(_ => Throw<bool>(), _ => throw new Exception("Factory invoked after predicate threw.")));
        Propagates(() => success.Ensure(_ => false, _ => Throw<string>()));
        Propagates(() => success.Match(_ => Throw<string>(), e => e));
        Propagates(() => failure.Match(v => v, _ => Throw<string>()));
        Propagates(() => success.Tap(_ => Throw<Unit>()));
        Propagates(() => failure.TapError(_ => Throw<Unit>()));
        Propagates(() => failure.OrElse(_ => Throw<Outcome>()));
        Propagates(() => Maybe<string>.None.ToResult(Throw<string>));
    }
}
