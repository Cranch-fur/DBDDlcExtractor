using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

using CUE4Parse.FileProvider;






namespace DBDDlcExtractor
{
    public enum ContentLayout
    {
        Legacy,
        Plugins
    }






    public struct ExtractionProgress
    {
        public int PackagesRead;
        public int FilesWritten;
        public int Queued;


        public ExtractionProgress(int packagesRead, int filesWritten, int queued)
        {
            this.PackagesRead = packagesRead;
            this.FilesWritten = filesWritten;
            this.Queued = queued;
        }
    }






    public sealed class ExtractionResult
    {
        public List<string> DlcFiles { get; private set; } = new List<string>();
        public List<string> ReferencedFiles { get; private set; } = new List<string>();
        public List<string> Failed { get; private set; } = new List<string>();
        public int FilesWritten { get; set; }
        public bool WasCancelled { get; set; }


        public void WriteManifest(string outputDirectory, string dlcName, int maxDepth)
        {
            Directory.CreateDirectory(outputDirectory);


            using (StreamWriter writer = new StreamWriter(Path.Combine(outputDirectory, "manifest.txt")))
            {
                writer.WriteLine($"DLC: {dlcName}");
                writer.WriteLine($"Reference depth: {(maxDepth < 0 ? "all" : maxDepth.ToString())}");
                writer.WriteLine($"Cancelled: {this.WasCancelled}");
                writer.WriteLine();

                writer.WriteLine($"[DLC files: {this.DlcFiles.Count}]");
                foreach (string path in this.DlcFiles)
                    writer.WriteLine(path);
                writer.WriteLine();

                writer.WriteLine($"[Referenced files: {this.ReferencedFiles.Count}]");
                foreach (string path in this.ReferencedFiles)
                    writer.WriteLine(path);
                writer.WriteLine();

                writer.WriteLine($"[Failed: {this.Failed.Count}]");
                foreach (string path in this.Failed)
                    writer.WriteLine(path);
            }
        }
    }






    /* Orders names the way people count, "K2" before "K10". */
    public sealed class NaturalComparer : IComparer<string>
    {
        public static readonly NaturalComparer Instance = new NaturalComparer();


        public int Compare(string x, string y)
        {
            if (x == null || y == null)
                return x == null ? (y == null ? 0 : -1) : 1;


            int i = 0;
            int j = 0;

            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int startX = i;
                    int startY = j;

                    while (i < x.Length && char.IsDigit(x[i]))
                        i++;
                    while (j < y.Length && char.IsDigit(y[j]))
                        j++;

                    string numberX = x.Substring(startX, i - startX).TrimStart('0');
                    string numberY = y.Substring(startY, j - startY).TrimStart('0');

                    /* A longer number without leading zeros is the bigger one. */
                    if (numberX.Length != numberY.Length)
                        return numberX.Length.CompareTo(numberY.Length);

                    int numberOrder = string.CompareOrdinal(numberX, numberY);
                    if (numberOrder != 0)
                        return numberOrder;
                }
                else
                {
                    int charOrder = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                    if (charOrder != 0)
                        return charOrder;

                    i++;
                    j++;
                }
            }


            return (x.Length - i).CompareTo(y.Length - j);
        }
    }






    /*
        * Finds the files that belong to a DLC and, optionally, everything they reference.
        * Legacy layout: a file belongs to a DLC when one of its folders is named after it, like "Data/Dlc/Kenya/", "UI/Icons/Maps/Kenya/" or a numbered "TiledMaps/Completed/13-Kenya/".
        * Plugins layout: every character and cosmetic is a content plugin, like "Plugins/DBDCharacters/K10/", and its files are everything inside it.
        * References are read from each package's name table, which holds both hard imports and soft object paths such as "/Game/Audio/SoundBanks/AMB_13.AMB_13".
    */
    public sealed class DlcCollector
    {
        private static readonly string[] packageExtensions = new string[] { ".uasset", ".umap" };
        private static readonly string[] companionExtensions = new string[] { ".uexp", ".ubulk", ".uptnl" };
        private static readonly Regex referenceRegex = new Regex(@"(?<![A-Za-z0-9_])/[A-Za-z0-9_]+/[A-Za-z0-9_\-/\.]+", RegexOptions.Compiled);
        private const int progressInterval = 100;


        private readonly DefaultFileProvider provider;
        private readonly List<string> allPaths;
        private readonly HashSet<string> allPathsSet;
        private readonly Dictionary<string, string> packageByMountPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);


        public string ProjectName { get; private set; }


        public int FileCount
        {
            get { return this.allPaths.Count; }
        }


        private string PluginsPrefix
        {
            get { return this.ProjectName + "/Plugins/"; }
        }


        public DlcCollector(DefaultFileProvider provider)
        {
            this.provider = provider;
            this.allPaths = provider.Files.Values.Select(file => file.Path).ToList();
            this.allPathsSet = new HashSet<string>(this.allPaths, StringComparer.OrdinalIgnoreCase);
            this.ProjectName = DetectProjectName(this.allPaths);


            foreach (string path in this.allPaths)
            {
                string mountPath = this.ToMountPath(path);
                if (mountPath != null && this.packageByMountPath.ContainsKey(mountPath) == false)
                    this.packageByMountPath.Add(mountPath, path);
            }
        }






        private static bool IsPackage(string path)
        {
            return packageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        }


        private static bool IsCompanion(string path)
        {
            return companionExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        }


        /* The root folder holding most "<Name>/Content/" paths, which is the game's project name. */
        private static string DetectProjectName(IEnumerable<string> paths)
        {
            Dictionary<string, int> rootCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);


            foreach (string path in paths)
            {
                int contentIndex = path.IndexOf("/Content/", StringComparison.OrdinalIgnoreCase);
                if (contentIndex <= 0)
                    continue;

                string root = path.Substring(0, contentIndex);
                if (root.Contains('/'))
                    continue;

                int count;
                rootCounts.TryGetValue(root, out count);
                rootCounts[root] = count + 1;
            }


            if (rootCounts.Count == 0)
                return "Game";

            return rootCounts.OrderByDescending(pair => pair.Value).First().Key;
        }


        /* "<Project>/Content/A/B.uasset" becomes "/Game/A/B", "<Project>/Plugins/X/Content/A.uasset" becomes "/X/A" and "Engine/Content/A.uasset" becomes "/Engine/A". */
        private string ToMountPath(string path)
        {
            if (IsPackage(path) == false)
                return null;

            int contentIndex = path.IndexOf("/Content/", StringComparison.OrdinalIgnoreCase);
            if (contentIndex <= 0)
                return null;


            string beforeContent = path.Substring(0, contentIndex);
            string root = beforeContent.Substring(beforeContent.LastIndexOf('/') + 1);
            bool isProjectContent = beforeContent.Contains('/') == false && root.Equals(this.ProjectName, StringComparison.OrdinalIgnoreCase);

            int restStart = contentIndex + "/Content/".Length;
            string rest = path.Substring(restStart, path.Length - restStart - Path.GetExtension(path).Length);

            return "/" + (isProjectContent ? "Game" : root) + "/" + rest;
        }


        /* "<Project>/Plugins/DBDCharacters/K10/Content/A.uasset" becomes "DBDCharacters/K10", the plugin's folder under Plugins. */
        private string PluginFolderOf(string path)
        {
            if (path.StartsWith(this.PluginsPrefix, StringComparison.OrdinalIgnoreCase) == false)
                return null;


            string rest = path.Substring(this.PluginsPrefix.Length);

            foreach (string marker in new string[] { "/Content/", "/Config/" })
            {
                int index = rest.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (index > 0)
                    return rest.Substring(0, index);
            }


            int lastSlash = rest.LastIndexOf('/');
            return lastSlash > 0 ? rest.Substring(0, lastSlash) : null;
        }






        public List<string> FindDlcNames(ContentLayout layout)
        {
            return layout == ContentLayout.Plugins ? this.FindPluginCodenames() : this.FindLegacyDlcNames();
        }


        public List<string> FindDlcFiles(string dlcName, ContentLayout layout)
        {
            return layout == ContentLayout.Plugins ? this.FindPluginFiles(dlcName) : this.FindLegacyDlcFiles(dlcName);
        }


        /* Subfolders of "<Project>/Content/Data/Dlc/", the layout used before plugins. Empty for other games. */
        private List<string> FindLegacyDlcNames()
        {
            string prefix = this.ProjectName + "/Content/Data/Dlc/";


            return this.allPaths
                .Where(path => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(path => path.Substring(prefix.Length))
                .Where(rest => rest.Contains('/'))
                .Select(rest => rest.Substring(0, rest.IndexOf('/')))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, NaturalComparer.Instance)
                .ToList();
        }


        private List<string> FindLegacyDlcFiles(string dlcName)
        {
            Regex numberedFolder = new Regex(@"^\d+-" + Regex.Escape(dlcName) + "$", RegexOptions.IgnoreCase);
            List<string> files = new List<string>();


            foreach (string path in this.allPaths)
            {
                string[] folders = path.Split('/');

                /* The last part is the file name, only folders count. */
                for (int i = 0; i < folders.Length - 1; i++)
                {
                    if (folders[i].Equals(dlcName, StringComparison.OrdinalIgnoreCase) || numberedFolder.IsMatch(folders[i]))
                    {
                        files.Add(path);
                        break;
                    }
                }
            }


            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }


        /*
            * The codenames found among content plugins.
            * A plugin directly under its group is its own codename, "DBDCharacters/K10" gives "K10".
            * A plugin nested deeper belongs to its parent folder, "DBDCustomization/Survivors/S02/MT_outfit_037" gives "S02".
        */
        private List<string> FindPluginCodenames()
        {
            HashSet<string> pluginFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in this.allPaths)
            {
                if (path.IndexOf("/Content/", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                string folder = this.PluginFolderOf(path);
                if (folder != null)
                    pluginFolders.Add(folder);
            }


            HashSet<string> codenames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in pluginFolders)
            {
                string[] parts = folder.Split('/');
                codenames.Add(parts.Length >= 3 ? parts[parts.Length - 2] : parts[parts.Length - 1]);
            }


            List<string> sorted = codenames.ToList();
            sorted.Sort(NaturalComparer.Instance);
            return sorted;
        }


        /* A plugin path like "DBDCharacters/K10", or any folder on the way to plugins like "K10", "S02" or "Survivors". */
        private List<string> FindPluginFiles(string name)
        {
            string normalized = name.Replace('\\', '/').Trim('/');
            bool isPath = normalized.Contains('/');
            List<string> files = new List<string>();


            foreach (string path in this.allPaths)
            {
                string folder = this.PluginFolderOf(path);
                if (folder == null)
                    continue;

                bool isMatch;
                if (isPath)
                    isMatch = folder.Equals(normalized, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase);
                else
                    isMatch = folder.Split('/').Any(part => part.Equals(normalized, StringComparison.OrdinalIgnoreCase));

                if (isMatch)
                    files.Add(path);
            }


            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }






        /* Writes the DLC's files and the packages they reference, up to maxDepth levels deep (0 is none, -1 is no limit). */
        public ExtractionResult Extract(IEnumerable<string> seedPaths, string outputDirectory, int maxDepth, bool includeEngine, IProgress<ExtractionProgress> progress, CancellationToken cancellationToken)
        {
            ExtractionResult result = new ExtractionResult();
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Queue<KeyValuePair<string, int>> queue = new Queue<KeyValuePair<string, int>>();
            int packagesRead = 0;


            foreach (string path in seedPaths)
            {
                if (visited.Add(path))
                    queue.Enqueue(new KeyValuePair<string, int>(path, 0));
            }


            while (queue.Count > 0)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    result.WasCancelled = true;
                    break;
                }


                KeyValuePair<string, int> entry = queue.Dequeue();
                string path = entry.Key;
                int depth = entry.Value;

                /* Saved together with their .uasset or .umap. */
                if (IsCompanion(path) && this.HasPackageFor(path))
                    continue;

                bool isPackage = IsPackage(path);
                byte[] headerBytes = isPackage ? this.SavePackage(path, outputDirectory, result) : this.SaveFile(path, outputDirectory, result);
                if (headerBytes == null)
                    continue;

                if (depth == 0)
                    result.DlcFiles.Add(path);
                else
                    result.ReferencedFiles.Add(path);


                packagesRead++;
                if (progress != null && packagesRead % progressInterval == 0)
                    progress.Report(new ExtractionProgress(packagesRead, result.FilesWritten, queue.Count));

                if (isPackage == false || (maxDepth >= 0 && depth >= maxDepth))
                    continue;


                foreach (string referencedPath in this.FindReferences(headerBytes, includeEngine))
                {
                    if (visited.Add(referencedPath))
                        queue.Enqueue(new KeyValuePair<string, int>(referencedPath, depth + 1));
                }
            }


            if (progress != null)
                progress.Report(new ExtractionProgress(packagesRead, result.FilesWritten, 0));

            return result;
        }


        private bool HasPackageFor(string companionPath)
        {
            string withoutExtension = companionPath.Substring(0, companionPath.Length - Path.GetExtension(companionPath).Length);
            return packageExtensions.Any(extension => this.allPathsSet.Contains(withoutExtension + extension));
        }


        /* Returns the .uasset or .umap bytes, which hold the name table. */
        private byte[] SavePackage(string path, string outputDirectory, ExtractionResult result)
        {
            try
            {
                IReadOnlyDictionary<string, byte[]> parts;
                if (this.provider.TrySavePackage(path, out parts) == false)
                {
                    result.Failed.Add(path);
                    return null;
                }


                byte[] header = null;

                foreach (KeyValuePair<string, byte[]> part in parts)
                {
                    WriteFile(outputDirectory, part.Key, part.Value);
                    result.FilesWritten++;

                    if (IsPackage(part.Key))
                        header = part.Value;
                }

                return header ?? new byte[0];
            }
            catch (Exception ex)
            {
                result.Failed.Add($"{path} ({ex.Message})");
                return null;
            }
        }


        private byte[] SaveFile(string path, string outputDirectory, ExtractionResult result)
        {
            try
            {
                byte[] data;
                if (this.provider.TrySaveAsset(path, out data) == false || data == null)
                {
                    result.Failed.Add(path);
                    return null;
                }


                WriteFile(outputDirectory, path, data);
                result.FilesWritten++;

                return data;
            }
            catch (Exception ex)
            {
                result.Failed.Add($"{path} ({ex.Message})");
                return null;
            }
        }


        private static void WriteFile(string outputDirectory, string gamePath, byte[] data)
        {
            string fullPath = Path.Combine(outputDirectory, gamePath.Replace('/', Path.DirectorySeparatorChar));

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, data);
        }


        /* "/Game/A/B.B_C" and "/Game/A/B" in the name table both lead to the game path of package "/Game/A/B". */
        private IEnumerable<string> FindReferences(byte[] headerBytes, bool includeEngine)
        {
            string text = Encoding.Latin1.GetString(headerBytes);
            HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);


            foreach (Match match in referenceRegex.Matches(text))
            {
                string reference = match.Value;

                if (reference.StartsWith("/Script/", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (includeEngine == false && reference.StartsWith("/Engine/", StringComparison.OrdinalIgnoreCase))
                    continue;


                int dot = reference.IndexOf('.');
                string packagePath = dot >= 0 ? reference.Substring(0, dot) : reference;

                string gamePath;
                if (this.packageByMountPath.TryGetValue(packagePath, out gamePath) && found.Add(gamePath))
                    yield return gamePath;
            }
        }
    }
}
