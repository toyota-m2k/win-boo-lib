using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static io.github.toyota32k.BooLib.Media.GGConverter;

namespace io.github.toyota32k.BooLib.Media;

public enum ExtractOption {
    QUICK,              // -c copy
    ACCURATE,
    ACCURATE_COMPRESS,  // -crf CRF -vf scale ...
}

//public class ConvertOption {
//    public bool Compress {get;}
//    public bool AccurateSeek {get;}  // for Extract

//    public ExtractOption AsExtractOption {
//        get {
//            if (Compress) {
//                return ExtractOption.ACCURATE_COMPRESS;
//            }
//            else if (AccurateSeek) {
//                return ExtractOption.ACCURATE;
//            }
//            else {
//                return ExtractOption.QUICK;
//            }
//        }
//    }

//    public ConvertOption(bool compress, bool accurateSeek) {
//        Compress = compress;
//        AccurateSeek = accurateSeek;
//    }

//    public static ConvertOption QuickExtract { get; } = new ConvertOption(compress: false, accurateSeek: false, fastStart: false);
//    public static ConvertOption AccurateExtract { get; } = new ConvertOption(compress: false, accurateSeek: true, fastStart: false);
//    public static ConvertOption Finalize { get; } = new ConvertOption(compress: true, accurateSeek: true, fastStart: true);
//}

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
    Task<IConvertResult> CompressAsync(string inPath, string outPath, Progress progress, IAnalysis? inputInfo = null);
    Task<IConvertResult> ExtractAsync(string inPath, string outPath, PlayRange range, ExtractOption option, Progress progress, IAnalysis? inputInfo = null);
    Task<IConvertResult> CombineAsync(List<string> files, string outPath, bool compress, Progress progress);
    void Cancel();
}
