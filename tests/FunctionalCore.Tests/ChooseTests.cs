using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-020–025, FC-301
public class ChooseTests
{
    [Fact]
    public void NullSourceIsRejectedAtTheCallSite()
    {
        Should.Throw<ArgumentNullException>(() => EnumerableExtensions.Choose<int>(null!)).ParamName.ShouldBe("source");
    }

    [Fact]
    public void OnlyPresentValuesAreYieldedInOrderIncludingDuplicatesAndDefaults()
    {
        Maybe<int>[] numbers = [default, Maybe<int>.Some(3), Maybe<int>.Some(0), default, Maybe<int>.Some(3)];
        numbers.Choose().ToArray().ShouldBe(new[] { 3, 0, 3 });
        new[] { Maybe<bool>.Some(false), default }.Choose().ToArray().ShouldBe(new[] { false });
        new[] { Maybe<string>.None, Maybe<string>.Some("") }.Choose().ToArray().ShouldBe(new[] { "" });
        Array.Empty<Maybe<int>>().Choose().ShouldBeEmpty();
        new Maybe<int>[2].Choose().ShouldBeEmpty();

        var payload = new object();
        new[] { Maybe<object>.Some(payload) }.Choose().Single().ShouldBeSameAs(payload);
    }

    [Fact]
    public void EnumerationsAcquireFreshEnumeratorsAndDisposeOnEarlyExitAndCompletion()
    {
        var items = new List<Maybe<int>> { default, Maybe<int>.Some(0), Maybe<int>.Some(4) };
        var source = new TrackedEnumerable<Maybe<int>>(items);
        var chosen = source.Choose();
        source.Acquisitions.ShouldBe(0);
        source.Moves.ShouldBe(0);

        using (var first = chosen.GetEnumerator())
        {
            first.MoveNext().ShouldBeTrue();
            first.Current.ShouldBe(0);
            source.Moves.ShouldBe(2);
        }
        source.Acquisitions.ShouldBe(1);
        source.Disposals.ShouldBe(1);

        items.Add(Maybe<int>.Some(7));
        chosen.ToArray().ShouldBe(new[] { 0, 4, 7 });
        source.Acquisitions.ShouldBe(2);
        source.Disposals.ShouldBe(2);
    }

    [Fact]
    public void SourceExceptionIsDeferredAndTheActiveEnumeratorIsDisposed()
    {
        var error = new FormatException();
        IEnumerable<Maybe<int>> Broken()
        {
            yield return Maybe<int>.Some(1);
            throw error;
        }

        var source = new TrackedEnumerable<Maybe<int>>(Broken());
        var chosen = source.Choose();
        source.Acquisitions.ShouldBe(0);
        using var iterator = chosen.GetEnumerator();
        iterator.MoveNext().ShouldBeTrue();
        iterator.Current.ShouldBe(1);
        Should.Throw<FormatException>(() => iterator.MoveNext()).ShouldBeSameAs(error);
        source.Disposals.ShouldBe(1);
    }

    // Count actual IEnumerator.Dispose calls, including when MoveNext throws.
    private sealed class TrackedEnumerable<T>(IEnumerable<T> items) : IEnumerable<T>
    {
        public int Acquisitions { get; private set; }
        public int Moves { get; private set; }
        public int Disposals { get; private set; }

        public IEnumerator<T> GetEnumerator()
        {
            Acquisitions++;
            return new Enumerator(this, items.GetEnumerator());
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        private sealed class Enumerator(TrackedEnumerable<T> owner, IEnumerator<T> inner) : IEnumerator<T>
        {
            public T Current => inner.Current;
            object? IEnumerator.Current => Current;

            public bool MoveNext()
            {
                owner.Moves++;
                return inner.MoveNext();
            }

            public void Dispose()
            {
                owner.Disposals++;
                inner.Dispose();
            }

            public void Reset() => throw new NotSupportedException();
        }
    }
}
