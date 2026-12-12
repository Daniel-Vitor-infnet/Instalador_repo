using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RepoModManager
{
    internal sealed class PerfilGraficoManifesto
    {
        public string[] Pastas { get; set; } = new string[0];
        public string PresetPerforme { get; set; } = "";
    }

    internal sealed class PackManifest
    {
        public int SchemaVersion { get; set; } = 1;
        public List<string> BaseCleanPlugins { get; set; } = new List<string>();
        public List<string> ManagedNoobFiles { get; set; } = new List<string>();
        public List<string> LoadableExtensions { get; set; } = new List<string>();
        public Dictionary<string, PerfilGraficoManifesto> GraphicProfiles { get; set; } =
            new Dictionary<string, PerfilGraficoManifesto>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class PackManifestService
    {
        private static readonly object CacheLock = new object();
        private static string _ultimaPasta = "";
        private static long _ultimoTicks;
        private static PackManifest _cacheManifest;

        public const string RelativoPackManifest = "BepInEx/NoobSupremo/pack_manifest.json";

        public static readonly string[] ExtensoesCarregaveisPadrao =
        {
            ".dll",
            ".repobundle",
            ".hhh"
        };

        public static PackManifest CriarPadrao()
        {
            var m = new PackManifest
            {
                SchemaVersion = 2,
                BaseCleanPlugins = new List<string>(AppConfig.PluginsMantidosNaBase),
                LoadableExtensions = new List<string>(ExtensoesCarregaveisPadrao),
                ManagedNoobFiles = new List<string>
                {
                    RelativoPackManifest,
                    AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.ArquivoCatalogoMods,
                    AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.ArquivoNetRules,
                    AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.PastaNoobLog + "/" + AppConfig.ArquivoLogsConfig,
                    AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.PastaNoobPerforme + "/" + AppConfig.ArquivoNoobPerformeConfig,
                    AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.PastaNoobPerforme + "/" + AppConfig.ArquivoNoobPerformeConfigLegado
                }
            };

            m.GraphicProfiles[GraficoService.PerfilDesempenho] = new PerfilGraficoManifesto
            {
                Pastas = new[] { GraficoService.PerfilDesempenho },
                PresetPerforme = GraficoService.PerfilDesempenho
            };
            m.GraphicProfiles[GraficoService.PerfilBatata] = new PerfilGraficoManifesto
            {
                Pastas = new[] { GraficoService.PerfilDesempenho, GraficoService.PerfilBatata },
                PresetPerforme = GraficoService.PerfilBatata
            };
            m.GraphicProfiles[GraficoService.PerfilQualidade] = new PerfilGraficoManifesto
            {
                Pastas = new[] { GraficoService.PerfilQualidade },
                PresetPerforme = ""
            };

            return m;
        }

        public static PackManifest Carregar(string pastaBase)
        {
            if (string.IsNullOrEmpty(pastaBase))
                return CriarPadrao();

            string caminho = RepoPaths.De(pastaBase).PackManifestJson;
            if (!File.Exists(caminho))
                return CriarPadrao();

            long ticks = 0;
            try { ticks = File.GetLastWriteTimeUtc(caminho).Ticks; } catch { }

            lock (CacheLock)
            {
                if (_cacheManifest != null &&
                    string.Equals(_ultimaPasta, pastaBase, StringComparison.OrdinalIgnoreCase) &&
                    _ultimoTicks == ticks)
                {
                    return _cacheManifest;
                }
            }

            PackManifest carregado = TentarParseArquivo(caminho, out _) ?? CriarPadrao();

            lock (CacheLock)
            {
                _ultimaPasta = pastaBase;
                _ultimoTicks = ticks;
                _cacheManifest = carregado;
            }

            return carregado;
        }

        public static PackManifest TentarParseArquivo(string caminhoArquivo, out string erro)
        {
            erro = null;
            try
            {
                if (!File.Exists(caminhoArquivo))
                {
                    erro = "Arquivo pack_manifest.json não encontrado.";
                    return null;
                }

                string json = File.ReadAllText(caminhoArquivo, Encoding.UTF8);
                if (!string.IsNullOrEmpty(json) && json[0] == '\uFEFF')
                    json = json.Substring(1);

                var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (root == null)
                {
                    erro = "JSON inválido (objeto raiz ausente).";
                    return null;
                }

                var padrao = CriarPadrao();
                var m = new PackManifest { SchemaVersion = 1 };

                if (root.TryGetValue("schemaVersion", out object sv) && sv != null)
                {
                    try { m.SchemaVersion = Convert.ToInt32(sv); } catch { }
                }

                var basePlugins = LerListaStrings(root, "baseCleanPlugins");
                m.BaseCleanPlugins = basePlugins.Count > 0 ? basePlugins : padrao.BaseCleanPlugins;

                var loadableExts = LerListaStrings(root, "loadableExtensions")
                    .Select(e => e.StartsWith(".") ? e.ToLowerInvariant() : ("." + e.ToLowerInvariant()))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                m.LoadableExtensions = loadableExts.Count > 0 ? loadableExts : padrao.LoadableExtensions;

                var managed = LerListaStrings(root, "managedNoobFiles")
                    .Select(s => s.Replace('\\', '/').TrimStart('/'))
                    .Where(s => !string.IsNullOrEmpty(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (!managed.Contains(RelativoPackManifest, StringComparer.OrdinalIgnoreCase))
                    managed.Insert(0, RelativoPackManifest);
                m.ManagedNoobFiles = managed.Count > 1 ? managed : padrao.ManagedNoobFiles;

                if (root.TryGetValue("graphicProfiles", out object gpObj) && gpObj is Dictionary<string, object> gpDict)
                {
                    foreach (var kv in gpDict)
                    {
                        var pd = kv.Value as Dictionary<string, object>;
                        if (pd == null) continue;

                        var pastas = LerListaStrings(pd, "folders").ToArray();
                        string preset = pd.TryGetValue("preset", out object pr) && pr != null ? pr.ToString().Trim() : "";

                        m.GraphicProfiles[kv.Key] = new PerfilGraficoManifesto
                        {
                            Pastas = pastas,
                            PresetPerforme = preset
                        };
                    }
                }

                if (m.GraphicProfiles.Count == 0)
                    m.GraphicProfiles = padrao.GraphicProfiles;

                return m;
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                return null;
            }
        }

        public static bool EhArquivoGerenciadoNoobSupremo(string caminhoRelativo, string pastaBaseOpcional = null)
        {
            string norm = (caminhoRelativo ?? "").Replace('\\', '/').TrimStart('/');
            if (norm.Equals(RelativoPackManifest, StringComparison.OrdinalIgnoreCase))
                return true;

            var padrao = CriarPadrao();
            if (padrao.ManagedNoobFiles.Any(f => f.Equals(norm, StringComparison.OrdinalIgnoreCase)))
                return true;

            PackManifest ativo = !string.IsNullOrEmpty(pastaBaseOpcional) ? Carregar(pastaBaseOpcional) : _cacheManifest;
            if (ativo != null && ativo.ManagedNoobFiles.Any(f => f.Equals(norm, StringComparison.OrdinalIgnoreCase)))
                return true;

            return false;
        }

        public static HashSet<string> ObterExtensoesModsCarregaveis(string pastaBase)
        {
            var m = Carregar(pastaBase);
            var list = (m.LoadableExtensions != null && m.LoadableExtensions.Count > 0)
                ? m.LoadableExtensions
                : new List<string>(ExtensoesCarregaveisPadrao);
            return new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
        }

        public static bool EhArquivoModCarregavel(string caminhoArquivo, string pastaBase = null)
        {
            if (string.IsNullOrWhiteSpace(caminhoArquivo))
                return false;
            string ext = Path.GetExtension(caminhoArquivo);
            if (string.IsNullOrEmpty(ext))
                return false;
            return ObterExtensoesModsCarregaveis(pastaBase).Contains(ext);
        }

        public static string[] ObterPastasCompostasGrafico(string pastaBase, ModoGrafico modo)
        {
            string nome = GraficoService.NomePerfil(modo);
            if (string.IsNullOrEmpty(nome)) return new string[0];

            var m = Carregar(pastaBase);
            if (m.GraphicProfiles.TryGetValue(nome, out var perfil) && perfil.Pastas != null && perfil.Pastas.Length > 0)
                return perfil.Pastas;

            switch (modo)
            {
                case ModoGrafico.Batata: return new[] { GraficoService.PerfilDesempenho, GraficoService.PerfilBatata };
                case ModoGrafico.Desempenho: return new[] { GraficoService.PerfilDesempenho };
                case ModoGrafico.Qualidade: return new[] { GraficoService.PerfilQualidade };
                default: return new string[0];
            }
        }

        public static bool PerfilUsaPresetPerforme(string pastaBase, ModoGrafico modo, out bool usarValorDesempenho)
        {
            usarValorDesempenho = true;
            string nome = GraficoService.NomePerfil(modo);
            if (string.IsNullOrEmpty(nome)) return false;

            var m = Carregar(pastaBase);
            if (m.GraphicProfiles.TryGetValue(nome, out var perfil))
            {
                if (string.IsNullOrWhiteSpace(perfil.PresetPerforme))
                    return false;
                usarValorDesempenho = !string.Equals(perfil.PresetPerforme, GraficoService.PerfilBatata, StringComparison.OrdinalIgnoreCase);
                return true;
            }

            if (modo == ModoGrafico.Desempenho) { usarValorDesempenho = true; return true; }
            if (modo == ModoGrafico.Batata) { usarValorDesempenho = false; return true; }
            return false;
        }

        public static List<string> ObterPluginsBaseLimpa(string pastaBase)
        {
            return Carregar(pastaBase).BaseCleanPlugins;
        }

        private static List<string> LerListaStrings(Dictionary<string, object> dict, string chave)
        {
            var res = new List<string>();
            if (dict == null || !dict.TryGetValue(chave, out object val) || val == null)
                return res;

            if (val is IEnumerable en && !(val is string))
            {
                foreach (object item in en)
                {
                    if (item != null)
                    {
                        string s = item.ToString().Trim();
                        if (!string.IsNullOrEmpty(s)) res.Add(s);
                    }
                }
            }
            return res;
        }
    }
}
