namespace Homebound.Core
{
    /// <summary>
    /// 她每天的心情（DESIGN.md §2.5：每天重新決定）。由存檔種子和日期決定，同一份存檔、同一天結果相同。
    /// 權重：普通 4、開心 2、累 3、壓力大 2（STATUS.md §9 的 7b，可以改）。
    /// </summary>
    public static class DailyMood
    {
        public const int NeutralWeight = 4;
        public const int HappyWeight = 2;
        public const int TiredWeight = 3;
        public const int StressedWeight = 2;

        public static Mood Roll(int seed, int day, string characterId)
        {
            var rng = DeterministicRandom.For(seed, day, "mood:" + characterId);
            int roll = rng.NextInt(0, NeutralWeight + HappyWeight + TiredWeight + StressedWeight);
            if (roll < NeutralWeight) return Mood.Neutral;
            roll -= NeutralWeight;
            if (roll < HappyWeight) return Mood.Happy;
            roll -= HappyWeight;
            return roll < TiredWeight ? Mood.Tired : Mood.Stressed;
        }
    }
}
