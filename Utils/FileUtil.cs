using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Storage;

namespace io.github.toyota32k.BooLib.Utils;

public static class FileUtil {
    private static readonly UtLog Logger = new UtLog("FileUtil");

    public static async Task MoveItemsInFolder(string src, string dst) {
        await Task.Run(async () => {
            if(!Path.Exists(dst)) {
                Directory.CreateDirectory(dst);
            }
            foreach(var file in Directory.GetFiles(src)) {
                var name = Path.GetFileName(file);
                var dstPath = Path.Combine(dst, name);
                File.Move(file, dst);
            }
            foreach(var dir in Directory.GetDirectories(src)) {
                var name = Path.GetFileName(dir);
                var dstPath = Path.Combine(dst, name);
                await MoveItemsInFolder(dir, dstPath);
                Directory.Delete(dir, true);
            }
        });
    }
    public static async Task CopyItemsInFolder(string src, string dst, bool overrite=false) {
        await Task.Run(async () => {
            if (!Path.Exists(dst)) {
                Directory.CreateDirectory(dst);
            }
            foreach (var file in Directory.GetFiles(src)) {
                var name = Path.GetFileName(file);
                var dstPath = Path.Combine(dst, name);
                File.Copy(file, dstPath, overrite);
            }
            foreach (var dir in Directory.GetDirectories(src)) {
                var name = Path.GetFileName(dir);
                var dstPath = Path.Combine(dst, name);
                await CopyItemsInFolder(dir, dstPath, overrite);
            }
        });
    }

    public static bool IsSameFile(string path1, string path2) {
        var fileInfo1 = new FileInfo(path1);
        var fileInfo2 = new FileInfo(path2);

        // フルパスで比較（Windowsは大文字小文字を区別しない）
        return string.Equals(
            fileInfo1.FullName,
            fileInfo2.FullName,
            StringComparison.OrdinalIgnoreCase
        );
    }

    public static bool IsSameDirectory(string path1, string path2) {
        var dir1 = new DirectoryInfo(path1);
        var dir2 = new DirectoryInfo(path2);
        return string.Equals(
            dir1.FullName.TrimEnd(Path.DirectorySeparatorChar),
            dir2.FullName.TrimEnd(Path.DirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase
        );
    }

    public static async Task DeleteFolder(string path) {
        if (!Directory.Exists(path)) {
            return; // 最初から存在しない
        }

        async Task delete(string path) {
            foreach (var file in Directory.GetFiles(path)) {
                var name = Path.GetFileName(file);
                var dstPath = Path.Combine(path, name);
                File.Delete(dstPath);
            }
            foreach (var dir in Directory.GetDirectories(path)) {
                var name = Path.GetFileName(dir);
                var dstPath = Path.Combine(path, name);
                await delete(dstPath);
            }
        }

        await Task.Run(async () => {
            await delete(path);
        });
    }

    public static bool IsFolderEmpty(string path) {
        return !Directory.EnumerateFileSystemEntries(path).Any();
    }


    public static async Task MoveItemsInFolder(StorageFolder src,  StorageFolder dst) { 
        foreach(var file in await src.GetFilesAsync()) {
            await file.MoveAsync(dst);
        }
        foreach (var dir in await src.GetFoldersAsync()) {
            var sub = await dst.CreateFolderAsync(dir.Name);
            await MoveItemsInFolder(dir, sub);
            await dir.DeleteAsync(StorageDeleteOption.PermanentDelete);
        }
    }

    public static async Task CopyItemsInFolder(StorageFolder src, StorageFolder dst) {
        foreach (var file in await src.GetFilesAsync()) {
            await file.CopyAsync(dst);
        }
        foreach (var dir in await src.GetFoldersAsync()) {
            var sub = await dst.CreateFolderAsync(dir.Name);
            await CopyItemsInFolder(dir, sub);
        }
    }

    public static async Task<bool> IsEmpty(this StorageFolder folder) {
        return (await folder.GetItemsAsync()).Count == 0;
    }

    public static bool SafeDelete(string outFilePath) {
        try {
            File.Delete(outFilePath);
            return true;
        } catch {
            return false;
        }
    }
    public static string SafeNameOf(string name) {
        // ファイル名に使えない文字を取得
        string invalidChars = new string(Path.GetInvalidFileNameChars());

        // ファイル名に使えない文字と、それに対応する全角文字の辞書を作成
        Dictionary<char, char> replaceChars = new Dictionary<char, char>()
        {
            {'\\', '￥'},
            {'/', '／'},
            {':', '：'},
            {'*', '＊'},
            {'?', '？'},
            {'"', '”'},
            {'<', '＜'},
            {'>', '＞'},
            {'|', '｜'}
        };

        // 正規表現で置き換える
        Regex regex = new Regex($"[{Regex.Escape(invalidChars)}]");
        return regex.Replace(name, m => replaceChars[m.Value[0]].ToString());
    }

    public static bool CreateFolder(string path) {
        try {
            if (!Directory.Exists(path)) {
                Directory.CreateDirectory(path);
            }
            return true;
        } catch {
            return false;
        }
    }
    public static async Task<StorageFile> CreateStorageFile(string path, CreationCollisionOption option= CreationCollisionOption.ReplaceExisting) {
        var folderPath = Path.GetDirectoryName(path);
        var fileName = Path.GetFileName(path);
        var folder = await StorageFolder.GetFolderFromPathAsync(folderPath);
        return await folder.CreateFileAsync(fileName, CreationCollisionOption.ReplaceExisting);
    }

    public static bool OpenWithAssociatedApp(string filePath) {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) {
            return false;
        }

        try {
            var psi = new ProcessStartInfo {
                FileName = filePath,
                UseShellExecute = true, // 関連付けアプリで開くために必須
                WorkingDirectory = Path.GetDirectoryName(filePath) ?? string.Empty,
            };
            using var _ = Process.Start(psi);
            return true;
        }
        catch (Win32Exception ex) {
            // 関連付けアプリがない場合など
            Logger.Error(ex, $"Failed to open '{filePath}'");
            return false;
        }
    }

    public static bool SafeReplace(string source, string destination) {
        var backupFilePath = destination + ".bak";
        try {
            if (File.Exists(backupFilePath)) {
                File.Delete(backupFilePath);
            }
        } catch (Exception ex) {
            Logger.Error(ex, $"Failed to delete backup file '{backupFilePath}'");
            return false;
        }

        try {
            // バックアップを作成（destinationをリネーム）
            File.Move(destination, backupFilePath);
            // destinationをsourceで置き換える
            File.Move(source, destination);
            // ここまで成功したらバックアップを削除
            SafeDelete(backupFilePath);
            return true;
        }
        catch (Exception ex) {
            Logger.Error(ex, $"Failed to replace '{destination}' with '{source}'");
            // 元に戻す
            try {
                File.Copy(backupFilePath, destination, overwrite: true);
                SafeDelete(backupFilePath);
            } catch (Exception restoreEx) {
                Logger.Error(restoreEx, $"Failed to restore backup file '{backupFilePath}' to '{destination}'");
            }
            return false;
        }
    }

}
