# FunctionalCore Library Design Specification

**Repository:** [DavidEaton/FunctionalCore](https://github.com/DavidEaton/FunctionalCore)  
**Document version:** 0.2.0  
**Status:** Owner-approved design direction (D-01, D-02, D-04, D-06, D-08); remaining decisions and implementation verification pending  
**Date:** December 10, 2026  
**Intended location:** `SPECIFICATION.md` at the repository root  
**Audience:** Project owner, Codex, contributors, and reviewers

## 1. Purpose and authority

FunctionalCore is a small, dependency-free functional programming library for modern C#, designed to make ordinary domain and application code more explicit, composable, and correct. It is inspired by CSharpFunctionalExtensions but is not a fork, a drop-in replacement, or a commitment to reproduce that library's public interface.

This specification translates the project's earlier design essay, *Designing a Modern Functional Programming Library for C#*, into implementation contracts. The companion *CSharpFunctionalExtensions: Expressing Domain Meaning Through Functional Composition* provides background, not a compatibility requirement. The requirements here take precedence over illustrative code in either essay. The five owner decisions recorded in section 19.1 are approved constraints as of December 10, 2026. Other proposed design decisions remain subject to owner review. The approval of a design direction is not approval of an unverified implementation or permission to publish a package.

The terms MUST, MUST NOT, SHOULD, and MAY distinguish required behavior, prohibited behavior, recommended defaults, and optional implementation choices. Requirement identifiers are stable; tests and pull requests should refer to them. A proposed signature is an intended public contract, not a claim that a specific compiler has already accepted it. An unresolved design decision must be recorded before changing a public contract. No implementation or compiler tests have been performed in preparing this document.

## 2. Mission and success criteria

FunctionalCore shall enable developers to represent absence and expected failure without nullable success payloads, ambiguous defaults, or exceptions for ordinary business outcomes. Its abstractions must allow a developer to reason locally about what is evaluated, what is skipped, and which errors are preserved. Domain objects retain responsibility for their own invariants.

- **FC-001:** Provide a deliberately small vocabulary centered on `Maybe<T>`, `Result<T,E>`, and `Unit`.
- **FC-002:** Use typed errors and explicit construction. No unstructured error string is required by the library.
- **FC-003:** Make invalid states unrepresentable through ordinary supported construction where the C# type system permits it. Document unavoidable null-reference and value-type default behavior honestly.
- **FC-004:** Support both dependent, fail-fast composition and independent, error-accumulating validation, with visibly different contracts.
- **FC-005:** Keep production code independent of application frameworks and third-party packages. Test, benchmark, and build tooling may use packages.
- **FC-006:** Prove observable contracts with conventional unit tests and representative law/property tests; validate the consumer experience with a realistic domain example before production adoption.
- **FC-007:** Favor idiomatic, readable C# over advanced language constructs that add no demonstrable benefit.

### 2.1 Non-goals

FunctionalCore will not provide entity, aggregate, repository, or value-object base classes; persistence or web adapters; an effect system; a general-purpose monad interface hierarchy; automatic exception conversion; retry, logging, scheduling or transaction frameworks; source generators; serialization guarantees; legacy framework compatibility; or source/behavioral compatibility with CSharpFunctionalExtensions as a design objective. Familiar function names are desirable where they express the intended semantics; compatibility must never override this specification (D-02). No implicit conversions between raw values and outcomes in the initial release. Do not introduce additional result variants, overloads, or helper abstractions without an actual consumer need and a recorded decision.

### 2.2 Design priorities

Correctness > clarity > minimal public surface > maintainability > demonstrated performance improvements. Per D-01, native union syntax is optional; choose the representation that best enforces the required invariants and supports clear, verified consumer code. A shorter implementation is not necessarily a safer implementation. A readonly wrapper is not a promise that its contained object is immutable. Non-null is not synonymous with domain-valid. Generic wrappers cannot enforce arbitrary payload invariants.

## 3. Technology and repository architecture

### 3.1 Toolchain

**FC-010:** Target `net11.0` and C# 15 exclusively (D-06). Do not multitarget .NET 10, .NET Standard, or any other framework, or introduce compatibility shims. Any future change requires explicit owner approval. Pin an actually installed, supported .NET 11 SDK in `global.json` after running `dotnet --list-sdks` and `dotnet --info`; prefer a stable SDK, disable prerelease selection for a stable build, and avoid inventing an SDK version. Set nullable annotations and analysis on, enable compiler warnings as errors, and use deterministic builds. Select C# 15 explicitly or rely on the documented `net11.0` default; do not use `latest` or `preview` in the production project. A preview-only feature may be explored in an isolated experiment, not silently adopted.

Microsoft documents native unions and closed hierarchies as C# 15 features. The implementation must nevertheless verify their actual behavior with the pinned SDK, not just the language proposal.

### 3.2 Naming and layout

```text
FunctionalCore/
  FunctionalCore.slnx
  global.json
  Directory.Build.props
  Directory.Packages.props              # optional; centralize package versions if used
  .editorconfig
  .gitignore
  .github/workflows/ci.yml
  README.md
  SPECIFICATION.md
  AGENTS.md
  LICENSE                             # MIT; establish or verify in M0
  CHANGELOG.md
  docs/
    decisions/                        # architecture decision records
    public-api.md
    migration.md
    benchmark-report.md
  src/FunctionalCore/
    FunctionalCore.csproj
    Maybe/
    Result/
    Collections/
    Validation/
    Async/
    Unit.cs
  tests/FunctionalCore.Tests/
  tests/FunctionalCore.LawTests/
  benchmarks/FunctionalCore.Benchmarks/
  examples/FunctionalCore.Examples/
```

This is a target layout, not a requirement to create empty projects and directories immediately. Organize implementation by concept; keep the root public namespace `FunctionalCore` initially. Project name, assembly name, and proposed package ID are `FunctionalCore`. Package name availability and the presence/content of the repository LICENSE remain unverified. The project license choice is approved: MIT (D-08). Existing repository contents were not inspected or modified; reconcile the proposed layout with them before scaffolding.

**FC-011:** The production assembly must not reference the examples, tests, benchmarks, CSharpFunctionalExtensions, or external production packages. No dependency on StockTrac. Prefer internal helpers and avoid a public `Internal` namespace.

**FC-012:** Use standard .NET coding conventions, descriptive type parameters (`T`, `E`, `U`, `F` are acceptable in mathematical contracts; more descriptive names are welcome in public documentation), XML documentation for public members, and conventional extension methods or C# extension members where the result is clearer. Do not mix equivalent forms indiscriminately. Record public signatures in `docs/public-api.md` after each approved milestone.

## 4. Cross-cutting semantic contracts

### 4.1 Valid outcomes and nullability

**FC-020:** Successful and present payloads and failure errors must be non-null. Apply `where T : notnull` and corresponding constraints to payload/error/output type parameters. This is compile-time guidance, not runtime enforcement. Guard runtime nulls at public construction and operation boundaries. A raw null is not automatically `None`, a failure, or a valid success. A deliberately named nullable-boundary conversion is permissible (section 5).

**FC-021:** Null required arguments (including delegates) throw `ArgumentNullException`, even on an inactive branch. Validate receiver first, then other required arguments in declared order, before user code executes. A delegate that is called and returns an illegal null (payload, error, result, task, or required output) violates a contract and throws `InvalidOperationException`. A direct null supplied by a caller is an argument violation. An inactive delegate is never invoked simply to validate its return. Nullable optional arguments expressly allowed by a signature are exceptions to the rule.

**FC-022:** Expected absence and expected business failures are values; programming defects and unexpected exceptions remain exceptions. Do not blanket-catch or silently convert exceptions thrown by a delegate, comparer, enumerator, or infrastructure call. Preserve ordinary exception and cancellation behavior; never report cancellation as a domain error automatically. Result and Maybe MUST NOT expose throwing Value/Error accessors on the wrapper (D-04). Use Match, TryGetValue, TryGetError where applicable, or safe case patterns. A get-only property on a concrete case that always contains that payload is permitted; it must not throw merely because of case selection. Argument and callback contract violations remain exceptions under FC-020–021.

**FC-023:** All wrappers are shallowly immutable. They shall not mutate, clone, serialize, or normalize arbitrary payloads. Their equality follows `EqualityComparer<T>.Default` or `EqualityComparer<E>.Default` as applicable, including reference equality for payload types that use it. Do not claim that arrays or arbitrary collections acquire structural equality merely by being wrapped. Hash codes must be consistent with equality in-process, not guaranteed stable across processes. A mutable payload can change equality/hash behavior; document this limitation.

**FC-024:** Operations are synchronous and eager unless explicitly asynchronous or documented as deferred. Each applicable callback runs once per operation invocation (or once per element where specified). Preserve the original payload/error on paths that do not transform it. This means value equality and reference identity for unchanged reference payloads, not a general guarantee of wrapper reference identity. Do not perform hidden retries, parallelism, or scheduling.

### 4.2 Boundary of the invariant promise

**FC-025:** The guarantee applies to supported managed construction and ordinary public use. Reflection, unsafe code, uninitialized-object APIs, hostile serializers, and arbitrary mutation of caller-owned objects are outside its scope. A reference-type wrapper can itself be null at runtime; this is a contract violation, not a domain case. A value-type payload may be default and may have its own invalid domain state; FunctionalCore cannot determine this generically. Callers must supply validated domain values.

## 5. Maybe<T>

### 5.1 Semantic model

`Maybe<T>` represents exactly one of two alternatives: `Some(T)` and `None`. `Some(0)`, `Some(false)`, and `Some("")` are present values; they are not absence. `None` has no meaningful payload. It carries no reason or error information.

**FC-100:** Implement as a readonly record struct with private storage and controlled creation. The zero-initialized representation MUST be None, including `default(Maybe<T>)`, `new Maybe<T>()`, and zero-initialized array elements. A separate presence discriminator is required; comparing the payload to `default(T)` is not sufficient. No public setter, init property, positional construction, or `with` expression may change its case or bypass null guards. An empty `with` copy is harmless.

**FC-101:** Two None values of the same closed type are equal. Two Some values are equal when their payloads are equal. Some and None are unequal even if the Some payload equals `default(T)`. The equality and hash implementation must not depend on irrelevant inactive storage. Equality across different closed generic types is not promised. Supply `==` and `!=` consistently.

### 5.2 Initial public contract

Signatures below describe callable shapes rather than a complete compilable declaration. All payload/output type parameters are constrained to `notnull` where applicable.

```csharp
// Factories and observation
static Maybe<T> None { get; }
static Maybe<T> Some(T value);
bool HasValue { get; }
bool HasNoValue { get; }
bool TryGetValue([MaybeNullWhen(false)] out T value);

// Composition
Maybe<U> Map<U>(Func<T, U> transform);
Maybe<U> Bind<U>(Func<T, Maybe<U>> next);
Maybe<T> Where(Func<T, bool> predicate);
U Match<U>(Func<T, U> some, Func<U> none);
Maybe<T> Tap(Action<T> action);
Maybe<T> OrElse(Func<Maybe<T>> alternative);
T GetValueOrDefault(T fallback);
T GetValueOrDefault(Func<T> fallback);
Result<T, E> ToResult<E>(Func<E> errorFactory);
```

`TryGetValue` returns true and the stored value for Some; false and `default(T)` for None. The annotation describes that the output may be null when false. The output is not meaningful unless true. No public throwing `Value` accessor; this is an owner-approved constraint (D-04). Use Match, Bind or TryGetValue. A property-pattern interface may be prototyped, but it must not expose an unsafe payload accessor just for convenience.

**FC-102:** Explicit boundary conversion helpers shall distinguish nullable reference types from nullable value types. Because constraints alone cannot differentiate overload signatures, choose distinct names for the two helpers:

```csharp
// Static non-generic Maybe factory helper; proposed API
static Maybe<T> FromNullableReference<T>(T? value) where T : class;
static Maybe<T> FromNullableValue<T>(T? value) where T : struct;
```

Both return None for null, Some for non-null. These are the only automatic null-to-absence conversions in the initial surface. `Maybe<T>.Some(null!)` must throw. The names can be refined before public release; the semantic distinction is mandatory.

### 5.3 Operation semantics

| Operation | Some | None |
|---|---|---|
| Map | Call transform; wrap non-null output | Return None of output type |
| Bind | Call next; return its Maybe | Return None of output type |
| Where | Keep original if predicate true, otherwise None | Return None |
| Match | Call some with payload | Call none with no argument |
| Tap | Call action, keep original | Skip action |
| OrElse | Keep original | Call alternative once |
| GetValueOrDefault | Return payload | Return supplied value or invoke fallback |
| ToResult | Success with payload | Failure from lazily invoked error factory |

`Where` is filtering, not validation; when it rejects, no explanation survives. Use Result/Ensure when the reason is significant. `Match` outputs are non-null by the common contract; return Unit for effect-only branch handling if appropriate.

### 5.4 Native pattern matching experiment

**FC-103:** Evaluate whether a custom C# 15 union representation can preserve a valid None default, support case matching, avoid nullable payload exposure, and avoid unnecessary boxing. Treat this as a nonblocking experiment. Do not replace the readonly record struct or add public case types merely to make use of native unions unless a decision record and compiler tests establish a superior design. Match and TryGetValue are sufficient for the initial release.

## 6. Unit

**FC-110:** `Unit` is a readonly record struct with no instance data. All instances are equal; default is a valid unit value. Expose `Unit.Value` as the conventional named instance. It represents a successful outcome that contains no meaningful information, not absence or failure. Use `Result<Unit,E>` for command outcomes. No separate `Result`, `Result<T>`, or `UnitResult<E>` types in the initial library.

## 7. Result<T,E>

### 7.1 Semantic model and preferred representation

A Result is exactly one of Success(T) or Failure(E). There is no uninitialized, empty, pending, canceled, or partial-success case. A Failure must contain a non-null error. Success must contain a non-null value. `Result<string,string>` must remain unambiguous. `Result<Unit,E>` supports commands. A failure never exposes a meaningful success payload, and vice versa.

**FC-200:** Under D-01, correctness is mandatory and no particular union mechanism is required. Prefer, provisionally, a C# 15 `closed record class` with two sealed nested record cases (SuccessCase and FailureCase), each with get-only payload properties and restricted, validating construction. Factories named `Success` and `Failure` are distinct from case type names. This model avoids manufacturing a meaningless zero-initialized result instance, while enabling the compiler's exhaustive matching support over closed hierarchies. `default(Result<T,E>)` is null, not a valid result. The nullable type system cannot stop every null; public operations must reject it. Use a closed hierarchy only after passing the compiler probe in section 7.4.

A compiler-generated native union declaration has a default struct state with no active case, as described in Microsoft's union reference. That is why it is not the preferred public representation. Custom struct unions cannot eliminate zero initialization; inventing a generic default error, treating `default(T)` as a success, or hiding a third invalid state would weaken the contract. A custom reference-type union is worth measuring, but its exposed object/case protocol and conversion semantics require scrutiny. If the chosen record hierarchy fails the construction/equality/exhaustiveness probes, fall back to a controlled immutable reference hierarchy with explicit Match, document the pattern-matching tradeoff, and seek approval before altering the public case contract.

**FC-201:** No externally derived case types, public setters or init-only payload setters, or raw implicit conversions. No copy operation may create a null payload. Record copy constructors and generated members must be included in the invariant review. Ordinary valid `with` copies may preserve case/payload; changing payloads through `with` is prohibited. No publicly callable base constructor that permits other cases. Use internal/private construction wherever the compiler permits; inspect emitted API for escape hatches.

**FC-202:** Same-case equality is delegated to the active payload's default equality comparer; unlike cases compare unequal even if their payloads are equal or their types coincide. Hashing respects equality. No dependence on inactive storage. `IsSuccess` and `IsFailure` are complementary for every non-null result. No throwing Value/Error accessor on the wrapper (D-04). Prefer Match, TryGetValue, TryGetError and case patterns. Get-only payload properties on the appropriate concrete cases are safe and permitted.

### 7.2 Public contract

```csharp
// Declared on Result<T,E> (T and E : notnull)
static Result<T,E> Success(T value);
static Result<T,E> Failure(E error);
bool IsSuccess { get; }
bool IsFailure { get; }
bool TryGetValue([MaybeNullWhen(false)] out T value);
bool TryGetError([MaybeNullWhen(false)] out E error);

// Case types, exact declaration confirmed by compiler experiment
// Result<T,E>.SuccessCase.Value : T (get only)
// Result<T,E>.FailureCase.Error : E (get only)

// Composition
Result<U,E> Map<U>(Func<T,U> transform);
Result<U,E> Bind<U>(Func<T,Result<U,E>> next);
Result<T,F> MapError<F>(Func<E,F> transform);
Result<T,E> Ensure(Func<T,bool> predicate, Func<T,E> errorFactory);
U Match<U>(Func<T,U> success, Func<E,U> failure);
Result<T,E> Tap(Action<T> action);
Result<T,E> TapError(Action<E> action);
Result<T,E> OrElse(Func<E,Result<T,E>> alternative);
Maybe<T> ToMaybe();
```

The composition signatures above may be implemented as extension methods. **Use extension methods for Result operations that require the null-receiver guard**, rather than implying instance methods can intercept null dispatch. Observation properties on a null reference cannot be invoked and are outside the guard promise; invoking them throws ordinary `NullReferenceException`. TryGet methods should also be extensions if null guards are promised. Maintain one fluent spelling, not duplicate instance and extension surfaces. `TryGetValue` returns true only on success and `TryGetError` returns true only on failure; on false, the out parameter is `default` and meaningless. Null receiver passed to a public extension operation throws `ArgumentNullException`.

### 7.3 Composition truth table

| Operation | Success | Failure |
|---|---|---|
| Map | Call transform; wrap output as Success | Preserve original error with new value type |
| Bind | Invoke next; return resulting valid Result | Preserve original error with new value type |
| MapError | Preserve original value with new error type | Call transform; wrap new error |
| Ensure | Evaluate predicate; keep success if true, otherwise evaluate error factory and return Failure | Skip predicate and error factory |
| Match | Invoke success callback | Invoke failure callback |
| Tap | Invoke action and preserve outcome | Skip action, preserve outcome |
| TapError | Skip action, preserve outcome | Invoke error action and preserve outcome |
| OrElse | Preserve success | Invoke recovery with original error; use returned outcome |
| ToMaybe | Some(value) | None, deliberately losing the error |

**FC-203:** Ensure must build its error lazily and exactly once, only when a successful input fails the predicate. A prior failure wins. Ensure must not be used to outsource aggregate invariants to callers. If a callback throws, the exception propagates. `Tap` and `TapError` do not promise atomicity, rollback, or a successful side effect. An action whose failure determines the overall outcome should use Bind with an explicitly represented outcome.

**FC-204:** Recovery via OrElse does not automatically preserve the first error if recovery itself fails. Applications that need both errors must explicitly compose them. ToMaybe intentionally discards error information; documentation must say so.

### 7.4 Representation decision gate (before public API freeze)

Implement throwaway prototypes in a non-shipping area or separate branch: (A) closed record hierarchy; (B) generated union with case wrappers; (C) custom union/reference or readonly struct with explicit tagging. Compare default/null behavior, case visibility, compiler exhaustiveness, equality, record-copy safety, generic cases with identical payload/error types, payload null rejection, allocation/copy behavior, API surface, and consumer code readability.

The compiler probes must include: exhaustive switch over both valid cases with warnings as errors; deliberately missing case diagnostic; negative build for deriving an outside case; negative build for assigning payload through `with` or an initializer; null constructor/factory tests; arrays and default values; record copies; and tests for `Result<int,int>` and `Result<string,string>`. Test in a separate consumer assembly. A representation that violates FC-200's two-case semantics is rejected for production even if benchmarks are faster. Capture actual SDK, commands, outcomes, code snippets and decision in `docs/decisions/0001-result-representation.md`. Do not publish experimental case APIs. D-01 approves invariant-first selection, not a particular representation; record and review the winning implementation before public API freeze. If a language feature cannot satisfy the contracts, reject it rather than weakening the contracts.

## 8. Collection operations

**FC-300:** `Find<T>(this IEnumerable<T> source, Func<T,bool> predicate)` returns Some(first match in enumeration order), or None if no match. Enumerate once at most, dispose the enumerator on early exit or exception, stop immediately after the first match, and do not use `FirstOrDefault` to infer absence. Validate source and predicate before enumerating. A sequence yielding null violates the non-null element contract: throw `InvalidOperationException` when an encountered element is null, before calling the predicate. Unvisited elements are not validated. No unique-match semantics are implied.

**FC-301:** `Choose<T>(this IEnumerable<Maybe<T>> source)` returns a deferred `IEnumerable<T>` that yields only Some payloads in source order, including zero/false/empty string. Null source is rejected at call time (use a non-iterator outer method if needed). Enumeration and exceptions from the source occur when the returned sequence is enumerated. Each enumeration enumerates its source again; no hidden caching. Do not use LINQ internals that alter the documented evaluation behavior. This operation is a second-priority helper, not required for the first Maybe milestone.

`Find` is for first-match lookup. A future unique lookup must distinguish no match from multiple matches if the consuming domain requires it. No `FindSingle` is promised in version 0.1.

## 9. Independent validation and collection composition

### 9.1 Separate semantics

**FC-400:** Bind is dependent and fail-fast. Error-accumulating operations combine independently computable outcomes; they are not alternative implementations of Bind. For dependent validation, do not invent errors for checks that cannot meaningfully run without an earlier value. Perform all independent validations before combining their results.

A simple collection of errors is not sufficient to establish the invariant that an aggregate validation failure contains at least one error. Introduce one supporting type, `NonEmptyErrors<E>`, as a proposed necessity for validation. It is not a second monad or a mandatory base error type. This is a new decision relative to the essay's optional Validation proposal; it avoids a fourth wrapper with overlapping semantics.

### 9.2 NonEmptyErrors<E>

**FC-401:** Implement an immutable sealed reference type with a private defensive snapshot of one or more non-null errors, in deterministic order. Suggested interface: `IReadOnlyList<E>`, Count, indexer, and enumeration; factory `Create(E first, params E[] remaining)` and `Append(NonEmptyErrors<E> other)`. Reject null arrays/errors/other arguments, including elements. Use `ArgumentException` for a null element inside a direct collection argument, with the argument name and index. Do not expose the backing array, even as a castable `IReadOnlyList<E>`. No empty creation method. No implicit flattening or deduplication. Preserve duplicates. Generic errors remain shallowly immutable only.

**FC-402:** `NonEmptyErrors<E>` implements structural sequence equality and consistent hash codes using the default element comparer. Equality considers order and duplicates. Provide value equality through `IEquatable<NonEmptyErrors<E>>` and `Equals`/`GetHashCode`; overload `==`/`!=` consistently if exposed. Append is associative up to value equality; order is left then right. Avoid quadratic repeated copying in bulk combinators by collecting into a private builder and publishing once. The type may internally use framework immutable collections or private arrays; no external dependency.

### 9.3 Public validation operations

Use explicit names for fail-fast and accumulating operations. Proposed static class `Results` (not a new result type) and collection extensions. Signatures assume all generic payload/error/output types are `notnull`.

```csharp
// Heterogeneous independent validation, static factories
static Result<(T1 First,T2 Second),NonEmptyErrors<E>> Combine<T1,T2,E>(
    Result<T1,E> first, Result<T2,E> second);
static Result<(T1 First,T2 Second,T3 Third),NonEmptyErrors<E>> Combine<T1,T2,T3,E>(
    Result<T1,E> first, Result<T2,E> second, Result<T3,E> third);

// Homogeneous fail-fast collection operations
Result<IReadOnlyList<T>,E> Sequence<T,E>(this IEnumerable<Result<T,E>> source);
Result<IReadOnlyList<U>,E> Traverse<T,U,E>(
    this IEnumerable<T> source, Func<T,Result<U,E>> transform);

// Homogeneous error-accumulating operations
Result<IReadOnlyList<T>,NonEmptyErrors<E>> SequenceAll<T,E>(
    this IEnumerable<Result<T,E>> source);
Result<IReadOnlyList<U>,NonEmptyErrors<E>> TraverseAll<T,U,E>(
    this IEnumerable<T> source, Func<T,Result<U,E>> transform);
```

**FC-403:** Combine accepts already-evaluated results. Validate every result argument as non-null before collecting. Return a tuple of values in parameter order when all succeed. Otherwise return all errors in parameter order; successes are not returned. No tuple of invalid partially initialized values escapes. Calling code must evaluate the independent factories separately or as arguments; Combine cannot force evaluation if a factory has thrown before the call.

**FC-404:** Sequence enumerates once in order and stops on the first failure. Traverse calls transform once per visited input and stops on its first failure. Return success containing an immutable/read-only snapshot of values if every result succeeds; empty input is success with an empty snapshot. On failure no partial collection is returned. Dispose enumerators. Direct source null throws `ArgumentNullException`; an encountered null element, null result or null callback-produced result throws `InvalidOperationException`. Do not enumerate again to count or collect. Never treat a null wrapper as a failure.

**FC-405:** SequenceAll and TraverseAll consume every item in a finite input unless an unexpected exception occurs. On failure, collect every error in encounter order; never silently drop duplicates. On success, return values in encounter order. Empty input is successful. The accumulating versions may not terminate on infinite sequences; document the finite-input requirement. An unexpected exception propagates even after earlier business failures; do not convert it to a domain error or return an incomplete aggregate. Neither version runs callbacks concurrently.

**FC-406:** Result collection snapshots must not expose mutable storage, and must not depend on subsequent source mutations. `IReadOnlyList<T>` is a read-only interface, not itself an immutability guarantee; enforce the stronger snapshot property by implementation. The generic Result equality contract still delegates to the payload's own comparer; two successful snapshots are not promised to compare structurally unless their concrete type does so. Test their contents separately. A nested `NonEmptyErrors<NonEmptyErrors<E>>` is not automatically flattened; callers can explicitly use Append/MapError if needed. Add a dedicated flattening or applicative chaining API only when actual examples justify it.

**FC-407:** Do not introduce `Validation<T,E>` in the first release unless the owner approves a decision record showing that the above operations fail to support real use cases cleanly. Add Combine arities beyond three only with a representative consumer scenario; consider a purposeful validation type instead of unbounded overload proliferation.

## 10. Asynchronous composition

**FC-500:** Initial async support focuses on `Task<Result<T,E>>`. Do not initially implement ValueTask, asynchronous enumerables, parallel traversal, or every Maybe async overload. Add a minimal, explicit Task-based surface after synchronous semantics stabilize. No synchronous blocking (`.Result`, `.Wait()`, or `GetAwaiter().GetResult()` in production composition), `Task.Run` for ordinary composition, or `async void` callbacks. Use `ConfigureAwait(false)` within library awaits where appropriate; callbacks own their own context behavior.

Proposed extension signatures (showing shape, not every constraint):

```csharp
// Async callback from an immediate result
Task<Result<U,E>> MapAsync<T,U,E>(this Result<T,E> source,
    Func<T,CancellationToken,Task<U>> transform, CancellationToken cancellationToken = default);
Task<Result<U,E>> BindAsync<T,U,E>(this Result<T,E> source,
    Func<T,CancellationToken,Task<Result<U,E>>> next, CancellationToken cancellationToken = default);
Task<Result<T,E>> TapAsync<T,E>(this Result<T,E> source,
    Func<T,CancellationToken,Task> action, CancellationToken cancellationToken = default);
Task<Result<T,E>> EnsureAsync<T,E>(this Result<T,E> source,
    Func<T,CancellationToken,Task<bool>> predicate, Func<T,E> errorFactory,
    CancellationToken cancellationToken = default);

// Corresponding Task<Result<T,E>> receiver overloads for the four operations above.
// Sync callback over a Task receiver (examples; add exactly Map, Bind, Ensure, Tap):
Task<Result<U,E>> MapAsync<T,U,E>(this Task<Result<T,E>> source,
    Func<T,U> transform, CancellationToken cancellationToken = default);
Task<Result<U,E>> BindAsync<T,U,E>(this Task<Result<T,E>> source,
    Func<T,Result<U,E>> next, CancellationToken cancellationToken = default);
Task<Result<T,E>> EnsureAsync<T,E>(this Task<Result<T,E>> source,
    Func<T,bool> predicate, Func<T,E> errorFactory, CancellationToken cancellationToken = default);
Task<Result<T,E>> TapAsync<T,E>(this Task<Result<T,E>> source,
    Action<T> action, CancellationToken cancellationToken = default);
```

This bounds the initial surface at twelve overloads, four operations times three receiver/callback combinations. Token-aware delegates make cancellation explicit. For an immediate synchronous result and synchronous callback, use the ordinary synchronous operation, not an async overload. MapErrorAsync, TapErrorAsync, OrElseAsync and MatchAsync are deferred until needed. Await a Task receiver before synchronous recovery or conversion in consumer code.

**FC-501:** Validate all direct required references at method invocation, even if source is failed or token canceled. For deterministic argument validation use a synchronous outer guard and an asynchronous inner implementation. After argument validation, check cancellation before any user callback. For a Task receiver, await it with cancellation support (e.g., `WaitAsync(token)`); cancellation of waiting does not cancel the upstream task itself. Check cancellation again immediately after awaiting the source and before invoking callbacks. If the supplied token is canceled at these checkpoints, return a canceled task rather than a domain failure, even for an upstream failure. If a callback is in progress, cancellation is cooperative: pass the token, await its task normally, do not promise to interrupt or roll back effects, and do not add a post-success cancellation check that misreports a completed side effect. For EnsureAsync, check again before invoking the error factory if the predicate returns false. A cancellation request racing with completion has no stronger ordering guarantee than these checkpoints.

**FC-502:** A source task that faults or is canceled propagates its exception/cancellation; do not execute downstream delegates. A source task that completes with null, a callback returning a null task, or a callback returning a result/payload null violates the contract and faults the returned task with `InvalidOperationException`. Inactive callbacks do not run. Do not await a task twice unnecessarily or wrap exceptions as errors. Async result completion must preserve the synchronous success/failure truth tables unless canceled according to FC-501. Document the timing distinction between direct argument exceptions and asynchronous faults. Use `TaskCompletionSource` with asynchronous continuations in tests, not arbitrary sleep delays.

## 11. Error modeling and domain boundaries

**FC-600:** FunctionalCore places no inheritance, message, code, logging, or serialization requirement on `E` beyond non-null. A domain can use a string, an enum, a sealed record, a closed record hierarchy, or a validated value object. A non-null error may still be semantically invalid for its domain; domain error factories enforce those rules. Do not create a mandatory `Error` base type, `Error.None`, or an empty string sentinel. A convenience structured `Error` record is deferred until multiple concrete use cases justify it.

Applications should distinguish domain errors (business invariant violations), application errors (missing resources, authorization/business workflow outcomes), and infrastructure failures. Expected infrastructure conditions may be translated at a boundary using explicit error mapping. Unexpected exceptions propagate according to the application's policy. An absent entity can be a Maybe from a repository, then become a typed error in the application feature when absence prevents the operation.

Domain factories should accept raw boundary values where necessary, validate them, and return valid domain objects only on success. Domain objects may still need internal defensive checks. FunctionalCore does not validate email addresses, phone numbers, identifiers or money; these belong to domain code. Never use Tap to mutate an aggregate in a way that bypasses its own methods. Never rely on fluent Ensure chains outside an aggregate to protect invariants that the aggregate itself must enforce.

## 12. Representative consumer scenarios

These are illustrative StockTrac-like domain examples, not claims about existing StockTrac features or requirements. Implement a small standalone examples project; do not import StockTrac or create a second production domain library. All example snippets must compile against the final approved signatures before release.

### Scenario EX-01 — Present zero versus absence

A list of repair-order balances contains zero. A search for the first zero balance returns Some(0). A search for a negative balance in the same nonnegative list returns None. Mapping a value through an identity function preserves the two different outcomes. Tests cover empty sequence and a source that would throw if enumeration continues after the match.

### Scenario EX-02 — Value object creation

A `CustomerName` sealed record has a private validating construction path and get-only value. Its factory accepts `string?` and returns `Result<CustomerName,DomainError>`. Null, empty and whitespace-only input return a typed failure (not a thrown exception from the factory); acceptable input is normalized according to explicitly documented example rules. The factory is a boundary that handles raw input before calling Success; the library must reject Success(null). A consumer cannot construct an invalid name with a setter or record `with` expression.

### Scenario EX-03 — Independent customer validation

A customer creation request contains name, email address, and phone. Validate each independently and convert each error to a shared example `DomainError` type. Accumulate all failures using Combine and create the customer only when all validations succeed:

```csharp
var name = CustomerName.Create(request.Name);
var email = EmailAddress.Create(request.Email);
var phone = PhoneNumber.Create(request.Phone);

return Results.Combine(name, email, phone)
    .Map(values => Customer.CreateFromValidatedValues(
        values.First, values.Second, values.Third));
```

The last factory must be total for valid inputs; if cross-field invariants can fail, use Bind and lift its error into `NonEmptyErrors<DomainError>`. The three validations share an error type and return typed Results. If all are invalid, return all three errors in name/email/phone order. If the email alone fails, return a one-error aggregate. No customer is created in either case. A cross-field rule executes only after its prerequisite values exist. Define the sample rule separately from production StockTrac business rules.

### Scenario EX-04 — Dependent repair-order creation

Validate a raw customer identifier; Bind to find its customer using a Maybe converted to a typed not-found Result; Bind to validate the vehicle's association with the customer; Bind to the repair-order factory. A failed identifier prevents the lookup. A missing customer prevents vehicle validation and creation. Map may transform the final successful repair order to an identifier. Verify invocation counts and exact error preservation.

### Scenario EX-05 — Aggregate invariants and side effects

A repair order's `Authorize` method decides whether an order in its current state can be authorized and returns `Result<Unit,DomainError>`. A canceled order cannot be authorized; the aggregate checks this inside its own method even if the caller neglects to use Ensure. A successful command may be followed by a persistence operation via BindAsync; a persistence failure is not ignored by Tap. Logging may be observed via Tap after persistence succeeds. A failed save does not imply any automatic rollback of prior in-memory mutation: the example must explicitly describe the transaction boundary and error handling responsibilities of the application.

### Scenario EX-06 — Typed error interpretation

Handle a success, customer-not-found error and authorization conflict via Match and a closed hierarchy of example domain errors or conventional pattern matching. No caller parses an error message to select behavior. MapError translates the domain error into an application error while preserving its successful value. ToMaybe is used only in a scenario where the reason for failure is intentionally irrelevant.

### Scenario EX-07 — Import validation and cancellation

TraverseAll a finite list of input rows, each factory returning an error containing its row number or a valid value. Report errors in encounter order and do not persist partial results. Compare fail-fast Traverse on the same data. For a separate asynchronous lookup example, cancel while awaiting a task; the operation must remain canceled, not produce a validation error. No use of real databases, network services or wall-clock sleeps is necessary for these examples.

## 13. Verification strategy

### 13.1 Test organization

**FC-700:** Use xUnit and Shouldly for unit and scenario tests. Use a separate law-test project or a clearly designated suite. Evaluate a property-testing framework such as FsCheck for development-only use; owner preference for xUnit/Shouldly remains intact. If a property library is not chosen, use reproducible generated inputs with recorded seeds, edge-case data and deterministic functions. No claim of formal proof from finite testing.

Group tests by concept and contract, e.g., `MaybeConstructionTests`, `ResultCompositionTests`, `FindTests`, `ValidationTests`, `AsyncCancellationTests`. Prefer names communicating behavior rather than implementation. Include the requirement ID in a test trait, a comment, or the traceability document. Tests must not depend on private fields or a chosen internal representation unless specifically designated as representation probes. Use theory tests for exhaustive case combinations and boundary inputs. Use spies/counters for callbacks and enumeration, not timing assumptions.

### 13.2 Mandatory test matrix

| Test group | Required cases | Requirements |
|---|---|---|
| Maybe construction | None, default, parameterless construction, array initialization, Some zero/false/empty string, Some null rejection, nullable conversions | FC-020, FC-100–102 |
| Maybe observation/equality | Both TryGet branches, default out values, same/different case, equal/unequal payloads, hash consistency; public API contains no throwing Value accessor | FC-101, D-04 |
| Maybe composition | Every Some/None truth-table row; argument nulls even when skipped; lazy fallback/error; illegal callback return; exception propagation; exact callback count | FC-021–024, FC-102 |
| Unit | Default equals named instance; equality/hash consistency; successful command | FC-110 |
| Result construction | Valid success/failure, null payload/error, null wrapper rejection, equal underlying value/error types, sealed case behavior, copy safety | FC-200–202 |
| Result observation | Both TryGet methods for both cases, complementary flags, correct case patterns, equality/hash consistency; no throwing wrapper Value/Error accessors | FC-202, D-04 |
| Map and Bind | Both branches, changing generic value type, preservation of original error, no nested Result from Bind, null result/payload rejection | FC-021–024, FC-203 |
| Ensure | Success true/false, prior failure, lazy error factory, predicate throw, error factory throw, exact call counts | FC-203 |
| Match and recovery | Each callback branch, recovery success/failure, both delegates validated, discarded errors in ToMaybe, Maybe to Result conversion | FC-204 |
| Tap | Both branches of Tap and TapError, preserved values, exceptions propagate, no callback retry | FC-024, FC-203 |
| Find | Empty, first/middle/last match, no match, default-valued match, null source/predicate, encountered null, no second enumeration, disposal on match/error | FC-300 |
| Choose | Deferred work, immediate null-source rejection, order, zero values, repeat enumeration, disposal | FC-301 |
| NonEmptyErrors | One/many errors, null direct/element argument, no mutable array escape, snapshot of source array, structural equality/order/duplicates, append associativity | FC-401–402 |
| Combine | All success and every binary/ternary failure combination, heterogeneous value types, ordered errors, duplicate errors, null result arguments, no final factory on failure | FC-403 |
| Sequence/Traverse | Empty, all successful, early failure, stop enumeration/callback, snapshot not mutable, exception and null handling, disposal | FC-404, FC-406 |
| SequenceAll/TraverseAll | All failure combinations, order, duplicates, empty/all success, every callback once, thrown exception after failure, snapshot safety | FC-405–406 |
| Async | All twelve overloads, success/failure, receiver task faults/cancellation, null tasks/results, inactive callback skipped, callback exceptions/cancellation | FC-500–502 |
| Async cancellation | Pre-canceled, cancel while waiting, cancel before callback, cooperative in-progress cancellation, completed callback after cancellation without rollback, Ensure error-factory checkpoint | FC-501–502 |
| Consumer compilation | Exhaustive case matching, missing-case warning, external subclass rejected, forbidden setter/with usage rejected, nullable analysis, generic inference | FC-200–201, FC-203 |
| Domain scenarios | All EX-01 through EX-07 with actual example code and invocation-count checks | FC-006, FC-600 |

For negative compilation tests, use isolated fixtures or a compiler test harness; expected failures must not break the normal solution build. Verify specific diagnostic categories rather than brittle message text. Include a positive control build to distinguish intended negative diagnostics from a broken toolchain.

### 13.3 Mathematical contracts

**FC-701:** For well-formed values and pure, total, non-null-returning functions, use semantic equality to test the following laws. Here `Return` denotes Some for Maybe and Success for Result, not a mandatory public method. Result laws use a fixed error type. Test both cases, including None and Failure. Functions returning exceptions, observing object identity, or causing side effects are outside the law-test domain. A law does not require the wrappers to share object identity or allocation behavior.

```text
Functor identity:       m.Map(x => x) ≡ m
Functor composition:    m.Map(f).Map(g) ≡ m.Map(x => g(f(x)))
Monad left identity:    Return(x).Bind(f) ≡ f(x)
Monad right identity:   m.Bind(Return) ≡ m
Monad associativity:    m.Bind(f).Bind(g) ≡ m.Bind(x => f(x).Bind(g))
Error-map identity:     r.MapError(e => e) ≡ r
Error-map composition:  r.MapError(f).MapError(g) ≡ r.MapError(e => g(f(e)))
```

For Result, include functions which return success on some inputs and failure on others. For Maybe, include functions which return Some or None. Include value and reference types with meaningful equality. Test equality reflexivity, symmetry, transitivity, and equal-value hash consistency on representative well-behaved payloads; the library does not repair pathological payload equality implementations.

**FC-702:** Test validation accumulation separately: ordered error concatenation has associative behavior, empty input yields successful empty collection, and combining independent results does not depend on short-circuiting. Test `NonEmptyErrors.Append` associativity. Do not claim that accumulating validation is the same monad as fail-fast Result. Comparing regrouped tuple results requires an explicit mapping to an equivalent shape; nested tuples do not automatically have the same type or equality semantics. Sequence/Traverse comparisons must use structural contents rather than assume structural wrapper equality for arbitrary list implementations.

**FC-703:** Include differential tests against CSharpFunctionalExtensions for overlapping, intentionally equivalent behavior only. Any differences in null handling, default Result, error aggregation, or exception policy are specified differences, not automatically defects. The external package remains a test/benchmark dependency only if needed. Record its exact pinned version. Never use its behavior as the oracle for a conflicting normative FunctionalCore requirement. Source compatibility is explicitly not a release gate (D-02).

## 14. Performance engineering

**FC-800:** Use BenchmarkDotNet in a separate project, with a pinned external baseline version. Compare equivalent behavior using matching value and error types, input data, callback shapes and workload. Separate representation-prototype benchmarks from the supported public interface. Report runtime, SDK, operating system, processor, build configuration, allocation metrics, execution time distributions or uncertainty, and baseline ratios. Do not publish unmeasured performance claims.

Minimum benchmark scenarios: Maybe Some/None construction, access, and Map; Result success/failure construction, Map, Bind, Ensure; chain lengths 1, 5, 20; early and late failure; value and reference payloads; small and large structs; capturing and noncapturing delegates; Find first/last/missing element at multiple sizes; validation success and failure-heavy sequences; completed Task composition and a genuinely asynchronous callback where reproducible. Benchmark memory allocation and large collection growth; verify all results are consumed to prevent dead-code elimination. Validate behavior separately in unit tests.

There is no arbitrary nanosecond or allocation target for the initial release. A correctness regression is never justified by a benchmark. A material regression in a representative workload should be investigated and documented before release. For asynchronous or database-bound consumer code, distinguish wrapper overhead from total feature latency. Do not gate routine continuous integration on noisy timing thresholds. Save a reproducible baseline report in `docs/benchmark-report.md` after measurements; do not create fabricated numbers.

## 15. Continuous integration, packaging and documentation

**FC-900:** Establish a repeatable clean-checkout build with the pinned .NET SDK. On a supported local or CI environment, run the following commands (adapt only if the existing repository uses a different approved solution path):

```sh
dotnet --info
dotnet restore FunctionalCore.slnx
dotnet build FunctionalCore.slnx -c Release --no-restore
dotnet test FunctionalCore.slnx -c Release --no-build --no-restore
dotnet pack src/FunctionalCore/FunctionalCore.csproj -c Release --no-build -o artifacts/packages
```

CI should run on pull requests and pushes to the default branch; prefer Linux and Windows for the release gate when available. Set an explicit SDK installation from global.json, minimal workflow permissions, and no publishing secrets for ordinary builds. Use stable, reviewed action versions and package references. Keep a local reproducible path if hosted CI is unavailable or billing-limited. A blocked CI run is not a passed test. Restore and pack must succeed from a clean checkout; verify package contents and dependency metadata. Confirm that the production project targets only `net11.0` and compiles with C# 15 (D-06).

**FC-901:** FunctionalCore is intended for open-source distribution under the MIT license (D-08). In M0, establish or verify a root `LICENSE` containing the standard MIT license text with the correct copyright holder and year; confirm those details from the owner or existing repository rather than guessing. Preserve existing attribution and applicable third-party notices. Produce a NuGet package with README, XML documentation, repository metadata, symbols/source-link configuration if appropriate, and `PackageLicenseExpression` set to `MIT`. Verify the license file, package license metadata, target framework and dependency metadata before release. Open-source intent does not authorize changing repository visibility or publishing a package; publication remains subject to owner approval and package-name/ownership verification. Use semantic versioning; start with `0.1.0` prerelease packages as appropriate. No claim of stable API compatibility until an explicit stable release. Review breaking changes, even during initial development, and document them. Production assembly must have no third-party runtime dependencies.

**FC-902:** README shall teach Maybe, Result, Unit, Find, Map, Bind, Ensure, Tap and independent validation using short compiling examples. Explain null handling, wrong-case observation, default behavior, typed errors, exception propagation, ordering, cancellation and equality. Include an explicit comparison with CSharpFunctionalExtensions: inspiration and familiar function names, not a source-compatible or behavior-compatible replacement (D-02). Document operation contracts and every supported overload. No copying of upstream code without verifying the applicable license and retaining required notices. For independent implementation, use this specification and original code; document any reused source and attribution in a license/notice file. The project's own MIT license is an independent owner decision (D-08), not an inference from the upstream license.

**FC-903:** Provide `docs/migration.md` showing equivalent usage for CSharpFunctionalExtensions consumers, including conversion from string errors, Result without value, Maybe creation, Find, Map, Bind, Ensure, Tap, Combine, and async operations. Explicitly identify non-equivalences. No adapter package is required. All published snippets must compile against the supported release or be clearly marked pseudocode.

## 16. Implementation roadmap and release gates

Each milestone should be a small, reviewable change or series of changes. Keep the main branch buildable. A milestone may be marked complete only when its acceptance criteria are supported by actual test results or clearly documented verification evidence.

| Milestone | Deliverables | Acceptance gate |
|---|---|---|
| M0: Foundation | Inspect repo, reconcile layout, pin SDK, create solution/library/tests, configure nullable and build settings, record approved decisions, establish or verify MIT license | Clean restore/build/test on a supported environment; no invented version; net11.0/C# 15 only; MIT license and copyright details verified or blocker recorded |
| M1: Maybe and Unit | Valid-default Maybe, Unit, synchronous Maybe operations except ToResult, Find | FC-100–103, FC-110 and FC-300 tests pass; laws for Maybe pass; null/default behavior demonstrated; no throwing Value accessor |
| M2: Result representation | Three throwaway experiments, representation decision record, core Result and case APIs | FC-200–202 and section 7.4 probes pass; no throwing wrapper Value/Error accessors; invariant-first representation documented and reviewed before public freeze |
| M3: Synchronous composition | Result operations and Maybe-to-Result conversion, Choose | FC-203–204, FC-301, law tests pass; no hidden exception conversion |
| M4: Validation | NonEmptyErrors, Combine, Sequence, Traverse, accumulating variants | FC-400–407 pass; EX-03 and EX-07 synchronous portions demonstrate semantics |
| M5: Async | Bounded Task-based surface | FC-500–502 pass; deterministic cancellation and fault tests; no overload expansion without approval |
| M6: Consumer proof | Standalone StockTrac-like examples and migration guidance | EX-01 through EX-07 pass; review readability and actual missing needs |
| M7: Release candidate | Benchmark report, API inventory, package, documentation, license review | FC-800 and FC-900–903 fulfilled; no known invariant violations; MIT license/metadata, exclusive target and approved public API verified; owner approves release |

Do not make StockTrac dependent on an unreviewed representation or incomplete contract. For early integration, use a small isolated branch or standalone example; adopt the package in real application code only after the relevant gates pass. Do not pursue a complete rewrite of StockTrac as part of this library project.

## 17. Instructions for Codex and contributors

1. Read this specification and the repository's existing instructions before modifying files. Inspect the current tree and SDK. If the tree differs from the proposed layout, preserve existing valid work and report the discrepancy.
2. Work on one milestone at a time. Before implementation, identify the affected requirement IDs, planned files, test cases, and decisions that need owner review.
3. Start with tests that describe observable behavior. Establish failing tests for new behavior, implement the minimum correct change, and rerun the relevant tests plus the full suite. Do not weaken an assertion or suppress a warning merely to make a build pass.
4. Prefer straightforward language constructs. Use record structs for types with meaningful defaults, record classes or closed hierarchies for semantically closed cases, and pattern matching where it improves clarity. Do not add native union syntax merely to satisfy a stylistic goal at the expense of invariants. The owner explicitly approved correctness-first representation selection (D-01).
5. Keep public types and methods minimal. Do not independently introduce implicit conversions, extra result variants, a general error hierarchy, new production dependencies, automatic exception handling, throwing wrapper Value/Error accessors, compatibility-driven APIs, or new target frameworks. Follow the approved decisions in section 19.1; do not reopen them without explicit owner direction.
6. Verify nullable contracts and runtime guards. Do not use the null-forgiving operator to conceal an invariant violation; a narrowly justified use after a proven discriminator/guard is permitted with an explanation and test.
7. Keep documentation and test contracts synchronized. Record approved design changes before changing a requirement. Do not silently reinterpret Combine as fail-fast, Find as nullable lookup, or cancellation as a failure.
8. Run commands in the available environment and report actual outcomes. If the SDK, network, package restore, or hosted CI is blocked, state exactly what was and was not executed. Never claim passing tests based on inspection alone.
9. Report the implemented requirements, test results, outstanding issues, changes to public interfaces, and next milestone in the pull request. Stop before publishing packages or introducing breaking public decisions not authorized by the owner.

Suggested first Codex task:

> Read SPECIFICATION.md. Inspect the existing repository and installed .NET SDKs. Implement milestone M0 only. Configure a minimal .NET 11/C# 15 solution using an actual available stable SDK and nullable warnings as errors. Add the xUnit/Shouldly test infrastructure, record the five approved decisions, establish or verify the MIT LICENSE and package license metadata (confirm copyright details if missing), document the commands and any blockers, and do not implement Maybe or Result yet. Do not overwrite existing work or publish anything. Report all differences between the repository and the proposed layout.

Suggested second task after M0 review:

> Implement M1 according to FC-020 through FC-025, FC-100 through FC-103, FC-110 and FC-300. Exclude Maybe-to-Result conversion until M3 and do not ship experimental union APIs. Add the appropriate unit and law tests. Demonstrate the default Maybe behavior, Some(0), Some(null) rejection, first-match enumeration, and callback contracts. Report actual build and test results.

## 18. Requirements traceability and definition of done

A production-ready feature is done when its public contract is documented, construction and boundary invariants are enforced, all relevant branch and edge-case tests pass, mathematical laws applicable to it are tested, examples compile, no new unapproved dependencies or overloads are introduced, and the corresponding requirements are reviewed. Record command lines, SDK and test output summaries in the pull request. A code review is not a substitute for a successful build.

A release candidate is done only when all milestones are complete or explicitly deferred by the owner, the full test suite and negative compiler probes have run, package inspection confirms the intended public assembly and dependencies, the benchmark report contains actual measurements, MIT license text, copyright details, package license metadata and package ownership are verified, only net11.0/C# 15 is supported, the approved no-throwing-accessor surface is verified, and the examples demonstrate application-level value. There must be no unresolved correctness defect that violates FC-020, FC-100 or FC-200. Unavailable external services or unperformed checks must be visible in the release report.

### Requirements index

- FC-001–007: purpose, minimal surface, invariants and project objectives.
- FC-010–012: technology, naming, dependencies and organization.
- FC-020–025: nullability, exceptions, equality, callback behavior and invariant boundaries.
- FC-100–103: Maybe representation and operations.
- FC-110: Unit.
- FC-200–204: Result representation and behavior.
- FC-300–301: collection lookup and selection.
- FC-400–407: validation and aggregation.
- FC-500–502: asynchronous composition.
- FC-600: error modeling and domain boundaries.
- FC-700–703: tests, laws and baseline comparison.
- FC-800: benchmark methodology.
- FC-900–903: build, packaging, documentation and migration.

## 19. Architecture decisions and owner review

### 19.1 Approved owner decisions — December 10, 2026

These five decisions are binding project constraints. They supersede any conflicting provisional defaults in version 0.1.0. Codex must not treat them as questions requiring a second approval.

| ID | Approved decision | Consequences and verification |
|---|---|---|
| D-01 | Prioritize correctness, regardless of implementation. | Native C# union types are optional. Retain the preferred closed reference hierarchy as a candidate, not a mandate; verify the representation using section 7.4 and FC-200–202. |
| D-02 | Independent library with familiar function names. | No source- or behavioral-compatibility requirement with CSharpFunctionalExtensions. Follow FunctionalCore contracts; retain migration guidance and equivalent-behavior benchmarks only. FC-011, FC-703, FC-902–903. |
| D-04 | No throwing Value properties; prefer Match, TryGetValue and pattern matching. | No throwing Value/Error accessors on Result or Maybe wrappers; safe case-specific get-only payload properties permitted. Verify the public surface and observation tests. FC-022, FC-100–103, FC-202. |
| D-06 | .NET 11 and C# 15 only. | Exclusive net11.0 target, C# 15, pinned verified SDK; no older-framework multitargeting. FC-010, FC-900. |
| D-08 | Open source under the MIT license. | Standard MIT LICENSE, verified copyright information and MIT package metadata; preserve applicable third-party notices. Actual release or visibility changes still require authorization. FC-901–902. |

### 19.2 Remaining decisions requiring owner review

The following proposed defaults have not been explicitly approved. They need not prevent M0 or independent Maybe work from beginning, provided implementation does not prematurely freeze a disputed public contract. The actual Result representation remains subject to the experiment and review in section 7.4; D-01 itself is settled.

| ID | Question | Proposed default | When required |
|---|---|---|---|
| D-03 | Are `Result<Unit,E>` and typed errors sufficient, or are shorthand result variants desired? | One Result family; no shorthand variants until consumer evidence | Before M2 API freeze |
| D-05 | Is accumulating validation best represented by a nonempty error collection or its own Validation type? | NonEmptyErrors and explicit Combine/TraverseAll; defer Validation | Before M4 |
| D-07 | Is there a need for LINQ query syntax, ValueTask, or asynchronous Maybe? | Defer; add only with examples and tests | Before any related expansion |
| D-09 | Is the package ID `FunctionalCore` available and owned by the repository owner? | Verify availability and ownership before publication; rename package separately if necessary | Before M7 |
| D-10 | Does the application favor fail-fast Find over enforcing unique matches, and how should nullable collection elements behave? | Find first match; reject encountered null; separate explicit nullable/unique APIs if needed | Before M1 API freeze |
| D-11 | Should async cancellation take precedence over returning a preexisting business failure? | Explicit token checkpoint policy in FC-501; owner may prefer failure-first if justified | Before M5 |

### Change control

Create short decision records for consequential choices: context, alternatives, decision, consequences, affected requirements, and verification. When a decision is approved, update the specification version and relevant tests. Distinguish a decision to change a contract from a refactor that preserves it. This specification is deliberately more concrete than the design essay; unapproved defaults are useful for implementation but not substitutes for owner approval of the public design. Record any later change to an approved decision explicitly; implementation agents must not change it unilaterally.

### Revision history

| Version | Date | Changes |
|---|---|---|
| 0.1.0 | December 10, 2026 | Initial proposed specification and decision register. |
| 0.2.0 | December 10, 2026 | Recorded owner approval of D-01, D-02, D-04, D-06, D-08; aligned toolchain, accessor policy, representation selection, compatibility policy, MIT licensing, verification and release gates. Other decisions remain open. |

## 20. References and provenance

Project design inputs (provided by the owner in this conversation):

- `functional-core-design.md` — *Designing a Modern Functional Programming Library for C#*, the prior architectural essay.
- `csharp-functional-extensions.md` — *CSharpFunctionalExtensions: Expressing Domain Meaning Through Functional Composition*, the prior learning essay.

The public contracts, cancellation policy, validation error type, test matrix, and milestone gates originated in version 0.1.0 as proposed designs derived from those principles rather than copied from the essays or upstream source. Version 0.2.0 incorporates the five explicit owner decisions listed in section 19.1; it does not imply approval of the remaining proposals.

External technical references, consulted December 10, 2026:

- [Microsoft Learn — What's new in C# 15](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new): framework/language version and new language features.
- [Microsoft Learn — Union types](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union): generated union defaults and custom union possibilities.
- [Microsoft Learn — Explore union types in C#](https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/tutorials/unions): examples and default-case handling.
- [Microsoft Learn — closed modifier](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/closed): closed hierarchy and exhaustiveness support.
- [Microsoft Learn — Records](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/record): record equality and closed record hierarchies.
- [Microsoft Learn — Structs language specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/structs): default value semantics.
- [CSharpFunctionalExtensions source repository](https://github.com/vkhorikov/CSharpFunctionalExtensions): conceptual inspiration and comparison baseline. Verify its applicable license before reusing any implementation.

No upstream implementation was copied into this specification. No repository edits, package-name checks, license-file inspection, compiler probes, tests, or benchmarks were performed as part of drafting or revising this specification. The revision updates the existing document rather than replacing its architecture or implementation scope.

---

**Guiding principle:** Every abstraction earns its place by making application behavior more correct, more expressive, or easier to reason about. FunctionalCore exists to reduce incidental complexity, not to introduce a new framework around it.
