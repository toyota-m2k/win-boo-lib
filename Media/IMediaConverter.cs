using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace io.github.toyota32k.BooLib.Media;

public enum ExtractOption {
    QUICK,              // -c copy
    TRANSCODE,          // -crf CRF -vf scale ...
    ACCURATE_COMPRESS,           // -crf CRF -vf scale ... -r frameRate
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
