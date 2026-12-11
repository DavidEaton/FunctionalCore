using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace FunctionalCore.Tests;

// FC-020–025, FC-100–102, FC-110
public class MaybeTests
{
    [Fact]
    public void ZeroInitializedValuesAreNone()
    {
        foreach (var value in new[] { default(Maybe<string>), new Maybe<string>(), (new Maybe<string>[1])[0] })
        {
            value.ShouldBe(Maybe<string>.None);
            value.HasValue.ShouldBeFalse();
            value.HasNoValue.ShouldBeTrue();
            value.TryGetValue(out var payload).ShouldBeFalse();
            payload.ShouldBeNull();
        }

        Maybe<int>.None.TryGetValue(out var number).ShouldBeFalse();
        number.ShouldBe(0);
    }

    [Fact]
    public void DefaultPayloadsCanBePresent()
    {
        var zero = Maybe<int>.Some(0);
        zero.TryGetValue(out var payload).ShouldBeTrue();
        payload.ShouldBe(0);
        zero.HasNoValue.ShouldBeFalse();
        (zero != Maybe<int>.None).ShouldBeTrue();
        Maybe<bool>.Some(false).HasValue.ShouldBeTrue();
        Maybe<string>.Some("").HasValue.ShouldBeTrue();
        Should.Throw<ArgumentNullException>(() => Maybe<string>.Some(null!));
    }

    [Fact]
    public void OnlyNamedBoundaryConversionsAcceptNull()
    {
        Maybe.FromNullableReference<string>(null).ShouldBe(Maybe<string>.None);
        Maybe.FromNullableValue<int>(null).ShouldBe(Maybe<int>.None);
        Maybe.FromNullableReference("").ShouldBe(Maybe<string>.Some(""));
        Maybe.FromNullableValue<int>(0).ShouldBe(Maybe<int>.Some(0));
    }

    [Fact]
    public void PublicPropertiesCannotReplacePayloadOrChangeCase()
    {
        var type = typeof(Maybe<string>);
        type.GetProperty("Value").ShouldBeNull();
        type.GetProperties().Where(p => p.CanWrite).ShouldBeEmpty();
        type.GetConstructors().Where(c => c.GetParameters().Length > 0).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyActiveCallbacksRunExactlyOnce(bool present)
    {
        var value = present ? Maybe<int>.Some(7) : Maybe<int>.None;
        var calls = new List<string>();
        var mapped = value.Map(x => { calls.Add("Map"); return x.ToString(); });
        mapped.ShouldBe(present ? Maybe<string>.Some("7") : Maybe<string>.None);
        value.Bind(x => { calls.Add("Bind"); return Maybe<int>.Some(x + 1); })
            .ShouldBe(present ? Maybe<int>.Some(8) : Maybe<int>.None);
        value.Where(x => { calls.Add("Where"); return x == 7; }).ShouldBe(value);
        value.Where(_ => false).ShouldBe(Maybe<int>.None);
        value.Tap(_ => calls.Add("Tap")).ShouldBe(value);
        value.Match(x => { calls.Add("some"); return x; }, () => { calls.Add("none"); return 3; }).ShouldBe(present ? 7 : 3);
        value.OrElse(() => { calls.Add("OrElse"); return Maybe<int>.Some(4); }).ShouldBe(present ? value : Maybe<int>.Some(4));
        value.GetValueOrDefault(() => { calls.Add("fallback"); return 5; }).ShouldBe(present ? 7 : 5);
        value.GetValueOrDefault(6).ShouldBe(present ? 7 : 6);
        calls.ToArray().ShouldBe(present
            ? new[] { "Map", "Bind", "Where", "Tap", "some" }
            : new[] { "none", "OrElse", "fallback" });
    }

    [Fact]
    public void RequiredArgumentsAreCheckedEvenWhenInactiveAndBeforeInvocation()
    {
        var none = Maybe<string>.None;
        var some = Maybe<string>.Some("x");
        Should.Throw<ArgumentNullException>(() => none.Map<int>(null!));
        Should.Throw<ArgumentNullException>(() => none.Bind<int>(null!));
        Should.Throw<ArgumentNullException>(() => none.Where(null!));
        Should.Throw<ArgumentNullException>(() => none.Tap(null!));
        Should.Throw<ArgumentNullException>(() => some.OrElse(null!));
        Should.Throw<ArgumentNullException>(() => some.GetValueOrDefault((string)null!));
        Should.Throw<ArgumentNullException>(() => some.GetValueOrDefault((Func<string>)null!));
        Should.Throw<ArgumentNullException>(() => none.Match<int>(null!, null!)).ParamName.ShouldBe("some");
        Should.Throw<ArgumentNullException>(() => some.Match<int>(_ => throw new Exception(), null!)).ParamName.ShouldBe("none");
    }

    [Fact]
    public void IllegalCallbackOutputsThrowOnlyWhenEvaluated()
    {
        var some = Maybe<string>.Some("x");
        var none = Maybe<string>.None;
        Should.Throw<InvalidOperationException>(() => some.Map<string>(_ => null!));
        Should.Throw<InvalidOperationException>(() => some.Match<string>(_ => null!, () => "ok"));
        Should.Throw<InvalidOperationException>(() => none.Match(_ => "ok", () => null!));
        Should.Throw<InvalidOperationException>(() => none.GetValueOrDefault(() => null!));
        none.Map<string>(_ => null!).ShouldBe(none);
        some.GetValueOrDefault(() => null!).ShouldBe("x");
        var error = new OperationCanceledException();
        Should.Throw<OperationCanceledException>(() => some.Tap(_ => throw error)).ShouldBeSameAs(error);
    }

    [Fact]
    public void UnchangedReferencePayloadsKeepIdentityAndDefaultEquality()
    {
        var array = new[] { 1 };
        var some = Maybe<int[]>.Some(array);
        some.Where(_ => true).Tap(_ => { }).GetValueOrDefault(Array.Empty<int>()).ShouldBeSameAs(array);
        (some == Maybe<int[]>.Some(array)).ShouldBeTrue();
        (some == Maybe<int[]>.Some(new[] { 1 })).ShouldBeFalse();
    }

    [Fact]
    public void NamedAndDefaultUnitAreEqual()
    {
        (default(Unit) == Unit.Value).ShouldBeTrue();
        new Unit().GetHashCode().ShouldBe(Unit.Value.GetHashCode());
    }
}
