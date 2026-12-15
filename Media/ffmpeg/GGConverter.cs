using FFMpegCore;
using FFMpegCore.Arguments;
using FFMpegCore.Enums;
using io.github.toyota32k.BooLib.Media.ffmpeg;
using io.github.toyota32k.BooLib.Utils;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace io.github.toyota32k.BooLib.Media;

public class GGConverter : IMediaConverter {
    private readonly UtLog Logger = new UtLog("GGConverter");
    public int MaxLengthInPixel { get; set; } = GGConfig.MaxLengthInPixel;    // 長辺の最大値
    public int MaxFrameRate { get; set; } = GGConfig.MaxFrameRate;
    public BitrateDirective MaxBitRate { get; set; } = BitrateDirective.Default; // FFMpeg では使用しない（画質はCRFで指定）
    public int CRF { get; set; } = GGConfig.CRF;                         // 圧縮率
    public VideoCodecOption PreferCodec { get; set; } = VideoCodecOption.NoChange;
    public Rotation Rotation { get; set; } = Rotation.RotateZero;

    #region Utilities

    /**
     * MAX_LENGTHに収まる映像サイズを計算する。
     * @return -vf scale用のSize /すでにMAX_LENGTH以下なら null
     */
    private Size? calcVideoSizeForCompress(IAnalysis inputInfo) {
        var video = inputInfo.Video;
        if (video.IsEmpty) {
            return null;
        }

        if (video.Width > video.Height) {
            if (video.Width > MaxLengthInPixel) {
                return new Size(MaxLengthInPixel, -2);
            }
        }
        else {
            if (video.Height > MaxLengthInPixel) {
                return new Size(-4, MaxLengthInPixel);
            }
        }
        return null;
    }

    private double calcFrameRateForCompress(IAnalysis inputInfo) {
        var video = inputInfo.Video;
        if (video.IsEmpty) {
            return 0;
        }
        if (video.FrameRate > (double)MaxFrameRate*1.2) {
            // MaxFrameRateより20%以上大きければ
            return MaxFrameRate;
        }
        return 0;
    }

    private const double BITRATE_FACTOR = 2.0;  // 俺様が勝手に作ったパラメーターｗ
    private static int calcRecomendedBitRate(IAnalysis inputInfo, Size? newSize) {
        // 実験の結果、ピクセルあたりのビットレート、
        // bitRate / (width*height*frameRate/30)
        // が、2.0くらいにすれば、十分だったので、これを超える場合は無駄に大きいビットレートとして制限する。
        var video = inputInfo.Video;
        if (video == null) return 0;
        var recomended = BITRATE_FACTOR * video.Width * video.Height * video.FrameRate / 30;
        if (video.BitRate < recomended) return 0;
        if (newSize == null) return (int)recomended;
        return (int)(BITRATE_FACTOR * newSize.Value.Width * newSize.Value.Height * video.FrameRate / 30);
    }

    private static string TimeSpanText(TimeSpan ts) {
        return ts.ToString(@"hh\:mm\:ss");
    }
    #endregion  // Utilities

    #region Cancellation

    private Action? mCancelAction = null;

    public void Cancel() {
        mCancelAction?.Invoke();
        mCancelAction = null;
    }

    #endregion

    #region Analyze

    public async Task<IAnalysis?> AnalyzeAsync(string inPath) {
        return await GGAnalyzer.AnalyzeAsync(inPath);
    }
    #endregion


    #region Compression

    public class SaveMetadataArgument : IArgument {
        bool UseSecondaryPath = false;
        public SaveMetadataArgument(bool useSecondaryPath=false) {
            UseSecondaryPath = useSecondaryPath;
        }
        public string Text => !UseSecondaryPath
            ? "-map_metadata 0 -movflags +faststart+use_metadata_tags"
            : $"-map_metadata 1 -movflags +faststart+use_metadata_tags";
    }

    private SupportedCodec ResolveCodec(VideoCodecOption codec, IAnalysis? inputInfo) {
        return codec switch {
            VideoCodecOption.H264 => SupportedCodec.AVC,
            VideoCodecOption.H265 => SupportedCodec.HEVC,
            _ => inputInfo?.Video.CodecName.Contains("HEVC", StringComparison.OrdinalIgnoreCase)==true ? SupportedCodec.HEVC : SupportedCodec.AVC
        };
    }

    /**
     * 動画ファイル圧縮用Argumentの生成
     */
    public FFMpegArgumentProcessor CompressArguments(string inPath, string outPath, Progress progress, IAnalysis inputInfo) {
        GGConfig.Configure();
        Size? size = calcVideoSizeForCompress(inputInfo);
        double frameRate = calcFrameRateForCompress(inputInfo);
        var duration = inputInfo.Duration;
        progress.UpdateProcess(Progress.Id.COMPRESSING, duration);
        var encoder = GGEncoder.AvailableEncoders.FirstOrDefault(it=>it.Type!=EncoderVender.Software) ?? GGEncoder.Software;
        var codec = ResolveCodec(PreferCodec, inputInfo);

        return FFMpegArguments
            .FromFileInput(inPath)
            .OutputToFile(outPath, overwrite: true, options => {
                if (size.HasValue||!Rotation.IsZero) {
                    options
                    .WithVideoFilters(filter => {
                        if (size.HasValue) {
                            filter.Scale(size.Value);
                        }
                        if (!Rotation.IsZero) {
                            filter.WithRotation(Rotation);
                        }
                    });
                }
                if (frameRate > 0) {
                    options
                    .WithFramerate(frameRate);
                }
                //if (PreferCodec!=VideoCodecOption.NoChange) {
                //    var vcodec = PreferCodec switch {
                //        VideoCodecOption.H265 => VideoCodec.LibX265,
                //        _ => VideoCodec.LibX264
                //    };
                //    options.WithVideoCodec(vcodec);
                //}
                options
                .WithGGEncoder(encoder, codec, CRF)
                //.WithConstantRateFactor(CRF)
                //.WithFastStart()      // SaveMetadataArgumentに含まれる
                .WithArgument(new SaveMetadataArgument())
                ;
            })
            .NotifyOnProgress(s => {
                progress.UpdateDuration(s);
            })
            .Apply(it => {
                Logger.Info("ffmpeg "+ it.Arguments);
            });

    }

    public async Task<IConvertResult> CompressAsync(
        string inPath,                                  // 入力ファイル
        string outPath,                                 // 出力ファイル
        Progress progress,                              // 進捗コールバック
        CancellationToken? cancellationToken = null,    // キャンセル用トークン
        IAnalysis? inputInfo = null) {                  // 入力ファイル情報 (optional)
        GGConfig.Configure();
        if (inputInfo == null) {
            inputInfo = await GGAnalyzer.AnalyzeAsync(inPath);
        }
        try {
            cancellationToken?.Register(Cancel);
            await CompressArguments(inPath, outPath, progress, inputInfo)
                .CancellableThrough(out mCancelAction)
                .ProcessAsynchronously();
            //await VerifyOutput(outPath);
            return ConvertResult.Success(inputInfo, await GGAnalyzer.AnalyzeAsync(outPath));
        }
        catch (Exception e) {
            if (!FileUtil.IsSameFile(outPath, inPath)) {    // inPathを消してしまわないように
                FileUtil.SafeDelete(outPath);
            }
            return ConvertResult.Error(e, inputInfo);
        }
        finally {
            mCancelAction = null;
        }
    }

    #endregion // Compression

    #region Extraction

    private FFMpegArgumentProcessor ExtractArguments(string inPath, string outPath, PlayRange range, ExtractOption extractOption, Progress progress, IAnalysis inputInfo) {
        if (progress.TotalDuration==TimeSpan.Zero) {
            progress.UpdateProcess(Progress.Id.SPLITTING, inputInfo.Duration);
        }
        var initial = progress.CurrentDuration;
        var encoder = GGEncoder.BestEncoder;
        var codec = ResolveCodec(PreferCodec, inputInfo);
        return FFMpegArguments
                .FromFileInput(inPath, verifyExists: true, (options) => {
                    options.Seek(TimeSpan.FromMilliseconds(range.Start));
                    //if (range.End != 0 && range.End > range.Start) {
                    //    options.WithDuration(TimeSpan.FromMilliseconds(range.End - range.Start));
                    //}
                })
                .OutputToFile(outPath, overwrite: true, (options) => {
                    if (range.End != 0 && range.End > range.Start) {
                        options.WithDuration(TimeSpan.FromMilliseconds(range.End - range.Start));
                    }

                    switch (extractOption) {
                        case ExtractOption.QUICK:
                            options
                            .CopyChannel(Channel.Both);
                            break;

                        case ExtractOption.TRANSCODE:
                        default:
                            Size? size = calcVideoSizeForCompress(inputInfo);
                            if (size.HasValue||!Rotation.IsZero) {
                                options
                                .WithVideoFilters(filter => {
                                    if (size.HasValue) {
                                        filter.Scale(size.Value);
                                    }
                                    if (!Rotation.IsZero) {
                                        filter.WithRotation(Rotation);
                                    }
                                });
                            }
                            double frameRate = calcFrameRateForCompress(inputInfo);
                            if (frameRate > 0) {
                                options
                                .WithFramerate(frameRate);
                            }
                            options
                            .WithConstantRateFactor(CRF)
                            .WithSpeedPreset(Speed.Fast)
                            .CopyChannel(Channel.Audio);
                            break;
                        //default:    // ExtractOption.ACCURATE
                        //    options.WithSpeedPreset(Speed.Fast);
                        //    options.CopyChannel(Channel.Audio);
                        //    break;
                    }
                    options
                    //.WithFastStart()  SaveMetadataArgumentに含まれる
                    .WithArgument(new SaveMetadataArgument());
                    
                    if (extractOption!=ExtractOption.QUICK && PreferCodec != VideoCodecOption.NoChange) {
                        var encoder = GGEncoder.BestEncoder;
                        var codec = ResolveCodec(PreferCodec, inputInfo);
                        options.WithGGEncoder(encoder, codec, CRF);
                    }
                })
                .NotifyOnProgress(ts => {
                    Logger.Debug($"ts={TimeSpanText(ts)} range={TimeSpanText(range.StartAsTimeSpan)} - {TimeSpanText(range.TrueSpanAsTimeSpan(inputInfo.Duration))}");
                    progress.UpdateDuration(initial + ts);
                })
                .Apply(it => {
                    Logger.Info("ffmpeg " + it.Arguments);
                });
    }

    public async Task<IConvertResult> ExtractAsync(
        string inPath,                                  // 入力ファイル
        string outPath,                                 // 出力ファイル
        PlayRange range,                                // 抽出範囲
        ExtractOption extractOption,                    // 抽出オプション（QUICK/ACCURATE/ACCURATE_COMPRESS）
        Progress progress,                              // 進捗通知用コールバック
        CancellationToken? cancellationToken = null,    // キャンセル用トークン
        IAnalysis? inputInfo = null) {                  // 入力ファイルの解析情報 (optional)
        if (inputInfo == null) {
            inputInfo = GGAnalyzer.Analyze(inPath);
        }
        try {
            cancellationToken?.Register(Cancel);
            await ExtractArguments(inPath, outPath, range, extractOption, progress, inputInfo)
                .CancellableThrough(out mCancelAction)
                .ProcessAsynchronously();
            //await VerifyOutput(outPath);
            return ConvertResult.Success(inputInfo, GGAnalyzer.Analyze(outPath));
        }
        catch (Exception e) {
            if (!FileUtil.IsSameFile(outPath, inPath)) {    // inPathを消してしまわないように
                FileUtil.SafeDelete(outPath);
            }
            return ConvertResult.Error(e, inputInfo);
        }
        finally {
            mCancelAction = null;
        }
    }

    #endregion

    #region Combination

    private FFMpegArgumentProcessor CombineArguments(List<string> files, string outPath, bool compress, Progress progress, TimeSpan totalDuration) {
        progress.UpdateProcess(Progress.Id.COMBINING, totalDuration);
        return FFMpegArguments
            .FromDemuxConcatInput(files)
            .AddFileInput(files[0])         // メタデータ用の入力
            .OutputToFile(outPath, overwrite: true, (options) => {
                if (!compress) {
                    options.CopyChannel();
                }
                else {
                    if (PreferCodec != VideoCodecOption.NoChange) {
                        var encoder = GGEncoder.BestEncoder;
                        var codec = ResolveCodec(PreferCodec, null);
                        options.WithGGEncoder(encoder, codec, CRF);
                    }
                    var inputInfo = GGAnalyzer.Analyze(files[0]);
                    Size? size = calcVideoSizeForCompress(inputInfo);
                    if (size.HasValue||!Rotation.IsZero) {
                        options.WithVideoFilters(filter => {
                            if (size.HasValue) {
                                filter.Scale(size.Value);
                            }
                            if (!Rotation.IsZero) {
                                filter.WithRotation(Rotation);
                            }
                        });
                    }
                    double frameRate = calcFrameRateForCompress(inputInfo);
                    if (frameRate > 0) {
                        options.WithFramerate(frameRate);
                    }
                    options
                    //.WithFastStart()  SaveMetadataArgumentに含まれる
                    .WithCustomArgument("-map 0")                       // 映像・音声は concat 入力からだけ取る
                    .WithArgument(new SaveMetadataArgument(useSecondaryPath: true));

                }
            })
            .NotifyOnProgress((TimeSpan s) => {
                progress.UpdateDuration(s);
            })
            .Apply(it => {
                Logger.Info("ffmpeg " + it.Arguments);
            });
    }

    public async Task<IConvertResult> CombineAsync(
        List<string> files,                         // 入力ファイルリスト
        string outPath,                             // 出力ファイル
        bool compress,                              // 圧縮するかどうか
        Progress progress,                          // 進捗通知用コールバック
        CancellationToken? cancellationToken = null // キャンセル用トークン
        ) {
        try {
            cancellationToken?.Register(Cancel);
            var totalDuration = new TimeSpan();
            Logger.Info("Combining files:");
            foreach (var file in files) {
                Logger.Info(" - " + file);
                totalDuration += await ConvUtil.GetDurationAsync(file);
            }

            await CombineArguments(files, outPath, compress, progress, totalDuration)
                .CancellableThrough(out mCancelAction)
                .ProcessAsynchronously();
            //await VerifyOutput(outPath);
            return ConvertResult.Success(Analysis.Empty, GGAnalyzer.Analyze(outPath));
        }
        catch (Exception e) {
            FileUtil.SafeDelete(outPath);
            return ConvertResult.Error(e, Analysis.Empty);
        }
        finally {
            mCancelAction = null;
        }
    }

    //async Task VerifyOutput(string outPath) {
    //    var fs = new FastStart() { RemoveFreeAtom = false };
    //    var file = File.OpenRead(outPath);
    //    if (await fs.Check(file)) {
    //        Logger.Error("Output file is not optimized for streaming: " + outPath);
    //    }
    //}

    #endregion
}

