using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RepoModManager
{
    /// <summary>
    /// Migracao unica e silenciosa dos arquivos .txt/.dat antigos em %LOCALAPPDATA%\RepoModManager
    /// para um unico settings.json (schemaVersion 2).
    /// IMPORTANTE: Nunca apaga net_rules.dat (lido tambem pelo NoobCheck no PC ADM).
    /// </summary>
    internal static class SettingsMigration
    {
        public static bool MigrateIfNeeded()
        {
            if (AppSettingsStore.Exists())
            {
                RemoveAllMigratedLegacyFiles();
                return false;
            }

            try
            {
                var data = new AppSettingsData { SchemaVersion = 2 };

                string gamePath = ReadTrimmed(AppConfig.CaminhoConfigLocal);
                if (!string.IsNullOrEmpty(gamePath))
                    data.GamePath = gamePath;

                string graphic = ReadTrimmed(AppConfig.CaminhoModoGraficoGlobal);
                if (!string.IsNullOrEmpty(graphic))
                {
                    data.GlobalGraphicProfile = graphic;
                    data.HasGlobalGraphicProfile = true;
                }

                string logsRaw = ReadTrimmed(AppConfig.CaminhoLogsGlobal);
                if (!string.IsNullOrEmpty(logsRaw))
                    data.GlobalLogsDiagnostic = logsRaw.Equals("True", StringComparison.OrdinalIgnoreCase);

                string resetRaw = ReadTrimmed(AppConfig.CaminhoReset1Global);
                if (!string.IsNullOrEmpty(resetRaw))
                    data.Reset1Done = resetRaw.Equals("True", StringComparison.OrdinalIgnoreCase);

                string admToken = ReadTrimmed(AppConfig.CaminhoSessaoAdmin);
                if (!string.IsNullOrEmpty(admToken))
                    data.AdminSessionToken = admToken;

                string betaToken = ReadTrimmed(AppConfig.CaminhoSessaoBeta);
                if (!string.IsNullOrEmpty(betaToken))
                    data.BetaSessionToken = betaToken;

#if !STORE_BUILD
                string stableRepo = ReadTrimmed(AppConfig.CaminhoConfigRepoEstavelLocal);
                if (!string.IsNullOrEmpty(stableRepo))
                    data.LocalStableRepoPath = stableRepo;

                string betaRepo = ReadTrimmed(AppConfig.CaminhoConfigRepoBetaLocal);
                if (!string.IsNullOrEmpty(betaRepo))
                    data.LocalBetaRepoPath = betaRepo;

                if (File.Exists(AppConfig.CaminhoMigracaoIrrelevantes))
                {
                    var filesSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var keysSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (string raw in File.ReadAllLines(AppConfig.CaminhoMigracaoIrrelevantes, Encoding.UTF8))
                    {
                        string l = raw.Trim();
                        if (l.Length == 0 || l.StartsWith("#") || l.StartsWith(";")) continue;
                        string[] p = l.Split('|');
                        if (p.Length == 2 && p[1].Trim() == "*")
                        {
                            string a = p[0].Trim().Replace('\\', '/').TrimStart('/');
                            if (a.Length > 0) filesSet.Add(a);
                        }
                        else if (p.Length >= 3)
                        {
                            string a = p[0].Trim().Replace('\\', '/').TrimStart('/');
                            string s = p[1].Trim();
                            string k = string.Join("|", p.Skip(2)).Trim();
                            if (a.Length > 0 && k.Length > 0)
                                keysSet.Add(a + "|" + s + "|" + k);
                        }
                    }

                    data.MigrationIrrelevantFiles = filesSet.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                    data.MigrationIrrelevantKeys = keysSet.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                }
#endif

                AppSettingsStore.Save(data);
                RemoveAllMigratedLegacyFiles();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void RemoveAllMigratedLegacyFiles()
        {
            var candidates = new List<string>
            {
                AppConfig.CaminhoConfigLocal,
                AppConfig.CaminhoModoGraficoGlobal,
                AppConfig.CaminhoLogsGlobal,
                AppConfig.CaminhoReset1Global,
                AppConfig.CaminhoSessaoAdmin,
                AppConfig.CaminhoSessaoBeta
            };

#if !STORE_BUILD
            candidates.Add(AppConfig.CaminhoConfigRepoEstavelLocal);
            candidates.Add(AppConfig.CaminhoConfigRepoBetaLocal);
            candidates.Add(AppConfig.CaminhoMigracaoIrrelevantes);
#endif

            foreach (string path in candidates)
            {
                try
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch { }
            }
        }

        private static string ReadTrimmed(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return "";
                string txt = File.ReadAllText(path, Encoding.UTF8);
                if (!string.IsNullOrEmpty(txt) && txt[0] == '\uFEFF')
                    txt = txt.Substring(1);
                return txt.Trim();
            }
            catch
            {
                return "";
            }
        }
    }
}
