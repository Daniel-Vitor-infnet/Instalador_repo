using System;
using System.Collections.Generic;
using System.Globalization;

namespace RepoModManager
{
    /// <summary>
    /// Helper unificado para leitura, busca, comparacao e escrita segura em arquivos .cfg do BepInEx.
    /// Trata comentarios com '#' e ';', BOM UTF-8 e insercao limpa por secao.
    /// </summary>
    internal static class BepInExCfgHelper
    {
        public static string StripBom(string text)
        {
            if (!string.IsNullOrEmpty(text) && text[0] == '\uFEFF')
                return text.Substring(1);
            return text ?? "";
        }

        public static List<string> SplitLines(string content)
        {
            string clean = StripBom(content).Replace("\r\n", "\n").Replace("\r", "\n");
            return new List<string>(clean.Split('\n'));
        }

        public static string MakeSectionKeyId(string section, string key)
        {
            return (section ?? "").Trim() + "\u001F" + (key ?? "").Trim();
        }

        public static Dictionary<string, string> ExtractValueMap(string content)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(content))
                return map;

            string currentSection = "";
            foreach (string line in SplitLines(content))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || IsCommentLine(trimmed))
                    continue;

                if (IsSectionHeader(trimmed, out string secName))
                {
                    currentSection = secName;
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq > 0)
                {
                    string key = line.Substring(0, eq).Trim();
                    string val = line.Substring(eq + 1).Trim();
                    if (key.Length > 0)
                        map[MakeSectionKeyId(currentSection, key)] = val;
                }
            }

            return map;
        }

        public static int FindKeyLineIndex(
            IList<string> lines,
            string targetSection,
            string targetKey,
            out string currentValue)
        {
            return FindKeyLineIndex(lines, targetSection, targetKey, out currentValue, out _);
        }

        public static int FindKeyLineIndex(
            IList<string> lines,
            string targetSection,
            string targetKey,
            out string currentValue,
            out bool foundSection)
        {
            currentValue = "";
            foundSection = string.IsNullOrEmpty(targetSection) || targetSection == "*";
            if (lines == null || string.IsNullOrEmpty(targetKey))
                return -1;

            string currentSection = "";
            bool filterBySection = !string.IsNullOrEmpty(targetSection) && targetSection != "*";

            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = (lines[i] ?? "").Trim();
                if (trimmed.Length == 0 || IsCommentLine(trimmed))
                    continue;

                if (IsSectionHeader(trimmed, out string secName))
                {
                    currentSection = secName;
                    if (filterBySection && string.Equals(currentSection, targetSection, StringComparison.OrdinalIgnoreCase))
                        foundSection = true;
                    continue;
                }

                if (filterBySection && !string.Equals(currentSection, targetSection, StringComparison.OrdinalIgnoreCase))
                    continue;

                int eq = trimmed.IndexOf('=');
                if (eq <= 0)
                    continue;

                string keyName = trimmed.Substring(0, eq).Trim();
                if (string.Equals(keyName, targetKey, StringComparison.OrdinalIgnoreCase))
                {
                    currentValue = trimmed.Substring(eq + 1).Trim();
                    return i;
                }
            }

            return -1;
        }

        public static bool SetOrInsertKey(
            List<string> lines,
            string targetSection,
            string key,
            string value,
            bool insertIfMissing)
        {
            int idx = FindKeyLineIndex(lines, targetSection, key, out string currentVal);
            if (idx >= 0)
            {
                if (ValuesEquivalent(currentVal, value))
                    return false;

                int eq = lines[idx].IndexOf('=');
                string left = lines[idx].Substring(0, eq).TrimEnd();
                lines[idx] = string.IsNullOrEmpty(value) ? (left + " =") : (left + " = " + value);
                return true;
            }

            if (!insertIfMissing)
                return false;

            InsertKeyInSection(lines, targetSection, key, value);
            return true;
        }

        public static void InsertKeyInSection(List<string> lines, string targetSection, string key, string value)
        {
            string formattedLine = string.IsNullOrEmpty(value) ? (key + " =") : (key + " = " + value);

            if (string.IsNullOrEmpty(targetSection) || targetSection == "*")
            {
                lines.Add(formattedLine);
                return;
            }

            int sectionHeaderIdx = -1;
            int nextSectionIdx = lines.Count;

            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = (lines[i] ?? "").Trim();
                if (IsSectionHeader(trimmed, out string secName))
                {
                    if (sectionHeaderIdx < 0)
                    {
                        if (string.Equals(secName, targetSection, StringComparison.OrdinalIgnoreCase))
                            sectionHeaderIdx = i;
                    }
                    else
                    {
                        nextSectionIdx = i;
                        break;
                    }
                }
            }

            if (sectionHeaderIdx >= 0)
            {
                int insertAt = nextSectionIdx;
                while (insertAt > sectionHeaderIdx + 1 && string.IsNullOrWhiteSpace(lines[insertAt - 1]))
                    insertAt--;
                lines.Insert(insertAt, formattedLine);
            }
            else
            {
                if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[lines.Count - 1]))
                    lines.Add("");
                lines.Add("[" + targetSection + "]");
                lines.Add(formattedLine);
            }
        }

        public static bool ValuesEquivalent(string a, string b)
        {
            string na = (a ?? "").Trim();
            string nb = (b ?? "").Trim();
            if (string.Equals(na, nb, StringComparison.Ordinal))
                return true;
            if (bool.TryParse(na, out bool ba) && bool.TryParse(nb, out bool bb))
                return ba == bb;
            if (decimal.TryParse(na, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal da) &&
                decimal.TryParse(nb, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal db))
                return da == db;
            return false;
        }

        public static bool IsCommentLine(string trimmed)
        {
            return trimmed.StartsWith("#") || trimmed.StartsWith(";");
        }

        public static bool IsSectionHeader(string trimmed, out string sectionName)
        {
            if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
            {
                sectionName = trimmed.Substring(1, trimmed.Length - 2).Trim();
                return true;
            }
            sectionName = "";
            return false;
        }
    }
}
