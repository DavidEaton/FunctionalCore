using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-400, FC-403, FC-406–407
public class CombineTests
{
    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "first")]
    [InlineData(2, "second")]
    [InlineData(3, "first,second")]
    public void BinaryCombineCollectsFailuresInArgumentOrder(int failures, string expectedErrors)
    {
        var first = Input(failures, 1, 0, "first");
        var second = Input(failures, 2, "", "second");
        var result = Results.Combine(first, second);

        if (expectedErrors.Length == 0)
        {
            result.TryGetValue(out var pair).ShouldBeTrue();
            pair.First.ShouldBe(0);
            pair.Second.ShouldBe("");
        }
        else
        {
            AssertErrors(result, expectedErrors);
        }
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "first")]
    [InlineData(2, "second")]
    [InlineData(3, "first,second")]
    [InlineData(4, "third")]
    [InlineData(5, "first,third")]
    [InlineData(6, "second,third")]
    [InlineData(7, "first,second,third")]
    public void TernaryCombineCollectsFailuresInArgumentOrder(int failures, string expectedErrors)
    {
        var token = new object();
        var result = Results.Combine(Input(failures, 1, 0, "first"),
            Input(failures, 2, "", "second"), Input(failures, 4, token, "third"));

        if (expectedErrors.Length == 0)
        {
            result.TryGetValue(out var triple).ShouldBeTrue();
            triple.First.ShouldBe(0);
            triple.Second.ShouldBe("");
            triple.Third.ShouldBeSameAs(token);
        }
        else
        {
            AssertErrors(result, expectedErrors);
        }
    }

    [Fact]
    public void AllArgumentsAreValidatedBeforeReturningAnyBusinessFailure()
    {
        var failed = Result<int, string>.Failure("business failure");
        Should.Throw<ArgumentNullException>(() => Results.Combine<int, int, string>(null!, null!)).ParamName.ShouldBe("first");
        Should.Throw<ArgumentNullException>(() => Results.Combine<int, int, string>(failed, null!)).ParamName.ShouldBe("second");
        Should.Throw<ArgumentNullException>(() => Results.Combine<int, int, int, string>(null!, null!, null!)).ParamName.ShouldBe("first");
        Should.Throw<ArgumentNullException>(() => Results.Combine<int, int, int, string>(failed, null!, null!)).ParamName.ShouldBe("second");
        Should.Throw<ArgumentNullException>(() => Results.Combine<int, int, int, string>(failed, failed, null!)).ParamName.ShouldBe("third");
    }

    [Fact]
    public void CombiningTheSameGroupTwiceKeepsBothGroupsIntact()
    {
        var group = NonEmptyErrors<int>.Create(3, 4);
        var failure = Result<Unit, NonEmptyErrors<int>>.Failure(group);
        var result = Results.Combine(failure, failure);
        var groups = result.Match(_ => throw new Exception("Expected a failure."), errors => errors);
        groups.Count.ShouldBe(2);
        groups[0].ShouldBeSameAs(group);
        groups[1].ShouldBeSameAs(group);
    }

    private static Result<T, string> Input<T>(int mask, int bit, T value, string error) where T : notnull =>
        (mask & bit) == 0 ? Result<T, string>.Success(value) : Result<T, string>.Failure(error);

    private static void AssertErrors<T>(Result<T, NonEmptyErrors<string>> result, string expected) where T : notnull
    {
        result.TryGetValue(out _).ShouldBeFalse();
        var errors = result.Match(_ => throw new Exception("Expected a failure."), reasons => reasons);
        errors.ToArray().ShouldBe(expected.Split(','));
    }
}
