using System;
using System.Runtime.CompilerServices;

var absent = default(IntOption);
var zero = new IntOption(0);
if (absent is not None || zero is not 0)
    throw new InvalidOperationException("Unexpected case for default or present zero.");

if (ReferenceEquals(zero.Value, zero.Value))
    throw new InvalidOperationException("Expected separate boxes for the two payload reads.");

Console.WriteLine("Default matched None, present zero matched 0, and Value boxed the integer.");

readonly record struct None;

[Union]
readonly struct IntOption
{
    private readonly int? value;

    public IntOption(None none) => value = null;
    public IntOption(int value) => this.value = value;

    public object Value => value is int present ? (object)present : new None();
}
