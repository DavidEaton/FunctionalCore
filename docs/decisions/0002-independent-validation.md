# 0002. Accumulate independent failures in NonEmptyErrors<E>

**Accepted — December 24, 2026.** At the M4 kickoff the owner approved D-05 and the validation interface in specification section 9. Use the existing `Result<T,E>` family. An accumulating operation returns `Result<T,NonEmptyErrors<E>>`, so every aggregate failure carries at least one typed error.

## Alternatives and consequences

| Approach | Advantage | Cost to consumers |
|---|---|---|
| Result with a nonempty error collection | Reuses the existing factories, case patterns, Map, Bind and Match. The failure type guarantees a first error and preserves subsequent errors in order. | Validators must agree on an error type. Callers translate field-specific errors with MapError and explicitly lift a single error when binding into an aggregate. |
| Result with a plain read-only list of errors | Uses an existing collection interface. | A caller can construct an empty failure or pass a mutable list through its read-only interface. Every consumer would have to reestablish those invariants. |
| A separate Validation type | Could give applicative operations their own vocabulary and support more elaborate validation expressions. | Adds another public representation, observation API and conversions to dependent Result workflows. The customer and import scenarios can express their independent checks with the existing Result family. |

## Consumer contract

Validate independent fields first, then pass the results to binary or ternary `Results.Combine`. A successful tuple is in argument order. A mapped constructor runs only when the tuple is available. Checks that need a previously validated value belong in Bind. A thrown exception during argument evaluation propagates before Combine can run.

Use Sequence or Traverse to stop at the first failure. Use SequenceAll or TraverseAll when every error in a finite input matters. Traversal is eager and sequential. A failure suppresses publication of a value batch. Earlier side effects in a caller's callback are the caller's responsibility.

An aggregate is a shallow, ordered snapshot. Duplicate errors retain their positions. If each input error is already a group, the result contains groups. Consumers can use Append when they explicitly want to concatenate two groups. Successful batches also snapshot their elements and callers compare their contents when they need sequence equality.

The fixed arities cover heterogeneous customer fields. Homogeneous batches use the collection operations. A larger arity or a new validation type would require a concrete consumer case and a separate decision.

This decision covers FC-400–407 and FC-702. EX-03 exercises the success prerequisite for customer construction. EX-07 contrasts fail-fast and accumulating row validation before saving a batch.
