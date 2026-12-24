# Public API inventory

## M1 public API

All members are in the `FunctionalCore` namespace. The following inventory shows callable signatures. Record structs also supply ordinary record equality, hash codes, and equality operators.

```csharp
public readonly record struct Maybe<T> where T : notnull
{
    public static Maybe<T> None { get; }
    public static Maybe<T> Some(T value);
    public bool HasValue { get; }
    public bool HasNoValue { get; }
    public bool TryGetValue([MaybeNullWhen(false)] out T value);
    public Maybe<U> Map<U>(Func<T, U> transform) where U : notnull;
    public Maybe<U> Bind<U>(Func<T, Maybe<U>> next) where U : notnull;
    public Maybe<T> Where(Func<T, bool> predicate);
    public U Match<U>(Func<T, U> some, Func<U> none) where U : notnull;
    public Maybe<T> Tap(Action<T> action);
    public Maybe<T> OrElse(Func<Maybe<T>> alternative);
    public T GetValueOrDefault(T fallback);
    public T GetValueOrDefault(Func<T> fallback);
}

public static class Maybe
{
    public static Maybe<T> FromNullableReference<T>(T? value) where T : class;
    public static Maybe<T> FromNullableValue<T>(T? value) where T : struct;
}

public readonly record struct Unit
{
    public static Unit Value { get; }
}

public static class EnumerableExtensions
{
    public static Maybe<T> Find<T>(this IEnumerable<T> source, Func<T, bool> predicate)
        where T : notnull;
}
```

`default(Maybe<T>)`, parameterless construction, and zero-initialized array entries all produce None. A present payload can itself be a default value. Some rejects null. TryGetValue writes the type default on absence. Equality compares cases and uses the default comparer for present payloads. Wrapping a mutable object preserves its identity and changing it can affect equality or hashing. Callers remain responsible for domain invariants.

Operations validate required arguments in declaration order, including inactive delegates. Direct null arguments throw ArgumentNullException. A called delegate returning an illegal null throws InvalidOperationException. Each selected callback runs synchronously once, and its exceptions propagate. Find validates each visited element before applying its predicate, rejects encountered nulls with InvalidOperationException, and disposes its enumerator even on early exit or exception.

### Find contract pending D-10

Owner approval is outstanding before the Find API freezes. FC-300 proposes returning the first match, even if later elements might also match. A null element encountered during the search throws before the predicate runs. Elements after a match are never inspected. Unique-match enforcement or nullable-element lookup would require a separate decision.

### M1 requirements traceability

| Requirements | Verification |
|---|---|
| FC-020–022, FC-024 | `MaybeTests` checks explicit null conversions, invalid arguments and callback outputs, branch selection, invocation counts, fallback timing and propagated cancellation. `FindTests` checks exception identity for enumeration and predicate failures. |
| FC-023, FC-025, FC-100–102 | `MaybeTests` covers zero initialization, presence of default payloads, both observation paths, the public construction surface, reference identity and array equality. `MaybeLawTests` exercises equality and hashing of well-formed values. Domain validation and mutation of caller-owned objects remain the caller's responsibility. |
| FC-103 | The isolated compiler probe below exercises default and present-zero patterns and object payload reads. |
| FC-110 | `MaybeTests.NamedAndDefaultUnitAreEqual` covers the fieldless Unit's named value, default and hash. |
| FC-300 | `FindTests` covers empty and missing results, first/middle/last matches, prefix-only visits, encountered nulls, argument order and disposal. |
| FC-700–701 | The designated xUnit/Shouldly suite `MaybeLawTests` uses deterministic functions, boundary cases and seed 701 for both value and reference payloads. It exercises functor identity/composition and monad left/right identity and associativity for Some and None where applicable. |
| FC-703 | `MaybeComparisonTests` compares Map and TryGetValue for absent, present-zero and present nonzero integers against test-only CSharpFunctionalExtensions 3.7.0. |

## FC-103 representation check

An isolated net11.0/C# 15 console probe on SDK 11.0.101 used a readonly struct marked with UnionAttribute, constructors for a fieldless None case and an int case, and private nullable-int storage. Its public object Value returned either the None case or the boxed integer. In Release, the default matched the None pattern, present zero matched the constant 0 pattern, and two Value reads on present zero produced distinct boxed objects. Typed case accessors could avoid boxing during pattern matches, but the public object accessor and case construction protocol would still expand the API. M1 uses the tagged readonly record struct with Match and TryGetValue.

Reproduce the probe from the repository root with `dotnet run --project experiments/MaybeRepresentation -c Release`. The experiment inherits the solution's language and SDK settings and builds separately from the shipping library.

## M2 proposed API under owner review

D-01 and D-04 govern correctness and wrapper access. The following interface is provisional pending representation review and D-03. All types are in FunctionalCore.

```csharp
public closed record class Result<T, E> where T : notnull where E : notnull
{
    public sealed record SuccessCase : Result<T, E> { public T Value { get; } }
    public sealed record FailureCase : Result<T, E> { public E Error { get; } }
    public static Result<T, E> Success(T value);
    public static Result<T, E> Failure(E error);
    public bool IsSuccess { get; }
    public bool IsFailure { get; }
}

public static class ResultExtensions
{
    public static bool TryGetValue<T, E>(this Result<T, E> result, [MaybeNullWhen(false)] out T value)
        where T : notnull where E : notnull;
    public static bool TryGetError<T, E>(this Result<T, E> result, [MaybeNullWhen(false)] out E error)
        where T : notnull where E : notnull;
}
```

Cases have no public constructors. Records supply equality (including equality operators), hash codes, ToString and shallow cloning for `with`. The non-positional cases have no synthesized Deconstruct. A default wrapper reference is null. Factories reject null payloads and TryGet extensions reject a null receiver with ArgumentNullException. TryGet writes the type default on false. Case-specific getters always return the active payload. Equality and hashing use the case and the active payload's default comparer. Mutable payloads can change a result's equality or hash.

[Representation comparison, probes and requirements traceability](decisions/0001-result-representation.md)
