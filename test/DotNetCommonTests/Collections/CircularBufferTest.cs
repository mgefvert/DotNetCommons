using DotNetCommons.Collections;

namespace DotNetCommonTests.Collections;

[TestClass]
public class CircularBufferTest
{
    private static readonly Random Rnd = new();

    [TestMethod]
    public void StressTest1()
    {
        var buffer = new CircularBuffer<int>(4);

        for (int i = 0; i < 1000; i++)
        {
            var n = Rnd.Next(1, 999);
            buffer.Write(n);
            Assert.AreEqual(n, buffer.Read());
        }
    }

    [TestMethod]
    public void StressTest2()
    {
        var buffer = new CircularBuffer<int>(4);

        var source = new List<int>();
        for (int i = 0; i < 999; i++)
            source.Add(Rnd.Next(1, 999));

        var result = new List<int>();

        for (int i = 0; i < 333; i++)
        {
            buffer.Write(source[i * 3]);
            buffer.Write(source[i * 3 + 1]);
            buffer.Write(source[i * 3 + 2]);

            result.Add(buffer.Read());
            result.Add(buffer.Read());
            result.Add(buffer.Read());
        }

        CollectionAssert.AreEqual(source, result);
    }

    [TestMethod]
    public void TestContains()
    {
        var buffer = new CircularBuffer<int>(4);
        Assert.IsFalse(buffer.Contains(10));

        buffer = new CircularBuffer<int>(4);
        buffer.Write(10);
        buffer.Write(20);

        Assert.IsTrue(buffer.Contains(10));
        Assert.IsTrue(buffer.Contains(20));
        Assert.IsFalse(buffer.Contains(30));

        buffer = new CircularBuffer<int>(4);
        buffer.Write(10);
        buffer.Write(20);
        buffer.Write(30);
        buffer.Write(40);

        Assert.IsTrue(buffer.Contains(30));
        Assert.IsTrue(buffer.Contains(40));
        Assert.IsFalse(buffer.Contains(50));
    }

    [TestMethod]
    public void TestOverflow()
    {
        var buffer = new CircularBuffer<int>(4);
        Assert.AreEqual(OverflowPolicy.Throw, buffer.OverflowPolicy);
        buffer.Write(10);
        buffer.Write(20);
        buffer.Write(30);
        buffer.Write(40);

        using var values = buffer.Values().GetEnumerator();
        Assert.IsTrue(values.MoveNext());
        Assert.ThrowsExactly<CircularBufferFullException>(() => buffer.Write(50));
        Assert.IsTrue(values.MoveNext());
        Assert.AreEqual(20, values.Current);
        Assert.IsTrue(buffer.Full);
        CollectionAssert.AreEqual(new[] { 10, 20, 30, 40 }, buffer.Values().ToArray());
    }

    [TestMethod]
    public void OverwriteOldestKeepsMostRecentValuesInFifoOrder()
    {
        var buffer = new CircularBuffer<int>(3, OverflowPolicy.OverwriteOldest);
        Assert.AreEqual(OverflowPolicy.OverwriteOldest, buffer.OverflowPolicy);

        for (var value = 1; value <= 8; value++)
            buffer.Write(value);

        Assert.IsTrue(buffer.Full);
        Assert.AreEqual(3, buffer.Count);
        Assert.AreEqual(6, buffer.First);
        Assert.AreEqual(8, buffer.Last);
        CollectionAssert.AreEqual(new[] { 6, 7, 8 }, buffer.Values().ToArray());

        Assert.AreEqual(6, buffer.Read());
        buffer.Write(9);
        CollectionAssert.AreEqual(new[] { 7, 8, 9 }, buffer.Values().ToArray());
        Assert.AreEqual(7, buffer.Read());
        Assert.AreEqual(8, buffer.Read());
        Assert.AreEqual(9, buffer.Read());
        Assert.IsTrue(buffer.Empty);
    }

    [TestMethod]
    public void OverwriteOldestWorksAtCapacityOne()
    {
        var buffer = new CircularBuffer<string>(1, OverflowPolicy.OverwriteOldest);
        buffer.Write("old");
        buffer.Write("new");

        Assert.IsTrue(buffer.Full);
        Assert.AreEqual(1, buffer.Count);
        Assert.AreEqual("new", buffer.First);
        Assert.AreEqual("new", buffer.Last);
        CollectionAssert.AreEqual(new[] { "new" }, buffer.Values().ToArray());
        Assert.AreEqual("new", buffer.Read());
        Assert.IsTrue(buffer.Empty);
    }

    [TestMethod]
    public void ConstructorRejectsUndefinedOverflowPolicy()
    {
        var exception = Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new CircularBuffer<int>(1, (OverflowPolicy)99));
        Assert.AreEqual("overflowPolicy", exception.ParamName);
    }

    [TestMethod]
    public void ContainsFindsStoredNull()
    {
        var buffer = new CircularBuffer<string?>(2);
        buffer.Write("value");
        Assert.IsFalse(buffer.Contains(null));

        buffer.Write(null);
        Assert.IsTrue(buffer.Contains(null));

        buffer.Read();
        Assert.IsNull(buffer.Read());
        buffer.Write("next");
        Assert.IsFalse(buffer.Contains(null));
    }

    [TestMethod]
    public void ClearEmptiesWrappedBufferAndAllowsReuse()
    {
        var buffer = new CircularBuffer<string>(2, OverflowPolicy.OverwriteOldest);
        buffer.Write("first");
        buffer.Write("second");
        buffer.Write("third");
        buffer.Clear();

        Assert.IsTrue(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual(0, buffer.Count);
        Assert.IsFalse(buffer.Values().Any());
        buffer.Write("next");
        Assert.AreEqual("next", buffer.Read());
    }

    [TestMethod]
    public void ReadInvalidatesActiveEnumerationAfterLastValue()
    {
        var buffer = new CircularBuffer<int>(2);
        buffer.Write(1);

        using var values = buffer.Values().GetEnumerator();
        Assert.IsTrue(values.MoveNext());

        buffer.Read();
        Assert.ThrowsExactly<InvalidOperationException>(() => values.MoveNext());
    }

    [TestMethod]
    public void OverwriteInvalidatesActiveEnumeration()
    {
        var buffer = new CircularBuffer<int>(2, OverflowPolicy.OverwriteOldest);
        buffer.Write(1);
        buffer.Write(2);

        using var values = buffer.Values().GetEnumerator();
        Assert.IsTrue(values.MoveNext());

        buffer.Write(3);
        Assert.ThrowsExactly<InvalidOperationException>(() => values.MoveNext());
    }

    [TestMethod]
    public void ClearInvalidatesActiveEnumeration()
    {
        var buffer = new CircularBuffer<int>(3);
        buffer.Write(1);
        buffer.Write(2);

        using var values = buffer.Values().GetEnumerator();
        Assert.IsTrue(values.MoveNext());

        buffer.Clear();
        Assert.ThrowsExactly<InvalidOperationException>(() => values.MoveNext());
    }

    [TestMethod]
    public void TestReadAndWrite()
    {
        var buffer = new CircularBuffer<int>(4);
        Assert.IsTrue(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual(0, buffer.Count);
        Assert.AreEqual(4, buffer.Size);
        Assert.AreEqual("", string.Join(",", buffer.Values()));

        buffer.Write(10);
        Assert.AreEqual(1, buffer.Count);
        Assert.AreEqual(10, buffer.First);
        Assert.AreEqual(10, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("10", string.Join(",", buffer.Values()));

        buffer.Write(20);
        Assert.AreEqual(2, buffer.Count);
        Assert.AreEqual(10, buffer.First);
        Assert.AreEqual(20, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("10,20", string.Join(",", buffer.Values()));

        buffer.Write(30);
        Assert.AreEqual(3, buffer.Count);
        Assert.AreEqual(10, buffer.First);
        Assert.AreEqual(30, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("10,20,30", string.Join(",", buffer.Values()));

        buffer.Write(40);
        Assert.AreEqual(4, buffer.Count);
        Assert.AreEqual(10, buffer.First);
        Assert.AreEqual(40, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsTrue(buffer.Full);
        Assert.AreEqual("10,20,30,40", string.Join(",", buffer.Values()));

        var n = buffer.Read();
        Assert.AreEqual(10, n);
        Assert.AreEqual(3, buffer.Count);
        Assert.AreEqual(20, buffer.First);
        Assert.AreEqual(40, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("20,30,40", string.Join(",", buffer.Values()));

        buffer.Write(50);
        Assert.AreEqual(4, buffer.Count);
        Assert.AreEqual(20, buffer.First);
        Assert.AreEqual(50, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsTrue(buffer.Full);
        Assert.AreEqual("20,30,40,50", string.Join(",", buffer.Values()));

        n = buffer.Read();
        Assert.AreEqual(20, n);
        Assert.AreEqual(3, buffer.Count);
        Assert.AreEqual(30, buffer.First);
        Assert.AreEqual(50, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("30,40,50", string.Join(",", buffer.Values()));

        buffer.Write(60);
        Assert.AreEqual(4, buffer.Count);
        Assert.AreEqual(30, buffer.First);
        Assert.AreEqual(60, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsTrue(buffer.Full);
        Assert.AreEqual("30,40,50,60", string.Join(",", buffer.Values()));

        n = buffer.Read();
        Assert.AreEqual(30, n);
        Assert.AreEqual(3, buffer.Count);
        Assert.AreEqual(40, buffer.First);
        Assert.AreEqual(60, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("40,50,60", string.Join(",", buffer.Values()));

        n = buffer.Read();
        Assert.AreEqual(40, n);
        Assert.AreEqual(2, buffer.Count);
        Assert.AreEqual(50, buffer.First);
        Assert.AreEqual(60, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("50,60", string.Join(",", buffer.Values()));

        n = buffer.Read();
        Assert.AreEqual(50, n);
        Assert.AreEqual(1, buffer.Count);
        Assert.AreEqual(60, buffer.First);
        Assert.AreEqual(60, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("60", string.Join(",", buffer.Values()));

        n = buffer.Read();
        Assert.AreEqual(60, n);
        Assert.AreEqual(0, buffer.Count);
        Assert.IsTrue(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("", string.Join(",", buffer.Values()));
    }

    [TestMethod]
    public void TestSingle()
    {
        var buffer = new CircularBuffer<int>(1);
        Assert.AreEqual(0, buffer.Count);
        Assert.IsTrue(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("", string.Join(",", buffer.Values()));

        buffer.Write(10);
        Assert.AreEqual(1, buffer.Count);
        Assert.AreEqual(10, buffer.First);
        Assert.AreEqual(10, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsTrue(buffer.Full);
        Assert.AreEqual("10", string.Join(",", buffer.Values()));

        var n = buffer.Read();
        Assert.AreEqual(10, n);
        Assert.AreEqual(0, buffer.Count);
        Assert.IsTrue(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("", string.Join(",", buffer.Values()));

        buffer.Write(20);
        Assert.AreEqual(1, buffer.Count);
        Assert.AreEqual(20, buffer.First);
        Assert.AreEqual(20, buffer.Last);
        Assert.IsFalse(buffer.Empty);
        Assert.IsTrue(buffer.Full);
        Assert.AreEqual("20", string.Join(",", buffer.Values()));

        n = buffer.Read();
        Assert.AreEqual(20, n);
        Assert.AreEqual(0, buffer.Count);
        Assert.IsTrue(buffer.Empty);
        Assert.IsFalse(buffer.Full);
        Assert.AreEqual("", string.Join(",", buffer.Values()));
    }

    [TestMethod]
    public void TestUnderflow_Empty()
    {
        var buffer = new CircularBuffer<int>(4);
        Assert.ThrowsExactly<CircularBufferEmptyException>(() => buffer.Read());
    }

    [TestMethod]
    public void TestUnderflow_NotEmpty()
    {
        var buffer = new CircularBuffer<int>(4);
        buffer.Write(10);
        buffer.Read();
        Assert.ThrowsExactly<CircularBufferEmptyException>(() => buffer.Read());
    }
}
