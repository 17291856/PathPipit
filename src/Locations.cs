using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace PathPipit
{
    internal class Problem : Exception
    {
        private readonly string chinese;

        public Problem(string english, string traditional) : base(english)
        {
            chinese = traditional;
        }

        public string Text(bool zh) { return zh ? chinese : Message; }
    }

    internal enum Kind { Folder, Document, Select, Missing }

    internal sealed class Location
    {
        public readonly string Path;
        public readonly string Parent;
        public readonly Kind Kind;

        public Location(string path, string parent, Kind kind)
        {
            Path = path;
            Parent = parent;
            Kind = kind;
        }

        public string Name
        {
            get
            {
                string name = System.IO.Path.GetFileName(Path);
                return string.IsNullOrEmpty(name) ? Path : name;
            }
        }

        public bool Reveal(bool requested)
        {
            return Kind == Kind.Select || (requested && Kind != Kind.Missing && Parent != Path);
        }
    }

    internal static class Locations
    {
        private static readonly HashSet<string> Documents = new HashSet<string>(
            (".txt .md .rst .log .pdf .csv .tsv .json .toml .yaml .yml .docx .xlsx .pptx .odt .ods .odp .rtf " +
             ".png .jpg .jpeg .webp .bmp .gif .tif .tiff .heic .avif .mp3 .wav .flac .ogg .aac .m4a " +
             ".mp4 .mov .mkv .avi .webm").Split(' '), StringComparer.OrdinalIgnoreCase);

        private static readonly Regex Prefix = Pattern(
            @"^(?:(?:檔案路徑|資料夾路徑|完整路徑|路徑|位置|(?:file |folder |full )?path|location)\s*[:：]\s*|[-*•]\s+)");
        private static readonly Regex Variable = Pattern(@"^%([a-z_][\w()\-]*)%(?=[\\/]|$)");
        private static readonly Regex Reserved = Pattern(
            @"^(?:con|prn|aux|nul|conin\$|conout\$|(?:com|lpt)[0-9¹²³])(?: *\.|$)");
        private static readonly Regex Fragment = Pattern(@"#L\d+(?:C\d+)?(?:-L?\d+(?:C\d+)?)?$");
        private static readonly Regex Invalid = Pattern(@"[\x00-\x1F<>:""|?*\u202a-\u202e\u2066-\u2069]");
        private static readonly Regex Line = Pattern(@":\d+(?::\d+)?$");

        private static Regex Pattern(string value)
        {
            return new Regex(value, RegexOptions.CultureInvariant | RegexOptions.IgnoreCase,
                             TimeSpan.FromMilliseconds(180));
        }

        // Normalize pasted text without accessing disk, resolving a share or evaluating a command.
        public static string Normalize(string raw)
        {
            string text = (raw ?? "").Trim().Trim('\uFEFF', '\u200B').Trim();
            if (text.Length > 32767)
                throw new Problem("This path is too long.", "路徑太長，請只貼上要開啟的位置。");
            if (text.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                throw new Problem("Paste one path at a time.", "請一次貼上一條路徑。");

            bool encoded = false;
            const string left = "\"'`“‘「『<【";
            const string right = "\"'`”’」』>】";
            for (int i = 0; i < 6 && text.Length > 1; i++)
            {
                int pair = left.IndexOf(text[0]);
                var prefix = Prefix.Match(text);
                int link = text.IndexOf("](", StringComparison.Ordinal);
                if (pair >= 0 && text[text.Length - 1] == right[pair])
                    text = text.Substring(1, text.Length - 2).Trim();
                else if (prefix.Success)
                    text = text.Substring(prefix.Length).Trim();
                else if (text[0] == '[' && link > 0 && text.EndsWith(")"))
                {
                    text = text.Substring(link + 2, text.Length - link - 3).Trim();
                    encoded = true;
                }
                else break;
            }

            if (text.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(5);
                int end = text.IndexOfAny(new[] { '#', '?' });
                if (end >= 0) text = text.Substring(0, end);
                if (text.StartsWith("//localhost/", StringComparison.OrdinalIgnoreCase))
                    text = text.Substring(11);
                else if (text.StartsWith("///", StringComparison.Ordinal))
                    text = text.Substring(2);
                else if (text.StartsWith("//", StringComparison.Ordinal) &&
                         !Regex.IsMatch(text, @"^//[\w.\-]+/"))
                    throw new Problem("Invalid host name in this file link.", "無法辨認連結中的主機名稱。");
                encoded = true;
            }
            if (encoded) text = Uri.UnescapeDataString(text);
            if (Regex.IsMatch(text, @"^/[a-zA-Z]:[\\/]")) text = text.Substring(1);
            if (Regex.IsMatch(text, @"^/mnt/[a-zA-Z](?:/|$)"))
                text = char.ToUpperInvariant(text[5]) + ":/" + text.Substring(Math.Min(text.Length, 7));

            text = text.Replace('/', '\\');
            if (text == "~" || text.StartsWith(@"~\"))
                text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile,
                    Environment.SpecialFolderOption.DoNotVerify) + text.Substring(1);
            var variable = Variable.Match(text);
            if (variable.Success)
            {
                string value = Environment.GetEnvironmentVariable(variable.Groups[1].Value);
                if (string.IsNullOrEmpty(value))
                    throw new Problem("Unknown variable " + variable.Value, "找不到環境變數 " + variable.Value);
                text = value.Replace('/', '\\') + text.Substring(variable.Length);
            }
            if (text.StartsWith(@"\\?\") || text.StartsWith(@"\\.\"))
                throw new Problem("Device paths are not supported.", "請貼上一般檔案路徑，不支援裝置路徑。");

            bool share = text.StartsWith(@"\\", StringComparison.Ordinal);
            if (!share && !Regex.IsMatch(text, @"^[A-Za-z]:\\"))
                throw new Problem(@"Use a full path such as C:\Users or %USERPROFILE%.",
                                  @"請貼上完整路徑，例如 C:\Users 或 %USERPROFILE%。");
            string root = share ? @"\\" : text.Substring(0, 3);
            string tail = Line.Replace(text.Substring(root.Length), "");
            if (Invalid.IsMatch(tail))
                throw new Problem("Remove invalid characters from the path.", "路徑中有無效字元。");
            var parts = new List<string>();
            foreach (string part in tail.Split('\\'))
            {
                if (part == "" || part == "." || part == "..")
                {
                    if (share && parts.Count < 2) throw InvalidShare();
                    if (part == ".." && parts.Count > (share ? 2 : 0))
                        parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                if (Reserved.IsMatch(part) || part.EndsWith(".") || part.EndsWith(" "))
                    throw new Problem("Invalid name in the path.", "路徑中有無效的檔案或資料夾名稱。");
                parts.Add(part);
            }
            if (share && parts.Count < 2) throw InvalidShare();
            return root + string.Join(@"\", parts);
        }

        private static Problem InvalidShare()
        {
            return new Problem("Include the server and shared folder.", "請填入主機與共用資料夾名稱。");
        }

        private static Kind Inspect(string path)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.Directory) != 0) return Kind.Folder;
                return Documents.Contains(Path.GetExtension(path)) ? Kind.Document : Kind.Select;
            }
            catch (FileNotFoundException) { return Kind.Missing; }
            catch (DirectoryNotFoundException) { return Kind.Missing; }
            catch (UnauthorizedAccessException)
            {
                throw new Problem("Access denied. Check folder permissions.", "無法存取，請確認資料夾權限。");
            }
            catch (PathTooLongException)
            {
                throw new Problem("This path is too long for Windows.", "路徑超過 Windows 可處理的長度。");
            }
        }

        // Probe a literal first, so actual filenames ending in #L12 keep their meaning.
        public static Location Find(string path)
        {
            Kind kind = Inspect(path);
            if (kind == Kind.Missing && Fragment.IsMatch(path))
            {
                string candidate = Fragment.Replace(path, "");
                if (!candidate.EndsWith(@"\"))
                {
                    candidate = Normalize(candidate);
                    kind = Inspect(candidate);
                    if (kind != Kind.Missing) path = candidate;
                }
            }
            string parent = Path.GetDirectoryName(path);
            if (kind != Kind.Missing)
                return new Location(path, string.IsNullOrEmpty(parent) ? path : parent, kind);
            while (!string.IsNullOrEmpty(parent))
            {
                if (Inspect(parent) == Kind.Folder) return new Location(path, parent, kind);
                parent = Path.GetDirectoryName(parent);
            }
            throw new Problem("Check the drive or network share.", "找不到可用的位置，請確認磁碟或共用資料夾。");
        }
    }
}
