# 0003. Cancellation checkpoints for Task composition

**Accepted — December 25, 2026.** The owner approved D-11, the FC-501 checkpoint policy and the twelve overloads in section 10 for M5.

## When cancellation wins

1. Calling an overload validates its receiver and required delegates in declaration order. A null direct argument throws `ArgumentNullException` at the call site, including on a failed source or with a pre-canceled token.
2. After validation, a canceled token produces a canceled task. For a task receiver, cancellation can end the wait while the upstream operation continues under its owner's control.
3. After successfully awaiting the source, check the token again before inspecting or dispatching the result. At these checkpoints cancellation takes precedence even if a business failure is already available.
4. Pass the supplied token to the selected asynchronous callback and await its task normally. The callback controls cancellation of its own work. Its successful completion stands even if cancellation was requested during the call. This applies to completed effects in TapAsync and to synchronous callbacks too.
5. A false EnsureAsync predicate opens a second callback boundary. Check cancellation immediately before invoking the synchronous error factory. A true predicate completes successfully without that additional checkpoint.

Previously observed side effects belong to the caller. There is no rollback. Racing events have only the ordering established by these checkpoints. A faulted or canceled upstream task bypasses callbacks. Exceptions from invoked delegates, including exceptions before they return a task, propagate through the returned task. A null source result, null callback task, or illegal null callback output faults it with `InvalidOperationException`.

## Alternatives and consequences

Giving an existing business failure precedence would make a canceled pipeline's outcome depend on which branch it reached. Checking the token after every completed callback could report a canceled Tap after its effect had succeeded. The selected policy gives consumers predictable interruption points and preserves a completed callback's outcome. Callers needing a specific I/O operation to stop must pass the token into that operation.

The synchronous callback forms use the same checkpoints around dispatch and error construction. Each operation has two token-aware asynchronous callback forms, for immediate and task receivers, plus one synchronous callback form on a task receiver. D-07 continues to govern future expansion.

This decision covers FC-020–025 and FC-500–502.
