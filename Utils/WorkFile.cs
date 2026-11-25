using System;
using System.Collections.Generic;
using System.Text;

namespace io.github.toyota32k.BooLib.Utils; 
public class WorkFile: IDisposable {
    public string Path { get; }

    private WorkFile(string path) {
        Path = path;
    }
    public void Dispose() {
        FileUtil.SafeDelete(Path);
    }

    public static WorkFile CreateInTempDir(string refName, string extension) {
        var tempPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), refName + extension);
        if (System.IO.File.Exists(tempPath)) {
            FileUtil.SafeDelete(tempPath);
        }
        return new WorkFile(tempPath);
    }

    public static WorkFile CreateInSameDirWith(string referenceFilePath, string suffix="_tmp") { 
        var fileName = System.IO.Path.GetFileNameWithoutExtension(referenceFilePath);
        var ext = System.IO.Path.GetExtension(referenceFilePath);
        var dir = System.IO.Path.GetDirectoryName(referenceFilePath);
        if (dir == null) {
            return CreateInTempDir(fileName, ext);
        }
        var newPath = System.IO.Path.Combine(dir, fileName + suffix + ext);
        if (System.IO.File.Exists(newPath)) {
            FileUtil.SafeDelete(newPath);
        }
        return new WorkFile(newPath);
    }

    public static WorkFile CreateTempFile(bool inSameDir, string referenceFilePath, string suffix="-tmp", bool overwriteIfExists=true) {
        var refFileName = System.IO.Path.GetFileNameWithoutExtension(referenceFilePath);
        var ext = System.IO.Path.GetExtension(referenceFilePath);
        var fileName = refFileName + suffix + ext;
        var dir = System.IO.Path.GetDirectoryName(referenceFilePath);
        if (!inSameDir || dir==null) {
            dir = System.IO.Path.GetTempPath();
        } else {
            if (suffix.IsEmpty()) {
                suffix = "-tmp";    // refファイルと同一フォルダに作る場合に、同名だと困る。
            }
        }
        var tempPath = System.IO.Path.Combine(dir, fileName);
        int retry = 0;
        while (System.IO.File.Exists(tempPath)) {
            if (overwriteIfExists) {
                FileUtil.SafeDelete(tempPath);
                break;
            }
            else {
                retry++;
                tempPath = $"{refFileName}{suffix}({retry}){ext}";
            }
        }
        return new WorkFile(tempPath);
    }
}
