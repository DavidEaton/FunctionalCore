# 0001. Represent Result with a closed record class

**Accepted — December 24, 2026.** At the M3 kickoff the owner approved the closed record hierarchy and resolved D-03. Use a single `Result<T,E>` family with typed errors and `Result<Unit,E>` for commands. [M2 implementation and experiments](https://github.com/DavidEaton/FunctionalCore/pull/3)

## Comparison on the pinned compiler

The independent net11.0 consumer references the three prototypes in a non-packable assembly outside the solution, plus the provisional production library. Both projects inherit C# 15.0, nullable analysis and warnings as errors. The following storage observations describe the representations. We did not benchmark throughput or allocation counts.

| Question | Closed record class | Generated union of sealed record wrappers | Sealed, explicitly tagged class |
|---|---|---|---|
| Default and case exclusivity | Null reference for default and array slots. Every instance is one concrete case. | Zeroed struct is an ordinary instance containing neither wrapper. The consumer observed the null pattern for both default and an array slot. Reject under FC-200. | Null reference for default and array slots. Private constructor pairs a Boolean tag with a non-null object through two factories. |
| Boundaries and visibility | Public sealed nested cases, internal validating constructors, private base constructor. Closed base rejects even an external record calling its copy constructor. | Public typed wrapper constructors reject null payloads. Struct cannot be extended. Compiler supplies construction from wrappers, including implicit conversions. Wrapper validation cannot protect zero initialization. | Sealed, private constructor, no externally constructible cases. Both factories reject null. Public object payload needs a cast for typed access. |
| Exhaustiveness | A switch on a non-null result needs exactly two typed arms. Omitting failure gives CS8509 naming FailureCase. | Compiler accepts a switch containing only the two wrappers. Passing default to it throws SwitchExpressionException. An explicit null arm handles that third state. | The Boolean tag can be switched exhaustively, but cannot narrow the type of the separate payload. |
| Equality and copies | Record runtime type distinguishes cases. Synthesized case equality and hashing use the sole active field and its default comparer. Empty `with` preserves the case and shallow payload. Get-only properties reject reassignment. | Copies the struct and its wrapper reference. Wrappers have record equality and get-only payloads. Equal success wrappers gave equal unions and hashes, unlike cases with payload zero compared unequal. | Explicit equality and hash implementation must select the same tag and typed comparer. Ordinary assignment copies the reference. Class has no record clone. |
| Equal type arguments | Named factories and case types distinguish successes from failures. | Wrapper type distinguishes alternatives even when both contain int. | Named factories and stored tag distinguish alternatives even when both contain int. |
| Storage and consumer cost | One case object with a typed field. Assignment copies a reference, `with` allocates a shallow record copy. Typed case observation requires no boxed payload storage. Record-generated methods enlarge the visible API. | Value-type outer wrapper and a record object for each constructed case here. Typed wrapper stores its payload directly. Consumer must understand the default trap and generated union protocol. | One object with tag and object field. Value payloads box on storage. A type-safe observation API would require additional projections. The developer must maintain tag, casts and comparer dispatch together. |

Choose the closed hierarchy. It ties each payload's static type, null guard, comparer and lifetime to its case. A consumer can destructure it without a fallback that would silently accept an added case. The explicit tag preserves construction invariants but gives the compiler less information. Reflection, unsafe construction and hostile deserialization are outside FC-025. Payload ownership stays with callers, including responsibility for mutable hash keys.

## Reproduce

From the repository root, using Linux x64 SDK 11.0.101 and Roslyn 5.12.0-1.26569.104 (d203efbcc95e6e682202de9bfe890a1bfd20a3f9):

```sh
dotnet restore FunctionalCore.slnx
dotnet build FunctionalCore.slnx -c Release --no-restore
dotnet test FunctionalCore.slnx -c Release --no-build --no-restore
bash experiments/ResultRepresentation/verify.sh
```

On the merged M1 baseline a908a64, restore and Release build succeeded with zero warnings and errors. All 20 tests passed, covering Maybe construction and observation, null/default and callback contracts, equality, functor/monad laws, Unit and first-match enumeration. The inventory records the FC-103 comparison. The M2 tests initially failed to compile with CS0103/CS0246 before Result existed.

On the M2 branch, restore and Release build succeeded with zero warnings and errors. All 28 xUnit tests passed. The consumer control passed and all nine negative builds produced the expected diagnostics.

The script first builds and runs an independent consumer. It exercises equal generic arguments, nullable flow, null guards, defaults, arrays, shallow copies and case patterns. For example, this switch compiles with warnings as errors:

```csharp
static string Read(Result<string, string> result) => result switch
{
    Result<string, string>.SuccessCase s => s.Value,
    Result<string, string>.FailureCase f => f.Error
};
```

Each negative build compiles one additional source file using `dotnet build Consumer -c Release --no-restore --disable-build-servers -m:1 -p:Probe=NAME` from the experiment directory. The driver checks the exit code, source filename and diagnostic ID.

| Consumer probe | Compiler result |
|---|---|
| Missing / HierarchyMissing | CS8509, missing failure arm in production / prototype hierarchy |
| NativeMissing | CS8509, missing failure wrapper |
| Outside | CS9382, external closed base even via `base(valid)` |
| Sealed | CS0509, sealed success case |
| Constructor | CS1729, no accessible success constructor taking one argument |
| Copy / CopyError | CS0200, assignment to read-only Value / Error via `with` |
| ObjectInitializer | CS1729 for construction and CS0200 for the initializer assigning Error |

## Traceability

| Requirements | Evidence |
|---|---|
| FC-020, FC-021, FC-025 | Non-null constraints on both type arguments, constructor and extension receiver guards. ResultTests and the consumer exercise forced runtime nulls, default reference slots and valid zero payloads. |
| FC-022, FC-024, FC-202 | Synchronous TryGet extensions return false and type default for the inactive case and preserve active reference identity. No callbacks in M2. ResultTests inspect the wrapper for forbidden accessors. |
| FC-023, FC-201, FC-202 | ResultTests exercise default payload comparers, cross-case inequality, equal hashes and shallow copies. Public reflection and consumer diagnostics cover inheritance, constructors and mutation. |
| FC-200, section 7.4 | Three experimental implementations, independent control and negative builds above. The owner approved the representation before M3 implementation. |
