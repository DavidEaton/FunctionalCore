using System;

namespace Candidates.Native;

public sealed record Success<T>(T Input) where T : notnull
{
    public T Input { get; } = Input ?? throw new ArgumentNullException(nameof(Input));
}

public sealed record Failure<E>(E Input) where E : notnull
{
    public E Input { get; } = Input ?? throw new ArgumentNullException(nameof(Input));
}

public union Outcome<T, E>(Success<T>, Failure<E>) where T : notnull where E : notnull;
