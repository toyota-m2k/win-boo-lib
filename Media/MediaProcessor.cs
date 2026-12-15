using io.github.toyota32k.BooLib.Media.builtin;
using io.github.toyota32k.BooLib.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static io.github.toyota32k.BooLib.Media.builtin.FastStart;

namespace io.github.toyota32k.BooLib.Media;

public class MediaProcessor: IMediaConverter {
    private static readonly UtLog Logger = new UtLog("MediaProcessor");
    public IMediaConverter Converter { get; } // = GGConfig.UseFFMpeg ? new GGConverter() : new BuiltInConverter();
    public bool TempFileInSameDir { get; set; } = true;

    public static MediaProcessor SharedInstance {
        get {
            var ffmpeg = GGConfig.IsFFmpegAvailable;
            if (field!=null &&
                (ffmpeg && field.Converter is GGConverter ||
                !ffmpeg && field.Converter is BuiltInConverter)) {
                return field;
            }
            field = new MediaProcessor(ffmpeg);
            return field;
        }
    }

    public MediaProcessor(bool useFFMpeg) {
        Converter = useFFMpeg ? new GGConverter() : new BuiltInConverter();
    }

    #region IMediaConverter Properties

    public VideoCodecOption PreferCodec {
        get => Converter.PreferCodec;
        set { Converter.PreferCodec = value; }
    }
    public int MaxLengthInPixel {
        get => Converter.MaxLengthInPixel;
        set { Converter.MaxLengthInPixel = value; }
    }
    public int MaxFrameRate {
        get => Converter.MaxFrameRate;
        set { Converter.MaxFrameRate = value; }
    }
    public BitrateDirective MaxBitRate {
        get => Converter.MaxBitRate;
        set { Converter.MaxBitRate = value; }
    }
    public int CRF {
        get => Converter.CRF;
        set { Converter.CRF = value; }
    }

    public Rotation Rotation {
        get => Converter.Rotation;
        set { Converter.Rotation = value; }
    }

    #endregion

    #region Internals

    public class OutputStreamFactory : IOutputStreamFactory {
        private string outPath;
        private Stream? stream = null;
        public OutputStreamFactory(string path) {
            outPath = path;
        }

        public Stream Create() {
            stream = new FileStream(outPath, FileMode.Create, FileAccess.ReadWrite);
            return stream;
        }

        public void Delete() {
            stream?.Dispose();
            FileUtil.SafeDelete(outPath);
        }
    }

    private async Task<IConvertResult> CorrectResult(string outPath, IConvertResult r) {
        var lastAnalysis = await Converter.AnalyzeAsync(outPath);
        if (lastAnalysis != null) {
            return new ConvertResult(r.Result, r.Before, lastAnalysis, r.Exception);
        }
        else return r;
    }

    private async Task<IConvertResult> WithFastStart(string outPath, Func<string,Task<IConvertResult>> proc) {
        if (Converter is BuiltInConverter) {
            using (var tempFile = WorkFile.CreateTempFile(TempFileInSameDir, outPath)) {
                IConvertResult? r = null;
                try {
                    // まず tempFile を出力ファイルとして処理実行
                    r = await proc(tempFile.Path);
                    if (!r.Result) {
                        return r;   // error in converter
                    }
                    // FastStart実行 ...  入力：tempFile --> 出力：outPath 
                    var fs = new FastStart();
                    var outFactory = new OutputStreamFactory(outPath);
                    using var inStream = new FileStream(tempFile.Path, FileMode.Open, FileAccess.Read);
                    var fsr = await fs.Process(inStream, outFactory);
                    if (fsr) {
                        // FastStart成功： outPathに結果が入っている
                        return await CorrectResult(outPath, r);
                    }
                } catch (Exception e) {
                    Logger.Error(e);
                    if (r == null) {
                        return ConvertResult.Error(e, Analysis.Empty);
                    }
                }

                // 変換は成功したが FastStartできなかった（または、不要だった）
                // --> tempFile を outPath にコピー
                Debug.Assert(r.Result);
                try {
                    File.Move(tempFile.Path, outPath, overwrite: true);
                    return await CorrectResult(outPath, r);
                }
                catch (Exception e) {
                    Logger.Error(e);
                    return ConvertResult.Error(e, r.Before);
                }
            }
        } else {
            return await proc(outPath);
        }
    }

    #endregion

    #region IMediaConverter I/F (Raw Processing)

    public async Task<IAnalysis?> AnalyzeAsync(string inPath) {
        return await Converter.AnalyzeAsync(inPath);
    }

    public void Cancel() {
        Converter.Cancel();
    }


    public async Task<IConvertResult> CompressAsync(string inPath, string outPath, Progress progress, CancellationToken? cancellationToken = null, IAnalysis? inputInfo = null) {
        if (FileUtil.IsSameFile(inPath, outPath)) {
            return ConvertResult.Error(new ArgumentException("input path is equals to output path."), Analysis.Empty);
        }
        return await WithFastStart(outPath, (dstPath) => {
            return Converter.CompressAsync(inPath, dstPath, progress, cancellationToken, inputInfo);
        });
    }
    public async Task<IConvertResult> ExtractAsync(string inPath, string outPath, PlayRange range, ExtractOption option, Progress progress, CancellationToken? cancellationToken = null, IAnalysis? inputInfo = null) {
        if (FileUtil.IsSameFile(inPath, outPath)) {
            return ConvertResult.Error(new ArgumentException("input path is equals to output path."), Analysis.Empty);
        }
        if (option.FastStart) {
            return await WithFastStart(outPath, (dstPath) => {
                return Converter.ExtractAsync(inPath, dstPath, range, option, progress, cancellationToken, inputInfo);
            });
        }
        else {
            return await Converter.ExtractAsync(inPath, outPath, range, option, progress, cancellationToken, inputInfo);
        }
    }

    public Task<IConvertResult> CombineAsync(List<string> files, string outPath, bool compress, Progress progress, CancellationToken? cancellationToken = null) {
        return WithFastStart(outPath, (dstPath) => {
            return Converter.CombineAsync(files, dstPath, compress, progress, cancellationToken);
        });
    }

    #endregion

    #region Combinative Processing

    public async Task<List<IConvertResult>?> SplitAsync(
        string inPath,                                  // 入力ファイル
        List<string> outPaths,                          // 出力ファイル
        List<PlayRange> ranges,                         // 有効再生範囲の配列
        Progress progress,                              // 進捗コールバック
        CancellationToken cancellationToken,            // キャンセル用トークン
        IAnalysis? inputInfo = null) {                  // 入力ファイル情報（optional)
        if (ranges.Count!=outPaths.Count) {
            throw new ArgumentException("output file count mismatch");
        }
        if (inputInfo == null) {
            progress.UpdateProcess(Progress.Id.ANALYZING, null);
            inputInfo = await AnalyzeAsync(inPath) ?? Analysis.Empty;
        }
        if (ranges.Count == 1) {
            var r = await ExtractAsync(inPath, outPaths[0], ranges[0], ExtractOption.TRANSCODE, progress, cancellationToken, inputInfo);
            return [r];
        }
        var totalDuration = TimeSpan.FromMilliseconds(ranges.Aggregate((ulong)0, (sum, range) => sum + range.TrueSpan(inputInfo.Duration)));
        // PlayRange毎にファイルを分割
        progress.Reset(Progress.Id.SPLITTING, totalDuration, ranges.Count);
        TimeSpan initial = TimeSpan.Zero;
        List<IConvertResult> results = new(ranges.Count);
        for (int i = 0; i < ranges.Count; i++) {
            progress.UpdateCount(i + 1);
            var range = ranges[i];
            var r = await ExtractAsync(inPath, outPaths[i], range, ExtractOption.TRANSCODE, progress, cancellationToken, inputInfo);
            results[i] = r;
        }
        return results;
    }

    public async Task<IConvertResult> TrimmingAsync(
        string inPath,                                  // 入力ファイル
        string outPath,                                 // 出力ファイル
        List<PlayRange> ranges,                         // 有効再生範囲の配列
        Progress progress,                              // 進捗コールバック
        CancellationToken cancellationToken,            // キャンセル用トークン
        IAnalysis? inputInfo = null) {                  // 入力ファイル情報（optional)
        if (FileUtil.IsSameFile(inPath, outPath)) {
            return ConvertResult.Error(new ArgumentException("input path is equals to output path."), Analysis.Empty);
        }
        if (ranges.Count == 0) {
            return ConvertResult.Error(new Exception("No range specified"), inputInfo??Analysis.Empty);
        }
        if (inputInfo == null) {
            progress.UpdateProcess(Progress.Id.ANALYZING, null);
            inputInfo = await AnalyzeAsync(inPath) ?? Analysis.Empty;
        }
        if (ranges.Count == 1) {
            return await ExtractAsync(inPath, outPath, ranges[0], ExtractOption.TRANSCODE, progress, cancellationToken, inputInfo);
        }

        var totalDuration = TimeSpan.FromMilliseconds(ranges.Aggregate((ulong)0, (sum, range) => sum + range.TrueSpan(inputInfo.Duration)));
        var tempFiles = new DisposableCollection();
        try {
            // 各区間で再エンコードし、トリミングと変換を確定する。
            progress.Reset(Progress.Id.SPLITTING, totalDuration, ranges.Count);
            for (int i = 0; i < ranges.Count; i++) {
                if (cancellationToken.IsCancellationRequested) {
                    throw new OperationCanceledException();
                }
                progress.UpdateCount(i+1);
                var tempPath = WorkFile.CreateTempFile(false, outPath, $"-({i})");
                tempFiles.Add(tempPath);
                var range = ranges[i];
                if (!(await Converter.ExtractAsync(inPath, tempPath.Path, range, ExtractOption.TRANSCODE_NO_FASTSTART, progress, cancellationToken, inputInfo)).Result) {
                    throw new Exception($"Failed to split {i}");
                }
            }

            // 変換済みの区間をコピー結合する（対応するコンバーターの場合）。
            progress.Reset(Progress.Id.COMBINING, totalDuration, 0);
            if (cancellationToken.IsCancellationRequested) {
                throw new OperationCanceledException();
            }
            var combineResult = await CombineAsync(tempFiles.Disposables.Select(it=>((WorkFile)it).Path).ToList(), outPath, false, progress, cancellationToken);
            if (!combineResult.Result) {
                throw new Exception("Failed to combine files.");
            }

            return ConvertResult.Success(inputInfo, combineResult.After);
        }
        catch (Exception e) {
            FileUtil.SafeDelete(outPath);
            return ConvertResult.Error(e, inputInfo);
        }
        finally {
            tempFiles.Dispose();
        }
    }

    #endregion


}
