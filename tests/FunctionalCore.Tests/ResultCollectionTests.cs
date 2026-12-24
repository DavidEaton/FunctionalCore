using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;
using Outcome = FunctionalCore.Result<int, string>;

namespace FunctionalCore.Tests;

// FC-404–406
public class ResultCollectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SequenceReadsOnceAndReturnsOnlyTheApplicableErrors(bool accumulate)
    {
        var source = new TrackedEnumerable<Outcome>(
            [Outcome.Success(0), Outcome.Failure("a"), Outcome.Success(1), Outcome.Failure("b"), Outcome.Failure("a")]);

        var result = accumulate ? source.SequenceAll() : source.Sequence().MapError(e => NonEmptyErrors<string>.Create(e));
        result.TryGetValue(out var partial).ShouldBeFalse();
        partial.ShouldBeNull();
        var errors = result.Match(_ => throw new Exception(), e => e);
        errors.ToArray().ShouldBe(accumulate ? new[] { "a", "b", "a" } : new[] { "a" });
        source.Acquisitions.ShouldBe(1);
        source.Moves.ShouldBe(accumulate ? 6 : 2);
        source.Disposals.ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TraverseCallsTheTransformExactlyOncePerVisitedInput(bool accumulate)
    {
        var source = new TrackedEnumerable<int>([1, 2, 3, 2]);
        var calls = new List<int>();
        Result<bool, string> Validate(int value)
        {
            calls.Add(value);
            return value == 2 ? Result<bool, string>.Failure("two") : Result<bool, string>.Success(false);
        }

        var result = accumulate ? source.TraverseAll(Validate) : source.Traverse(Validate).MapError(e => NonEmptyErrors<string>.Create(e));
        result.TryGetValue(out var partial).ShouldBeFalse();
        partial.ShouldBeNull();
        var errors = result.Match(_ => throw new Exception(), e => e);
        errors.ToArray().ShouldBe(accumulate ? new[] { "two", "two" } : new[] { "two" });
        calls.ToArray().ShouldBe(accumulate ? new[] { 1, 2, 3, 2 } : new[] { 1, 2 });
        source.Acquisitions.ShouldBe(1);
        source.Moves.ShouldBe(accumulate ? 5 : 2);
        source.Disposals.ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllSuccessfulBatchesAreIndependentReadOnlySnapshots(bool accumulate)
    {
        var first = new object();
        var second = new object();
        var results = new List<Result<object, int>> { Result<object, int>.Success(first), Result<object, int>.Success(second) };
        var values = new List<object> { first, second };
        var inputResults = new TrackedEnumerable<Result<object, int>>(results);
        var inputValues = new TrackedEnumerable<object>(values);
        var calls = 0;
        Result<object, int> Wrap(object value) { calls++; return Result<object, int>.Success(value); }

        var sequence = accumulate ? Success(inputResults.SequenceAll()) : Success(inputResults.Sequence());
        var traverse = accumulate ? Success(inputValues.TraverseAll(Wrap)) : Success(inputValues.Traverse(Wrap));
        calls.ShouldBe(2);
        results.Clear();
        values.Clear();
        foreach (var snapshot in new[] { sequence, traverse })
        {
            snapshot.Count.ShouldBe(2);
            snapshot[0].ShouldBeSameAs(first);
            snapshot[1].ShouldBeSameAs(second);
            if (snapshot is IList<object> generic)
                Should.Throw<NotSupportedException>(() => generic[0] = new object());
            if (snapshot is IList list)
                Should.Throw<NotSupportedException>(() => list.RemoveAt(0));
            // A read-only facade can still reveal its mutable collection through SyncRoot.
            if (snapshot is ICollection { SyncRoot: IList storage })
                Should.Throw<NotSupportedException>(() => storage[0] = new object());
        }
        inputResults.Acquisitions.ShouldBe(1);
        inputResults.Disposals.ShouldBe(1);
        inputValues.Acquisitions.ShouldBe(1);
        inputValues.Disposals.ShouldBe(1);
    }

    [Fact]
    public void DirectArgumentsAreCheckedBeforeEnumerating()
    {
        IEnumerable<Outcome> missingResults = null!;
        Should.Throw<ArgumentNullException>(() => missingResults.Sequence()).ParamName.ShouldBe("source");
        Should.Throw<ArgumentNullException>(() => missingResults.SequenceAll()).ParamName.ShouldBe("source");

        Func<int, Outcome> missingTransform = null!;
        IEnumerable<int> missingValues = null!;
        Should.Throw<ArgumentNullException>(() => missingValues.Traverse(missingTransform)).ParamName.ShouldBe("source");
        Should.Throw<ArgumentNullException>(() => missingValues.TraverseAll(missingTransform)).ParamName.ShouldBe("source");
        var values = new TrackedEnumerable<int>([]);
        Should.Throw<ArgumentNullException>(() => values.Traverse(missingTransform)).ParamName.ShouldBe("transform");
        Should.Throw<ArgumentNullException>(() => values.TraverseAll(missingTransform)).ParamName.ShouldBe("transform");
        values.Acquisitions.ShouldBe(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EncounteredNullsAndNullCallbackResultsAbortAndDispose(bool accumulate)
    {
        var results = new TrackedEnumerable<Outcome>([Outcome.Success(0), null!]);
        var elements = new TrackedEnumerable<string>(["valid", null!]);
        var calls = 0;
        Outcome Convert(string value) { calls++; return Outcome.Success(value.Length); }
        var values = new TrackedEnumerable<int>([1]);
        Outcome NullResult(int _) => null!;

        if (accumulate)
        {
            Should.Throw<InvalidOperationException>(() => results.SequenceAll());
            Should.Throw<InvalidOperationException>(() => elements.TraverseAll(Convert));
            Should.Throw<InvalidOperationException>(() => values.TraverseAll(NullResult));
        }
        else
        {
            Should.Throw<InvalidOperationException>(() => results.Sequence());
            Should.Throw<InvalidOperationException>(() => elements.Traverse(Convert));
            Should.Throw<InvalidOperationException>(() => values.Traverse(NullResult));
        }
        calls.ShouldBe(1);
        results.Disposals.ShouldBe(1);
        elements.Disposals.ShouldBe(1);
        values.Disposals.ShouldBe(1);
    }

    [Fact]
    public void AccumulationStillRejectsNullsAfterABusinessFailure()
    {
        Outcome[] results = [Outcome.Failure("prior"), null!];
        string[] inputs = ["bad", null!];
        Should.Throw<InvalidOperationException>(() => results.SequenceAll());
        Should.Throw<InvalidOperationException>(() => inputs.TraverseAll(_ => Outcome.Failure("bad")));
        Should.Throw<InvalidOperationException>(() => new[] { 1, 2 }.TraverseAll(n => n == 1 ? Outcome.Failure("bad") : null!));
    }

    [Fact]
    public void SourceExceptionsAfterABusinessFailurePropagateFromSequenceAll()
    {
        var error = new FormatException();
        IEnumerable<Outcome> Broken()
        {
            yield return Outcome.Failure("prior");
            throw error;
        }

        var source = new TrackedEnumerable<Outcome>(Broken());
        source.Sequence().TryGetError(out var reason).ShouldBeTrue();
        reason.ShouldBe("prior");
        Should.Throw<FormatException>(() => source.SequenceAll()).ShouldBeSameAs(error);
        source.Disposals.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CallbackExceptionsPropagateAndDispose(bool earlierFailure)
    {
        var error = new OperationCanceledException();
        var source = new TrackedEnumerable<int>([1, 2]);
        Outcome Check(int value) => value == 2 ? throw error : earlierFailure ? Outcome.Failure("prior") : Outcome.Success(1);
        if (earlierFailure)
            source.Traverse(Check).IsFailure.ShouldBeTrue();
        else
            Should.Throw<OperationCanceledException>(() => source.Traverse(Check)).ShouldBeSameAs(error);
        Should.Throw<OperationCanceledException>(() => source.TraverseAll(Check)).ShouldBeSameAs(error);
        source.Disposals.ShouldBe(2);
    }

    [Fact]
    public void AccumulatingOperationsKeepGroupsAsIndividualErrors()
    {
        var group = NonEmptyErrors<int>.Create(1, 1);
        var failure = Result<Unit, NonEmptyErrors<int>>.Failure(group);
        var result = new[] { failure, failure }.SequenceAll();
        var errors = result.Match(_ => throw new Exception(), e => e);
        errors.Count.ShouldBe(2);
        errors[0].ShouldBeSameAs(group);
        errors[1].ShouldBeSameAs(group);
    }

    [Fact]
    public void LargeFailureBatchPreservesEveryPosition()
    {
        const int size = 25000;
        var result = Enumerable.Range(0, size).TraverseAll(i => Result<Unit, int>.Failure(i % 7));
        var errors = result.Match(_ => throw new Exception(), e => e);
        errors.Count.ShouldBe(size);
        errors.SequenceEqual(Enumerable.Range(0, size).Select(i => i % 7)).ShouldBeTrue();
    }

    private static IReadOnlyList<T> Success<T, E>(Result<IReadOnlyList<T>, E> result) where T : notnull where E : notnull =>
        result.Match(values => values, _ => throw new Exception("Expected a successful batch."));
}
