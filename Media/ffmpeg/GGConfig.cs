using FFMpegCore;
using io.github.toyota32k.BooLib.Media.ffmpeg;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace io.github.toyota32k.BooLib.Media;

public interface IGGConfigSource {
    bool UseFFMpeg { get; }
    string FFMpegPath { get; }
    //EncoderVender FFMpegEncoderVender { get; }
    //bool PreferHardwareEncoder { get; }
    int MaxLengthInPixel { get; }
    int MaxFrameRate { get; }
    int CRF { get; }
    uint MaxBitRate { get; }
    VideoCodecOption OutputVideoCodec { get; }
}

public class GGConfig {

    public class GGConfigDefault : IGGConfigSource {
        private const int DEFAULT_MAX_LENGTH = 1440;
        private const int DEFAULT_MAX_FPS = 30;

        public bool UseFFMpeg { get; set; } = false;
        public string FFMpegPath { get; set; } = string.Empty;
        //public EncoderVender FFMpegEncoderVender { get; set; } = EncoderVender.Software;
        //public bool PreferHardwareEncoder { get; set; } = true;
        public int MaxLengthInPixel { get; set; } = DEFAULT_MAX_LENGTH /*HD*/; // 1920 FHD;
        public int MaxFrameRate { get; set; } = DEFAULT_MAX_FPS;
        public int CRF { get; set; } = 23;
        public uint MaxBitRate { get; set; } = 2_000_000;

        public VideoCodecOption OutputVideoCodec { get; set; } = VideoCodecOption.NoChange;
    }

    public static IGGConfigSource Source { get; set; } = new GGConfigDefault();

    private const int DEFAULT_MAX_LENGTH = 1440;
    private const double DEFAULT_MAX_FPS = 30;

    public static bool UseFFMpeg { 
        get => Source.UseFFMpeg;
        set { if (Source is GGConfigDefault d) { d.UseFFMpeg = value; } else { throw new InvalidOperationException("Cannot set UseFFMpeg on a non-default source."); } }
    }
    public static string FFMpegPath { 
        get => Source.FFMpegPath;
        set { if (Source is GGConfigDefault d) { d.FFMpegPath = value; } else { throw new InvalidOperationException("Cannot set FFMpegPath on a non-default source."); } }
    }
    //public static EncoderVender FFMpegEncoderVender {
    //    get => Source.FFMpegEncoderVender;
    //    set { if (Source is GGConfigDefault d) { d.FFMpegEncoderVender = value; } else { throw new InvalidOperationException("Cannot set FFMpegEncoderVender on a non-default source."); } }
    //}
    //public static bool PreferHardwareEncoder {
    //    get => Source.PreferHardwareEncoder;
    //    set { if (Source is GGConfigDefault d) { d.PreferHardwareEncoder = value; } else { throw new InvalidOperationException("Cannot set PreferHardwareEncoder on a non-default source."); } }
    //}
    public static int MaxLengthInPixel {
        get => Source.MaxLengthInPixel;
        set { if (Source is GGConfigDefault d) { d.MaxLengthInPixel = value; } else { throw new InvalidOperationException("Cannot set MaxLengthInPixel on a non-default source."); } }
    }
    public static int MaxFrameRate {
        get => Source.MaxFrameRate;
        set { if (Source is GGConfigDefault d) { d.MaxFrameRate = value; } else { throw new InvalidOperationException("Cannot set MaxFrameRate on a non-default source."); } }
    }
    public static int CRF {
        get => Source.CRF;
        set { if (Source is GGConfigDefault d) { d.CRF = value; } else { throw new InvalidOperationException("Cannot set CRF on a non-default source."); } }
    }
    public static uint MaxBitRate {
        get => Source.MaxBitRate;
        set { if (Source is GGConfigDefault d) { d.MaxBitRate = value; } else { throw new InvalidOperationException("Cannot set MaxBitRate on a non-default source."); } }
    }

    public static VideoCodecOption OutputVideoCodec {
        get => Source.OutputVideoCodec;
        set { if (Source is GGConfigDefault d) { d.OutputVideoCodec = value; } else { throw new InvalidOperationException("Cannot set OutputVideoCodec on a non-default source."); } }
    }

    public static string ResolveFFMpegPath() {
        if (!string.IsNullOrEmpty(FFMpegPath)) {
            return FFMpegPath;
        }
        else {
            return "ffmpeg";
        }
    }
    /**
     * FSApiからFFMpegCoreを初期化するために呼び出します。
     */
    public static void Configure() {
        GlobalFFOptions.Configure(conf => {
            var path = FFMpegPath ?? string.Empty;
            conf.BinaryFolder = Path.GetDirectoryName(path) ?? string.Empty;
        });
    }

    public static async Task<bool> IsFFmpegAvailableAsync() {
        try {
            var ffpath = string.IsNullOrEmpty(FFMpegPath) ? "ffmpeg" : FFMpegPath;
            using var p = Process.Start(new ProcessStartInfo {
                FileName = ffpath, 
                Arguments = "-version",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;

            var stdout = p.StandardOutput.ReadToEndAsync();
            _ = p.StandardError.ReadToEndAsync(); // バッファが詰まらないよう読み捨てる

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException) { p.Kill(); return false; }

            return p.ExitCode == 0 &&
                   (await stdout).StartsWith("ffmpeg version", StringComparison.OrdinalIgnoreCase);
        }
        catch (Win32Exception e) {
            // NativeErrorCode 2 = 見つからない、5 = アクセス拒否 など
            return false;
        }
    }

    public static bool IsFFmpegAvailable { get; private set; }
    public static async void CheckFFMpegAvailability() {
        IsFFmpegAvailable = await IsFFmpegAvailableAsync();
    }
}
