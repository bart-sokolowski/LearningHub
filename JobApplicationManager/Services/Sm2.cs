namespace JobApplicationManager.Services
{
    // SM-2 spaced repetition (SuperMemo). Pure & static, same style as Momentum.cs.
    // quality: 1-5 from the UI; <3 counts as a lapse.
    public static class Sm2
    {
        public record Result(int IntervalDays, double EaseFactor, int Repetitions);

        public static Result Next(int quality, int repetitions, double easeFactor, int intervalDays)
        {
            quality = Math.Clamp(quality, 1, 5);
            if (quality < 3)
                return new Result(1, Math.Max(1.3, easeFactor - 0.2), 0);

            var ef = Math.Max(1.3, easeFactor + (0.1 - (5 - quality) * (0.08 + (5 - quality) * 0.02)));
            var interval = repetitions switch
            {
                0 => 1,
                1 => 6,
                _ => Math.Max(1, (int)Math.Round(intervalDays * ef)),
            };
            return new Result(interval, ef, repetitions + 1);
        }
    }
}
