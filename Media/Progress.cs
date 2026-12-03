using System;

namespace io.github.toyota32k.BooLib.Media;


public class Progress {
    public enum Id {
        NONE,
        ANALYZING,
        TRIMMING,
        SPLITTING,
        EXTRACTING,
        COMBINING,
        COMPRESSING,
        OPTIMIZING,
        DISPOSING,
    }

    public Id ProcessId { get; private set; } = Id.NONE; // 現在の処理内容
    public double PercentOfTime => TotalDuration > TimeSpan.Zero ? Math.Clamp( (double)CurrentDuration.Ticks * 100.0 / (double)TotalDuration.Ticks, 0, 100) : 0;
    public double PercentOfCount => TotalCount > 0 ? Math.Clamp((double)CurrentCount * 100.0 / (double)TotalCount, 0, 100) : 0;

    public int TotalCount { get; private set; } = 1;    // 総処理数
    public int CurrentCount { get; private set; } = 0;

    private static TimeSpan empty = TimeSpan.Zero;  
    public TimeSpan TotalDuration { get; private set; } = empty;
    public TimeSpan CurrentDuration { get; private set; } = empty;

    public event Action<Progress>? OnProgressChanged;

    public void Reset() {
        ProcessId = Id.NONE;
        TotalDuration = empty;
        CurrentDuration = empty;
        TotalCount = 1;
        CurrentCount = 0;
    }

    public void Reset(Id processId, TimeSpan totalDuration, int totalCount = 1) {
        ProcessId = processId;
        TotalDuration = totalDuration;
        CurrentDuration = empty;
        TotalCount = Math.Max(1,totalCount);
        CurrentCount = 0;
    }

    public void UpdateProcess(Id processId, TimeSpan? totalDuration) {
        ProcessId = processId;
        TotalDuration = totalDuration ?? empty;
        CurrentDuration = empty;
        Notify();
    }

    public void UpdateCount(int count) {
        CurrentCount = Math.Min(TotalCount, count);
        Notify();
    }
    public void IncrementCount() {
        UpdateCount(CurrentCount + 1);
    }

    public void UpdateDuration(TimeSpan duration) {
        CurrentDuration = duration;
        Notify();
    }

    public string ComposeDurationMessage() {
        return TimeSpanProgress(CurrentDuration, TotalDuration, PercentOfTime);
    }
    public string ComposeCountProgress() {
        return CountProgress(CurrentCount, TotalCount);
    }

    private void Notify() {
        OnProgressChanged?.Invoke(this);
    }

    private static string TimeSpanProgress(TimeSpan current, TimeSpan total, double percent) {
        string currentText, totalText;
        if (total.TotalMinutes > 60) {
            currentText = current.ToString(@"hh\:mm\:ss");
            totalText = total.ToString(@"hh\:mm\:ss");
        }
        else {
            currentText = current.ToString(@"mm\:ss");
            totalText = total.ToString(@"mm\:ss");
        }
        var percentText = percent.ToString("F1");
        var composed = $"{currentText}/{totalText} ({percentText}%)";

        //var percent2 = current.Ticks * 100.0 / total.Ticks;
        //Logger.Debug(composed + $"  ({current}/{total}/{percent}/{percent2})");


        return composed;
    }

    private static string CountProgress(int current, int total) {
        var percent = (double)current * 100 / (double)total;
        return $"{current}/{total} ({Math.Round(percent)}%)";
    }

}
