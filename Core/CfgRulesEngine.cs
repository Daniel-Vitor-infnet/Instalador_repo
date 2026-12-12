using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RepoModManager
{
    /// <summary>
    /// Motor generico para listas de regras no formato:
    ///   Arquivo.cfg ; [Secao] ; Chave ; ValorOn ; ValorOff
    /// Usado por LogsConfig.txt (Logs) e NoobPerformeConfig.txt (Perfis Graficos).
    /// </summary>
    internal static class CfgRulesEngine
    {
        public static string ResolveCfgPathSafe(string bepInExConfigDir, string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(bepInExConfigDir))
                return null;

            string norm = fileName.Trim().Replace('/', '\\').TrimStart('\\');
            const string pref = @"BepInEx\config\";
            if (norm.StartsWith(pref, StringComparison.OrdinalIgnoreCase))
                norm = norm.Substring(pref.Length);

            if (string.IsNullOrWhiteSpace(norm) || Path.IsPathRooted(norm))
                return null;

            string configFull = Path.GetFullPath(bepInExConfigDir);
            string bepInExRoot = Path.GetDirectoryName(configFull.TrimEnd('\\')) ?? configFull;
            if (!bepInExRoot.EndsWith("\\"))
                bepInExRoot += "\\";

            string fullPath = Path.GetFullPath(Path.Combine(configFull, norm));
            return fullPath.StartsWith(bepInExRoot, StringComparison.OrdinalIgnoreCase) ? fullPath : null;
        }

        public static List<LogConfigRule> LoadRules(string rulesTxtPath)
        {
            var rules = new List<LogConfigRule>();
            if (string.IsNullOrWhiteSpace(rulesTxtPath) || !File.Exists(rulesTxtPath))
                return rules;

            foreach (string rawLine in File.ReadAllLines(rulesTxtPath, Encoding.UTF8))
            {
                string line = StripInlineComment(rawLine).Trim();
                if (string.IsNullOrEmpty(line))
                    continue;

                string[] parts = line.Split(';');
                for (int i = 0; i < parts.Length; i++)
                    parts[i] = parts[i].Trim();

                if (parts.Length < 2 || string.IsNullOrEmpty(parts[0]))
                    continue;

                var rule = new LogConfigRule { FileName = parts[0] };

                if (parts.Length == 2)
                {
                    rule.Key = parts[1];
                }
                else if (parts.Length == 3)
                {
                    if (BepInExCfgHelper.IsSectionHeader(parts[1], out string sec))
                    {
                        rule.Section = sec;
                        rule.Key = parts[2];
                    }
                    else
                    {
                        rule.Key = parts[1];
                        rule.OnValue = parts[2];
                    }
                }
                else if (parts.Length == 4)
                {
                    rule.Key = parts[1];
                    rule.OnValue = parts[2];
                    rule.OffValue = parts[3];
                }
                else
                {
                    if (BepInExCfgHelper.IsSectionHeader(parts[1], out string sec))
                        rule.Section = sec;
                    rule.Key = parts[2];
                    rule.OnValue = parts[3];
                    rule.OffValue = parts[4];
                }

                if (!string.IsNullOrEmpty(rule.Key))
                    rules.Add(rule);
            }

            return rules;
        }

        public static LogConfigState InspectState(string bepInExConfigDir, string rulesTxtPath)
        {
            var state = new LogConfigState();
            var rules = LoadRules(rulesTxtPath);
            state.RulesTotal = rules.Count;

            if (rules.Count == 0 || string.IsNullOrWhiteSpace(bepInExConfigDir) || !Directory.Exists(bepInExConfigDir))
                return state;

            foreach (var group in GroupByFile(rules))
            {
                string cfgPath = ResolveCfgPathSafe(bepInExConfigDir, group.Key);
                if (string.IsNullOrEmpty(cfgPath) || !File.Exists(cfgPath))
                    continue;

                string[] lines;
                try { lines = File.ReadAllLines(cfgPath, Encoding.UTF8); }
                catch { continue; }

                foreach (var rule in group.Value)
                {
                    if (rule.IsFixedRule)
                        continue;

                    if (BepInExCfgHelper.FindKeyLineIndex(lines, rule.Section, rule.Key, out string currentVal) >= 0)
                    {
                        state.ToggleRulesMatchedOnDisk++;
                        if (string.Equals(currentVal.Trim(), rule.OnValue.Trim(), StringComparison.OrdinalIgnoreCase))
                            state.ToggleCurrentlyOnCount++;
                    }
                }
            }

            return state;
        }

        public static LogConfigApplyResult ApplyRules(
            string bepInExConfigDir,
            string rulesTxtPath,
            bool useOnValue,
            string sourceDisplayName,
            string modeLabel,
            bool createMissingFiles = false)
        {
            var result = new LogConfigApplyResult();
            string srcName = string.IsNullOrWhiteSpace(sourceDisplayName) ? Path.GetFileName(rulesTxtPath ?? "regras.txt") : sourceDisplayName;

            if (string.IsNullOrWhiteSpace(rulesTxtPath) || !File.Exists(rulesTxtPath))
            {
                result.Success = false;
                result.Summary = $"Arquivo de regras não encontrado: {srcName}";
                return result;
            }

            if (string.IsNullOrWhiteSpace(bepInExConfigDir))
            {
                result.Success = false;
                result.Summary = "Caminho da pasta BepInEx\\config inválido.";
                return result;
            }

            var rules = LoadRules(rulesTxtPath);
            if (rules.Count == 0)
            {
                result.Success = false;
                result.Summary = $"Nenhuma regra válida encontrada em {srcName}.";
                return result;
            }

            if (!Directory.Exists(bepInExConfigDir))
            {
                result.Success = false;
                result.Summary = "Pasta BepInEx\\config ainda não existe.";
                return result;
            }

            foreach (var group in GroupByFile(rules))
            {
                string cfgPath = ResolveCfgPathSafe(bepInExConfigDir, group.Key);
                if (string.IsNullOrEmpty(cfgPath))
                {
                    result.RulesSkipped += group.Value.Count;
                    continue;
                }

                bool isNewFile = !File.Exists(cfgPath);
                if (isNewFile && !createMissingFiles)
                {
                    result.RulesSkipped += group.Value.Count;
                    continue;
                }

                try
                {
                    var lines = isNewFile
                        ? new List<string>()
                        : BepInExCfgHelper.SplitLines(File.ReadAllText(cfgPath, Encoding.UTF8));

                    bool fileChanged = false;

                    foreach (var rule in group.Value)
                    {
                        string targetVal = useOnValue ? rule.OnValue : rule.OffValue;
                        int idx = BepInExCfgHelper.FindKeyLineIndex(lines, rule.Section, rule.Key, out string currentVal);

                        if (idx >= 0)
                        {
                            if (string.Equals(currentVal.Trim(), targetVal.Trim(), StringComparison.OrdinalIgnoreCase))
                            {
                                result.KeysAlreadyMatching++;
                                continue;
                            }

                            int eq = lines[idx].IndexOf('=');
                            string leftSide = lines[idx].Substring(0, eq).TrimEnd();
                            lines[idx] = $"{leftSide} = {targetVal}";
                            fileChanged = true;
                            result.KeysUpdated++;
                        }
                        else if (!string.IsNullOrEmpty(rule.Section))
                        {
                            BepInExCfgHelper.InsertKeyInSection(lines, rule.Section, rule.Key, targetVal);
                            fileChanged = true;
                            result.KeysUpdated++;
                        }
                        else
                        {
                            result.RulesSkipped++;
                        }
                    }

                    if (fileChanged)
                    {
                        string content = string.Join(Environment.NewLine, lines) + Environment.NewLine;
                        GameStorageService.EscreverTextoSeguro(cfgPath, content);
                        if (isNewFile) result.FilesCreated++;
                        else result.FilesModified++;
                    }
                }
                catch (Exception ex)
                {
                    result.RulesSkipped += group.Value.Count;
                    result.Warnings.Add($"{group.Key}: {ex.Message}");
                }
            }

            result.Success = true;
            string createdPart = result.FilesCreated > 0 ? $", {result.FilesCreated} criado(s)" : "";
            result.Summary =
                $"{modeLabel} | {result.KeysUpdated} chave(s) em {result.FilesModified} arquivo(s){createdPart} " +
                $"({result.KeysAlreadyMatching} já estavam ok, {result.RulesSkipped} ignorada(s)).";
            return result;
        }

        private static Dictionary<string, List<LogConfigRule>> GroupByFile(List<LogConfigRule> rules)
        {
            var dict = new Dictionary<string, List<LogConfigRule>>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in rules)
            {
                if (!dict.TryGetValue(r.FileName, out var list))
                {
                    list = new List<LogConfigRule>();
                    dict[r.FileName] = list;
                }
                list.Add(r);
            }
            return dict;
        }

        private static string StripInlineComment(string line)
        {
            if (string.IsNullOrEmpty(line))
                return "";

            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("#"))
                return "";

            int hashIdx = line.IndexOf(" #", StringComparison.Ordinal);
            return hashIdx >= 0 ? line.Substring(0, hashIdx) : line;
        }
    }
}
