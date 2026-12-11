namespace FunctionalCore;

/// <summary>A result payload that carries no information. All instances compare equal.</summary>
public readonly record struct Unit
{
    /// <summary>Gets the conventional unit value.</summary>
    public static Unit Value => default;
}
