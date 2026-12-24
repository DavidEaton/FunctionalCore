using System.Collections.Generic;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-020–025, FC-203–204
public class ResultCompositionTests
{
    [Fact]
    public void MapTransformsTheSuccessPayloadOnce()
    {
        string[] names = ["Ada", "Bo"];
        var calls = 0;
        Result<int, string> mapped = Result<string[], string>.Success(names).Map(values =>
        {
            values.ShouldBeSameAs(names);
            calls++;
            return values.Length;
        });

        mapped.ShouldBe(Result<int, string>.Success(2));
        calls.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BindReturnsTheNextComputationDirectly(bool nextSucceeds)
    {
        var next = nextSucceeds ? Result<int, string>.Success(0) : Result<int, string>.Failure("invalid");
        var calls = 0;
        Result<int, string> bound = Result<string, string>.Success("input").Bind(value =>
        {
            calls++;
            value.ShouldBe("input");
            return next;
        });

        bound.ShouldBeSameAs(next);
        calls.ShouldBe(1);
    }

    [Fact]
    public void FailureSkipsMapAndBindAndCarriesItsErrorAcrossValueTypes()
    {
        var error = new object();
        var failure = Result<string, object>.Failure(error);
        var calls = 0;
        var mapped = failure.Map(value => { calls++; return value.Length; });
        mapped.TryGetError(out var mappedError).ShouldBeTrue();
        mappedError.ShouldBeSameAs(error);

        var bound = mapped.Bind(length => { calls++; return Result<bool, object>.Success(length > 0); });
        bound.TryGetError(out var boundError).ShouldBeTrue();
        boundError.ShouldBeSameAs(error);
        calls.ShouldBe(0);
    }

    [Fact]
    public void MapErrorTransformsOnlyTheFailureAndPreservesTheSuccessReference()
    {
        var payload = new object();
        string[] reasons = ["invalid"];
        var calls = 0;
        int CountReasons(string[] errors)
        {
            calls++;
            errors.ShouldBeSameAs(reasons);
            return errors.Length;
        }

        Result<object, int> unchanged = Result<object, string[]>.Success(payload).MapError(CountReasons);
        unchanged.TryGetValue(out var value).ShouldBeTrue();
        value.ShouldBeSameAs(payload);
        calls.ShouldBe(0);

        var mapped = Result<object, string[]>.Failure(reasons).MapError(CountReasons);
        mapped.ShouldBe(Result<object, int>.Failure(1));
        calls.ShouldBe(1);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void EnsureCreatesAnErrorOnlyAfterARejectedSuccess(bool succeeded, bool accepted)
    {
        var payload = new object();
        var priorError = new object();
        var newError = new object();
        var result = succeeded ? Result<object, object>.Success(payload) : Result<object, object>.Failure(priorError);
        var calls = new List<string>();

        var checkedResult = result.Ensure(value =>
        {
            calls.Add("predicate");
            value.ShouldBeSameAs(payload);
            return accepted;
        }, value =>
        {
            calls.Add("factory");
            value.ShouldBeSameAs(payload);
            return newError;
        });

        if (succeeded && accepted)
        {
            calls.ToArray().ShouldBe(new[] { "predicate" });
            checkedResult.TryGetValue(out var value).ShouldBeTrue();
            value.ShouldBeSameAs(payload);
        }
        else
        {
            calls.ToArray().ShouldBe(succeeded ? new[] { "predicate", "factory" } : System.Array.Empty<string>());
            checkedResult.TryGetError(out var error).ShouldBeTrue();
            error.ShouldBeSameAs(succeeded ? newError : priorError);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TapsAndMatchVisitOnlyTheRepresentedCase(bool succeeded)
    {
        var payload = new object();
        var error = new object();
        var result = succeeded ? Result<object, object>.Success(payload) : Result<object, object>.Failure(error);
        var calls = new List<string>();

        var observed = result
            .Tap(value => { calls.Add("tap"); value.ShouldBeSameAs(payload); })
            .TapError(reason => { calls.Add("tapError"); reason.ShouldBeSameAs(error); })
            .Match(value => { calls.Add("success"); return value; },
                   reason => { calls.Add("failure"); return reason; });

        observed.ShouldBeSameAs(succeeded ? payload : error);
        calls.ToArray().ShouldBe(succeeded ? new[] { "tap", "success" } : new[] { "tapError", "failure" });
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void OrElseKeepsSuccessOrUsesTheRecoveryOutcome(bool succeeded, bool recoverySucceeds)
    {
        var value = new object();
        var error = new object();
        var replacement = new object();
        var result = succeeded ? Result<object, object>.Success(value) : Result<object, object>.Failure(error);
        var calls = 0;

        var recovered = result.OrElse(reason =>
        {
            calls++;
            reason.ShouldBeSameAs(error);
            return recoverySucceeds ? Result<object, object>.Success(replacement) : Result<object, object>.Failure(replacement);
        });

        calls.ShouldBe(succeeded ? 0 : 1);
        if (succeeded || recoverySucceeds)
        {
            recovered.TryGetValue(out var payload).ShouldBeTrue();
            payload.ShouldBeSameAs(succeeded ? value : replacement);
        }
        else
        {
            recovered.TryGetError(out var reason).ShouldBeTrue();
            reason.ShouldBeSameAs(replacement);
        }
    }

    [Fact]
    public void ToMaybePreservesSuccessAndDiscardsTheFailureError()
    {
        var payload = new object();
        Result<object, string>.Success(payload).ToMaybe().TryGetValue(out var value).ShouldBeTrue();
        value.ShouldBeSameAs(payload);
        Result<int, string>.Success(0).ToMaybe().ShouldBe(Maybe<int>.Some(0));
        Result<int, string>.Failure("reason").ToMaybe().ShouldBe(Maybe<int>.None);
    }

    [Fact]
    public void ToResultPreservesSomeAndCreatesTheErrorOnceForNone()
    {
        var payload = new object();
        var error = new object();
        var calls = 0;
        object CreateError() { calls++; return error; }

        var present = Maybe<object>.Some(payload).ToResult(CreateError);
        present.TryGetValue(out var value).ShouldBeTrue();
        value.ShouldBeSameAs(payload);
        Maybe<int>.Some(0).ToResult(CreateError).ShouldBe(Result<int, object>.Success(0));
        calls.ShouldBe(0);

        var absent = default(Maybe<object>).ToResult(CreateError);
        absent.TryGetError(out var reason).ShouldBeTrue();
        reason.ShouldBeSameAs(error);
        calls.ShouldBe(1);
    }
}
