using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-401–402
public class NonEmptyErrorsTests
{
    [Fact]
    public void FactorySnapshotsOrderedErrorsIncludingDuplicates()
    {
        var first = new Reason(1);
        var second = new Reason(2);
        Reason[] tail = [second, first];
        IReadOnlyList<Reason> errors = NonEmptyErrors<Reason>.Create(first, tail);
        tail[0] = new Reason(3);

        errors.Count.ShouldBe(3);
        errors[0].ShouldBeSameAs(first);
        errors[1].ShouldBeSameAs(second);
        errors[2].ShouldBeSameAs(first);
        errors.ToArray().ShouldBe(new[] { first, second, first });
        ((IEnumerable)errors).Cast<Reason>().ToArray().ShouldBe(errors.ToArray());
        (errors is IList<Reason>).ShouldBeFalse();
        (errors is IList).ShouldBeFalse();

        var singleton = NonEmptyErrors<int>.Create(0);
        singleton.Count.ShouldBe(1);
        singleton[0].ShouldBe(0);
        Should.Throw<ArgumentOutOfRangeException>(() => { _ = singleton[-1]; });
        Should.Throw<ArgumentOutOfRangeException>(() => { _ = singleton[1]; });
        typeof(NonEmptyErrors<>).IsSealed.ShouldBeTrue();
        typeof(NonEmptyErrors<>).GetConstructors().ShouldBeEmpty();
    }

    [Fact]
    public void InvalidArgumentsIdentifyTheArgumentAndTheOffendingElement()
    {
        Should.Throw<ArgumentNullException>(() => NonEmptyErrors<string>.Create(null!, null!)).ParamName.ShouldBe("first");
        Should.Throw<ArgumentNullException>(() => NonEmptyErrors<string>.Create("a", null!)).ParamName.ShouldBe("remaining");
        var invalid = Should.Throw<ArgumentException>(() => NonEmptyErrors<string>.Create("a", "b", null!, "d"));
        invalid.GetType().ShouldBe(typeof(ArgumentException));
        invalid.ParamName.ShouldBe("remaining");
        invalid.Message.ShouldContain("[1]");
        Should.Throw<ArgumentNullException>(() => NonEmptyErrors<int>.Create(1).Append(null!)).ParamName.ShouldBe("other");
    }

    [Fact]
    public void EqualityAndHashingUseTheOrderedSequenceOfErrors()
    {
        var a = NonEmptyErrors<Reason>.Create(new(1), new Reason(2), new Reason(1));
        var b = NonEmptyErrors<Reason>.Create(new(1), new Reason(2), new Reason(1));
        a.Equals(b).ShouldBeTrue();
        ((object)b).Equals(a).ShouldBeTrue();
        (a == b).ShouldBeTrue();
        (a != NonEmptyErrors<Reason>.Create(new(1), new Reason(1), new Reason(2))).ShouldBeTrue();
        a.Equals(NonEmptyErrors<Reason>.Create(new(1), new Reason(2))).ShouldBeFalse();
        a.GetHashCode().ShouldBe(b.GetHashCode());
        new HashSet<NonEmptyErrors<Reason>> { a }.Contains(b).ShouldBeTrue();
        (a == null).ShouldBeFalse();
        NonEmptyErrors<Reason>? absent = null;
        (absent == null).ShouldBeTrue();

        var array = new[] { 1 };
        NonEmptyErrors<int[]>.Create(array).Equals(NonEmptyErrors<int[]>.Create(new[] { 1 })).ShouldBeFalse();
    }

    private sealed record Reason(int Code);
}
