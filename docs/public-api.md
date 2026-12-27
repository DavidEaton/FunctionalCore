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

## M2 approved Result representation

D-01 and D-04 govern correctness and wrapper access. The owner approved the closed hierarchy and the single Result family in D-03. Use `Result<Unit,E>` for commands. All types are in FunctionalCore.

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

## M3 synchronous composition

The following declarations show the eleven added signatures. The nine Result operations are extension methods so callers can use fluent syntax and receive `ArgumentNullException` for a null receiver. Each call checks required arguments in declaration order before choosing a branch. An invoked callback that returns a null value, error, or Result raises `InvalidOperationException`. Exceptions from user code propagate.

```csharp
public static class ResultExtensions
{
    public static Result<U, E> Map<T, E, U>(this Result<T, E> result, Func<T, U> transform)
        where T : notnull where E : notnull where U : notnull;
    public static Result<U, E> Bind<T, E, U>(this Result<T, E> result, Func<T, Result<U, E>> next)
        where T : notnull where E : notnull where U : notnull;
    public static Result<T, F> MapError<T, E, F>(this Result<T, E> result, Func<E, F> transform)
        where T : notnull where E : notnull where F : notnull;
    public static Result<T, E> Ensure<T, E>(this Result<T, E> result, Func<T, bool> predicate, Func<T, E> errorFactory)
        where T : notnull where E : notnull;
    public static U Match<T, E, U>(this Result<T, E> result, Func<T, U> success, Func<E, U> failure)
        where T : notnull where E : notnull where U : notnull;
    public static Result<T, E> Tap<T, E>(this Result<T, E> result, Action<T> action)
        where T : notnull where E : notnull;
    public static Result<T, E> TapError<T, E>(this Result<T, E> result, Action<E> action)
        where T : notnull where E : notnull;
    public static Result<T, E> OrElse<T, E>(this Result<T, E> result, Func<E, Result<T, E>> alternative)
        where T : notnull where E : notnull;
    public static Maybe<T> ToMaybe<T, E>(this Result<T, E> result) where T : notnull where E : notnull;
}

public readonly record struct Maybe<T> where T : notnull
{
    public Result<T, E> ToResult<E>(Func<E> errorFactory) where E : notnull;
}

public static class EnumerableExtensions
{
    public static IEnumerable<T> Choose<T>(this IEnumerable<Maybe<T>> source) where T : notnull;
}
```

### M3 requirements traceability

| Requirements | Behavior | Verification |
|---|---|---|
| FC-020–022, FC-025 | Null receivers and null delegates are argument violations, including on an inactive branch. Callback output guards apply only when the callback runs. Unexpected exceptions and cancellation propagate. | `ResultCallbackTests` checks argument names and precedence, invalid outputs, exception identity and invocation counts. |
| FC-023–024, FC-203 | Map transforms successes, Bind returns the next Result directly, and MapError transforms failures. Unchanged reference payloads retain identity across generic type changes. | `ResultCompositionTests` checks both cases with distinct input and output types. |
| FC-024, FC-203 | Ensure evaluates a success predicate once. Only a rejected success invokes the error factory. A failure skips both. Tap and TapError observe only their selected case. Side effects and transaction boundaries belong to the caller. | `ResultCompositionTests` records call order and preserved payloads. `ResultCallbackTests` checks that exceptions escape on the first invocation. |
| FC-024, FC-204, §5.3 | Match selects one callback. OrElse recovers only a failure and a second failure carries the recovery error. ToMaybe discards failure information. ToResult preserves Some and calls its error factory once for None. | `ResultCompositionTests` and `ResultCallbackTests` cover branch selection, reference identity, and lazy error construction. |
| FC-301 | Choose validates its source immediately. Each enumeration streams present values in order, including duplicates and default values. It disposes the active source enumerator on completion, early exit, or source exception. | `ChooseTests` counts source acquisitions, moves, and disposal calls, changes the source between enumerations, and checks exception identity. |
| FC-701 | Functor identity and composition, monad left/right identity and associativity, MapError identity and composition, semantic equality and hash consistency. | `ResultLawTests` exercises both cases with pure functions, integer and string payloads, boundary values and seed 701. `MaybeLawTests` covers Some and None. |

After a Release build, this command runs both law suites.

```sh
dotnet test FunctionalCore.slnx -c Release --no-build --no-restore --filter 'FullyQualifiedName~LawTests'
```

## M4 independent validation

The owner approved ordered, nonempty aggregate errors and explicit accumulating operations under D-05. Independent validators supply ordinary typed Results to Combine. Callers then use Map to construct an object or Bind to run a check that requires the validated fields. [Decision and consumer tradeoffs](decisions/0002-independent-validation.md)

```csharp
public sealed class NonEmptyErrors<E> : IReadOnlyList<E>, IEquatable<NonEmptyErrors<E>> where E : notnull
{
    public static NonEmptyErrors<E> Create(E first, params E[] remaining);
    public int Count { get; }
    public E this[int index] { get; }
    public NonEmptyErrors<E> Append(NonEmptyErrors<E> other);
    public IEnumerator<E> GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator();
    public bool Equals(NonEmptyErrors<E>? other);
    public override bool Equals(object? obj);
    public override int GetHashCode();
    public static bool operator ==(NonEmptyErrors<E>? left, NonEmptyErrors<E>? right);
    public static bool operator !=(NonEmptyErrors<E>? left, NonEmptyErrors<E>? right);
}

public static class Results
{
    public static Result<(T1 First, T2 Second), NonEmptyErrors<E>> Combine<T1, T2, E>(
        Result<T1, E> first, Result<T2, E> second) where T1 : notnull where T2 : notnull where E : notnull;
    public static Result<(T1 First, T2 Second, T3 Third), NonEmptyErrors<E>> Combine<T1, T2, T3, E>(
        Result<T1, E> first, Result<T2, E> second, Result<T3, E> third)
        where T1 : notnull where T2 : notnull where T3 : notnull where E : notnull;
}

public static class EnumerableExtensions
{
    public static Result<IReadOnlyList<T>, E> Sequence<T, E>(this IEnumerable<Result<T, E>> source)
        where T : notnull where E : notnull;
    public static Result<IReadOnlyList<U>, E> Traverse<T, U, E>(this IEnumerable<T> source, Func<T, Result<U, E>> transform)
        where T : notnull where U : notnull where E : notnull;
    public static Result<IReadOnlyList<T>, NonEmptyErrors<E>> SequenceAll<T, E>(this IEnumerable<Result<T, E>> source)
        where T : notnull where E : notnull;
    public static Result<IReadOnlyList<U>, NonEmptyErrors<E>> TraverseAll<T, U, E>(
        this IEnumerable<T> source, Func<T, Result<U, E>> transform)
        where T : notnull where U : notnull where E : notnull;
}
```

Create requires a first error. It rejects a null first error or remaining array with ArgumentNullException. A null array element raises ArgumentException identifying `remaining` and its zero-based index. Append rejects a null argument and concatenates its operands left to right. The collection owns its storage. Equality and hashing use the default element comparer in sequence order. Mutable error objects retain their identity and can affect equality and hashing.

Combine validates its arguments in declaration order and returns either the complete tuple or every error in that order. Sequence and Traverse stop at the first failure. SequenceAll and TraverseAll visit the complete finite input and keep each error, including duplicates and nested groups. Traversal calls the transform once per visited input. Null sources or transforms raise ArgumentNullException. Encountered null elements, null result wrappers and null callback results raise InvalidOperationException. Exceptions from user code or the source propagate, including after earlier business failures.

Each batch operation enumerates the source once and disposes its enumerator. Empty input succeeds with an empty snapshot. Successful batches own a shallow, read-only snapshot in encounter order. Source mutations cannot change its membership. Compare successful snapshots by their contents when sequence equality matters. Bulk accumulation builds a private list of errors and copies it once for publication. A failure exposes only the error outcome.

### M4 requirements traceability

| Requirements | Evidence |
|---|---|
| FC-400, FC-403, FC-407 | `CombineTests` exercises all four binary and eight ternary case combinations with heterogeneous values, null argument precedence and repeated groups. `ResultCompositionTests` continues to verify dependent Bind. |
| FC-401–402 | `NonEmptyErrorsTests` covers nonempty construction, null diagnostics, defensive copying, observation, structural equality, operators and hash consistency. `ValidationLawTests` checks append order, operand preservation and associativity with seed 702. |
| FC-404–406 | `ResultCollectionTests` counts enumerator acquisitions, moves, callbacks and disposals, checks failures and exceptions after a prefix, exercises null boundaries, and attempts mutation through collection interfaces. The suite also checks nested groups and a 25,000-error batch. |
| FC-702 | `ValidationLawTests` checks empty success, independent evaluation, ordered concatenation and both binary regroupings of a ternary Combine after explicit tuple mapping and error concatenation. |
| EX-03, EX-07 (synchronous) | `ValidationScenarioTests` runs the standalone example factories. Invalid customer fields produce ordered name, email and phone errors before number allocation. The import reports row 8 at the first failure and rows 8 and 3 on the accumulating path. Only a complete valid batch reaches the save callback. |

Run the examples from the repository root with `dotnet run --project examples/FunctionalCore.Examples -c Release`.

## M5 asynchronous composition

The owner approved twelve extension methods on `FunctionalCore.ResultExtensions`. Each row gives the callback parameter for each receiver form and the return type. All receivers are named `source`. All overloads end with `CancellationToken cancellationToken = default`. The generic parameters `T`, `U` and `E` each have a `notnull` constraint wherever they appear.

| Method | `Result<T,E>` with async callback | `Task<Result<T,E>>` with async callback | `Task<Result<T,E>>` with sync callback | Returns |
|---|---|---|---|---|
| `MapAsync<T,U,E>` | `Func<T,CancellationToken,Task<U>> transform` | `Func<T,CancellationToken,Task<U>> transform` | `Func<T,U> transform` | `Task<Result<U,E>>` |
| `BindAsync<T,U,E>` | `Func<T,CancellationToken,Task<Result<U,E>>> next` | `Func<T,CancellationToken,Task<Result<U,E>>> next` | `Func<T,Result<U,E>> next` | `Task<Result<U,E>>` |
| `EnsureAsync<T,E>` | `Func<T,CancellationToken,Task<bool>> predicate` | `Func<T,CancellationToken,Task<bool>> predicate` | `Func<T,bool> predicate` | `Task<Result<T,E>>` |
| `TapAsync<T,E>` | `Func<T,CancellationToken,Task> action` | `Func<T,CancellationToken,Task> action` | `Action<T> action` | `Task<Result<T,E>>` |

Every EnsureAsync overload takes a synchronous `Func<T,E> errorFactory` immediately after the predicate. Write asynchronous callbacks with two parameters, such as `(value, token) => SaveAsync(value, token)`. On task receivers, a one-parameter delegate selects the synchronous form. This matters in particular for TapAsync, whose synchronous form accepts an `Action<T>`.

Only success invokes the selected callback. MapAsync wraps the transformed value and BindAsync returns the continuation's Result directly. EnsureAsync keeps an accepted value and constructs an error once for a rejected value. TapAsync awaits the action once and preserves the represented outcome. Each operation carries a prior business failure's original error forward.

### Cancellation and exception timing

1. The method call validates the receiver, then each required delegate in declaration order. It throws `ArgumentNullException` synchronously for the first missing argument, even if the source has failed or the token is canceled.
2. After validation, a pre-canceled token produces a canceled task. A caller may also cancel while waiting for the upstream task. The upstream operation can still finish and its owner can await it separately.
3. Immediately after the source completes successfully, cancellation takes precedence over case dispatch, including propagation of an existing business failure. A faulted or canceled upstream task propagates its exception or cancellation.
4. A selected asynchronous callback receives the supplied token. Once it starts, its own completion determines the outcome. In particular, a completed TapAsync effect still yields the original outcome if cancellation arrived while it was running. A false EnsureAsync predicate requires another token check immediately before constructing the error.

A null upstream Result, a null callback task, or a null callback-produced payload, Result or error faults the returned task with `InvalidOperationException`. Exceptions from user callbacks propagate through that task, including exceptions thrown before a callback returns its task. [D-11 decision and consequences](decisions/0003-async-cancellation.md)

### M5 requirements traceability

| Requirements | Verification |
|---|---|
| FC-020–022, FC-025, FC-502 | `AsyncBoundaryTests` checks direct argument precedence and synchronous exception timing, null task and output faults, original exceptions, canceled upstream tasks and skipped callbacks. |
| FC-023–024, FC-500, FC-502 | `AsyncCompositionTests` covers each overload on success and failure, exactly-once dispatch, reference identity of unchanged payloads and errors, a default-valued output, and Bind returning the supplied next Result. |
| FC-501–502, D-11 | `AsyncCancellationTests` uses explicit task completion signals to separate upstream waiting, resumed dispatch, callback execution and error construction. It checks the supplied token and distinguishes canceled tasks from completed effects. |
| FC-500, D-11 | The independent `experiments/AsyncConsumer` assembly compiles calls to all twelve methods with inferred type arguments, typed return values, method groups and lambdas. It runs those calls and inspects the shipping assembly's public overload count and optional token parameters. |

From the repository root, after the Release solution build, run the focused tests and independent consumer with these commands.

```sh
dotnet test FunctionalCore.slnx -c Release --no-build --no-restore --filter 'FullyQualifiedName~Async'
dotnet run --project experiments/AsyncConsumer -c Release
```

## M6 consumer verification

M6 exercises the M1–M5 public surface from the standalone examples assembly. All domain types, workflows and storage callbacks belong to that consumer. [Seven scenarios, migration patterns and usability findings](migration.md)
