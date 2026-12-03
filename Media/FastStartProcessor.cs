using io.github.toyota32k.BooLib.Media.builtin;
using io.github.toyota32k.BooLib.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static io.github.toyota32k.BooLib.Media.MediaProcessor;

namespace io.github.toyota32k.BooLib.Media; 
public class FastStartProcessor {
    private readonly UtLog Logger = new UtLog("FastStartProcessor");
    public bool TempFileInSameDir { get; set; } = true;

    public Progress Progress { get; } = new Progress();
    public List<string> ErrorFiles { get; } = new List<string>();
    public List<string> Results { get; } = new List<string>();

    public void Refresh() {
        isCancelled = false;
        ErrorFiles.Clear();
        Results.Clear();
    }

    bool isCancelled = false;
    public void Cancel() {
        isCancelled = true;
    }

    public async Task<List<string>> Check(IList<string> files) {
        Refresh();
        Progress.Reset(Progress.Id.ANALYZING, TimeSpan.Zero, files.Count);
        var fs = new FastStart() { RemoveFreeAtom = false };
        foreach (var file in files) {
            try {
                Progress.UpdateCount(Progress.CurrentCount + 1);
                using var stream = System.IO.File.OpenRead(file);
                var r = await fs.Check(stream);
                if (r) {
                    Results.Add(file);
                }
                await Task.Delay(100);
            }
            catch (Exception e) {
                Logger.Error(e);
                ErrorFiles.Add(file);
            }
            if (isCancelled) {
                throw new OperationCanceledException();
            }
        }
        return Results.ToList();
    }

    public async Task<IList<string>> Convert(IList<(string inFile, string outFile)> files, Action<(string inFile, string outFile)>? onFileConverted=null) {
        Refresh();
        Progress.Reset(Progress.Id.OPTIMIZING, TimeSpan.Zero, files.Count);
        var fs = new FastStart() { RemoveFreeAtom = true };
        foreach (var file in files) {
            WorkFile? workFile = null;
            Progress.UpdateCount(Progress.CurrentCount + 1);
            try {
                var outFile = file.outFile;
                if (FileUtil.IsSameFile(file.inFile, file.outFile)) {
                    workFile = WorkFile.CreateTempFile(TempFileInSameDir, file.outFile);
                    outFile = workFile.Path;
                }
                using var stream = System.IO.File.OpenRead(file.inFile);
                if (await fs.Process(stream, new OutputStreamFactory(outFile))) {
                    if (workFile != null) {
                        File.Move(workFile.Path, file.outFile, overwrite: true);
                    }
                    Results.Add(file.outFile);
                    onFileConverted?.Invoke(file);
                }
            }
            catch (Exception e) {
                Logger.Error(e);
                ErrorFiles.Add(file.inFile);
            }
            finally {
                workFile?.Dispose();
            }
            if (isCancelled) {
                throw new OperationCanceledException();
            }
        }
        return Results.ToList();
    }
}
