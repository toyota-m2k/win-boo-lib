using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace io.github.toyota32k.BooLib.Media;

//public enum ExtractOption {
//    QUICK,
//    TRANSCODE,
//}
public sealed class ExtractOption {
    public bool Transcode { get; }
    public bool FastStart { get; }

    private ExtractOption(bool transcode, bool fastStart) {
        Transcode = transcode;
        FastStart = fastStart;
    }

    public static ExtractOption QUICK { get; } = new ExtractOption(false, true);
    public static ExtractOption TRANSCODE { get; } = new ExtractOption(true, true);

    // FastStartなし：Trimming の一時ファイル用
    public static ExtractOption QUICK_NO_FASTSTART { get; } = new ExtractOption(false, false);
    public static ExtractOption TRANSCODE_NO_FASTSTART { get; } = new ExtractOption(true, false);

}


public enum VideoCodecOption {
    H264,
    H265,
    NoChange,
}

public struct BitrateDirective {
    public bool Auto;
    public PresetQuality Quality;
    public uint Bitrate;
    public BitrateDirective(bool auto, PresetQuality quality, uint maxBitrate) {
        Auto = auto;
        Quality = quality;
        Bitrate = maxBitrate;
    }
    public static BitrateDirective Default = new BitrateDirective(true, PresetQuality.Std, 2_000_000);
}

public interface IMediaConverter {
    VideoCodecOption PreferCodec { get; set; }
    int MaxLengthInPixel { get; set; }
    int MaxFrameRate { get; set; }
    BitrateDirective MaxBitRate { get; set; }          // BuiltInConverterのみ（ffmpegでは無視される）
    int CRF { get; set; }               // ffmpegのみ (BuiltInConverterでは無視される）
    Rotation Rotation { get; set; }

    Task<IAnalysis?> AnalyzeAsync(string inPath);
    Task<IConvertResult> CompressAsync(string inPath, string outPath, Progress progress, CancellationToken? cancellationToken = null, IAnalysis? inputInfo = null);
    Task<IConvertResult> ExtractAsync(string inPath, string outPath, PlayRange range, ExtractOption option, Progress progress, CancellationToken? cancellationToken = null, IAnalysis? inputInfo = null);
    Task<IConvertResult> CombineAsync(List<string> files, string outPath, bool compress, Progress progress, CancellationToken? cancellationToken = null);
    void Cancel();
}
