using FFMpegCore;
using FFMpegCore.Enums;
using io.github.toyota32k.BooLib.Utils;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage;

namespace io.github.toyota32k.BooLib.Media;

public class GGConverter : IMediaConverter {
    public UtLog Logger { get; } = MediaProcessor.Logger;
    public int MaxLengthInPixel { get; set; } = GGConfig.MaxLengthInPixel;    // 長辺の最大値
    public double MaxFrameRate { get; set; } = GGConfig.MaxFrameRate;
    public int CRF { get; set; } = GGConfig.CRF;                         // 圧縮率
    public VideoCodecOption PreferCodec { get; set; } = VideoCodecOption.NoChange;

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
                return new Size(MaxLengthInPixel, -1);
            }
        }
        else {
            if (video.Height > MaxLengthInPixel) {
                return new Size(-1, MaxLengthInPixel);
            }
        }
        return null;
    }

    private double calcFrameRateForCompress(IAnalysis inputInfo) {
        var video = inputInfo.Video;
        if (video.IsEmpty) {
            return 0;
        }
        if (video.FrameRate > (double)MaxFrameRate) {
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

    /**
     * 動画ファイル圧縮用Argumentの生成
     */
    public FFMpegArgumentProcessor CompressArguments(string inPath, string outPath, Progress progress, IAnalysis inputInfo) {
        GGConfig.Configure();
        Size? size = calcVideoSizeForCompress(inputInfo);
        double frameRate = calcFrameRateForCompress(inputInfo);
        var duration = inputInfo.Duration;
        progress.UpdateProcess(Progress.Id.COMPRESSING, duration);

        return FFMpegArguments
            .FromFileInput(inPath)
            .OutputToFile(outPath, overwrite: false, options => {
                if (size.HasValue) {
                    options
                    .WithVideoFilters(filter => {
                        filter
                        .Scale(size.Value);
                    });
                }
                if (frameRate > 0) {
                    options
                    .WithFramerate(frameRate);
                }
                if (PreferCodec!=VideoCodecOption.NoChange) {
                    var vcodec = PreferCodec switch {
                        VideoCodecOption.H265 => VideoCodec.LibX265,
                        _ => VideoCodec.LibX264
                    };
                    options.WithVideoCodec(vcodec);
                }
                options
                .WithConstantRateFactor(CRF)
                .WithFastStart()
                ;
            })
            .NotifyOnProgress(s => {
                progress.UpdateDuration(s);
            })
            .Apply(it => {
                Logger.Info(it.Arguments);
            });

    }

    public async Task<IConvertResult> CompressAsync(
        string inPath,                  // 入力ファイル
        string outPath,                 // 出力ファイル
        Progress progress,           // 進捗コールバック
        IAnalysis? inputInfo = null) {  // 入力ファイル情報 (optional)
        GGConfig.Configure();
        if (inputInfo == null) {
            inputInfo = await GGAnalyzer.AnalyzeAsync(inPath);
        }
        try {
            await CompressArguments(inPath, outPath, progress, inputInfo)
                .CancellableThrough(out mCancelAction)
                .ProcessAsynchronously();
            return ConvertResult.Success(inputInfo, await GGAnalyzer.AnalyzeAsync(outPath));
        }
        catch (Exception e) {
            return ConvertResult.Error(e, inputInfo);
        }
        finally {
            mCancelAction = null;
        }
    }

    #endregion // Compression

    #region Extraction

    private FFMpegArgumentProcessor ExtractArguments(string inPath, string outPath, PlayRange range, ExtractOption extractOption, Progress progress, IAnalysis inputInfo) {
        if (progress.TotalDuration.Ticks==0) {
            progress.UpdateProcess(Progress.Id.SPLITTING, inputInfo.Duration);
        }
        var initial = progress.CurrentDuration;
        return FFMpegArguments
                .FromFileInput(inPath, verifyExists: true, (options) => {
                    options.Seek(TimeSpan.FromMilliseconds(range.Start));
                    if (range.End != 0 && range.End > range.Start) {
                        options.WithDuration(TimeSpan.FromMilliseconds(range.End - range.Start));
                    }
                })
                .OutputToFile(outPath, overwrite: true, (options) => {
                    switch (extractOption) {
                        case ExtractOption.QUICK:
                            options.CopyChannel();
                            break;
                        case ExtractOption.ACCURATE_COMPRESS:
                            Size? size = calcVideoSizeForCompress(inputInfo);
                            if (size.HasValue) {
                                options
                                .WithVideoFilters(filter => {
                                    filter
                                    .Scale(size.Value);
                                });
                            }
                            double frameRate = calcFrameRateForCompress(inputInfo);
                            if (frameRate > 0) {
                                options
                                .WithFramerate(frameRate);
                            }
                            options
                            .WithConstantRateFactor(CRF)
                            .WithFastStart();
                            break;
                        default:    // ExtractOption.ACCURATE
                            break;
                    }
                    if (extractOption!=ExtractOption.QUICK && PreferCodec != VideoCodecOption.NoChange) {
                        var vcodec = PreferCodec switch {
                            VideoCodecOption.H265 => VideoCodec.LibX265,
                            _ => VideoCodec.LibX264
                        };
                        options.WithVideoCodec(vcodec);
                    }
                })
                .NotifyOnProgress(ts => {
                    Logger.Debug($"ts={TimeSpanText(ts)} range={TimeSpanText(range.StartAsTimeSpan)} - {TimeSpanText(range.TrueSpanAsTimeSpan(inputInfo.Duration))}");
                    progress.UpdateDuration(initial + ts);
                })
                .Apply(it => {
                    Logger.Info(it.Arguments);
                });
    }

    public async Task<IConvertResult> ExtractAsync(
        string inPath,                      // 入力ファイル
        string outPath,                     // 出力ファイル
        PlayRange range,                    // 抽出範囲
        ExtractOption extractOption,        // 抽出オプション（QUICK/ACCURATE/ACCURATE_COMPRESS）
        Progress progress,               // 進捗通知用コールバック
        IAnalysis? inputInfo = null) {      // 入力ファイルの解析情報 (optional)
        if (inputInfo == null) {
            inputInfo = GGAnalyzer.Analyze(inPath);
        }
        try {
            await ExtractArguments(inPath, outPath, range, extractOption, progress, inputInfo)
                .CancellableThrough(out mCancelAction)
                .ProcessAsynchronously();
            return ConvertResult.Success(inputInfo, GGAnalyzer.Analyze(outPath));
        }
        catch (Exception e) {
            FileUtil.SafeDelete(outPath);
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
        return FFMpegArguments.FromDemuxConcatInput(files)
            .OutputToFile(outPath, overwrite: true, (options) => {
                if (!compress) {
                    options.CopyChannel();
                }
                else {
                    if (PreferCodec != VideoCodecOption.NoChange) {
                        var vcodec = PreferCodec switch {
                            VideoCodecOption.H265 => VideoCodec.LibX265,
                            _ => VideoCodec.LibX264
                        };
                        options.WithVideoCodec(vcodec);
                    }
                    var inputInfo = GGAnalyzer.Analyze(files[0]);
                    Size? size = calcVideoSizeForCompress(inputInfo);
                    if (size.HasValue) {
                        options.WithVideoFilters(filter => {
                            filter
                            .Scale(size.Value);
                        });
                    }
                    double frameRate = calcFrameRateForCompress(inputInfo);
                    if (frameRate > 0) {
                        options.WithFramerate(frameRate);
                    }
                    options.WithFastStart();
                }
            })
            .NotifyOnProgress((TimeSpan s) => {
                progress.UpdateDuration(s);
            })
            .Apply(it => {
                Debug.WriteLine(it.Arguments);
            });
    }

    public async Task<IConvertResult> CombineAsync(List<string> files, string outPath, bool compress, Progress progress) {
        try {
            var totalDuration = new TimeSpan();
            foreach (var file in files) {
                totalDuration += await ConvUtil.GetDurationAsync(file);
            }

            await CombineArguments(files, outPath, compress, progress, totalDuration)
                .CancellableThrough(out mCancelAction)
                .ProcessAsynchronously();
            return ConvertResult.Success(Analysis.Empty, GGAnalyzer.Analyze(outPath));
        }
        catch (Exception e) {
            FileUtil.SafeDelete(outPath);
            return ConvertResult.Error(e, GGAnalyzer.Analyze(outPath));
        }
        finally {
            mCancelAction = null;
        }
    }

    #endregion

    //#region Trimming with Ranges

    //public ConvertResult Trimming(
    //    string inPath,                      // 入力ファイル
    //    string outPath,                     // 出力ファイル
    //    List<PlayRange> ranges,             // 有効再生範囲の配列
    //    ExtractOption extractOption,        // 抽出オプション
    //    IMPProgress progress,               // 進捗コールバック
    //    IAnalysis? inputInfo=null) {        // 入力ファイル情報（optional)
    //    GGConfig.Configure();
    //    if (inputInfo == null) {
    //        inputInfo = GGAnalyzer.Analyze(inPath);
    //    }
    //    if (ranges.Count == 0) {
    //        return ConvertResult.Error(new Exception("No range specified"), inputInfo);
    //    }
    //    if (ranges.Count == 1) {
    //        ConvUtil.ProgressProcess(progress, MPProcessId.TRIMMING);
    //        return Extract(inPath, outPath, ranges[0], extractOption, progress, TimeSpan.Zero, TimeSpan.FromMilliseconds(ranges[0].TrueSpan((ulong)(Math.Round(inputInfo.Duration.TotalMilliseconds)))), inputInfo);
    //    }

    //    var totalDuration = TimeSpan.FromMilliseconds(ranges.Aggregate((ulong)0, (sum, range) => sum + range.TrueSpan((ulong)(Math.Round(inputInfo.Duration.TotalMilliseconds)))));
    //    var tempFiles = new List<string>();
    //    try {
    //        // PlayRange毎にファイルを分割
    //        ConvUtil.ProgressProcess(progress, MPProcessId.SPLITTING);
    //        TimeSpan initial = TimeSpan.Zero;
    //        for (int i = 0; i < ranges.Count; i++) {
    //            var tempPath = ConvUtil.TempPathFrom(outPath, i);
    //            tempFiles.Add(tempPath);
    //            var range = ranges[i];
    //            if (!Extract(inPath, tempPath, range, extractOption, progress, initial, totalDuration, inputInfo).Result) {
    //                throw new Exception($"Failed to split {i}");
    //            }
    //            initial += TimeSpan.FromMilliseconds(range.TrueSpan((ulong)(Math.Round(inputInfo.Duration.TotalMilliseconds))));
    //            //CountProgress("Splitting:", progress, i + 1, ranges.Count);
    //        }

    //        // 分割したファイルを結合
    //        var combineResult = Combine(tempFiles, outPath, progress, totalDuration);
    //        if (!combineResult.Result) {
    //            throw new Exception("Failed to combine files.");
    //        }

    //        ConvUtil.ProgressProcess(progress, MPProcessId.DISPOSING, 100, "Completed.");
    //        return ConvertResult.Success(inputInfo, combineResult.After);
    //    }
    //    catch (Exception e) {
    //        ConvUtil.ProgressProcess(progress, MPProcessId.DISPOSING, 0, "Failed.");
    //        FileUtil.SafeDelete(outPath);
    //        return ConvertResult.Error(e, inputInfo);
    //    }
    //    finally {
    //        foreach (var file in tempFiles) {
    //            FileUtil.SafeDelete(file);
    //        }
    //    }
    //}
    //public async Task<ConvertResult> TrimmingAsync(string inPath, string outPath, List<PlayRange> ranges, ExtractOption extractOption, IMPProgress progress, IAnalysis inputInfo) {
    //    GGConfig.Configure();
    //    if (inputInfo == null) {
    //        inputInfo = GGAnalyzer.Analyze(inPath);
    //    }
    //    if (ranges.Count == 0) {
    //        return ConvertResult.Error(new Exception("No range specified"), inputInfo);
    //    }
    //    if (ranges.Count == 1) {
    //        ConvUtil.ProgressProcess(progress, MPProcessId.TRIMMING);
    //        return await ExtractAsync(inPath, outPath, ranges[0], extractOption, progress, TimeSpan.Zero, TimeSpan.FromMilliseconds(ranges[0].TrueSpan((ulong)(Math.Round(inputInfo.Duration.TotalMilliseconds)))), inputInfo);
    //    }

    //    var totalDuration = TimeSpan.FromMilliseconds(ranges.Aggregate((ulong)0, (sum, range) => sum + range.TrueSpan((ulong)(Math.Round(inputInfo.Duration.TotalMilliseconds)))));
    //    var tempFiles = new List<string>();
    //    try {
    //        // PlayRange毎にファイルを分割
    //        ConvUtil.ProgressProcess(progress, MPProcessId.SPLITTING);
    //        TimeSpan initial = TimeSpan.Zero;
    //        for (int i = 0; i < ranges.Count; i++) {
    //            var tempPath = ConvUtil.TempPathFrom(outPath, i);
    //            tempFiles.Add(tempPath);
    //            var range = ranges[i];
    //            if (!(await ExtractAsync(inPath, tempPath, range, extractOption, progress, initial, totalDuration, inputInfo)).Result) {
    //                throw new Exception($"Failed to split {i}");
    //            }
    //            initial += range.TrueSpanAsTimeSpan((ulong)Math.Round(inputInfo.Duration.TotalMilliseconds));
    //            // CountProgress("Splitting:", progress, i + 1, ranges.Count);
    //        }

    //        // 分割したファイルを結合
    //        var combineResult = await CombineAsync(tempFiles, outPath, progress, totalDuration);
    //        if (!combineResult.Result) {
    //            throw new Exception("Failed to combine files.");
    //        }

    //        ConvUtil.ProgressProcess(progress, MPProcessId.DISPOSING, 100, "Completed.");
    //        return ConvertResult.Success(inputInfo, combineResult.After);
    //    }
    //    catch (Exception e) {
    //        ConvUtil.ProgressProcess(progress, MPProcessId.DISPOSING, 0, "Failed.");
    //        FileUtil.SafeDelete(outPath);
    //        return ConvertResult.Error(e, inputInfo);
    //    }
    //    finally {
    //        foreach (var file in tempFiles) {
    //            FileUtil.SafeDelete(file);
    //        }
    //    }
    //}
    //#endregion
}

