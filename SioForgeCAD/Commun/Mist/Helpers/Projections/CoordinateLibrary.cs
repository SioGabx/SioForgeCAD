using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SioForgeCAD.Commun.Mist.Helpers.Projections
{        /// <summary>
         /// Library of coordinate systems installed by Autodesk products (ReCap, Civil 3D, Map) in
         /// %ProgramData%\Autodesk\Geospatial Coordinate Systems.
         /// ReCap only accepts these codes: if given an unknown code, it silently ignores reprojection,
         /// so Lazo only exposes the definitions found here.
         /// Coordsys.CSD binary format: 4-byte header followed by 728-byte records (key, group, unit, description, EPSG).
         /// </summary>

    public class CoordinateLibrary
    {
        /// <summary>
        /// Represents a coordinate system from the Autodesk library (CS-MAP), using the code format recognized by ReCap.
        /// </summary>
        public sealed class CoordSystem
        {
            public string Key { get; }
            public string Group { get; }
            public string Unit { get; }
            public string Description { get; }
            public int Epsg { get; }

            public bool IsLegacy =>
                string.Equals(Group, "LEGACY", StringComparison.OrdinalIgnoreCase) ||
                Description.StartsWith("Deprecated", StringComparison.OrdinalIgnoreCase);

            public string Label => !string.IsNullOrEmpty(Description) ? Description : Key;

            public CoordSystem(string key, string group, string unit, string description, int epsg)
            {
                Key = key ?? string.Empty;
                Group = group ?? string.Empty;
                Unit = unit ?? string.Empty;
                Description = description ?? string.Empty;
                Epsg = epsg;
            }

            public override string ToString() => $"{Key} ({Label})";
        }


        private const string FolderPrefix = "Geospatial Coordinate Systems";
        private const string DictionaryFileName = "Coordsys.CSD";

        // Binary layout constants for Coordsys.CSD
        private const int HeaderSize = 4;
        private const int RecordSize = 728;
        private const int KeyOffset = 0;
        private const int KeyLength = 24;
        private const int GroupOffset = 96;
        private const int GroupLength = 24;
        private const int UnitOffset = 192;
        private const int UnitLength = 16;
        private const int DescriptionOffset = 584;
        private const int DescriptionLength = 64;
        private const int EpsgOffset = 724;

        private static readonly Lazy<string> _folder = new Lazy<string>(FindLatestLibraryFolder);
        private static readonly Lazy<IReadOnlyList<CoordSystem>> _all = new Lazy<IReadOnlyList<CoordSystem>>(LoadAll);
        private static readonly Lazy<Dictionary<string, CoordSystem>> _byKey = new Lazy<Dictionary<string, CoordSystem>>(BuildKeyIndex);

        /// <summary>
        /// Path to the latest installed version of the coordinate system library, or null if not installed.
        /// </summary>
        public static string Folder => _folder.Value;

        /// <summary>
        /// All loaded coordinate systems from the dictionary.
        /// </summary>
        public static IReadOnlyList<CoordSystem> All => _all.Value;

        /// <summary>
        /// Indicates whether a valid Autodesk coordinate system dictionary was found and loaded.
        /// </summary>
        public static bool IsAvailable => All.Count > 0;

        private static string FindLatestLibraryFolder()
        {
            try
            {
                string root = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Autodesk");

                if (!Directory.Exists(root))
                    return null;

                return Directory.GetDirectories(root, $"{FolderPrefix} *")
                    .Where(dir => File.Exists(Path.Combine(dir, DictionaryFileName)))
                    .OrderByDescending(ParseFolderVersion)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        private static Version ParseFolderVersion(string folderPath)
        {
            string folderName = Path.GetFileName(folderPath);
            string versionPart = folderName.Replace(FolderPrefix, string.Empty).Trim();
            return Version.TryParse(versionPart, out Version version) ? version : new Version(0, 0);
        }

        private static IReadOnlyList<CoordSystem> LoadAll()
        {
            string folder = Folder;
            if (string.IsNullOrEmpty(folder))
                return Array.Empty<CoordSystem>();

            return Load(Path.Combine(folder, DictionaryFileName)).AsReadOnly();
        }

        private static Dictionary<string, CoordSystem> BuildKeyIndex()
        {
            var index = new Dictionary<string, CoordSystem>(All.Count, StringComparer.OrdinalIgnoreCase);
            foreach (CoordSystem cs in All)
            {
                if (!index.ContainsKey(cs.Key))
                    index[cs.Key] = cs;
            }
            return index;
        }

        internal static List<CoordSystem> Load(string path)
        {
            var list = new List<CoordSystem>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return list;

            try
            {
                byte[] data = File.ReadAllBytes(path);
                if (data.Length < HeaderSize + RecordSize || (data.Length - HeaderSize) % RecordSize != 0)
                    return list;

                Encoding encoding = Encoding.GetEncoding(1252);

                for (int start = HeaderSize; start + RecordSize <= data.Length; start += RecordSize)
                {
                    string key = ReadNullTerminatedString(data, start + KeyOffset, KeyLength, encoding);
                    if (key.Length == 0)
                        continue;

                    string group = ReadNullTerminatedString(data, start + GroupOffset, GroupLength, encoding);
                    string unit = ReadNullTerminatedString(data, start + UnitOffset, UnitLength, encoding);
                    string description = ReadNullTerminatedString(data, start + DescriptionOffset, DescriptionLength, encoding);
                    int epsg = ReadInt16LittleEndian(data, start + EpsgOffset);

                    list.Add(new CoordSystem(key, group, unit, description, epsg));
                }
            }
            catch
            {
                list.Clear();
            }

            return list;
        }

        private static string ReadNullTerminatedString(byte[] data, int start, int maxLength, Encoding encoding)
        {
            int end = start;
            int limit = start + maxLength;
            while (end < limit && data[end] != 0)
                end++;

            return encoding.GetString(data, start, end - start).Trim();
        }

        private static short ReadInt16LittleEndian(byte[] data, int offset)
        {
            if (BitConverter.IsLittleEndian)
                return BitConverter.ToInt16(data, offset);

            return (short)((data[offset + 1] << 8) | data[offset]);
        }

        /// <summary>
        /// Finds a coordinate system by its exact Autodesk key (case-insensitive).
        /// </summary>
        public static CoordSystem Find(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return null;

            return _byKey.Value.TryGetValue(key.Trim(), out CoordSystem cs) ? cs : null;
        }

        /// <summary>
        /// Finds the best matching Autodesk coordinate system for a given EPSG code,
        /// preferring active (non-legacy) definitions and shorter keys.
        /// </summary>
        public static CoordSystem FindByEpsg(int epsg)
        {
            if (epsg <= 0)
                return null;

            return All
                .Where(cs => cs.Epsg == epsg)
                .OrderBy(cs => cs.IsLegacy ? 1 : 0)
                .ThenBy(cs => cs.Key.Length)
                .FirstOrDefault();
        }

        /// <summary>
        /// Searches active coordinate systems matching all query terms across key, description, or EPSG code.
        /// </summary>
        public static List<CoordSystem> Search(string query, int maxResults)
        {
            if (maxResults <= 0 || string.IsNullOrWhiteSpace(query))
                return new List<CoordSystem>();

            string[] words = query.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string firstWordEpsg = StripEpsgPrefix(words[0]);

            return All
                .Where(cs => !cs.IsLegacy && MatchesAllWords(cs, words))
                .OrderBy(cs => cs.Epsg > 0 && cs.Epsg.ToString(CultureInfo.InvariantCulture) == firstWordEpsg ? 0 : 1)
                .ThenBy(cs => cs.Key.Length)
                .Take(maxResults)
                .ToList();
        }

        private static bool MatchesAllWords(CoordSystem cs, string[] words)
        {
            foreach (string word in words)
            {
                bool matchesKey = cs.Key.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchesDesc = cs.Description.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchesEpsg = cs.Epsg > 0 &&
                                   cs.Epsg.ToString(CultureInfo.InvariantCulture) == StripEpsgPrefix(word);

                if (!matchesKey && !matchesDesc && !matchesEpsg)
                    return false;
            }
            return true;
        }

        private static string StripEpsgPrefix(string term)
        {
            return term.StartsWith("epsg:", StringComparison.OrdinalIgnoreCase)
                ? term.Substring(5)
                : term;
        }
    }
}
