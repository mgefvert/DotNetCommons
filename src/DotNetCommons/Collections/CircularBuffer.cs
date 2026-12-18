// ReSharper disable UnusedMember.Global

using System.Runtime.CompilerServices;

namespace DotNetCommons.Collections;

/// <summary>
/// Specifies how a circular buffer handles a write at capacity.
/// </summary>
public enum OverflowPolicy
{
    /// <summary>
    /// Reject the write with a <see cref="CircularBufferFullException"/>.
    /// </summary>
    Throw,

    /// <summary>
    /// Replace the oldest item with the new item.
    /// </summary>
    OverwriteOldest
}

public class CircularBufferFullException : Exception
{
    public CircularBufferFullException() : base("Circular buffer is full")
    {
    }
}

public class CircularBufferEmptyException : Exception
{
    public CircularBufferEmptyException() : base("Circular buffer is empty")
    {
    }
}

/// <summary>
/// A fixed-size FIFO buffer.
/// </summary>
/// <remarks>Concurrent access requires external synchronization.</remarks>
public class CircularBuffer<T>
{
    private readonly T[] _items;
    private int _readPosition;
    private int _writePosition;
    private int _version;

    /// <summary>
    /// Any items available in the buffer?
    /// </summary>
    public bool Empty => !Full && _readPosition == _writePosition;

    /// <summary>
    /// Is the buffer full?
    /// </summary>
    public bool Full { get; private set; }

    /// <summary>
    /// Current size of the circular buffer (the total number of elements that can be stored in it).
    /// </summary>
    public int Size => _items.Length;

    /// <summary>
    /// The behavior when writing to a full buffer.
    /// </summary>
    public OverflowPolicy OverflowPolicy { get; }

    public CircularBuffer(int size, OverflowPolicy overflowPolicy = OverflowPolicy.Throw)
    {
        if (size < 1)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (overflowPolicy is not (OverflowPolicy.Throw or OverflowPolicy.OverwriteOldest))
            throw new ArgumentOutOfRangeException(nameof(overflowPolicy));

        _items = new T[size];
        OverflowPolicy = overflowPolicy;
    }

    private void Advance(ref int position)
    {
        position++;
        if (position >= Size)
            position = 0;
    }

    private void AssertNotEmpty()
    {
        if (Empty)
            throw new CircularBufferEmptyException();
    }

    /// <summary>
    /// Clear the buffer.
    /// </summary>
    public void Clear()
    {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
        {
            var count = Count;
            var firstSegmentLength = Math.Min(count, Size - _readPosition);
            Array.Clear(_items, _readPosition, firstSegmentLength);
            Array.Clear(_items, 0, count - firstSegmentLength);
        }

        _writePosition = 0;
        _readPosition = 0;
        Full = false;
        _version++;
    }

    /// <summary>
    /// Check to see whether the buffer contains an item.
    /// </summary>
    public bool Contains(T result)
    {
        return Values().Contains(result, EqualityComparer<T>.Default);
    }

    /// <summary>
    /// The total number of items currently in the buffer.
    /// </summary>
    public int Count
    {
        get
        {
            if (Full)
                return Size;

            var result = _writePosition - _readPosition;
            if (result < 0)
                result += Size;

            return result;
        }
    }

    /// <summary>
    /// First item read non-destructively.
    /// </summary>
    public T First
    {
        get
        {
            AssertNotEmpty();
            return _items[_readPosition];
        }
    }

    /// <summary>
    /// Last item read non-destructively.
    /// </summary>
    public T Last
    {
        get
        {
            AssertNotEmpty();
            return _items[Prev(_writePosition)];
        }
    }

    private int Prev(int position)
    {
        return position > 0 ? position - 1 : Size - 1;
    }

    /// <summary>
    /// Read a single item from the buffer, or throw a <see cref="CircularBufferEmptyException"/> if
    /// the buffer is empty.
    /// </summary>
    public T Read()
    {
        AssertNotEmpty();

        var result = _items[_readPosition];
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            _items[_readPosition] = default!;

        Advance(ref _readPosition);
        Full = false;
        _version++;

        return result;
    }

    /// <summary>
    /// Enumerate the values in the buffer from oldest to newest.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The buffer changed after enumeration began.
    /// </exception>
    public IEnumerable<T> Values()
    {
        if (Empty)
            yield break;

        var version = _version;
        var current = _readPosition;
        do
        {
            yield return _items[current];
            if (version != _version)
                throw new InvalidOperationException("The circular buffer changed during enumeration.");

            Advance(ref current);
        } while (current != _writePosition);
    }

    /// <summary>
    /// Write an item to the buffer using the configured overflow policy.
    /// </summary>
    /// <exception cref="CircularBufferFullException">
    /// The buffer is full and the policy is <see cref="OverflowPolicy.Throw"/>.
    /// </exception>
    public void Write(T value)
    {
        if (Full)
        {
            if (OverflowPolicy == OverflowPolicy.Throw)
                throw new CircularBufferFullException();

            Advance(ref _readPosition);
        }

        _items[_writePosition] = value;

        Advance(ref _writePosition);
        Full = _writePosition == _readPosition;
        _version++;
    }
}
