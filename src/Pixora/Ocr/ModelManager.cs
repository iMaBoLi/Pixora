using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Pixora.Core;

namespace Pixora.Ocr
{
    internal sealed class LanguageModel
    {
        public string Code;
        public string Name;
        public string Size;
    }

    /// <summary>Language models: downloaded once, then used offline.</summary>
    internal static class ModelManager
    {
        private const string Source = "https://github.com/tesseract-ocr/tessdata_best/raw/4.1.0/";

        public static readonly LanguageModel[] Catalog =
        {
            new LanguageModel { Code = "fas", Name = "Persian", Size = "3 MB" },
            new LanguageModel { Code = "eng", Name = "English", Size = "15 MB" },
            new LanguageModel { Code = "ara", Name = "Arabic", Size = "12 MB" },
            new LanguageModel { Code = "urd", Name = "Urdu", Size = "Under 20 MB" },
            new LanguageModel { Code = "tur", Name = "Turkish", Size = "Under 20 MB" },
            new LanguageModel { Code = "deu", Name = "German", Size = "Under 20 MB" },
            new LanguageModel { Code = "fra", Name = "French", Size = "Under 20 MB" },
            new LanguageModel { Code = "spa", Name = "Spanish", Size = "Under 20 MB" },
            new LanguageModel { Code = "rus", Name = "Russian", Size = "Under 20 MB" },
            new LanguageModel { Code = "chi_sim", Name = "Chinese (Simplified)", Size = "Under 20 MB" },
            new LanguageModel { Code = "jpn", Name = "Japanese", Size = "Under 20 MB" },
            new LanguageModel { Code = "kor", Name = "Korean", Size = "Under 20 MB" },
        };

        private static string PathOf(string code) => Path.Combine(AppPaths.Models, code + ".traineddata");

        public static HashSet<string> Installed() => new HashSet<string>(
            Directory.GetFiles(AppPaths.Models, "*.traineddata").Select(Path.GetFileNameWithoutExtension));

        public static async Task DownloadAsync(string code, IProgress<double> progress, CancellationToken cancel)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var part = PathOf(code) + ".part";
            try
            {
                using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
                using (var response = await client.GetAsync(Source + code + ".traineddata",
                    HttpCompletionOption.ResponseHeadersRead, cancel))
                {
                    response.EnsureSuccessStatusCode();
                    var total = response.Content.Headers.ContentLength ?? 0;
                    long done = 0;
                    using (var input = await response.Content.ReadAsStreamAsync())
                    using (var output = File.Create(part))
                    {
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancel)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read, cancel);
                            done += read;
                            if (total > 0) progress?.Report((double)done / total);
                        }
                    }
                    if (total > 0 && done != total) throw new IOException("Incomplete download.");
                }
                Replace(part, code);
            }
            finally
            {
                if (File.Exists(part)) File.Delete(part);
            }
        }

        /// <summary>Installs a .traineddata file the user already has, with no network.</summary>
        public static void Import(string file)
        {
            var code = Path.GetFileNameWithoutExtension(file);
            TesseractOcr.Release();
            File.Copy(file, PathOf(code), true);
            if (!Settings.Current.Languages.Contains(code))
            {
                Settings.Current.Languages.Add(code);
                Settings.Current.Save();
            }
        }

        private static void Replace(string part, string code)
        {
            TesseractOcr.Release();
            if (File.Exists(PathOf(code))) File.Delete(PathOf(code));
            File.Move(part, PathOf(code));
        }

        public static void Delete(string code)
        {
            TesseractOcr.Release();
            if (File.Exists(PathOf(code))) File.Delete(PathOf(code));
        }
    }
}
