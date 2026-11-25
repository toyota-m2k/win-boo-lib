using FFMpegCore;
using System;

namespace io.github.toyota32k.BooLib.Media;

public static class GGConfig {
    private const int DEFAULT_MAX_LENGTH = 1440;
    private const double DEFAULT_MAX_FPS = 30;

    public static bool UseFFMpeg { get; set; } = false;
    public static string? FFMpegPath = null;
    public static Func<string>? FFMpegPathResolver { get; set; } = null;
    public static int MaxLengthInPixel { get; private set; } = DEFAULT_MAX_LENGTH /*HD*/; // 1920 FHD;
    public static double MaxFrameRate { get; private set; } = DEFAULT_MAX_FPS;
    public static int CRF { get; private set; } = 23;
    
    public enum VideoCodec {
        H264,
        H265,
        NoChange,
    }
    public static VideoCodec OutputVideoCodec { get; set; } = VideoCodec.NoChange;

    /**
     * FSApiからFFMpegCoreを初期化するために呼び出します。
     */
    public static void Configure() {
        GlobalFFOptions.Configure(conf => {
            var path = FFMpegPathResolver?.Invoke() ?? FFMpegPath ?? string.Empty;
            conf.BinaryFolder = path;
        });
    }

}
