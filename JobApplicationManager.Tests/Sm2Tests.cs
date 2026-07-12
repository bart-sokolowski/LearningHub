using JobApplicationManager.Services;
using Xunit;

public class Sm2Tests
{
    [Fact]
    public void First_successful_review_gives_one_day()
    {
        var r = Sm2.Next(quality: 4, repetitions: 0, easeFactor: 2.5, intervalDays: 0);
        Assert.Equal(1, r.IntervalDays);
        Assert.Equal(1, r.Repetitions);
    }

    [Fact]
    public void Second_successful_review_gives_six_days()
    {
        var r = Sm2.Next(4, 1, 2.5, 1);
        Assert.Equal(6, r.IntervalDays);
        Assert.Equal(2, r.Repetitions);
    }

    [Fact]
    public void Third_review_multiplies_interval_by_ease()
    {
        var r = Sm2.Next(5, 2, 2.5, 6);
        Assert.True(r.IntervalDays >= 15); // ~6 * 2.5+
        Assert.Equal(3, r.Repetitions);
    }

    [Fact]
    public void Failed_recall_resets_to_one_day_and_zero_reps()
    {
        var r = Sm2.Next(quality: 1, repetitions: 5, easeFactor: 2.5, intervalDays: 30);
        Assert.Equal(1, r.IntervalDays);
        Assert.Equal(0, r.Repetitions);
        Assert.True(r.EaseFactor < 2.5);
    }

    [Fact]
    public void Ease_factor_never_drops_below_1_3()
    {
        var ef = 1.3;
        for (var i = 0; i < 10; i++)
            ef = Sm2.Next(1, 0, ef, 1).EaseFactor;
        Assert.True(ef >= 1.3);
    }

    [Fact]
    public void Low_pass_quality_reduces_ease_high_raises_it()
    {
        Assert.True(Sm2.Next(3, 2, 2.5, 6).EaseFactor < 2.5);
        Assert.True(Sm2.Next(5, 2, 2.5, 6).EaseFactor > 2.5);
    }
}
