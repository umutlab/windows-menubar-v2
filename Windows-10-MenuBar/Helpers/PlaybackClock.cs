using System;

namespace Windows_10_MenuBar.Helpers;

public static class PlaybackClock
{
    // Bazı oynatıcılar LastUpdatedTime'ı hiç doldurmaz (1601 yılı gelir).
    private static readonly TimeSpan MaxReportAge = TimeSpan.FromDays(1);

    /// <summary>SMTC konumu yalnızca ara sıra bildirir; aradaki süreyi ekler.</summary>
    public static TimeSpan Estimate(
        TimeSpan reported, DateTimeOffset reportedAt, bool isPlaying, TimeSpan duration, DateTimeOffset now)
    {
        var position = reported;
        var age = now - reportedAt;
        if (isPlaying && age > TimeSpan.Zero && age < MaxReportAge)
            position += age;

        return duration > TimeSpan.Zero && position > duration ? duration : position;
    }
}
