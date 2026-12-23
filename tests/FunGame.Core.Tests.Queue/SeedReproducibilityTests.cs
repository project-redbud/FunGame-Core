using FunGame.Core.Library.Common;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Queue;

public class SeedReproducibilityTests
{
    [Fact]
    public void QueueConstructors_UseSplitMix64RandomAndRepeatForSameSeed()
    {
        GamingQueue first = new(_ => { }, seed: 7);
        GamingQueue second = new(QueueTestHelper.NewCharacters("A", "B"), _ => { }, seed: 7);
        MixGamingQueue mix = new(_ => { }, seed: 7);
        TeamGamingQueue team = new(_ => { }, seed: 7);
        Assert.IsType<SplitMix64Random>(first.Random);
        Assert.IsType<SplitMix64Random>(second.Random);
        Assert.IsType<SplitMix64Random>(mix.Random);
        Assert.IsType<SplitMix64Random>(team.Random);
        Assert.Equal(Draw(first.Random), Draw(second.Random));
        Assert.Equal(Draw(new MixGamingQueue(_ => { }, seed: 7).Random), Draw(new TeamGamingQueue(_ => { }, seed: 7).Random));
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(19)]
    [InlineData(20261224)]
    [InlineData(int.MaxValue)]
    public void QueueRandom_DifferentSeedsProduceDistinctStreams(int seed)
    {
        List<string> current = Draw(new MixGamingQueue(_ => { }, seed: seed).Random);
        List<string> baseline = Draw(new MixGamingQueue(_ => { }, seed: 19).Random);
        if (seed == 19) Assert.Equal(baseline, current);
        else Assert.NotEqual(baseline, current);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(19, true)]
    [InlineData(42, true)]
    [InlineData(-1, true)]
    [InlineData(19, false)]
    public void BossBattle_SameInputAndSeed_Repeats(int seed, bool usePolicy)
    {
        BossBattleFixture first = new(seed, mapMode: true, usePolicy: usePolicy);
        BossBattleFixture second = new(seed, mapMode: true, usePolicy: usePolicy);
        List<string> trace = first.Run();
        Assert.NotEmpty(trace);
        Assert.Equal(trace, second.Run());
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
