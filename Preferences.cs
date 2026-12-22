using System;
using System.IO;

namespace Your_Maid
{
    internal enum PetSize { Small, Medium, Large }
    internal enum Performance { Eco, Balanced, High }
    internal enum AppLanguage { System, Chinese, English, Japanese, Spanish, French }

    internal static class Preferences
    {
        internal static readonly string FileName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Your-Maid", "preferences.txt");
        internal static Performance Mode { get; private set; } = Performance.Balanced;
        internal static AppLanguage Language { get; private set; }
        internal static PetSize Size { get; private set; } = PetSize.Small;
        internal static double PetSide => Size == PetSize.Large ? 192 : Size == PetSize.Medium ? 144 : 96;
        internal static bool LargeText { get; private set; }
        internal static bool AutoUpdates { get; set; } = true;

        internal static bool StartPrivate { get; private set; }
        internal static bool CacheText { get; private set; } = true;

        private static PetSize ReadSize(string[] lines)
        {
            return lines.Length > 5 && Enum.TryParse(lines[5], out PetSize size) &&
                Enum.IsDefined(typeof(PetSize), size) ? size : PetSize.Small;
        }

        static Preferences()
        {
            try
            {
                if (!File.Exists(FileName)) return;
                var lines = File.ReadAllLines(FileName);
                if (lines.Length >= 3 && Enum.TryParse(lines[0], out Performance mode)
                    && Enum.IsDefined(typeof(Performance), mode)
                    && Enum.TryParse(lines[1], out AppLanguage language)
                    && Enum.IsDefined(typeof(AppLanguage), language)
                    && bool.TryParse(lines[2], out bool large))
                    Apply(mode, language, large);
                Size = ReadSize(lines);
                AutoUpdates = lines.Length < 7 || lines[6] != "False";
                StartPrivate = lines.Length > 3 && lines[3] == "True";
                CacheText = lines.Length < 5 || lines[4] != "False";
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void Apply(Performance mode, AppLanguage language, bool large)
        {
            Mode = mode;
            Language = language;
            LargeText = large;
        }

        internal static void Save(Performance mode, AppLanguage language, bool large, bool startPrivate, bool cache, PetSize size)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            File.WriteAllLines(FileName, new[] { mode.ToString(), language.ToString(), large.ToString(), startPrivate.ToString(), cache.ToString(), size.ToString(), AutoUpdates.ToString() });
            Size = size;
            StartPrivate = startPrivate;
            CacheText = cache;
            Apply(mode, language, large);
        }
    }
}
