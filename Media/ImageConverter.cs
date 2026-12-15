namespace io.github.toyota32k.BooLib.Media;

using io.github.toyota32k.BooLib.Utils;
using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Storage;

public static class ImageConverter {
    static readonly UtLog Logger = new UtLog("ImageConverter");
    const int MAX_SIDE_LENGTH = 2048;
    const long MAX_PIXCELS = 2_000_000;

    public static async Task<bool> ConvertToSafeSizedJpeg(
        string inputPath,
        string outputPath) {
        try {
            inputPath = Path.GetFullPath(inputPath);
            outputPath = Path.GetFullPath(outputPath);

            if (string.Equals(inputPath, outputPath, StringComparison.OrdinalIgnoreCase)) {
                throw new ArgumentException("Input and output paths must be different.");
            }

            var inputFile = await StorageFile.GetFileFromPathAsync(inputPath);
            using var input = await inputFile.OpenAsync(FileAccessMode.Read);
            var decoder = await BitmapDecoder.CreateAsync(input);

            uint width = decoder.PixelWidth;
            uint height = decoder.PixelHeight;
            if (width * height <= MAX_PIXCELS && Math.Max(width, height) <= MAX_SIDE_LENGTH) {
                // 変換不要
                return false;
            }

            double scale = Math.Min(
                1.0,
                Math.Min(
                    (double)MAX_SIDE_LENGTH / Math.Max(width, height),
                    Math.Sqrt((double)MAX_PIXCELS / ((double)width * height))));

            uint scaledWidth = (uint)Math.Max(1, Math.Floor(width * scale));
            uint scaledHeight = (uint)Math.Max(1, Math.Floor(height * scale));

            // 幅または高さが極端に小さい画像でも画素数の上限を守る。
            if ((long)scaledWidth * scaledHeight > MAX_PIXCELS) {
                if (scaledWidth > scaledHeight)
                    scaledWidth = (uint)(MAX_PIXCELS / scaledHeight);
                else
                    scaledHeight = (uint)(MAX_PIXCELS / scaledWidth);
            }

            var transform = new BitmapTransform {
                ScaledWidth = scaledWidth,
                ScaledHeight = scaledHeight,
                InterpolationMode = BitmapInterpolationMode.Fant
            };

            var pixelData = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Straight,
                transform,
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.ColorManageToSRgb);

            byte[] pixels = pixelData.DetachPixelData();

            // JPEG は透明度を持てないため、白背景に合成する。
            for (int i = 0; i < pixels.Length; i += 4) {
                int alpha = pixels[i + 3];
                for (int c = 0; c < 3; c++) {
                    pixels[i + c] = (byte)(
                        (pixels[i + c] * alpha + 255 * (255 - alpha) + 127) / 255);
                }
                pixels[i + 3] = 255;
            }

            bool swapsDimensions =
                decoder.OrientedPixelWidth == height &&
                decoder.OrientedPixelHeight == width;

            uint outputWidth = swapsDimensions ? scaledHeight : scaledWidth;
            uint outputHeight = swapsDimensions ? scaledWidth : scaledHeight;

            var folder = await StorageFolder.GetFolderFromPathAsync(
                Path.GetDirectoryName(outputPath)!);
            var outputFile = await folder.CreateFileAsync(
                Path.GetFileName(outputPath),
                CreationCollisionOption.ReplaceExisting);

            using var output = await outputFile.OpenAsync(FileAccessMode.ReadWrite);
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output);

            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Ignore,
                outputWidth,
                outputHeight,
                96,
                96,
                pixels);

            await encoder.FlushAsync();
            return true;
        } catch(Exception e) {
            Logger.Error(e);
            return false;
        }
    }
}