using FunGame.Core.Library.Common;

namespace FunGame.Core.Tests.Infrastructure;

public class SplitMix64RandomTests
{
    [Fact]
    public void Next_MatchesReferenceVectorAndMapsSignedSeedCanonically()
    {
        SplitMix64Random zero = new(0);
        Assert.Equal([1896895516, 926699317, 56766092], [zero.Next(), zero.Next(), zero.Next()]);

        SplitMix64Random one = new(1);
        Assert.Equal(1216681718, one.Next());
        Assert.Equal(1601554128, one.Next());

        SplitMix64Random negative = new(-1);
        Assert.Equal(970497489, negative.Next());
    }

    [Fact]
    public void FloatingPointMethods_MatchReferenceVectorsWithinUnitInterval()
    {
        SplitMix64Random doubles = new(0);
        Assert.Equal(0.8833108082136426, doubles.NextDouble(), 15);
        Assert.Equal(0.43152799704850997, doubles.NextDouble(), 15);
        Assert.Equal(0.026433771592597743, doubles.NextDouble(), 15);

        SplitMix64Random single = new(0);
        Assert.Equal(0x3F6220A8, BitConverter.SingleToInt32Bits(single.NextSingle()));
    }

    [Fact]
    public void NextInt64_MatchesReferenceVector()
    {
        SplitMix64Random random = new(0);
        Assert.Equal([8147104208329303767L, 3980143261097177850L, 243808509735772839L], [random.NextInt64(), random.NextInt64(), random.NextInt64()]);
    }

    [Fact]
    public void NextBytes_MatchesReferenceVectorForArrayAndSpan()
    {
        SplitMix64Random full = new(0);
        byte[] buffer = new byte[16];
        full.NextBytes(buffer);
        Assert.Equal([175, 205, 29, 123, 57, 168, 32, 226, 244, 101, 185, 161, 106, 158, 120, 110], buffer);

        byte[] partial = new byte[10];
        new SplitMix64Random(0).NextBytes(partial);
        Assert.Equal([175, 205, 29, 123, 57, 168, 32, 226, 244, 101], partial);

        byte[] span = new byte[10];
        new SplitMix64Random(0).NextBytes(span.AsSpan());
        Assert.Equal(partial, span);
        byte[] empty = [];
        new SplitMix64Random(0).NextBytes(empty.AsSpan());
        Assert.Empty(empty);
        Assert.Throws<ArgumentNullException>(() => new SplitMix64Random(0).NextBytes((byte[])null!));
    }

    [Fact]
    public void BoundedMethods_RespectRangesEdgesAndRejectInvalidArguments()
    {
        SplitMix64Random random = new(20261224);
        Assert.Equal(0, random.Next(0));
        Assert.Equal(0, random.Next(1));
        Assert.Equal(5, random.Next(5, 5));
        Assert.Equal(5, random.Next(5, 6));
        Assert.Equal(0L, random.NextInt64(0));
        Assert.Equal(-7L, random.NextInt64(-7, -7));
        Assert.Equal(-7L, random.NextInt64(-7, -6));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.Next(5, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt64(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt64(5, 4));

        for (int i = 0; i < 1000; i++)
        {
            int unbounded = random.Next();
            Assert.InRange(unbounded, 0, int.MaxValue - 1);
            Assert.InRange(random.Next(97), 0, 96);
            Assert.InRange(random.Next(int.MinValue, int.MaxValue), int.MinValue, int.MaxValue - 1);
            Assert.InRange(random.Next(-50, 50), -50, 49);
            double unit = random.NextDouble();
            Assert.InRange(unit, 0d, Math.BitDecrement(1d));
            float single = random.NextSingle();
            Assert.InRange(single, 0f, MathF.BitDecrement(1f));
            Assert.InRange(random.NextInt64(), 0L, long.MaxValue - 1);
            Assert.InRange(random.NextInt64(97), 0L, 96L);
            Assert.InRange(random.NextInt64(long.MinValue, long.MaxValue), long.MinValue, long.MaxValue - 1);
            Assert.InRange(random.NextInt64(-50, 50), -50L, 49L);
        }
    }

    [Fact]
    public void SameSeed_RepeatsAllDrawsAndDifferentSeedsDiverge()
    {
        SplitMix64Random first = new(12345);
        SplitMix64Random second = new(12345);
        Assert.Equal(Draw(first), Draw(second));
        Assert.NotEqual(Draw(new SplitMix64Random(12345)), Draw(new SplitMix64Random(54321)));
    }

    private static List<string> Draw(Random random)
    {
        List<string> values = [];
        for (int i = 0; i < 8; i++)
        {
            byte[] bytes = new byte[9];
            random.NextBytes(bytes);
            values.Add($"{random.Next()}|{random.Next(100)}|{random.Next(-50, 50)}|{random.NextDouble():R}|{random.NextSingle():R}|{random.NextInt64()}|{random.NextInt64(100)}|{random.NextInt64(-50, 50)}|{Convert.ToHexString(bytes)}");
        }
        return values;
    }
}
