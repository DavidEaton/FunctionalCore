# Migrating a feature from CSharpFunctionalExtensions

FunctionalCore is an independent library with familiar operation names. Port one feature at a time by choosing what absence, expected failure and success mean at its boundary. Types from the two assemblies have distinct identities. A package or namespace substitution alone cannot migrate the feature.

| Existing CSharpFunctionalExtensions idiom | FunctionalCore equivalent and behavior to check |
|---|---|
| Construct a Maybe with `Maybe.From(value)` or an implicit conversion | Use `Maybe<T>.Some(value)` for known presence and `Maybe<T>.None` for absence. Use `Maybe.FromNullableReference` or `Maybe.FromNullableValue` where raw null means absence. Some rejects null. Zero, false and the empty string can all be present. |
| Use a success, failure string or raw value as a Result | Choose both type arguments and call `Result<T,E>.Success(value)` or `Result<T,E>.Failure(error)`. There are no implicit conversions. For an incremental port, `Result<T,string>` preserves the original text. At a known boundary, use MapError to wrap that text with its field or operation. Select behavior from an error type or code when the producer supplies one. A legacy message alone cannot recover a missing error category. |
| Return a value-less Result from a command | Return `Result<Unit,E>` and use `Unit.Value` on success. RepairOrder.Authorize owns the state transition and can return an authorization conflict. |
| Read Value or Error from the wrapper | Use Match for both branches, TryGetValue/TryGetError for conditional access, or match a concrete Result case. A default Result reference is null. A default Maybe is None. |
| Find a match and map its value | Find takes a predicate and stops at the first match. A present zero survives Map. It validates encountered elements and disposes the enumerator. BalanceSearch.First demonstrates the difference from using a numeric default for absence. |
| Chain Map, Bind and Ensure | Map projects a successful payload. Bind accepts another Result with the same error type and stops at the first failure. Ensure accepts a predicate and a lazy error factory that receives the rejected value. A preexisting failure skips both. For instance, `number.Ensure(n => n > 0, _ => "Enter a positive number.")` takes a `Result<int,string>`. |
| Use Tap for a success-side action | Tap observes once. A callback exception propagates. Use Bind or BindAsync for a save with its own expected failure, so that a failed save reaches the caller. |
| Combine validations or concatenate error messages | Evaluate the fields independently and pass their typed Results to binary or ternary Results.Combine. Success contains the ordered tuple. Failure contains ordered, nonempty errors, including duplicates. For finite batches use TraverseAll to collect every error, or Traverse to stop at the first. |
| Compose tasks using fluent async overloads | MapAsync, BindAsync, EnsureAsync and TapAsync accept two-parameter asynchronous callbacks on either an immediate or task Result. A task receiver also accepts a synchronous callback. Pass the token into the underlying operation. In particular, a one-parameter asynchronous lambda is unsafe with the synchronous Action overload of TapAsync. |

For a string-typed field failure that already belongs to FunctionalCore, the migration step is `legacyName.MapError(text => new DomainError("name", text))`, where `legacyName` is a `Result<CustomerName,string>`. When the existing Result still belongs to CSharpFunctionalExtensions, branch on its success first and construct the corresponding FunctionalCore case at that boundary.

All required delegates must be supplied even on inactive branches. Direct null arguments throw at invocation. A callback producing an illegal null faults an async operation or throws in a synchronous chain. Exceptions and cancellation retain their own channels. Cancellation can end a wait even when an upstream business failure becomes available. A running callback owns its work and may complete successfully. [Cancellation policy](decisions/0003-async-cancellation.md)

## Walk through the consumer

Run `dotnet run --project examples/FunctionalCore.Examples -c Release` from the repository root. The examples project references the shipping project through its public API. Its workshop rules are local to the example.

| Scenario | Observation |
|---|---|
| EX-01 | BalanceSearch finds a present zero. A missing negative balance stays absent through identity mapping. |
| EX-02 | CustomerName accepts nullable input, trims outer whitespace and retains interior characters and case. Blank input yields a name error. The sealed record exposes a get-only value. |
| EX-03 | Customer.Create combines the name, parsed mailbox address and trimmed telephone digits, then checks whether the display name equals the email address ignoring case. Only a fully valid request allocates a customer number. |
| EX-04 | RepairOrder.Open checks a positive identifier, promotes a missing lookup to CustomerNotFound, verifies ownership and allocates an order number. RepairDesk.Number maps a created order to a receipt number. |
| EX-05 | Authorize permits only a draft order. BindAsync attempts the save after the transition and Tap logs only a successful save. A failed save leaves the in-memory instance authorized. The application owns the transaction. It must discard or reload the modified instance, or reconcile and retry persistence according to its concurrency policy. |
| EX-06 | RepairDesk translates typed errors into desk outcomes and uses Match to interpret the result. Only the optional receipt badge discards its failure explanation with ToMaybe. |
| EX-07 | FailFast stops at the first bad quantity. CollectAll reports each row in encounter order, then saves only complete successful batches. A separate quantity lookup can cancel its wait while the caller-owned source finishes. |

## Consumer review

Two places in these examples need explicit type information. The missing-customer factory produces the more specific CustomerNotFound, so RepairOrder.Open uses `ToResult<DomainError>` to keep a common error type through Bind. After Combine, a dependent check returns one DomainError, which Customer.Create lifts into NonEmptyErrors using MapError. Keeping those conversions next to the boundary makes the inferred types visible. More examples of these two patterns in API documentation would help consumers.

The callback shapes resolved without ambiguity in all seven scenarios. The synchronous Action overload of TapAsync makes callback arity worth calling out during migration. The save example instead uses a token-aware BindAsync because persistence can fail. These workflows supplied no concrete need for another overload or a new validation abstraction.

## Verification

ConsumerScenarioTests and ValidationScenarioTests call the example factories and workflows. They count calls, exercise rejected construction and compare typed outcomes. The law suites use xUnit and Shouldly with fixed seeds and explicit edge cases. FsCheck would add automatic generation and shrinking, but the current finite case matrices and small deterministic generators keep failures reproducible without an additional test dependency. These checks cover FC-006, FC-600 and FC-700. This guide covers FC-903.
