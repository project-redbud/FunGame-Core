namespace FunGame.Core.Library.Common
{
    /// <summary>
    /// 基于 SplitMix64 的确定性伪随机数生成器
    /// <para>继承 <see cref="Random"/> 并重写公开取值成员，使同一 <see cref="int"/> 种子在各运行时产生固定序列；本类不保证线程安全</para>
    /// </summary>
    public sealed class SplitMix64Random : Random
    {
        private const ulong Gamma = 0x9E3779B97F4A7C15UL;
        private const double DoubleUnit = 1.0 / (1UL << 53);
        private const float SingleUnit = 1.0f / (1UL << 24);

        private ulong _state;

        /// <summary>
        /// 使用指定种子创建 SplitMix64 随机数生成器
        /// <para>种子按无符号 32 位映射到 64 位状态，保证同一 int 值与符号位在各平台上得到相同初始状态</para>
        /// </summary>
        /// <param name="seed">随机数种子</param>
        public SplitMix64Random(int seed) : base(seed)
        {
            _state = unchecked((ulong)(uint)seed);
        }

        /// <summary>
        /// 生成下一个 32 位非负随机数，范围为 <c>[0, int.MaxValue)</c>
        /// </summary>
        /// <returns>随机数</returns>
        public override int Next() => (int)(NextUInt64() >> 33);

        /// <summary>
        /// 生成小于指定上限的非负随机数
        /// </summary>
        /// <param name="maxValue">不包含的上限，必须大于或等于 0</param>
        /// <returns>位于 <c>[0, maxValue)</c> 的随机数；<paramref name="maxValue"/> 为 0 时返回 0</returns>
        public override int Next(int maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxValue);
            if (maxValue <= 1) return 0;
            return (int)NextBounded((ulong)(uint)maxValue);
        }

        /// <summary>
        /// 生成指定范围内的随机数
        /// </summary>
        /// <param name="minValue">包含的下限</param>
        /// <param name="maxValue">不包含的上限，必须大于或等于 <paramref name="minValue"/></param>
        /// <returns>位于 <c>[minValue, maxValue)</c> 的随机数；上下限相等或相邻时返回 <paramref name="minValue"/></returns>
        public override int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue) throw new ArgumentOutOfRangeException(nameof(minValue), "minValue 不能大于 maxValue。");
            ulong range = (ulong)((long)maxValue - minValue);
            if (range <= 1) return minValue;
            return (int)((long)minValue + (long)NextBounded(range));
        }

        /// <summary>
        /// 生成位于 <c>[0, 1)</c> 的随机双精度浮点数
        /// </summary>
        /// <returns>随机数</returns>
        public override double NextDouble() => (double)(NextUInt64() >> 11) * DoubleUnit;

        /// <summary>
        /// 生成位于 <c>[0, 1)</c> 的随机单精度浮点数
        /// </summary>
        /// <returns>随机数</returns>
        public override float NextSingle() => (float)(NextUInt64() >> 40) * SingleUnit;

        /// <summary>
        /// 生成下一个 64 位非负随机数，范围为 <c>[0, long.MaxValue)</c>
        /// </summary>
        /// <returns>随机数</returns>
        public override long NextInt64() => (long)(NextUInt64() >> 1);

        /// <summary>
        /// 生成小于指定上限的非负 64 位随机数
        /// </summary>
        /// <param name="maxValue">不包含的上限，必须大于或等于 0</param>
        /// <returns>位于 <c>[0, maxValue)</c> 的随机数；<paramref name="maxValue"/> 为 0 时返回 0</returns>
        public override long NextInt64(long maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxValue);
            if (maxValue <= 1) return 0;
            return (long)NextBounded((ulong)maxValue);
        }

        /// <summary>
        /// 生成指定范围内的 64 位随机数
        /// </summary>
        /// <param name="minValue">包含的下限</param>
        /// <param name="maxValue">不包含的上限，必须大于或等于 <paramref name="minValue"/></param>
        /// <returns>位于 <c>[minValue, maxValue)</c> 的随机数；上下限相等或相邻时返回 <paramref name="minValue"/></returns>
        public override long NextInt64(long minValue, long maxValue)
        {
            if (minValue > maxValue) throw new ArgumentOutOfRangeException(nameof(minValue), "minValue 不能大于 maxValue。");
            ulong range = unchecked((ulong)maxValue - (ulong)minValue);
            if (range <= 1) return minValue;
            return unchecked((long)((ulong)minValue + NextBounded(range)));
        }

        /// <summary>
        /// 用随机字节填充缓冲区
        /// </summary>
        /// <param name="buffer">待填充的缓冲区</param>
        public override void NextBytes(byte[] buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            NextBytes(buffer.AsSpan());
        }

        /// <summary>
        /// 用随机字节填充缓冲区
        /// </summary>
        /// <param name="buffer">待填充的缓冲区</param>
        public override void NextBytes(Span<byte> buffer)
        {
            int index = 0;
            while (buffer.Length - index >= 8)
            {
                ulong value = NextUInt64();
                for (int offset = 0; offset < 8; offset++)
                {
                    buffer[index + offset] = (byte)(value >> (offset * 8));
                }
                index += 8;
            }
            if (index < buffer.Length)
            {
                ulong value = NextUInt64();
                for (int offset = 0; index < buffer.Length; index++, offset++)
                {
                    buffer[index] = (byte)(value >> (offset * 8));
                }
            }
        }

        /// <summary>
        /// 生成位于 <c>[0, 1)</c> 的随机双精度浮点数，与 <see cref="NextDouble"/> 共用同一序列
        /// </summary>
        /// <returns>随机数</returns>
        protected override double Sample() => NextDouble();

        /// <summary>
        /// 推进状态并生成下一个 64 位随机值
        /// </summary>
        /// <returns>64 位随机值</returns>
        private ulong NextUInt64()
        {
            unchecked
            {
                _state += Gamma;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>
        /// 使用拒绝采样把 64 位随机值映射为 <c>[0, bound)</c> 的无偏整数
        /// </summary>
        /// <param name="bound">上界，必须大于 0</param>
        /// <returns>无偏随机数</returns>
        private ulong NextBounded(ulong bound)
        {
            if (bound <= 1) return 0;
            ulong threshold = unchecked(0UL - bound) % bound;
            while (true)
            {
                ulong value = NextUInt64();
                UInt128 product = (UInt128)value * bound;
                if ((ulong)product >= threshold)
                {
                    return (ulong)(product >> 64);
                }
            }
        }
    }
}
