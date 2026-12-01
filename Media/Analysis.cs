using System;
using System.Globalization;
using System.Text;

namespace io.github.toyota32k.BooLib.Media;

public class Analysis : IAnalysis {
    public string FilePath { get; }
    public long Size { get; }
    public IVideoInfo Video { get; }
    public IAudioInfo Audio { get; }
    public DateTimeOffset? CreationDate { get; }
    public bool IsEmpty => Video.IsEmpty && Audio.IsEmpty;
    public ulong DurationMs {
        get {
            if (Video != null && Audio != null) {
                return Math.Max((ulong)Video.Duration.TotalMilliseconds, (ulong)Audio.Duration.TotalMilliseconds);
            }
            else {
                return (ulong)(Video?.Duration.TotalMilliseconds ?? Audio?.Duration.TotalMilliseconds ?? 0);
            }
        }
    }
    public TimeSpan Duration => TimeSpan.FromMilliseconds(DurationMs);

    public Analysis(string filePath, long size, IVideoInfo video, IAudioInfo audio, DateTimeOffset? creationDate) {
        FilePath = filePath;
        Size = size;
        Video = video;
        Audio = audio;
        CreationDate = creationDate;
    }

    public override string ToString() {
        StringBuilder sb = new StringBuilder();
        sb.Append("Size:     :").Append(Size.ToString("N0", CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append("Created   :").Append(CreationDate?.ToString("o") ?? "-").Append("\r\n");
        sb.Append("-------------------\r\n");
        sb.Append(Video.ToString());
        sb.Append("-------------------\r\n");
        sb.Append(Audio.ToString());
        return sb.ToString();
    }

    public static IAnalysis Empty => new Analysis(string.Empty,0, VideoInfo.Empty, AudioInfo.Empty, null);
}
