using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RepoModManager
{
    public sealed class LogConfigRule
    {
        public string FileName { get; set; } = "";
        public string Section { get; set; } = "";
        public string Key { get; set; } = "";
        public string OnValue { get; set; } = "true";
        public string OffValue { get; set; } = "false";

        public bool IsFixedRule =>
            string.Equals(OnValue.Trim(), OffValue.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public sealed class LogConfigState
    {
        public int RulesTotal { get; set; }
        public int ToggleRulesMatchedOnDisk { get; set; }
        public int ToggleCurrentlyOnCount { get; set; }
        public bool IsFullLogsEnabled =>
            ToggleRulesMatchedOnDisk > 0 && ToggleCurrentlyOnCount * 2 >= ToggleRulesMatchedOnDisk;
    }

    public sealed class LogConfigApplyResult
    {
        public bool Success { get; set; }
        public int FilesModified { get; set; }
        public int FilesCreated { get; set; }
        public int KeysUpdated { get; set; }
        public int KeysAlreadyMatching { get; set; }
        public int RulesSkipped { get; set; }
        public List<string> Warnings { get; } = new List<string>();
        public string Summary { get; set; } = "";
    }

    public static class LogConfigManager
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string GetConfigDir(string gameRootDir) =>
            RepoPaths.De(gameRootDir).Config;

        public static string GetRulesTxtPath(string gameRootDir) =>
            RepoPaths.De(gameRootDir).LogsConfigTxt;

        public static string GetPerformanceRulesTxtPath(string gameRootDir) =>
            RepoPaths.De(gameRootDir).ResolverNoobPerformeConfigTxt();

        private static string ResolverCaminhoCfgSeguro(string bepInExConfigDir, string fileName)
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
            if (!bepInExRoot.EndsWith("\\")) bepInExRoot += "\\";

            string completo = Path.GetFullPath(Path.Combine(configFull, norm));
            return completo.StartsWith(bepInExRoot, StringComparison.OrdinalIgnoreCase) ? completo : null;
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
                    if (IsSectionToken(parts[1], out string sec))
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
                    if (IsSectionToken(parts[1], out string sec))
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
                string cfgPath = ResolverCaminhoCfgSeguro(bepInExConfigDir, group.Key);
                if (string.IsNullOrEmpty(cfgPath) || !File.Exists(cfgPath))
                    continue;

                string[] lines;
                try { lines = File.ReadAllLines(cfgPath, Encoding.UTF8); }
                catch { continue; }

                foreach (var rule in group.Value)
                {
                    if (rule.IsFixedRule)
                        continue;

                    if (TryReadKeyValue(lines, rule.Section, rule.Key, out string currentVal))
                    {
                        state.ToggleRulesMatchedOnDisk++;
                        if (string.Equals(currentVal.Trim(), rule.OnValue.Trim(), StringComparison.OrdinalIgnoreCase))
                            state.ToggleCurrentlyOnCount++;
                    }
                }
            }

            return state;
        }

        /// <summary>
        /// Chame ao final de Instalar/Atualizar no instalador.
        /// Garante modo rapido em instalacoes novas e preserva quem ativou logs completos de proposito.
        /// </summary>
        public static LogConfigApplyResult ApplyAfterInstallOrUpdate(string gameRootDir)
        {
            string configDir = GetConfigDir(gameRootDir);
            string rulesTxt = GetRulesTxtPath(gameRootDir);

            if (!File.Exists(rulesTxt))
            {
                return new LogConfigApplyResult
                {
                    Success = false,
                    Summary = "LogsConfig.txt nao encontrado em BepInEx\\NoobSupremo\\NoobLog (pulando ajuste automatico)."
                };
            }

            EstadoLocal estado = EstadoLocalService.Ler(gameRootDir);

            // Se existir preferencia global de logs, prioriza para manter canais sincronizados
            bool? logsGlobal = EstadoLocalService.ObterLogsGlobal();
            bool enableFullLogs = logsGlobal ?? (estado.TemChaveLogsCompletos && estado.LogsCompletos);

            var result = ApplyLogsMode(configDir, rulesTxt, enableFullLogs);
            if (result.Success && (!estado.TemChaveLogsCompletos || (logsGlobal.HasValue && estado.LogsCompletos != logsGlobal.Value)))
            {
                EstadoLocalService.Atualizar(gameRootDir, e =>
                {
                    e.LogsCompletos = enableFullLogs;
                    e.TemChaveLogsCompletos = true;
                });
            }

            return result;
        }

        public static LogConfigApplyResult ApplyPerformancePreset(string gameRootDir, ModoGrafico modo)
        {
            if (!PackManifestService.PerfilUsaPresetPerforme(gameRootDir, modo, out bool usarDesempenho))
            {
                return new LogConfigApplyResult
                {
                    Success = true,
                    Summary = "Preset NoobPerforme não aplicável ao modo " + GraficoService.RotuloModo(modo) + "."
                };
            }

            string configDir = GetConfigDir(gameRootDir);
            string rulesTxt = GetPerformanceRulesTxtPath(gameRootDir);

            if (!File.Exists(rulesTxt))
            {
                return new LogConfigApplyResult
                {
                    Success = false,
                    Summary = "NoobPerformeConfig.txt não encontrado em BepInEx\\NoobSupremo\\NoobPerforme (pulando ajuste de configs)."
                };
            }

            var res = ApplyLogsMode(configDir, rulesTxt, enableFullLogs: usarDesempenho, createMissingFiles: true);
            if (res.Success)
            {
                string rotulo = GraficoService.RotuloModo(modo);
                string criadosTxt = res.FilesCreated > 0 ? $", {res.FilesCreated} criado(s)" : "";
                res.Summary =
                    $"NoobPerformeConfig ({rotulo}) aplicado | {res.KeysUpdated} chave(s) em {res.FilesModified} arquivo(s){criadosTxt} " +
                    $"({res.KeysAlreadyMatching} já estavam ok, {res.RulesSkipped} ignorada(s)).";
            }
            return res;
        }

        public static LogConfigApplyResult ApplyLogsMode(string bepInExConfigDir, string rulesTxtPath, bool enableFullLogs, bool createMissingFiles = false)
        {
            var result = new LogConfigApplyResult();

            if (string.IsNullOrWhiteSpace(rulesTxtPath) || !File.Exists(rulesTxtPath))
            {
                result.Success = false;
                result.Summary = $"Arquivo de lista nao encontrado: {rulesTxtPath}";
                return result;
            }

            if (string.IsNullOrWhiteSpace(bepInExConfigDir))
            {
                result.Success = false;
                result.Summary = "Caminho da pasta BepInEx\\config invalido.";
                return result;
            }

            var rules = LoadRules(rulesTxtPath);
            if (rules.Count == 0)
            {
                result.Success = false;
                result.Summary = "Nenhuma regra valida encontrada no LogsConfig.txt.";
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
                string cfgPath = ResolverCaminhoCfgSeguro(bepInExConfigDir, group.Key);
                if (string.IsNullOrEmpty(cfgPath))
                {
                    result.RulesSkipped += group.Value.Count;
                    continue;
                }

                bool arquivoNovo = !File.Exists(cfgPath);
                if (arquivoNovo && !createMissingFiles)
                {
                    result.RulesSkipped += group.Value.Count;
                    continue;
                }

                try
                {
                    var lines = arquivoNovo
                        ? new List<string>()
                        : new List<string>(File.ReadAllLines(cfgPath, Encoding.UTF8));
                    bool fileChanged = false;

                    foreach (var rule in group.Value)
                    {
                        string targetVal = enableFullLogs ? rule.OnValue : rule.OffValue;
                        int idx = FindKeyLineIndex(lines, rule.Section, rule.Key, out string currentVal);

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
                            InsertKeyInSection(lines, rule.Section, rule.Key, targetVal);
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
                        string dirCfg = Path.GetDirectoryName(cfgPath);
                        if (!string.IsNullOrEmpty(dirCfg))
                            Directory.CreateDirectory(dirCfg);
                        File.WriteAllLines(cfgPath, lines, Utf8NoBom);
                        if (arquivoNovo) result.FilesCreated++;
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
            string modeLabel = enableFullLogs ? "Logs completos ATIVADOS" : "Logs extras DESATIVADOS (modo rapido)";
            string createdPart = result.FilesCreated > 0 ? $", {result.FilesCreated} criado(s)" : "";
            result.Summary =
                $"{modeLabel} | {result.KeysUpdated} chave(s) em {result.FilesModified} arquivo(s){createdPart} " +
                $"({result.KeysAlreadyMatching} ja estavam ok, {result.RulesSkipped} ignorada(s)). " +
                "Valido na proxima abertura do jogo.";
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

        private static bool TryReadKeyValue(IList<string> lines, string section, string key, out string value)
        {
            int idx = FindKeyLineIndex(lines, section, key, out value);
            return idx >= 0;
        }

        private static int FindKeyLineIndex(IList<string> lines, string targetSection, string targetKey, out string currentValue)
        {
            currentValue = "";
            string currentSection = "";
            bool filterBySection = !string.IsNullOrEmpty(targetSection);

            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#"))
                    continue;

                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    currentSection = trimmed.Substring(1, trimmed.Length - 2).Trim();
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

        private static void InsertKeyInSection(List<string> lines, string targetSection, string key, string value)
        {
            int sectionHeaderIdx = -1;
            int nextSectionIdx = lines.Count;

            for (int i = 0; i < lines.Count; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    string secName = trimmed.Substring(1, trimmed.Length - 2).Trim();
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
                lines.Insert(insertAt, $"{key} = {value}");
            }
            else
            {
                if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[lines.Count - 1]))
                    lines.Add("");
                lines.Add($"[{targetSection}]");
                lines.Add($"{key} = {value}");
            }
        }

        private static bool IsSectionToken(string token, out string sectionName)
        {
            if (token.Length >= 2 && token[0] == '[' && token[token.Length - 1] == ']')
            {
                sectionName = token.Substring(1, token.Length - 2).Trim();
                return true;
            }
            sectionName = "";
            return false;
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
