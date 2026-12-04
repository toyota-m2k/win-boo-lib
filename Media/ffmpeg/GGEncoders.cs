using FFMpegCore;
using FFMpegCore.Arguments;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace io.github.toyota32k.BooLib.Media.ffmpeg;

public enum EncoderVender {
    Software,
    Intel,
    NVidia,
    AMD,

}
public sealed class GGEncoder {
    public EncoderVender Type { get; }
    public string Label { get; }
    public string HevcName { get; }
    public string AvcName { get; }
    public string HevcOption => $"-c:v {HevcName} -tag:v hvc1";
    public string AvcOption => $"-c:v {AvcName}";
    public int MaxCRF { get; }
    public int MinCRF { get; }
    public int StdCRF { get; }
    public int PracticalMinCRF { get; }
    public int PracticalMaxCRF { get; }
    public int HevcPracticalMinCRF { get; }
    public int HevcPracticalMaxCRF { get; }
    public string MinCRFDescription { get; }
    public string CRFOption(int crf) {
        return fnCRFOption(crf);
    }
    private Func<int,string> fnCRFOption { get; }

    GGEncoder(EncoderVender type, string label, string hevcName, string avcName, int minCRF, int maxCRF, int stdCRF, 
        int practicalMinCRF, int practicalMaxCRF, int hevcPracticalMinCRF, int hevcPracticalMaxCRF, string minCRFDescription,
        Func<int,string> getCrfOption) {
        Type = type;
        Label = label;
        HevcName = hevcName;
        AvcName = avcName;
        fnCRFOption = getCrfOption;
        MinCRF = minCRF;
        MaxCRF = maxCRF;
        StdCRF = stdCRF;
        PracticalMinCRF = practicalMinCRF;
        PracticalMaxCRF = practicalMaxCRF;
        HevcPracticalMinCRF = hevcPracticalMinCRF;
        HevcPracticalMaxCRF = hevcPracticalMaxCRF;
        MinCRFDescription = minCRFDescription;
    }



    public static readonly GGEncoder Software = new(EncoderVender.Software, "Software", "libx265", "libx264", 0, 51, 23, 18, 23, 23, 28, "Lossless", crf => $"-crf {crf}");
    public static readonly GGEncoder Intel = new(EncoderVender.Intel, "Intel QuickSync", "hevc_qsv", "h264_qsv", 1, 51, 23, 20, 25, 20, 25, "", crf => $"-global_quality {crf}");
    public static readonly GGEncoder NVidia = new(EncoderVender.NVidia, "NVidia NVENC", "hevc_nvenc", "h264_nvenc", 0, 51, 23, 20, 26, 20, 26, "Auto", crf => $"-cq {crf}");
    public static readonly GGEncoder AMD = new(EncoderVender.AMD, "AMD AMF", "hevc_amf", "h264_amf", 0, 51, 23, 20, 26, 20, 26, "", crf => $"-rc cqp -qp_i {crf} -qp_p {crf}");

    public static readonly GGEncoder[] List = new GGEncoder[] {
        GGEncoder.Software,
        GGEncoder.Intel,
        GGEncoder.NVidia,
        GGEncoder.AMD
    };

    public static GGEncoder Of(EncoderVender type) {
        return List.FirstOrDefault(it => it.Type == type) ?? Software;
    }

    public static List<GGEncoder> AvailableEncoders { 
        get {
            if (field == null) {
                field = List.Where(it => IsEncoderSupported(it.HevcName)).ToList();
            }
            return field;
        }
    }

    public static GGEncoder BestEncoder => AvailableEncoders.FirstOrDefault(it => it.Type != EncoderVender.Software) ?? Software;

    private static bool IsEncoderSupported(string encoder, int timeoutMs = 5000) {
        if (string.IsNullOrWhiteSpace(encoder)) {
            return false;
        }

        var startInfo = new ProcessStartInfo {
            FileName = GGConfig.ResolveFFMpegPath(),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // 引数インジェクション防止のため ArgumentList を使用 (.NET Core / .NET 5+)
        startInfo.ArgumentList.Add("-hide_banner");
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add("lavfi");
        startInfo.ArgumentList.Add("-i");
        startInfo.ArgumentList.Add("color=c=black:s=1280x720:d=1");
        startInfo.ArgumentList.Add("-c:v");
        startInfo.ArgumentList.Add(encoder);
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add("null");
        startInfo.ArgumentList.Add("-");

        try {
            using var process = Process.Start(startInfo);
            if (process == null) {
                return false;
            }

            // 出力バッファ詰まりによるデッドロックを防ぐため非同期で読み捨てる
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit(timeoutMs)) {
                try { process.Kill(entireProcessTree: true); } catch { /* 無視 */ }
                return false;
            }

            return process.ExitCode == 0;
        }
        catch {
            // ffmpeg が見つからない・起動できない場合など
            return false;
        }
    }
}

public class EncoderArgument : IArgument {
    private readonly GGEncoder _encoder;
    private readonly SupportedCodec _codec;
    private readonly int _crf;
    public EncoderArgument(GGEncoder encoder, SupportedCodec codec, int crf) {
        _encoder = encoder;
        _codec = codec;
        _crf = crf;
    }
    public string Text {
        get {
            var encoderOption = _codec switch {
                SupportedCodec.AVC => _encoder.AvcOption,
                SupportedCodec.HEVC=> _encoder.HevcOption + " -tag:v hvc1",
                _ => throw new NotImplementedException(),
            };
            var crfOption = _encoder.CRFOption(_crf);
            return $"{encoderOption} {crfOption}";
        }
    }
}

public static class GGEncoderExtensions {
    public static FFMpegArgumentOptions WithGGEncoder(this FFMpegArgumentOptions options, GGEncoder encoder, SupportedCodec codec, int crf) {
        var encoderArgs = new EncoderArgument(encoder, codec, crf);
        return options.WithArgument(encoderArgs);
    }
}

