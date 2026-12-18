using DotNetCommons.Numerics;
using FluentAssertions;

namespace DotNetCommonTests.Numerics;

[TestClass]
public class Pcg32RandomizerTest
{
    [TestMethod]
    public void Reference_Works()
    {
        var rng = new Pcg32Randomizer(42, 54);

        Assert.AreEqual(0xa15c02b7U, rng.NextUInt32());
        Assert.AreEqual(0x7b47f409U, rng.NextUInt32());
        Assert.AreEqual(0xba1d3330U, rng.NextUInt32());
        Assert.AreEqual(0x83d2f293U, rng.NextUInt32());
        Assert.AreEqual(0xbfa4784bU, rng.NextUInt32());
        Assert.AreEqual(0xcbed606eU, rng.NextUInt32());
    }
    
    [TestMethod]
    public void Next_Works()
    {
        var lcg = new Pcg32Randomizer(4711);
        var series = Enumerable.Range(1, 20).Select(_ => lcg.Next(0, 1000)).ToArray();
        series.Should().BeEquivalentTo(
            [918, 889, 734, 513, 313, 91, 410, 305, 837, 761, 746, 535, 279, 893, 605, 877, 312, 714, 248, 477]
        );
    }

    [TestMethod]
    public void Doesnt_Make_Stripes()
    {
        var lcg = new Pcg32Randomizer(4711);
        var series = Enumerable.Range(1, 20).Select(_ => lcg.Next(2)).ToArray();
        series.Should().NotBeEquivalentTo(
            [0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1]
        );
    }
}