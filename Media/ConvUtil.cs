using io.github.toyota32k.BooLib.Utils;
using System;
using System.Drawing;
using System.Threading.Tasks;
using Windows.Storage;

namespace io.github.toyota32k.BooLib.Media; 
public static class ConvUtil {
    private static readonly UtLog Logger = new UtLog("ConvUtil");

    #region File Meta Info

    private const string PROP_DURATION = "System.Media.Duration";   // ulong (100ns 単位)
    public static async Task<TimeSpan> GetDurationAsync(string path) {
        try {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var props = await file.Properties.RetrievePropertiesAsync((string[])[PROP_DURATION]);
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

}
