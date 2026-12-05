using System;

namespace Homebound.Core
{
    /// <summary>
    /// 可重現的亂數（SplitMix64）：同樣的種子一定產生同樣的序列。
    /// 用 <see cref="For"/> 依「存檔種子＋第幾天＋用途」各開一條序列，
    /// 所以存檔只要記住種子，不用記亂數的中間狀態，重玩同一天結果也相同（方便除錯）。
    /// </summary>
    public sealed class DeterministicRandom
    {
        ulong _state;

        public DeterministicRandom(ulong seed)
        {
            _state = seed;
        }

        /// <summary>依「存檔種子＋第幾天＋用途」開一條固定的亂數序列。</summary>
        public static DeterministicRandom For(int seed, int day, string purpose)
        {
            ulong h = Mix(unchecked((ulong)(uint)seed));
            h = Mix(h ^ unchecked((ulong)(uint)day));
            h = Mix(h ^ StableHash(purpose));
            return new DeterministicRandom(h);
        }

        public ulong NextUInt64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
            }
            return Mix(_state);
        }

        /// <summary>[0, 1) 之間的小數。</summary>
        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>[minInclusive, maxExclusive) 之間的整數。</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "上限必須大於下限");
            ulong range = (ulong)((long)maxExclusive - minInclusive);
            return (int)(minInclusive + (long)(NextUInt64() % range));
        }

        /// <summary>機率 p（0–1）成立時回傳 true。p ≥ 1 一定成立，p ≤ 0 一定不成立。</summary>
        public bool Chance(double p)
        {
            if (p >= 1.0) return true;
            if (p <= 0.0) return false;
            return NextDouble() < p;
        }

        static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>
        /// 跨平台、每次執行都固定的字串雜湊（FNV-1a 64 位元）。
        /// string.GetHashCode 每次執行可能不同，不能拿來產生可重現的亂數。
        /// </summary>
        static ulong StableHash(string s)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                if (s != null)
                {
                    foreach (char c in s)
                    {
                        h ^= c;
                        h *= 1099511628211UL;
                    }
                }
                return h;
            }
        }
    }
}
