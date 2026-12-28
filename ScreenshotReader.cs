using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Your_Maid
{
    internal static class ScreenshotReader
    {
        internal static bool Supports(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".png": case ".jpg": case ".jpeg": case ".bmp": return true;
                default: return false;
            }
        }

        internal static BitmapSource Decode(Stream stream)
        {
            if (stream.Length > 32L * 1024 * 1024) throw new InvalidDataException(L10n.Get("Size"));
            var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(stream,
                BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnDemand).Frames[0];
            CheckSize(frame);
            var copy = new WriteableBitmap(frame);
            copy.Freeze();
            return copy;
        }

        internal static void CheckSize(BitmapSource source)
        {
            if ((long)source.PixelWidth * source.PixelHeight > 16000000 ||
                source.PixelWidth > OcrEngine.MaxImageDimension || source.PixelHeight > OcrEngine.MaxImageDimension)
                throw new InvalidDataException(L10n.Get("ImageSize"));
        }

        internal static async Task<string> ReadAsync(string path, BitmapSource image, CancellationToken token)
        {
            if (image == null)
                using (var stream = File.OpenRead(path)) image = Decode(stream);
            token.ThrowIfCancellationRequested();
            var choice = L10n.Resolve(Preferences.Language, System.Globalization.CultureInfo.CurrentUICulture);
            string tag = new[] { "zh-Hans", "en", "ja", "es", "fr" }[(int)choice - 1];
            var available = OcrEngine.AvailableRecognizerLanguages;
            var preferred = available.FirstOrDefault(x => x.LanguageTag.StartsWith(tag, StringComparison.OrdinalIgnoreCase));
            var engine = (preferred == null ? null : OcrEngine.TryCreateFromLanguage(preferred)) ??
                OcrEngine.TryCreateFromUserProfileLanguages() ??
                available.Select(OcrEngine.TryCreateFromLanguage).FirstOrDefault(x => x != null);
            if (engine == null) throw new InvalidDataException(L10n.Get("NoOcr"));
            int width = image.PixelWidth, height = image.PixelHeight;
            var pixels = new byte[width * height * 4];
            new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, width * 4, 0);
            using (var bitmap = SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(), BitmapPixelFormat.Bgra8,
                width, height, BitmapAlphaMode.Ignore))
            {
                var result = await engine.RecognizeAsync(bitmap).AsTask(token);
                string text = string.Join(Environment.NewLine, result.Lines.Select(line => line.Text));
                if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException(L10n.Get("NoImageText"));
                return text;
            }
        }
    }
}
