using JobApplicationManager.Models;
using JobApplicationManager.Services;
using Xunit;

namespace JobApplicationManager.Tests
{
    public class MomentumTests
    {
        // Wed 2026-07-08; its week starts Mon 2026-07-06
        private static readonly DateTime Today = new(2026, 7, 8);

        [Fact]
        public void WeekStart_IsMonday()
        {
            Assert.Equal(new DateTime(2026, 7, 6), Momentum.WeekStart(Today));
            Assert.Equal(new DateTime(2026, 7, 6), Momentum.WeekStart(new DateTime(2026, 7, 6)));   // Monday itself
            Assert.Equal(new DateTime(2026, 6, 29), Momentum.WeekStart(new DateTime(2026, 7, 5))); // Sunday → prior Monday
        }

        [Fact]
        public void ApplicationsThisWeek_CountsOnlyCurrentWeek()
        {
            var dates = new[]
            {
                new DateTime(2026, 7, 6),   // Mon this week
                new DateTime(2026, 7, 8),   // today
                new DateTime(2026, 7, 5),   // Sunday last week
            };
            Assert.Equal(2, Momentum.ApplicationsThisWeek(dates, Today));
        }

        [Fact]
        public void StreakWeeks_CountsConsecutiveWeeks_EmptyCurrentWeekDoesNotBreak()
        {
            // Applications in the two prior weeks, none this week
            var dates = new[] { new DateTime(2026, 6, 30), new DateTime(2026, 6, 24) };
            Assert.Equal(2, Momentum.StreakWeeks(dates, Today));

            // Gap week ends the streak
            var gappy = new[] { new DateTime(2026, 6, 30), new DateTime(2026, 6, 10) };
            Assert.Equal(1, Momentum.StreakWeeks(gappy, Today));

            // This week + last week = 2
            var current = new[] { new DateTime(2026, 7, 7), new DateTime(2026, 6, 30) };
            Assert.Equal(2, Momentum.StreakWeeks(current, Today));

            Assert.Equal(0, Momentum.StreakWeeks(Array.Empty<DateTime>(), Today));
        }

        [Fact]
        public void AchievedMilestones_ProgressWithStatuses()
        {
            Assert.Empty(Momentum.AchievedMilestones(Array.Empty<ApplicationStatus>()));

            var keys = Momentum.AchievedMilestones(new[] { ApplicationStatus.Created })
                .Select(m => m.Key);
            Assert.Equal(new[] { "first_app" }, keys);

            keys = Momentum.AchievedMilestones(new[] { ApplicationStatus.Created, ApplicationStatus.OfferReceived })
                .Select(m => m.Key);
            Assert.Equal(new[] { "first_app", "first_response", "first_interview", "first_offer" }, keys);
        }
    }
}
