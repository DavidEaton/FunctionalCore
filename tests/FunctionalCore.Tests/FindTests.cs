using System;
using System.Collections.Generic;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-300
public class FindTests
{
    [Theory]
    [InlineData(3, 1)]
    [InlineData(0, 2)]
    [InlineData(2, 3)]
    [InlineData(-1, 3)]
    public void VisitsOnlyThePrefixNeededAndDisposes(int target, int expectedVisits)
    {
        int enumerations = 0, visits = 0, disposals = 0;
        IEnumerable<int> Balances()
        {
            (++enumerations).ShouldBe(1);
            try
            {
                foreach (var balance in new[] { 3, 0, 2 })
                {
                    if (++visits > expectedVisits)
                        throw new InvalidOperationException("Read beyond match");
                    yield return balance;
                }
            }
            finally
            {
                disposals++;
            }
        }

        var seen = new List<int>();
        Balances().Find(x => { seen.Add(x); return x == target; })
            .ShouldBe(target < 0 ? Maybe<int>.None : Maybe<int>.Some(target));
        visits.ShouldBe(expectedVisits);
        seen.Count.ShouldBe(visits);
        disposals.ShouldBe(1);
    }

    [Fact]
    public void ValidatesArgumentsBeforeEnumerating()
    {
        IEnumerable<int> Broken()
        {
            yield return int.Parse("unreachable");
        }
        Should.Throw<ArgumentNullException>(() => ((IEnumerable<int>)null!).Find(null!)).ParamName.ShouldBe("source");
        Should.Throw<ArgumentNullException>(() => Broken().Find(null!)).ParamName.ShouldBe("predicate");
        Array.Empty<int>().Find(_ => throw new Exception()).ShouldBe(Maybe<int>.None);
    }

    [Fact]
    public void RejectsOnlyEncounteredNullsBeforeCallingPredicate()
    {
        var source = new[] { "first", null! };
        source.Find(_ => true).ShouldBe(Maybe<string>.Some("first"));
        int calls = 0;
        Should.Throw<InvalidOperationException>(() => source.Find(_ => { calls++; return false; }));
        calls.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnumerationAndPredicateErrorsPropagateAndDispose(bool predicateThrows)
    {
        bool disposed = false;
        var error = new FormatException();
        IEnumerable<int> Source()
        {
            try
            {
                yield return 1;
                throw error;
            }
            finally
            {
                disposed = true;
            }
        }
        Should.Throw<FormatException>(() => Source().Find(_ => predicateThrows ? throw error : false))
            .ShouldBeSameAs(error);
        disposed.ShouldBeTrue();
    }
}
