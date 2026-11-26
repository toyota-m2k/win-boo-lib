using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace io.github.toyota32k.BooLib.Media;

public enum ExtractOption {
    QUICK,              // -c copy
    ACCURATE,
    ACCURATE_COMPRESS,  // -crf CRF -vf scale ...
}

public enum VideoCodecOption {
    H264,
    H265,
    NoChange,
}

public interface IMediaConverter {
    VideoCodecOption PreferCodec { get; set; }
    int MaxLengthInPixel { get; set; }
    double MaxFrameRate { get; set; }
    int CRF { get; set; }               // ffmpegのみ (BuiltInConverterでは無視される）

    Task<IAnalysis?> AnalyzeAsync(string inPath);
    Task<IConvertResult> CompressAsync(string inPath, string outPath, Progress progress, CancellationToken? cancellationToken = null, IAnalysis? inputInfo = null);
    Task<IConvertResult> ExtractAsync(string inPath, string outPath, PlayRange range, ExtractOption option, Progress progress, CancellationToken? cancellationToken = null, IAnalysis? inputInfo = null);
    Task<IConvertResult> CombineAsync(List<string> files, string outPath, bool compress, Progress progress, CancellationToken? cancellationToken = null);
    void Cancel();
}
