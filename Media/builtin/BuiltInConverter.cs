using FFMpegCore.Enums;
using io.github.toyota32k.BooLib.Utils;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace io.github.toyota32k.BooLib.Media.builtin; 

public class BuiltInConverter : IMediaConverter {
    public static UtLog Logger { get; } = new UtLog("BIP");

    public int MaxLengthInPixel { get; set; } = GGConfig.MaxLengthInPixel;    // 長辺の最大値
    public double MaxFrameRate { get; set; } = GGConfig.MaxFrameRate;
    public int CRF { get; set; } = GGConfig.CRF;                         // 圧縮率 ... ignored in BuiltInConverter
    public VideoCodecOption PreferCodec { get; set; } = VideoCodecOption.NoChange;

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

    public async Task<IAnalysis?> AnalyzeAsync(string inPath) {
        try {
            var mediaClip = await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(inPath));
            return new Analysis(new System.IO.FileInfo(inPath).Length, await GetVideoInfo(mediaClip), await GetAudioInfo(mediaClip), null);
        } catch (Exception e) {
            return null;
        }
    }

    private MediaEncodingProfile GetCopyEncodingProfile(MediaClip clip) {
        var profile = new MediaEncodingProfile();
        var audioTracks = clip.EmbeddedAudioTracks;
        if (audioTracks != null && audioTracks.Count > 0) {
            profile.Audio = audioTracks[0].GetAudioEncodingProperties();
        }
        var videoProps = clip.GetVideoEncodingProperties();
        if (videoProps!=null) {
            profile.Video = videoProps;
        }
        return profile;
    }

    private MediaEncodingProfile GetMediaEncodingProfile(MediaClip clip, bool compress) {
        if (!compress) { 
            return GetCopyEncodingProfile(clip);
        }
        return GetCompressEncodingProfile(clip);
    }

    private MediaEncodingProfile GetCompressEncodingProfile(MediaClip clip) {
        AudioEncodingProperties? audioProps = null;
        var audioTracks = clip.EmbeddedAudioTracks;
        if (audioTracks != null && audioTracks.Count > 0) {
            audioProps = audioTracks[0].GetAudioEncodingProperties();
        }

        // 動画のサイズ情報取得
        var prop = clip.GetVideoEncodingProperties();
        double width = prop.Width, height = prop.Height;
        double numerator = prop.PixelAspectRatio.Numerator, denominator = prop.PixelAspectRatio.Denominator;

        double maxLength = Math.Max(width, height);
        if (maxLength>MaxLengthInPixel) {
            width = width * MaxLengthInPixel / maxLength;
            height = height * MaxLengthInPixel / maxLength;
            maxLength = Math.Max(width, height);
        }
        Func<VideoEncodingQuality,MediaEncodingProfile> ProfileCreator;

        if (PreferCodec == VideoCodecOption.NoChange) {
            ProfileCreator = string.Equals(prop.Subtype,MediaEncodingSubtypes.Hevc, StringComparison.OrdinalIgnoreCase) ? MediaEncodingProfile.CreateHevc : MediaEncodingProfile.CreateMp4;
        }
        else {
            ProfileCreator = (PreferCodec== VideoCodecOption.H265) ? MediaEncodingProfile.CreateHevc : MediaEncodingProfile.CreateMp4;
        }

        MediaEncodingProfile profile;
        uint MaxBitrate = 2_000_000;
        if (maxLength<720) {
            profile = ProfileCreator(VideoEncodingQuality.Ntsc);
            MaxBitrate = 800_000;
        } else if (maxLength<1280) {
            profile = ProfileCreator(VideoEncodingQuality.HD720p);
            MaxBitrate = 2_000_000;
        } else if (maxLength<1920) {
            profile = ProfileCreator(VideoEncodingQuality.HD1080p);
            MaxBitrate = 3_000_000;
        }
        else if (maxLength<3840) {
            profile = ProfileCreator(VideoEncodingQuality.Uhd2160p);
            MaxBitrate = 4_000_000;
        }
        else {
            profile = ProfileCreator(VideoEncodingQuality.Uhd4320p);
            MaxBitrate = 4_000_000;
        }

        profile.Video.Width = (uint)Math.Round(width);
        profile.Video.Height = (uint)Math.Round(height);

        profile.Video.Bitrate = prop.Bitrate > 0 ? Math.Min(prop.Bitrate, MaxBitrate) : MaxBitrate;
        if ((prop.FrameRate.Numerator/prop.FrameRate.Denominator)< 30) {
            profile.Video.FrameRate.Numerator = prop.FrameRate.Numerator;
            profile.Video.FrameRate.Denominator = prop.FrameRate.Denominator;
        } else {
            profile.Video.FrameRate.Numerator = 30;
            profile.Video.FrameRate.Denominator = 1;
        }

        if (audioProps != null) {
            profile.Audio.ChannelCount = Math.Min(audioProps.ChannelCount, profile.Audio.ChannelCount);
        }
        return profile;
    }

    private IAsyncOperationWithProgress<TranscodeFailureReason, double>? mTrimmingTask;
    public void Cancel() {
        mTrimmingTask?.Cancel();
        mTrimmingTask = null;
    }

    public async Task<IConvertResult> CompressAsync(
        string inPath, 
        string outPath, 
        Progress progress, 
        IAnalysis? inputInfo = null) {
        var before = inputInfo ?? await AnalyzeAsync(inPath) ?? Analysis.Empty;
        try {
            var inFile = await StorageFile.GetFileFromPathAsync(inPath);
            var outFile = await StorageFile.GetFileFromPathAsync(outPath);
            var clip = await MediaClip.CreateFromFileAsync(inFile);
            var duration = clip.OriginalDuration;
            progress.UpdateProcess(Progress.Id.COMPRESSING, duration);
            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            mTrimmingTask = composition.RenderToFileAsync(outFile, MediaTrimmingPreference.Fast, GetCompressEncodingProfile(clip));
            mTrimmingTask.Progress = async (ai, pi) => {
                progress.UpdateDuration(TimeSpan.FromMilliseconds(duration.TotalMicroseconds * pi / 100));
            };
            var r = await mTrimmingTask;
            if (r == TranscodeFailureReason.None) {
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
        IAnalysis? inputInfo=null) {
        var before = inputInfo ?? await AnalyzeAsync(inPath) ?? Analysis.Empty;
        try {
            var inFile = await StorageFile.GetFileFromPathAsync(inPath);
            var outFile = await StorageFile.GetFileFromPathAsync(outPath);
            var clip = await MediaClip.CreateFromFileAsync(inFile);
            clip.TrimTimeFromStart = range.StartAsTimeSpan;
            clip.TrimTimeFromEnd = range.TrueEndAsTimeSpan((ulong)Math.Round(clip.OriginalDuration.TotalMilliseconds));
            var duration = clip.TrimTimeFromEnd - clip.TrimTimeFromStart;
            if (progress.TotalDuration.Ticks==0) {
                progress.UpdateProcess(Progress.Id.EXTRACTING, duration);
            }

            var composition = new MediaComposition();
            composition.Clips.Add(clip);
            mTrimmingTask = composition.RenderToFileAsync(outFile, MediaTrimmingPreference.Fast, GetCopyEncodingProfile(clip));
            mTrimmingTask.Progress = async (ai, pi) => {
                progress.UpdateDuration(TimeSpan.FromMilliseconds(duration.TotalMicroseconds * pi / 100));
            };
            var r = await mTrimmingTask;
            if (r == TranscodeFailureReason.None) {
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
        List<string> files, string outPath, 
        bool compress, 
        Progress progress) {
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
            var outFile = await StorageFile.GetFileFromPathAsync(outPath);
            mTrimmingTask = composition.RenderToFileAsync(outFile, MediaTrimmingPreference.Fast, GetCompressEncodingProfile(composition.Clips[0]));
            mTrimmingTask.Progress = async (ai, pi) => {
                progress.UpdateDuration(TimeSpan.FromMilliseconds(duration.TotalMicroseconds * pi / 100));
            };
            var r = await mTrimmingTask;
            if (r == TranscodeFailureReason.None) {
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
