using JobApplicationManager.Models;

namespace JobApplicationManager.Services
{
    /// <summary>Pure date/status math for the dashboard momentum card. Static so it's
    /// trivially testable — no DB, no clock injection, callers pass "today".</summary>
    public static class Momentum
    {
        /// <summary>Monday 00:00 of the week containing <paramref name="today"/>.</summary>
        public static DateTime WeekStart(DateTime today)
        {
            var diff = ((int)today.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
            return today.Date.AddDays(-diff);
        }

        public static int ApplicationsThisWeek(IEnumerable<DateTime> appliedDates, DateTime today)
        {
            var start = WeekStart(today);
            return appliedDates.Count(d => d.Date >= start);
        }

        /// <summary>Consecutive weeks with ≥1 application, counting back from this week.
        /// The current week may still be empty without breaking the streak.</summary>
        public static int StreakWeeks(IEnumerable<DateTime> appliedDates, DateTime today)
        {
            var weeks = appliedDates.Select(d => WeekStart(d)).ToHashSet();
            var cursor = WeekStart(today);

            var streak = 0;
            if (weeks.Contains(cursor)) streak++;
            // An empty current week doesn't break the run — you still have the week.
            cursor = cursor.AddDays(-7);
            while (weeks.Contains(cursor))
            {
                streak++;
                cursor = cursor.AddDays(-7);
            }
            return streak;
        }

        /// <summary>Milestone keys achieved given the current set of application statuses.</summary>
        public static IReadOnlyList<(string Key, string Message)> AchievedMilestones(
            IReadOnlyCollection<ApplicationStatus> statuses)
        {
            var achieved = new List<(string, string)>();
            if (statuses.Count > 0)
                achieved.Add(("first_app", "🚀 First application sent — the hunt is on!"));
            if (statuses.Any(s => s is ApplicationStatus.ResponseReceived or ApplicationStatus.InterviewScheduled
                    or ApplicationStatus.OfferReceived or ApplicationStatus.Accepted))
                achieved.Add(("first_response", "📬 First response received — they noticed you!"));
            if (statuses.Any(s => s is ApplicationStatus.InterviewScheduled
                    or ApplicationStatus.OfferReceived or ApplicationStatus.Accepted))
                achieved.Add(("first_interview", "🎤 First interview scheduled — go get 'em!"));
            if (statuses.Any(s => s is ApplicationStatus.OfferReceived or ApplicationStatus.Accepted))
                achieved.Add(("first_offer", "🏆 First offer received — huge milestone!"));
            return achieved;
        }
    }
}
