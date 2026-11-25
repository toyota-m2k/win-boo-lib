using io.github.toyota32k.BooLib.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Windows.Storage;

namespace io.github.toyota32k.BooLib.Media; 
public static class ConvUtil {
    public static UtLog Logger => MediaProcessor.Logger;

    #region File Meta Info

    private const string PROP_DURATION = "System.Media.Duration";   // ulong (100ns 単位)
    public static async Task<TimeSpan> GetDurationAsync(string path) {
        try {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var props = await file.Properties.RetrievePropertiesAsync([PROP_DURATION]);
            if (props.TryGetValue(PROP_DURATION, out var v) && v is ulong ticks && ticks > 0) {
                return TimeSpan.FromTicks((long)ticks);
            }
        }
        catch (Exception e) {
            Logger.Error(e);
        }
        return new TimeSpan();
    }

    #endregion

    #region Temp File

    //public static string TempPathFrom(string path, int num) {
    //    var dir = Path.GetDirectoryName(path);
    //    if (dir == null) {
    //        throw new ArgumentException($"Invalid path: {path}");
    //    }
    //    var ext = Path.GetExtension(path);
    //    var name = Path.GetFileNameWithoutExtension(path);
    //    return Path.Combine(dir, $"{name}_{num}{ext}");
    //}
    //public static string TempPathFrom(string path, string suffix) {
    //    var dir = Path.GetDirectoryName(path);
    //    if (dir == null) {
    //        throw new ArgumentException($"Invalid path: {path}");
    //    }
    //    var ext = Path.GetExtension(path);
    //    var name = Path.GetFileNameWithoutExtension(path);
    //    return Path.Combine(dir, $"{name}_{suffix}{ext}");
    //}
    //public static string TempPath(string path, string name) {
    //    var dir = Path.GetDirectoryName(path);
    //    if (dir == null) {
    //        throw new ArgumentException($"Invalid path: {path}");
    //    }
    //    var ext = Path.GetExtension(path);
    //    return Path.Combine(dir, name);
    //}
    #endregion
}
