# FunctionalCore
A minimalist, dependency-free functional programming library for modern C#, built around Result, Maybe, Unit, strongly typed errors, and composable operations. Design is domain-driven with explicit invariants, immutability, and making invalid states unrepresentable.

## Building and testing

Install the stable .NET SDK version pinned in `global.json`. From the repository root, run:

```sh
dotnet restore FunctionalCore.slnx
dotnet build FunctionalCore.slnx -c Release --no-restore
dotnet test FunctionalCore.slnx -c Release --no-build --no-restore
```

M0 establishes the build and test infrastructure. The five approved architecture decisions are recorded in [SPECIFICATION.md, section 19.1](SPECIFICATION.md#191-approved-owner-decisions--december-10-2026).
