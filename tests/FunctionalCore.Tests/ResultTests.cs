using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

public class ResultTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SameTypeArgumentsPreserveCaseAndPayload(bool succeeded)
    {
        var result = succeeded ? Result<int, int>.Success(0) : Result<int, int>.Failure(0);
        result.IsSuccess.ShouldBe(succeeded);
        result.IsFailure.ShouldBe(!succeeded);
        result.TryGetValue(out var value).ShouldBe(succeeded);
        result.TryGetError(out var error).ShouldBe(!succeeded);
        value.ShouldBe(0);
        error.ShouldBe(0);
        Result<Unit, string>.Success(default).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void NullIsOutsideBothCases()
    {
        Result<string, string>?[] slots = new Result<string, string>[1];
        slots[0].ShouldBeNull();
        Should.Throw<ArgumentNullException>(() => slots[0]!.TryGetValue(out _));
        Should.Throw<ArgumentNullException>(() => slots[0]!.TryGetError(out _));
        Should.Throw<ArgumentNullException>(() => Result<string, string>.Success(null!));
        Should.Throw<ArgumentNullException>(() => Result<string, string>.Failure(null!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CopiesAndEqualityUseOnlyCaseAndActivePayload(bool succeeded)
    {
        var payload = new int[] { 1 };
        Result<int[], int[]> Wrap(int[] p) => succeeded
            ? Result<int[], int[]>.Success(p) : Result<int[], int[]>.Failure(p);
        var original = Wrap(payload);
        var copy = original with { };
        ReferenceEquals(copy, original).ShouldBeFalse();
        (copy == Wrap(payload)).ShouldBeTrue();
        copy.GetHashCode().ShouldBe(Wrap(payload).GetHashCode());
        (copy == Wrap([1])).ShouldBeFalse();
        (Result<int[], int[]>.Success(payload) == Result<int[], int[]>.Failure(payload)).ShouldBeFalse();
        copy.TryGetValue(out var value);
        copy.TryGetError(out var error);
        ReferenceEquals(succeeded ? value : error, payload).ShouldBeTrue();
        (succeeded ? error : value).ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EqualDistinctPayloadsUseTheirDefaultComparer(bool succeeded)
    {
        Result<string, string> Wrap(string s) => succeeded
            ? Result<string, string>.Success(s) : Result<string, string>.Failure(s);
        var first = Wrap(new string('x', 3));
        var second = Wrap(new string('x', 3));
        first.Equals(second).ShouldBeTrue();
        first.GetHashCode().ShouldBe(second.GetHashCode());
        first.Equals(Wrap("other")).ShouldBeFalse();
    }

    [Fact]
    public void PublicConstructionAndMutationAreRestricted()
    {
        var wrapper = typeof(Result<string, string>);
        wrapper.GetProperty("Value").ShouldBeNull();
        wrapper.GetProperty("Error").ShouldBeNull();
        var cases = wrapper.GetNestedTypes();
        cases.Length.ShouldBe(2);
        foreach (var type in cases.Append(wrapper))
        {
            type.GetConstructors().ShouldBeEmpty();
            type.GetProperties().Where(p => p.SetMethod != null).ShouldBeEmpty();
            type.GetMethods().Where(m => m.Name == "op_Implicit").ShouldBeEmpty();
        }
        cases.All(type => type.IsSealed).ShouldBeTrue();
    }
}
