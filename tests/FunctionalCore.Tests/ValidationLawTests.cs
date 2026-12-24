using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-702
public class ValidationLawTests
{
    [Fact]
    public void AppendAssociatesAndPreservesTheOrderedContentsOfEachOperand()
    {
        var random = new Random(702);
        int[] Segment() => Enumerable.Range(0, random.Next(1, 25)).Select(_ => random.Next(0, 4)).ToArray();
        for (var sample = 0; sample < 128; sample++)
        {
            var x = Segment();
            var y = Segment();
            var z = Segment();
            var a = NonEmptyErrors<int>.Create(x[0], x[1..]);
            var b = NonEmptyErrors<int>.Create(y[0], y[1..]);
            var c = NonEmptyErrors<int>.Create(z[0], z[1..]);

            var left = a.Append(b).Append(c);
            var right = a.Append(b.Append(c));
            left.Equals(right).ShouldBeTrue();
            left.GetHashCode().ShouldBe(right.GetHashCode());
            left.ToArray().ShouldBe(x.Concat(y).Concat(z).ToArray());
            a.ToArray().ShouldBe(x);
            b.ToArray().ShouldBe(y);
            c.ToArray().ShouldBe(z);
        }
    }

    [Fact]
    public void EmptyInputIsSuccessfulForAllFourBatchOperations()
    {
        var empty = Array.Empty<Result<int, string>>();
        int[] values = [];
        Result<int, string> Unexpected(int _) => throw new Exception("No input to validate.");
        Empty(empty.Sequence());
        Empty(empty.SequenceAll());
        Empty(values.Traverse(Unexpected));
        Empty(values.TraverseAll(Unexpected));

        static void Empty<E>(Result<IReadOnlyList<int>, E> result) where E : notnull =>
            result.Match(batch => batch.Count, _ => throw new Exception("Empty batch failed.")).ShouldBe(0);
    }

    [Fact]
    public void RegroupedPairsAgreeAfterExplicitTupleMappingAndErrorConcatenation()
    {
        static NonEmptyErrors<string> Single(string error) => NonEmptyErrors<string>.Create(error);
        static NonEmptyErrors<string> Concatenate(NonEmptyErrors<NonEmptyErrors<string>> groups) =>
            groups.Skip(1).Aggregate(groups[0], (left, right) => left.Append(right));

        for (var mask = 0; mask < 8; mask++)
        {
            var a = (mask & 1) == 0 ? Result<int, string>.Success(0) : Result<int, string>.Failure("a");
            var b = (mask & 2) == 0 ? Result<string, string>.Success("") : Result<string, string>.Failure("b");
            var c = (mask & 4) == 0 ? Result<bool, string>.Success(false) : Result<bool, string>.Failure("c");
            var triple = Results.Combine(a, b, c);
            var left = Results.Combine(Results.Combine(a, b), c.MapError(Single))
                .Map(t => (First: t.First.First, Second: t.First.Second, Third: t.Second))
                .MapError(Concatenate);
            var right = Results.Combine(a.MapError(Single), Results.Combine(b, c))
                .Map(t => (First: t.First, Second: t.Second.First, Third: t.Second.Second))
                .MapError(Concatenate);

            left.ShouldBe(triple);
            right.ShouldBe(triple);
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void IndependentChecksAllRunAndCombineAgreesWithOrderedSequenceAll(bool first, bool second, bool third)
    {
        var calls = new List<int>();
        Result<int, int> Validate(int number, bool valid)
        {
            calls.Add(number);
            return valid ? Result<int, int>.Success(number) : Result<int, int>.Failure(number);
        }

        var one = Validate(1, first);
        var two = Validate(2, second);
        var three = Validate(3, third);
        var combined = Results.Combine(one, two, three);
        calls.ToArray().ShouldBe(new[] { 1, 2, 3 });
        var batched = new[] { one, two, three }.SequenceAll();
        combined.IsSuccess.ShouldBe(batched.IsSuccess);
        if (batched.TryGetError(out var errors))
        {
            combined.Match(_ => throw new Exception(), e => e).Equals(errors).ShouldBeTrue();
        }
        else
        {
            var tuple = combined.Match(t => t, _ => throw new Exception());
            var values = batched.Match(v => v, _ => throw new Exception());
            new[] { tuple.First, tuple.Second, tuple.Third }.ShouldBe(values.ToArray());
        }
    }
}
