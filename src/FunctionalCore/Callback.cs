using System;

namespace FunctionalCore;

internal static class Callback
{
    internal static T RequireOutput<T>(T output) where T : notnull =>
        output ?? throw new InvalidOperationException("A callback returned null.");
}
