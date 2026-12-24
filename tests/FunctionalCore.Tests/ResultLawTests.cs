using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-701. All functions used in the laws are pure and total over these inputs.
public class ResultLawTests
{
    private static IEnumerable<int> Samples()
    {
        var random = new Random(701);
        return new[] { int.MinValue, -2, -1, 0, 1, 2, int.MaxValue }
            .Concat(Enumerable.Range(0, 256).Select(_ => random.Next(-10000, 10001)));
    }

    [Fact]
    public void FunctorAndMonadLawsHoldForIntegerPayloads()
    {
        foreach (var n in Samples())
        {
            CheckValueLaws(n, "prior failure", x => unchecked(x + 1), x => ~x,
                x => x % 2 == 0 ? Result<int, string>.Success(x / 2) : Result<int, string>.Failure("odd"),
                x => x < 0 ? Result<int, string>.Failure("negative") : Result<int, string>.Success(~x));
        }
    }

    [Fact]
    public void FunctorAndMonadLawsHoldForStringPayloads()
    {
        foreach (var text in Samples().Select(n => n.ToString(CultureInfo.InvariantCulture)).Prepend(""))
        {
            CheckValueLaws(text, 0, x => x + "a", x => x.ToUpperInvariant(),
                x => x.Length % 2 == 0 ? Result<string, int>.Success(x + "!") : Result<string, int>.Failure(1),
                x => x.StartsWith('-') ? Result<string, int>.Failure(2) : Result<string, int>.Success("x" + x));
        }
    }

    private static void CheckValueLaws<T, E>(T value, E error, Func<T, T> f, Func<T, T> g,
        Func<T, Result<T, E>> next, Func<T, Result<T, E>> last) where T : notnull where E : notnull
    {
        var success = Result<T, E>.Success(value);
        success.Bind(next).ShouldBe(next(value)); // Left identity

        foreach (var result in new[] { success, Result<T, E>.Failure(error) })
        {
            result.Map(x => x).ShouldBe(result);
            result.Map(f).Map(g).ShouldBe(result.Map(x => g(f(x))));
            result.Bind(Result<T, E>.Success).ShouldBe(result); // Right identity
            result.Bind(next).Bind(last).ShouldBe(result.Bind(x => next(x).Bind(last)));
        }
    }

    [Fact]
    public void MapErrorSatisfiesIdentityAndCompositionForBothCases()
    {
        static string ToText(int n) => n.ToString(CultureInfo.InvariantCulture);
        static int Length(string text) => text.Length;

        foreach (var n in Samples())
        {
            var text = ToText(n);
            CheckErrorLaws(Result<string, int>.Success(text), ToText, Length);
            CheckErrorLaws(Result<string, int>.Failure(n), ToText, Length);
            CheckErrorLaws(Result<int, string>.Success(n), Length, ToText);
            CheckErrorLaws(Result<int, string>.Failure(text), Length, ToText);
        }
    }

    private static void CheckErrorLaws<T, E, F, G>(Result<T, E> result, Func<E, F> f, Func<F, G> g)
        where T : notnull where E : notnull where F : notnull where G : notnull
    {
        result.MapError(e => e).ShouldBe(result);
        result.MapError(f).MapError(g).ShouldBe(result.MapError(e => g(f(e))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SemanticEqualityIsReflexiveSymmetricTransitiveAndHashConsistent(bool succeeded)
    {
        Result<int, string> Create() => succeeded
            ? Result<int, string>.Success(0)
            : Result<int, string>.Failure(new string('x', 3));

        var first = Create();
        var second = Create();
        var third = Create();
        first.Equals(first).ShouldBeTrue();
        first.Equals(second).ShouldBeTrue();
        second.Equals(first).ShouldBeTrue();
        second.Equals(third).ShouldBeTrue();
        first.Equals(third).ShouldBeTrue();
        first.GetHashCode().ShouldBe(second.GetHashCode());
        second.GetHashCode().ShouldBe(third.GetHashCode());
    }
}
