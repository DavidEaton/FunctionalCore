# FunctionalCore
A minimalist, dependency-free functional programming library for modern C#, built around Result, Maybe, Unit, strongly typed errors, and composable operations. Design is domain-driven with explicit invariants, immutability, and making invalid states unrepresentable.

## Building and testing

Install the stable .NET SDK version pinned in `global.json`. From the repository root, run:

```sh
dotnet restore FunctionalCore.slnx
dotnet build FunctionalCore.slnx -c Release --no-restore
dotnet test FunctionalCore.slnx -c Release --no-build --no-restore
```

M0 establishes the build and test infrastructure. The specification records the approved architecture decisions. [Decision register](SPECIFICATION.md#191-approved-owner-decisions)

## Looking up a balance

```csharp
using FunctionalCore;

int[] balances = [12, 0, 4];
Maybe<int> zero = balances.Find(balance => balance == 0);
bool found = zero.TryGetValue(out int amount); // true, amount is 0
Maybe<int> missing = balances.Find(balance => balance < 0); // None
bool absent = default(Maybe<int>).HasNoValue; // true
string display = zero.Match(value => value.ToString(), () => "missing"); // "0"
```

Find stops at the first match. Map and Tap run only on a present value. OrElse invokes its fallback only for None. Some rejects a null payload with ArgumentNullException. Use FromNullableReference or FromNullableValue when null means absence at an input boundary. [M1 public API](docs/public-api.md)

## Independent validation

Use `Results.Combine` for independently checked fields and `TraverseAll` to collect row errors from a finite import. `Traverse` stops on its first failed row. Run the customer and import examples with the following command. [Validation API](docs/public-api.md#m4-independent-validation)

```sh
dotnet run --project examples/FunctionalCore.Examples -c Release
```

## Consumer examples and migration

The standalone workshop examples cover balance lookup, validated customer creation, repair-order authorization and ordered import validation. [Scenario walkthrough and CSharpFunctionalExtensions migration guide](docs/migration.md)
