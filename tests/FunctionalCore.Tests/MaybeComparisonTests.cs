using CSharpFunctionalExtensions;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-703: compare only Map on valid inputs and observation of its result.
public class MaybeComparisonTests
{
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(true, -2)]
    public void MapAndObservationAgreeOnNonNullPayloads(bool present, int input)
    {
        var local = present ? Maybe<int>.Some(input) : Maybe<int>.None;
        var baseline = present
            ? CSharpFunctionalExtensions.Maybe.From(input)
            : CSharpFunctionalExtensions.Maybe<int>.None;

        static int Square(int x) => x * x;
        var actual = local.Map(Square);
        var expected = baseline.Map(Square);
        actual.TryGetValue(out var value).ShouldBe(expected.TryGetValue(out var baselineValue));
        if (actual.HasValue)
            value.ShouldBe(baselineValue);
    }
}
