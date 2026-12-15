using FFMpegCore;
using System;
using System.Globalization;
using System.Text;

namespace io.github.toyota32k.BooLib.Media;

public interface IMediaInfo {
    bool IsEmpty { get; }
    string CodecName { get; }
    string Profile { get; }
    TimeSpan Duration { get; }
    long BitRate { get; }
}
public interface IVideoInfo : IMediaInfo {
    int Width { get; }
    int Height { get; }
    /// <summary>Rotation applied during decoding; zero when Width and Height are already oriented.</summary>
    int RotationDegrees => 0;
    double FrameRate { get; }
}
public interface IAudioInfo : IMediaInfo {
    int Channels { get; }
    int SampleRate { get; }
}

public abstract class MediaInfo : IMediaInfo {
    public string CodecName { get; }
    public string Profile { get; }
    public TimeSpan Duration { get; }
    public long BitRate { get; }
    public bool IsEmpty => string.IsNullOrEmpty(CodecName);
    protected MediaInfo() {
        CodecName = "";
        Profile = "";
        Duration = TimeSpan.Zero;
        BitRate = 0;
    }
    protected MediaInfo(string codecName, string profile, TimeSpan duration, long bitRate) {
        CodecName = codecName;
        Profile = profile;
        Duration = duration;
        BitRate = bitRate;
    }
    public override string ToString() {
        StringBuilder sb = new StringBuilder();
        sb.Append("Codec     :").Append(CodecName).Append("\r\n");
        sb.Append("Profile   :").Append(Profile).Append("\r\n");
        sb.Append("Duration  :").Append(Duration).Append("\r\n");
        sb.Append("BitRate   :").Append(BitRate.ToString("N0", CultureInfo.InvariantCulture)).Append("\r\n");
        return sb.ToString();
    }
}
public class AudioInfo : MediaInfo, IAudioInfo {
    public int Channels { get; }
    public int SampleRate { get; }

    private AudioInfo() {
        Channels = 0;
        SampleRate = 0;
    }
    public AudioInfo(string codecName, string profile, TimeSpan duration, long bitRate, int channels, int sampleRate)
        : base(codecName, profile, duration, bitRate) {
        Channels = channels;
        SampleRate = sampleRate;
    }
    public static AudioInfo Empty { get; } = new AudioInfo();
    public static AudioInfo FromProbe(IMediaAnalysis m) {
        var a = m.PrimaryAudioStream;
        if (a == null) return Empty;
        return new AudioInfo(a.CodecName, a.Profile, a.Duration, a.BitRate, a.Channels, a.SampleRateHz);
    }
    public override string ToString() {
        if (IsEmpty) return "No Audio Stream";
        StringBuilder sb = new StringBuilder();
        sb.Append("■ Audio").Append("\r\n");
        sb.Append(base.ToString());
        sb.Append("Channels  :").Append(Channels).Append("\r\n");
        sb.Append("SampleRate:").Append(SampleRate).Append("\r\n");
        return sb.ToString();
    }
}

public class VideoInfo : MediaInfo, IVideoInfo {
    public int Width { get; }
    public int Height { get; }
    public int RotationDegrees { get; }
    public double FrameRate { get; }

    private VideoInfo() {
        Width = 0;
        Height = 0;
        FrameRate = 0;
    }
    public VideoInfo(string codecName, string profile, TimeSpan duration, long bitRate, int width, int height, double frameRate)
        : this(codecName, profile, duration, bitRate, width, height, frameRate, 0) {
    }
    public VideoInfo(string codecName, string profile, TimeSpan duration, long bitRate, int width, int height, double frameRate, int rotationDegrees)
        : base(codecName, profile, duration, bitRate) {
        Width = width;
        Height = height;
        RotationDegrees = rotationDegrees;
        FrameRate = frameRate;
    }
    public static VideoInfo Empty { get; } = new VideoInfo();
    public static VideoInfo FromProbe(IMediaAnalysis m) {
        var v = m.PrimaryVideoStream;
        if (v == null) return Empty;
        return new VideoInfo(v.CodecName, v.Profile, v.Duration, v.BitRate, v.Width, v.Height, v.FrameRate, v.Rotation);
    }
    public override string ToString() {
        if (IsEmpty) return "No Video Stream";
        StringBuilder sb = new StringBuilder();
        sb.Append("■ Video").Append("\r\n");
        sb.Append(base.ToString());
        sb.Append("Width     :").Append(Width).Append("\r\n");
        sb.Append("Height    :").Append(Height).Append("\r\n");
        sb.Append("FrameRate :").Append(FrameRate).Append("\r\n");
        return sb.ToString();
    }
}

public interface IAnalysis {
    string FilePath { get; }
    long Size { get; }
    IVideoInfo Video { get; }
    IAudioInfo Audio { get; }
    /// <summary>メタデータから得た撮影／録画日時（無ければ null。妥当性チェックは利用側で行う）</summary>
    DateTimeOffset? CreationDate { get; }
    bool IsEmpty { get; }
    TimeSpan Duration { get; }
}