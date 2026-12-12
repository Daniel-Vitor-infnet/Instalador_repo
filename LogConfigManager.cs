using System;
using System.Collections.Generic;
using System.IO;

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
        public static string GetConfigDir(string gameRootDir) =>
            RepoPaths.De(gameRootDir).Config;

        public static string GetRulesTxtPath(string gameRootDir) =>
            RepoPaths.De(gameRootDir).LogsConfigTxt;

        public static string GetPerformanceRulesTxtPath(string gameRootDir) =>
            RepoPaths.De(gameRootDir).ResolverNoobPerformeConfigTxt();

        public static List<LogConfigRule> LoadRules(string rulesTxtPath) =>
            CfgRulesEngine.LoadRules(rulesTxtPath);

        public static LogConfigState InspectState(string bepInExConfigDir, string rulesTxtPath) =>
            CfgRulesEngine.InspectState(bepInExConfigDir, rulesTxtPath);

        public static LogConfigApplyResult ApplyAfterInstallOrUpdate(string gameRootDir)
        {
            string configDir = GetConfigDir(gameRootDir);
            string rulesTxt = GetRulesTxtPath(gameRootDir);

            if (!File.Exists(rulesTxt))
            {
                return new LogConfigApplyResult
                {
                    Success = false,
                    Summary = "LogsConfig.txt não encontrado em BepInEx\\NoobSupremo\\NoobLog (pulando ajuste automático)."
                };
            }

            EstadoLocal estado = EstadoLocalService.Ler(gameRootDir);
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

            string rotulo = GraficoService.RotuloModo(modo);
            return CfgRulesEngine.ApplyRules(
                configDir,
                rulesTxt,
                useOnValue: usarDesempenho,
                sourceDisplayName: Path.GetFileName(rulesTxt),
                modeLabel: $"NoobPerformeConfig ({rotulo}) aplicado",
                createMissingFiles: true);
        }

        public static LogConfigApplyResult ApplyLogsMode(
            string bepInExConfigDir,
            string rulesTxtPath,
            bool enableFullLogs,
            bool createMissingFiles = false)
        {
            string modeLabel = enableFullLogs
                ? "Logs completos ATIVADOS"
                : "Logs extras DESATIVADOS (modo rápido)";

            var res = CfgRulesEngine.ApplyRules(
                bepInExConfigDir,
                rulesTxtPath,
                useOnValue: enableFullLogs,
                sourceDisplayName: "LogsConfig.txt",
                modeLabel: modeLabel,
                createMissingFiles: createMissingFiles);

            if (res.Success)
                res.Summary += " Válido na próxima abertura do jogo.";

            return res;
        }
    }
}
