using System;
using System.Globalization;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-101, FC-701. Repeatable generated inputs plus explicit boundaries.
public class MaybeLawTests
{
    [Fact]
    public void ValueAndReferencePayloadsSatisfyFunctorMonadAndEqualityLaws()
    {
        var random = new Random(701);
        var numbers = new[] { int.MinValue, -1, 0, 1, int.MaxValue }
            .Concat(Enumerable.Range(0, 256).Select(_ => random.Next(-10000, 10001)));
        foreach (var n in numbers)
        {
            Check(n, x => unchecked(x + 1), x => ~x,
                x => x % 2 == 0 ? Maybe<int>.Some(x / 2) : default,
                x => x < 0 ? default : Maybe<int>.Some(x));
            Check(n.ToString(CultureInfo.InvariantCulture), x => x + "!", x => x.ToUpperInvariant(),
                x => x.StartsWith('-') ? default : Maybe<string>.Some(x + "a"),
                x => x.Length > 3 ? default : Maybe<string>.Some(x.ToUpperInvariant()));
        }
    }

    private static void Check<T>(T value, Func<T, T> f, Func<T, T> g,
        Func<T, Maybe<T>> next, Func<T, Maybe<T>> last) where T : notnull
    {
        var present = Maybe<T>.Some(value);
        present.Bind(next).ShouldBe(next(value));
        foreach (var m in new[] { present, Maybe<T>.None })
        {
            var identity = m.Map(x => x);
            var bound = m.Bind(Maybe<T>.Some);
            identity.ShouldBe(m);
            bound.ShouldBe(m);
            m.Map(f).Map(g).ShouldBe(m.Map(x => g(f(x))));
            m.Bind(next).Bind(last).ShouldBe(m.Bind(x => next(x).Bind(last)));
            m.Equals(m).ShouldBeTrue();
            m.Equals(identity).ShouldBeTrue();
            identity.Equals(m).ShouldBeTrue();
            identity.Equals(bound).ShouldBeTrue();
            m.GetHashCode().ShouldBe(bound.GetHashCode());
        }
    }
}
