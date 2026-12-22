using System;
using System.Globalization;
using Game.Infrastructure;

namespace Game.App
{
    public readonly struct AtlasEventWindow
    {
        public readonly DateTime StartUtc;
        public readonly DateTime EndUtc;
        public AtlasEventWindow(DateTime startUtc, DateTime endUtc)
        {
            StartUtc = startUtc;
            EndUtc = endUtc;
        }

        public bool Contains(DateTime utc) => StartUtc <= utc && utc < EndUtc;

        public static bool TryRead(IRemoteConfigService config, string prefix, out AtlasEventWindow window)
        {
            const DateTimeStyles utc = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;
            window = default;
            if (!DateTime.TryParse(config?.GetString(prefix + "_start_utc", ""), CultureInfo.InvariantCulture, utc, out var start)
                || !DateTime.TryParse(config?.GetString(prefix + "_end_utc", ""), CultureInfo.InvariantCulture, utc, out var end)
                || end <= start) return false;
            window = new AtlasEventWindow(start, end);
            return true;
        }

        private static readonly TimeZoneInfo Kyiv = FindKyiv();

        private static TimeZoneInfo FindKyiv()
        {
            foreach (var id in new[] { "Europe/Kyiv", "Europe/Kiev", "FLE Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            // Some stripped mobile runtimes ship without a zone database.
            var summer = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1,1,1,3,0,0), 3, 5, DayOfWeek.Sunday);
            var winter = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1,1,1,4,0,0), 10, 5, DayOfWeek.Sunday);
            var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(new DateTime(2000,1,1),
                DateTime.MaxValue.Date, TimeSpan.FromHours(1), summer, winter);
            return TimeZoneInfo.CreateCustomTimeZone("Kyiv", TimeSpan.FromHours(2), "Kyiv", "EET", "EEST", new[] {rule});
        }

        public static AtlasEventWindow WeeklyPortal(DateTime utc)
        {
            // Resolve each Friday independently. A local week can be shorter or longer than 168 hours.
            var local = TimeZoneInfo.ConvertTimeFromUtc(utc, Kyiv);
            var friday = local.Date.AddDays(-((7 + (int)local.DayOfWeek - (int)DayOfWeek.Friday) % 7)).AddHours(18);
            var start = TimeZoneInfo.ConvertTimeToUtc(friday, Kyiv);
            if (utc >= start.AddHours(48))
                start = TimeZoneInfo.ConvertTimeToUtc(friday.AddDays(7), Kyiv);
            return new AtlasEventWindow(start, start.AddHours(48));
        }
    }
}
