using io.github.toyota32k.BooLib.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace io.github.toyota32k.BooLib.Media.builtin; 

public class BuiltInConverter : IMediaConverter {
    private static readonly UtLog Logger = new UtLog("BuiltInConverter");

    public int MaxLengthInPixel { get; set; } = GGConfig.MaxLengthInPixel;    // 長辺の最大値
    public int MaxFrameRate { get; set; } = GGConfig.MaxFrameRate;
    public int MinFrameRate { get; set; } = 15;
    public BitrateDirective MaxBitRate { get; set; } = BitrateDirective.Default;
    public int CRF { get; set; } = GGConfig.CRF;                         // 圧縮率 ... ignored in BuiltInConverter
    public VideoCodecOption PreferCodec { get; set; } = VideoCodecOption.NoChange;
    public Rotation Rotation { get; set; } = Rotation.RotateZero;

    private async Task<VideoInfo> GetVideoInfo(MediaClip clip) {
        try {
            var vp = clip.GetVideoEncodingProperties();
            if (vp != null) {
                double frameRate = vp.FrameRate.Denominator == 0 ? 0.0 : (double)vp.FrameRate.Numerator / vp.FrameRate.Denominator;
                return new VideoInfo(vp.Subtype, "", clip.OriginalDuration, vp.Bitrate, (int)vp.Width, (int)vp.Height, frameRate);
            }
        } catch (Exception e) {
            Logger.Error(e);
        }
        return VideoInfo.Empty;
    }
    private async Task<AudioInfo> GetAudioInfo(MediaClip clip) {
        try {
            var audioTrack = clip.EmbeddedAudioTracks;
            if (audioTrack != null && audioTrack.Count > 0) {
                var ap = audioTrack[0].GetAudioEncodingProperties();
                return new AudioInfo(ap.Subtype, "", clip.OriginalDuration, ap.Bitrate, (int)ap.ChannelCount, (int)ap.SampleRate);
            }
        }
        catch (Exception e) {
            Logger.Error(e);
        }
        return AudioInfo.Empty;
    }

    private const string PROP_DATE_ENCODED = "System.Media.DateEncoded";
    private readonly string[] PROPS_DATE_ENCODED = [PROP_DATE_ENCODED];
    private async Task<DateTimeOffset?> GetEncodedDate(StorageFile file) {
        var props = await file.Properties.RetrievePropertiesAsync(PROPS_DATE_ENCODED);
        if (props.TryGetValue(PROP_DATE_ENCODED, out var v) && v is DateTimeOffset dto) {
            return dto;
        } else {
            return null;
        }
    }
    public async Task SetEncodedDate(StorageFile file, DateTimeOffset date) {
        try {
            var props = new Dictionary<string, object> { { PROP_DATE_ENCODED, date } };
            await file.Properties.SavePropertiesAsync(props);
        }
        catch (Exception e) {
            Logger.Error(e);
        }
    }

    public async Task<IAnalysis?> AnalyzeAsync(string inPath) {
        try {
            var file = await StorageFile.GetFileFromPathAsync(inPath);
            var mediaClip = await MediaClip.CreateFromFileAsync(file);
            return new Analysis(inPath, new FileInfo(inPath).Length, await GetVideoInfo(mediaClip), await GetAudioInfo(mediaClip), await GetEncodedDate(file));
        } catch (Exception e) {
            Logger.Error(e);
            return null;
        }
    }


    /**
     * ffmpeg -c copy をエミュレートする目的で作成したが、
     * 動きのないところと、動きの多いところが混在している動画（スマホのスクリーン録画で、真っ黒の画面が長時間撮影されたもの、など）
     * の場合に、fpsが異常に小さい値になっており、その値が採用されて再エンコードされると、カクカク動画ができてしまう。
     * MediaComposition で -c copy のエミュレートは不可能と判断し、このメソッドは使用しないこととした。
     * 且つ、GetCompressEncodingProfile()に、最小fps=29 の制限を加えることとする。
     */
    //private MediaEncodingProfile GetCopyEncodingProfile(MediaClip clip) {
    //    var profile = new MediaEncodingProfile();
    //    var audioTracks = clip.EmbeddedAudioTracks;
    //    if (audioTracks != null && audioTracks.Count > 0) {
    //        profile.Audio = audioTracks[0].GetAudioEncodingProperties();
    //    }
    //    var videoProps = clip.GetVideoEncodingProperties();
    //    if (videoProps!=null) {
    //        profile.Video = videoProps;
    //    }
    //    return profile;
    //}

    //private MediaEncodingProfile GetMediaEncodingProfile(MediaClip clip, bool compress) {
    //    if (!compress) { 
    //        return GetCopyEncodingProfile(clip);
    //    }
    //    return GetCompressEncodingProfile(clip);
    //}
    /// <summary>
    /// double のフレームレートを分数 (Numerator/Denominator) に変換する。
    /// 29.97 → 30000/1001, 30 → 30/1, 12.5 → 25/2 など。
    /// </summary>
    private static (uint Numerator, uint Denominator) ToFrameRateFraction(double fps) {
        if (double.IsNaN(fps) || double.IsInfinity(fps) || fps <= 0) {
            return (30, 1);
        }
        const double epsilon = 0.001;

        // 整数フレームレート (24, 30, 60 など)
        double rounded = Math.Round(fps);
        if (Math.Abs(fps - rounded) < epsilon) {
            return ((uint)rounded, 1);
        }

        // NTSC 系 (23.976, 29.97, 59.94 など) : n*1000/1001
        double ntscBase = Math.Round(fps * 1001.0 / 1000.0);
        if (Math.Abs(fps - ntscBase * 1000.0 / 1001.0) < epsilon) {
            return ((uint)ntscBase * 1000, 1001);
        }

        // その他 : 分母 1000 で近似して約分
        uint num = (uint)Math.Round(fps * 1000.0);
        uint den = 1000;
        uint gcd = Gcd(num, den);
        return (num / gcd, den / gcd);
    }

    private static uint Gcd(uint a, uint b) {
        while (b != 0) {
            (a, b) = (b, a % b);
        }
        return a == 0 ? 1 : a;
    }
    private MediaEncodingProfile GetCompressEncodingProfile(MediaClip clip) {
        AudioEncodingProperties? audioProps = null;
        var audioTracks = clip.EmbeddedAudioTracks;
        if (audioTracks != null && audioTracks.Count > 0) {
            audioProps = audioTracks[0].GetAudioEncodingProperties();
        }

        // MediaClip returns dimensions with the input rotation already applied.
        var prop = clip.GetVideoEncodingProperties();
        double width = prop.Width, height = prop.Height;
        double numerator = prop.PixelAspectRatio.Numerator, denominator = prop.PixelAspectRatio.Denominator;
        // PixelAspectRatio の考慮
        if ((numerator != 1 || denominator != 1) && numerator != 0 && denominator != 0) {
            width = width * numerator / denominator;
        }

        double maxLength = Math.Max(width, height);
        if (maxLength>MaxLengthInPixel) {
            width = width * MaxLengthInPixel / maxLength;
            height = height * MaxLengthInPixel / maxLength;
        }

        Func<VideoEncodingQuality,MediaEncodingProfile> ProfileCreator;
        SupportedCodec codec = SupportedCodec.AVC;
        if (PreferCodec == VideoCodecOption.NoChange) {
            codec = string.Equals(prop.Subtype, MediaEncodingSubtypes.Hevc, StringComparison.OrdinalIgnoreCase) ? SupportedCodec.HEVC : SupportedCodec.AVC;
        }
        else {
            codec = (PreferCodec == VideoCodecOption.H265) ? SupportedCodec.HEVC : SupportedCodec.AVC;
        }
        ProfileCreator = (codec== SupportedCodec.HEVC) ? MediaEncodingProfile.CreateHevc : MediaEncodingProfile.CreateMp4;

        uint w = (uint)Math.Round(width);
        uint h = (uint)Math.Round(height);

        MediaEncodingProfile profile = Math.Max(w, h) switch {
            <= 720 => ProfileCreator(VideoEncodingQuality.Ntsc),
            <= 1280 => ProfileCreator(VideoEncodingQuality.HD720p),
            <= 1920 => ProfileCreator(VideoEncodingQuality.HD1080p),
            <= 3840 => ProfileCreator(VideoEncodingQuality.Uhd2160p),
            _ => ProfileCreator(VideoEncodingQuality.Uhd4320p)
        };

        // 元動画のフレームレート：
        // 元動画のfpsがMinFrameRate（デフォルト15 / 当初 29 としていたが、普通に24とかの動画があるので15に変更）以下の場合、その値は使用しない（カクカク防止）
        var frameRate = Math.Max(MinFrameRate, (double)prop.FrameRate.Numerator / (double)prop.FrameRate.Denominator);
        // 出力動画のフレームレートは、frameRateとMaxFrameRateを超えない値
        // つまり、frameRateは MinFrameRateでクランプしているが、MaxFrameRateで、これより小さい値が設定された場合は、その設定が優先される。
        frameRate = Math.Min(MaxFrameRate, frameRate);

        var (num, den) = ToFrameRateFraction(frameRate);
        profile.Video.FrameRate.Numerator = num;
        profile.Video.FrameRate.Denominator = den;

        profile.Video.Width = w - (w % 4);       // widthは4の倍数でなければならない
        profile.Video.Height = h - (h % 4);      // heightは2の倍数でないとエラーになるっぽい。   
        // The input pixel aspect ratio is already included in width above.
        profile.Video.PixelAspectRatio.Numerator = 1;
        profile.Video.PixelAspectRatio.Denominator = 1;

        uint bitrate = (uint)MaxBitRate.Bitrate;
        if (MaxBitRate.Auto) {
            bitrate = BitrateGuideline.CalculateVideoBitrate(codec, w, h, MaxBitRate.Quality, (uint)Math.Round(frameRate));
        }
        profile.Video.Bitrate = prop.Bitrate > 0 ? Math.Min(prop.Bitrate, bitrate) : bitrate;

        if (audioProps != null) {
            profile.Audio.ChannelCount = Math.Min(audioProps.ChannelCount, profile.Audio.ChannelCount);
        }
        return profile;
    }

    
    private IAsyncInfo? mTrimmingTask;
    public void Cancel() {
        mTrimmingTask?.Cancel();
        mTrimmingTask = null;
    }

    private async Task<TranscodeFailureReason> RenderAsync(
        MediaComposition composition, StorageFile outFile, MediaEncodingProfile profile,
        Rotation rotation, TimeSpan duration, Progress progress, CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();
        if (rotation.IsZero) {
            var operation = composition.RenderToFileAsync(outFile, MediaTrimmingPreference.Fast, profile);
            mTrimmingTask = operation;
            operation.Progress = (ai, pi) => {
                progress.UpdateDuration(TimeSpan.FromMilliseconds(duration.TotalMilliseconds * pi / 100));
            };
            return await operation.AsTask(cancellationToken);
        }

        if (rotation.Angle == RotationAngle.Rotate90 || rotation.Angle == RotationAngle.Rotate270) {
            (profile.Video.Width, profile.Video.Height) = (profile.Video.Height, profile.Video.Width);
        }
        profile.Video.PixelAspectRatio.Numerator = 1;
        profile.Video.PixelAspectRatio.Denominator = 1;

        // Applying this effect to MediaClip can fail during RenderToFileAsync.
        var effect = rotation.GetTransform() ?? throw new InvalidOperationException("Unable to create the rotation effect.");
        var transcoder = new MediaTranscoder();
        transcoder.AddVideoEffect(effect.ActivatableClassId, true, effect.Properties);
        using var outputStream = await outFile.OpenAsync(FileAccessMode.ReadWrite);
        cancellationToken.ThrowIfCancellationRequested();
        var preparation = transcoder.PrepareMediaStreamSourceTranscodeAsync(composition.GenerateMediaStreamSource(), outputStream, profile);
        mTrimmingTask = preparation;
        var prepared = await preparation.AsTask(cancellationToken);
        if (!prepared.CanTranscode) {
            if (prepared.FailureReason == TranscodeFailureReason.None) {
                throw new InvalidOperationException("Unable to prepare media transcoding.");
            }
            return prepared.FailureReason;
        }

        cancellationToken.ThrowIfCancellationRequested();
        var transcode = prepared.TranscodeAsync();
        mTrimmingTask = transcode;
        transcode.Progress = (ai, pi) => {
            progress.UpdateDuration(TimeSpan.FromMilliseconds(duration.TotalMilliseconds * pi / 100));
        };
        await transcode.AsTask(cancellationToken);
        return TranscodeFailureReason.None;
    }

    private async Task SafeSetEncodedDate(string path, DateTimeOffset? date) {
        try { 
            if (!date.HasValue) return;
            var file = await StorageFile.GetFileFromPathAsync(path);
            await SetEncodedDate(file, date.Value);
        }
        catch (Exception e) {
            Logger.Error(e);
        }
    }

    public async Task<IConvertResult> CompressAsync(
        string inPath, 
        string outPath, 
        Progress progress,
        CancellationToken? cancellationToken = null,
        IAnalysis? inputInfo = null) {
        var before = inputInfo ?? await AnalyzeAsync(inPath) ?? Analysis.Empty;
        try {
            var inFile = await StorageFile.GetFileFromPathAsync(inPath);
            var outFile = await FileUtil.CreateStorageFile(outPath);
            var clip = await MediaClip.CreateFromFileAsync(inFile);
            var duration = clip.OriginalDuration;
            var rotation = Rotation;
            progress.UpdateProcess(Progress.Id.COMPRESSING, duration);
            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            var r = await RenderAsync(composition, outFile, GetCompressEncodingProfile(clip), rotation, duration, progress, cancellationToken ?? CancellationToken.None);
            if (r == TranscodeFailureReason.None) {
                await SafeSetEncodedDate(outPath, before.CreationDate);
                var after = await AnalyzeAsync(outPath) ?? Analysis.Empty;
                return ConvertResult.Success(before, after);
            }
            else {
                return ConvertResult.Error(new Exception($"{r}"), before);
            }
        } catch(Exception e) {
            Logger.Error(e);
            return ConvertResult.Error(e, before);
        } finally {
            mTrimmingTask = null;
        }
    }

    public async Task<IConvertResult> ExtractAsync(
        string inPath, string outPath,
        PlayRange range,
        ExtractOption option,
        Progress progress,
        CancellationToken? cancellationToken = null,
        IAnalysis? inputInfo=null) {
        var before = inputInfo ?? await AnalyzeAsync(inPath) ?? Analysis.Empty;
        try {
            var inFile = await StorageFile.GetFileFromPathAsync(inPath);
            var outFile = await FileUtil.CreateStorageFile(outPath);
            var clip = await MediaClip.CreateFromFileAsync(inFile);
            clip.TrimTimeFromStart = range.StartAsTimeSpan;
            clip.TrimTimeFromEnd = clip.OriginalDuration - range.TrueEndAsTimeSpan(clip.OriginalDuration);
            var rotation = Rotation;
            var duration = range.TrueEndAsTimeSpan(clip.OriginalDuration) - clip.TrimTimeFromStart;
            if (progress.TotalDuration == TimeSpan.Zero) {
                progress.UpdateProcess(Progress.Id.EXTRACTING, duration);
            }

            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            var r = await RenderAsync(composition, outFile, GetCompressEncodingProfile(clip), rotation, duration, progress, cancellationToken ?? CancellationToken.None);
            if (r == TranscodeFailureReason.None) {
                await SafeSetEncodedDate(outPath, before.CreationDate);
                var after = await AnalyzeAsync(outPath) ?? Analysis.Empty;
                return ConvertResult.Success(before, after);
            }
            else {
                return ConvertResult.Error(new Exception($"{r}"), before);
            }
        }
        catch (Exception e) {
            return ConvertResult.Error(e, before);
        }
        finally {
            mTrimmingTask = null;
        }
    }

    public async Task<IConvertResult> CombineAsync(
        List<string> files, 
        string outPath, 
        bool compress, 
        Progress progress,
        CancellationToken? cancellationToken = null
        ) {
        if (files.IsEmpty()) {
            return ConvertResult.Error(new ArgumentException("no input file"), Analysis.Empty);
        }
        try {
            var composition = new MediaComposition();
            TimeSpan duration = new TimeSpan();
            foreach (var file in files) {
                var clip = await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(file));
                composition.Clips.Add(clip);
                duration += clip.OriginalDuration;
            }
            progress.UpdateProcess(Progress.Id.COMBINING, duration);
            var outFile = await FileUtil.CreateStorageFile(outPath);
            var profile = GetCompressEncodingProfile(composition.Clips[0]);
            if (!Rotation.IsZero) {
                profile.Video.PixelAspectRatio.Numerator = 1;
                profile.Video.PixelAspectRatio.Denominator = 1;
            }
            // ExtractAsync has already rotated segments used by TrimmingAsync.
            var r = await RenderAsync(composition, outFile, profile, Rotation.RotateZero, duration, progress, cancellationToken ?? CancellationToken.None);
            if (r == TranscodeFailureReason.None) {
                var before = await AnalyzeAsync(files[0]) ?? Analysis.Empty;
                await SafeSetEncodedDate(outPath, before.CreationDate);
                var after = await AnalyzeAsync(outPath) ?? Analysis.Empty;
                return ConvertResult.Success(Analysis.Empty, after);
            }
            else {
                return ConvertResult.Error(new Exception($"{r}"), Analysis.Empty);
            }
        }
        catch (Exception e) {
            Logger.Error(e);
            return ConvertResult.Error(e, Analysis.Empty);
        }
        finally {
            mTrimmingTask = null;
        }
    }

}
