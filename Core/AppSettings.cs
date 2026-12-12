using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace RepoModManager
{
    internal sealed class MigrationDecisionRecord
    {
        public string Action { get; set; } = "";        // "Keep" | "Replace"
        public string SourceValue { get; set; } = "";
        public string TargetValue { get; set; } = "";
        public string DecidedAtUtc { get; set; } = "";
    }

    internal sealed class FileHashCacheEntry
    {
        public long Size { get; set; }
        public long LastWriteUtcTicks { get; set; }
        public string GitBlobSha1 { get; set; } = "";
    }

    internal sealed class AppSettingsData
    {
        public int SchemaVersion { get; set; } = 2;

        // Configuracoes globais do PC / instalador
        public string GamePath { get; set; } = "";
        public string GlobalGraphicProfile { get; set; } = "Original";
        public bool HasGlobalGraphicProfile { get; set; }
        public bool? GlobalLogsDiagnostic { get; set; }
        public bool Reset1Done { get; set; }

        // Sessoes locais (HMAC-SHA256 vinculado a maquina)
        public string AdminSessionToken { get; set; } = "";
        public string BetaSessionToken { get; set; } = "";

        // Caminhos dos repositorios Git locais (somente ADM standalone)
        public string LocalStableRepoPath { get; set; } = "";
        public string LocalBetaRepoPath { get; set; } = "";

        // Migracao 3 Etapas (ADM): irrelevantes permanentes + decisoes Manter/Substituir por (Direcao|Etapa|Arq|Secao|Chave)
        public List<string> MigrationIrrelevantFiles { get; set; } = new List<string>();
        public List<string> MigrationIrrelevantKeys { get; set; } = new List<string>();
        public Dictionary<string, MigrationDecisionRecord> MigrationDecisions { get; set; } =
            new Dictionary<string, MigrationDecisionRecord>(StringComparer.OrdinalIgnoreCase);

        // Cache de versoes de mods para consulta hibrida no Thunderstore (ChaveId -> VersaoInstalada)
        public Dictionary<string, string> KnownModVersions { get; set; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string LastThunderstoreSyncUtc { get; set; } = "";

        // Cache rapido de SHA-1 de disco por (Tamanho + Timestamp)
        public Dictionary<string, FileHashCacheEntry> DiskHashCache { get; set; } =
            new Dictionary<string, FileHashCacheEntry>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class AppSettingsStore
    {
        private static readonly object SyncLock = new object();
        private static AppSettingsData _cached;

        public static string SettingsPath => Path.Combine(AppConfig.PastaDadosAppLocal, "settings.json");

        public static bool Exists()
        {
            return File.Exists(SettingsPath);
        }

        public static AppSettingsData Load(bool forceReload = false)
        {
            lock (SyncLock)
            {
                if (!forceReload && _cached != null)
                    return _cached;

                var data = new AppSettingsData();
                if (File.Exists(SettingsPath))
                {
                    try
                    {
                        string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
                        if (!string.IsNullOrEmpty(json) && json[0] == '\uFEFF')
                            json = json.Substring(1);

                        var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var parsed = ser.Deserialize<AppSettingsData>(json);
                        if (parsed != null)
                            data = Normalize(parsed);
                    }
                    catch
                    {
                        data = new AppSettingsData();
                    }
                }

                _cached = data;
                return _cached;
            }
        }

        public static void Save(AppSettingsData data)
        {
            if (data == null) return;

            lock (SyncLock)
            {
                data = Normalize(data);
                data.SchemaVersion = 2;

                Directory.CreateDirectory(AppConfig.PastaDadosAppLocal);
                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                string json = ser.Serialize(data);

                string tmp = SettingsPath + ".tmp";
                File.WriteAllText(tmp, json, AppConfig.Utf8SemBom);
                if (File.Exists(SettingsPath))
                    File.Copy(tmp, SettingsPath, true);
                else
                    File.Move(tmp, SettingsPath);

                try
                {
                    if (File.Exists(tmp))
                        File.Delete(tmp);
                }
                catch { }

                _cached = data;
            }
        }

        public static AppSettingsData Update(Action<AppSettingsData> mutator)
        {
            lock (SyncLock)
            {
                var current = Load();
                mutator?.Invoke(current);
                Save(current);
                return current;
            }
        }

        public static void ClearMemoryCache()
        {
            lock (SyncLock)
            {
                _cached = null;
            }
        }

        private static AppSettingsData Normalize(AppSettingsData d)
        {
            if (d.MigrationIrrelevantFiles == null)
                d.MigrationIrrelevantFiles = new List<string>();
            if (d.MigrationIrrelevantKeys == null)
                d.MigrationIrrelevantKeys = new List<string>();
            if (d.MigrationDecisions == null)
                d.MigrationDecisions = new Dictionary<string, MigrationDecisionRecord>(StringComparer.OrdinalIgnoreCase);
            else
                d.MigrationDecisions = new Dictionary<string, MigrationDecisionRecord>(d.MigrationDecisions, StringComparer.OrdinalIgnoreCase);

            if (d.KnownModVersions == null)
                d.KnownModVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            else
                d.KnownModVersions = new Dictionary<string, string>(d.KnownModVersions, StringComparer.OrdinalIgnoreCase);

            if (d.DiskHashCache == null)
                d.DiskHashCache = new Dictionary<string, FileHashCacheEntry>(StringComparer.OrdinalIgnoreCase);
            else
                d.DiskHashCache = new Dictionary<string, FileHashCacheEntry>(d.DiskHashCache, StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(d.GlobalGraphicProfile))
                d.GlobalGraphicProfile = "Original";

            return d;
        }
    }
}
