using FFMpegCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace io.github.toyota32k.BooLib.Media;
public static class GGAnalyzer {
    /// <summary>
    /// 日時タグの優先順位（iPhone の creationdate はタイムゾーン付きで最も正確）
    /// </summary>
    private static readonly string[] CreationDateTagKeys = [
        "com.apple.quicktime.creationdate",
        "creation_time",
        "date",
    ];

    /// <summary>
    /// format → 各ストリームの順でタグを探し、最初に解釈できた日時を返す。
    /// </summary>
    private static DateTimeOffset? ExtractCreationDate(IMediaAnalysis m) {
        var tagSets = new List<IReadOnlyDictionary<string, string>>();
        if (m.Format?.Tags is { } ft) tagSets.Add(ft);
        foreach (var s in m.VideoStreams) { if (s.Tags is { } t) tagSets.Add(t); }
        foreach (var s in m.AudioStreams) { if (s.Tags is { } t) tagSets.Add(t); }

        foreach (var key in CreationDateTagKeys) {
            foreach (var tags in tagSets) {
                var value = tags.FirstOrDefault(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;
                if (string.IsNullOrEmpty(value)) continue;
                if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal, out var dto)) {
                    return dto;
                }
            }
        }
        return null;
    }

    //public class Analysis : IAnalysis {
    //    public long Size { get; }
    //    public IVideoInfo Video { get; }
    //    public IAudioInfo Audio { get; }
    //    /// <summary>メタデータから得た撮影／録画日時（無ければ null。妥当性チェックは利用側で行う）</summary>
    //    public DateTimeOffset? CreationDate { get; }
    //    public bool IsEmpty => Video.IsEmpty && Audio.IsEmpty;
    //    public ulong DurationMs {
    //        get {
    //            if (Video != null && Audio != null) {
    //                return Math.Max((ulong)Video.Duration.TotalMilliseconds, (ulong)Audio.Duration.TotalMilliseconds);
    //            }
    //            else {
    //                return (ulong)(Video?.Duration.TotalMilliseconds ?? Audio?.Duration.TotalMilliseconds ?? 0);
    //            }
    //        }
    //    }
    //    public TimeSpan Duration => TimeSpan.FromMilliseconds(DurationMs);

    //    private Analysis(long size, IVideoInfo video, IAudioInfo audio, DateTimeOffset? creationDate) {
    //        Size = size;
    //        Video = video;
    //        Audio = audio;
    //        CreationDate = creationDate;
    //    }
    //    private static Analysis FromProbe(long size, IMediaAnalysis m) =>
    //        new Analysis(size, VideoInfo.FromProbe(m), AudioInfo.FromProbe(m), ExtractCreationDate(m));
    //    public static Analysis FromPath(string path) {
    //        var fi = new FileInfo(path);
    //        try {
    //            var m = FFProbe.Analyse(path);
    //            return FromProbe(fi.Length, m);
    //        }
    //        catch (Exception e) {
    //            Debug.WriteLine(e.Message);
    //            return Empty;
    //        }
    //    }
    //    public static async Task<Analysis> FromPathAsync(string path) {
    //        var fi = new FileInfo(path);
    //        var m = await FFProbe.AnalyseAsync(path);
    //        return FromProbe(fi.Length, m);
    //    }

    //    public override string ToString() {
    //        StringBuilder sb = new StringBuilder();
    //        sb.Append("Size:     :").Append(Size.ToString("N0", CultureInfo.InvariantCulture)).Append("\r\n");
    //        sb.Append("Created   :").Append(CreationDate?.ToString("o") ?? "-").Append("\r\n");
    //        sb.Append("-------------------r\n");
    //        sb.Append(Video.ToString());
    //        sb.Append("-------------------r\n");
    //        sb.Append(Audio.ToString());
    //        return sb.ToString();
    //    }
    //    public static Analysis Empty => new Analysis(0, VideoInfo.Empty, AudioInfo.Empty, null);
    //}

    public static Analysis Analyze(string path) {
        GGConfig.Configure();
        var fi = new FileInfo(path);
        var m = FFProbe.Analyse(path);
        return new Analysis(fi.Length, VideoInfo.FromProbe(m), AudioInfo.FromProbe(m), ExtractCreationDate(m));
    }
    public static async Task<Analysis> AnalyzeAsync(string path) {
        GGConfig.Configure();
        var fi = new FileInfo(path);
        var m = await FFProbe.AnalyseAsync(path);
        return new Analysis(fi.Length, VideoInfo.FromProbe(m), AudioInfo.FromProbe(m), ExtractCreationDate(m));
    }
}
