using System;
using System.Collections;
using System.Collections.Generic;

namespace FunctionalCore.Tests;

// Count actual IEnumerator.Dispose calls, including when MoveNext throws.
internal sealed class TrackedEnumerable<T>(IEnumerable<T> items) : IEnumerable<T>
{
    public int Acquisitions { get; private set; }
    public int Moves { get; private set; }
    public int Disposals { get; private set; }

    public IEnumerator<T> GetEnumerator()
    {
        Acquisitions++;
        return new Enumerator(this, items.GetEnumerator());
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private sealed class Enumerator(TrackedEnumerable<T> owner, IEnumerator<T> inner) : IEnumerator<T>
    {
        public T Current => inner.Current;
        object? IEnumerator.Current => Current;

        public bool MoveNext()
        {
            owner.Moves++;
            return inner.MoveNext();
        }

        public void Dispose()
        {
            owner.Disposals++;
            inner.Dispose();
        }

        public void Reset() => throw new NotSupportedException();
    }
}
