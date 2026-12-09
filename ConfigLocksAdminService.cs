using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    internal sealed class ChaveCfgGitBeta
    {
        public string Secao { get; set; } = "";
        public string Chave { get; set; } = "";
        public string ValorGitBeta { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string ValorPadrao { get; set; } = "";
        public string TipoOuAceitos { get; set; } = "";
        public ModoTravaConfig Modo { get; set; } = ModoTravaConfig.Neutro;
    }

    internal sealed class ArquivoCfgGitBeta
    {
        public string CaminhoRelativoRepo { get; set; } = "";
        public string CaminhoRelativoCfg { get; set; } = "";
        public string ShaRemoto { get; set; } = "";
        public string PluginGuid { get; set; } = "";
        public string PluginNome { get; set; } = "";
        public string DllAssociada { get; set; } = "";
        public ModoTravaConfig ModoArquivo { get; set; } = ModoTravaConfig.Neutro;
        public List<ChaveCfgGitBeta> Chaves { get; set; } = new List<ChaveCfgGitBeta>();

        public bool TemQualquerRegra =>
            ModoArquivo != ModoTravaConfig.Neutro || Chaves.Any(c => c.Modo != ModoTravaConfig.Neutro);
    }

    internal sealed class ModDllAgrupadoGitBeta
    {
        public string NomeDll { get; set; } = "";
        public string CaminhoDllRepo { get; set; } = "";
        public List<ArquivoCfgGitBeta> Configs { get; set; } = new List<ArquivoCfgGitBeta>();

        public bool TemQualquerRegra => Configs.Any(c => c.TemQualquerRegra);
    }

    internal static class ConfigLocksAdminService
    {
        public static bool TentarCarregarRegras(string pastaBase, out List<RegraTravaConfig> regras)
        {
            regras = new List<RegraTravaConfig>();
            if (string.IsNullOrEmpty(pastaBase)) return false;

            string caminho = RepoPaths.De(pastaBase).NetRulesDat;
            if (!File.Exists(caminho)) return false;

            try
            {
                return NetRulesCodec.TryDecode(File.ReadAllBytes(caminho), AppConfig.ChaveAssinaturaSync, out regras);
            }
            catch
            {
                regras = new List<RegraTravaConfig>();
                return false;
            }
        }

        public static List<RegraTravaConfig> CarregarRegras(string pastaBase, bool fallbackGlobalAdmin = false)
        {
            if (TentarCarregarRegras(pastaBase, out var regras))
                return regras;

            if (fallbackGlobalAdmin && File.Exists(AppConfig.CaminhoNetRulesGlobal))
            {
                try
                {
                    if (NetRulesCodec.TryDecode(File.ReadAllBytes(AppConfig.CaminhoNetRulesGlobal), AppConfig.ChaveAssinaturaSync, out var globais))
                        return globais;
                }
                catch { }
            }

            return new List<RegraTravaConfig>();
        }

        public static string SalvarRegras(string pastaJogo, List<RegraTravaConfig> regras, out bool salvouNoGitBeta)
        {
            salvouNoGitBeta = false;
            var filtradas = (regras ?? new List<RegraTravaConfig>())
                .Where(r => r.Modo != ModoTravaConfig.Neutro)
                .OrderBy(r => r.CfgFile, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Section, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            byte[] dados = NetRulesCodec.Encode(filtradas, AppConfig.ChaveAssinaturaSync);

            // 1. Pasta do jogo
            string destinoJogo = RepoPaths.De(pastaJogo).NetRulesDat;
            GameStorageService.EscreverBytesSeguro(destinoJogo, dados);

            // 2. Global no PC do Admin
            try { GameStorageService.EscreverBytesSeguro(AppConfig.CaminhoNetRulesGlobal, dados); } catch { }

            // 3. Direto no repositorio Git Beta local (standalone .exe)
#if !STORE_BUILD
            string pastaBeta = ObterPastaRepoBetaSalvaOuPadrao();
            if (!string.IsNullOrEmpty(pastaBeta) && Directory.Exists(Path.Combine(pastaBeta, ".git")))
            {
                string destinoGit = RepoPaths.De(pastaBeta).NetRulesDat;
                GameStorageService.EscreverBytesSeguro(destinoGit, dados);
                salvouNoGitBeta = true;
                return destinoGit;
            }
#endif
            return destinoJogo;
        }

#if !STORE_BUILD
        public static string ObterPastaRepoBetaSalvaOuPadrao()
        {
            try
            {
                if (File.Exists(AppConfig.CaminhoConfigRepoBetaLocal))
                {
                    string salvo = File.ReadAllText(AppConfig.CaminhoConfigRepoBetaLocal, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(salvo) && Directory.Exists(salvo))
                        return salvo;
                }
            }
            catch { }
            return Directory.Exists(AppConfig.PastaRepoBetaPadrao) ? AppConfig.PastaRepoBetaPadrao : "";
        }
#endif

        public static bool ArquivoInteiroProtegidoAdmin(string caminhoRelativoRepo, List<RegraTravaConfig> regras)
        {
            if (regras == null || regras.Count == 0) return false;
            foreach (var r in regras)
                if (r.Modo == ModoTravaConfig.Admin && r.EhArquivoInteiro && RegraCasaComCaminhoRepo(r, caminhoRelativoRepo))
                    return true;
            return false;
        }

        public static List<RegraTravaConfig> ObterChavesAdminDoArquivo(string caminhoRelativoRepo, List<RegraTravaConfig> regras)
        {
            var lista = new List<RegraTravaConfig>();
            if (regras == null || regras.Count == 0) return lista;
            foreach (var r in regras)
                if (r.Modo == ModoTravaConfig.Admin && !r.EhArquivoInteiro && RegraCasaComCaminhoRepo(r, caminhoRelativoRepo))
                    lista.Add(r);
            return lista;
        }

        public static bool ArquivoTemAlgumaRegraImutavel(string caminhoRelativoRepo, List<RegraTravaConfig> regras)
        {
            if (regras == null || regras.Count == 0) return false;
            foreach (var r in regras)
                if (r.Modo == ModoTravaConfig.Imutavel && RegraCasaComCaminhoRepo(r, caminhoRelativoRepo))
                    return true;
            return false;
        }

        public static ModoTravaConfig ObterModoEfetivoChave(string relRepo, string secao, string chave, List<RegraTravaConfig> regras)
        {
            if (regras == null || regras.Count == 0) return ModoTravaConfig.Neutro;
            ModoTravaConfig modoArq = ModoTravaConfig.Neutro;

            foreach (var r in regras)
            {
                if (!RegraCasaComCaminhoRepo(r, relRepo)) continue;
                if (r.EhArquivoInteiro) { modoArq = r.Modo; continue; }
                if (string.Equals(r.Key, chave, StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrEmpty(r.Section) || r.Section == "*" || string.Equals(r.Section, secao, StringComparison.OrdinalIgnoreCase)))
                    return r.Modo;
            }
            return modoArq;
        }

        public static string AplicarGitPreservandoChavesAdmin(
            string textoLocal,
            string textoRemoto,
            List<RegraTravaConfig> regrasAdminChaves,
            out int chavesPreservadas)
        {
            chavesPreservadas = 0;
            if (string.IsNullOrEmpty(textoLocal) || regrasAdminChaves == null || regrasAdminChaves.Count == 0)
                return LimparBom(textoRemoto);

            var mapaLocal = ExtrairMapaValoresSimples(textoLocal);
            string[] linhasRemotas = LimparBom(textoRemoto).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            var saida = new List<string>(linhasRemotas.Length);
            string secaoAtual = "";

            foreach (string linha in linhasRemotas)
            {
                string trim = linha.Trim();
                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";")) { saida.Add(linha); continue; }
                if (trim.StartsWith("[") && trim.EndsWith("]")) { secaoAtual = trim.Substring(1, trim.Length - 2).Trim(); saida.Add(linha); continue; }

                int eq = linha.IndexOf('=');
                if (eq > 0)
                {
                    string chave = linha.Substring(0, eq).Trim();
                    bool ehAdmin = regrasAdminChaves.Any(r =>
                        string.Equals(r.Key, chave, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrEmpty(r.Section) || r.Section == "*" || string.Equals(r.Section, secaoAtual, StringComparison.OrdinalIgnoreCase)));

                    if (ehAdmin && mapaLocal.TryGetValue(secaoAtual + "\u001F" + chave, out string valLocal))
                    {
                        string prefixo = linha.Substring(0, eq).TrimEnd();
                        saida.Add(string.IsNullOrEmpty(valLocal) ? (prefixo + " =") : (prefixo + " = " + valLocal));
                        chavesPreservadas++;
                        continue;
                    }
                }
                saida.Add(linha);
            }
            return string.Join(Environment.NewLine, saida);
        }

        public static bool ArquivoInteiroTravadoParaUsuario(string caminhoRelativoRepo, List<RegraTravaConfig> regras)
        {
            if (regras == null || regras.Count == 0) return false;
            foreach (var r in regras)
                if ((r.Modo == ModoTravaConfig.Imutavel || r.Modo == ModoTravaConfig.Admin) &&
                    r.EhArquivoInteiro && RegraCasaComCaminhoRepo(r, caminhoRelativoRepo))
                    return true;
            return false;
        }

        public static List<RegraTravaConfig> ObterChavesTravadasDoArquivo(string caminhoRelativoRepo, List<RegraTravaConfig> regras)
        {
            var lista = new List<RegraTravaConfig>();
            if (regras == null || regras.Count == 0) return lista;
            foreach (var r in regras)
                if ((r.Modo == ModoTravaConfig.Imutavel || r.Modo == ModoTravaConfig.Admin) &&
                    !r.EhArquivoInteiro && RegraCasaComCaminhoRepo(r, caminhoRelativoRepo))
                    lista.Add(r);
            return lista;
        }

        // Para o usuário comum: aplica do Git apenas as chaves travadas (Imutavel/Admin) e preserva as chaves Neutras do disco.
        public static string AplicarChavesTravadasPreservandoNeutras(
            string textoLocal,
            string textoRemoto,
            List<RegraTravaConfig> regrasTravadasChaves,
            out int chavesAplicadas)
        {
            chavesAplicadas = 0;
            if (string.IsNullOrEmpty(textoLocal) || regrasTravadasChaves == null || regrasTravadasChaves.Count == 0)
                return LimparBom(textoLocal ?? textoRemoto ?? "");

            var mapaRemoto = ExtrairMapaValoresSimples(textoRemoto);
            string[] linhasLocais = LimparBom(textoLocal).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            var saida = new List<string>(linhasLocais.Length);
            string secaoAtual = "";

            foreach (string linha in linhasLocais)
            {
                string trim = linha.Trim();
                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";")) { saida.Add(linha); continue; }
                if (trim.StartsWith("[") && trim.EndsWith("]")) { secaoAtual = trim.Substring(1, trim.Length - 2).Trim(); saida.Add(linha); continue; }

                int eq = linha.IndexOf('=');
                if (eq > 0)
                {
                    string chave = linha.Substring(0, eq).Trim();
                    bool ehTravada = regrasTravadasChaves.Any(r =>
                        string.Equals(r.Key, chave, StringComparison.OrdinalIgnoreCase) &&
                        (string.IsNullOrEmpty(r.Section) || r.Section == "*" || string.Equals(r.Section, secaoAtual, StringComparison.OrdinalIgnoreCase)));

                    if (ehTravada && mapaRemoto.TryGetValue(secaoAtual + "\u001F" + chave, out string valRemoto))
                    {
                        string prefixo = linha.Substring(0, eq).TrimEnd();
                        saida.Add(string.IsNullOrEmpty(valRemoto) ? (prefixo + " =") : (prefixo + " = " + valRemoto));
                        chavesAplicadas++;
                        continue;
                    }
                }
                saida.Add(linha);
            }
            return string.Join(Environment.NewLine, saida);
        }

        // Associa cada .cfg do Git Beta a sua .dll mais provavel da arvore do Git Beta (zero acesso local)
        public static List<ModDllAgrupadoGitBeta> AgruparConfigsPorDllGitBeta(
            List<string> dllsGitBeta,
            List<ArquivoCfgGitBeta> configs)
        {
            var grupos = new Dictionary<string, ModDllAgrupadoGitBeta>(StringComparer.OrdinalIgnoreCase);

            foreach (string dllPath in dllsGitBeta)
            {
                string nomeDll = Path.GetFileName(dllPath);
                if (!grupos.ContainsKey(dllPath))
                {
                    grupos[dllPath] = new ModDllAgrupadoGitBeta
                    {
                        NomeDll = nomeDll,
                        CaminhoDllRepo = dllPath
                    };
                }
            }

            var avulsas = new ModDllAgrupadoGitBeta
            {
                NomeDll = "(Configs do Sistema / Sem DLL)",
                CaminhoDllRepo = ""
            };

            foreach (var cfg in configs)
            {
                string melhorDll = EncontrarMelhorDllParaCfg(cfg, dllsGitBeta);
                if (!string.IsNullOrEmpty(melhorDll) && grupos.TryGetValue(melhorDll, out var grupo))
                {
                    cfg.DllAssociada = grupo.NomeDll;
                    grupo.Configs.Add(cfg);
                }
                else
                {
                    cfg.DllAssociada = "";
                    avulsas.Configs.Add(cfg);
                }
            }

            var lista = grupos.Values
                .Where(g => g.Configs.Count > 0)
                .OrderByDescending(g => g.TemQualquerRegra)
                .ThenBy(g => g.NomeDll, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (avulsas.Configs.Count > 0)
                lista.Add(avulsas);

            return lista;
        }

        private static string EncontrarMelhorDllParaCfg(ArquivoCfgGitBeta cfg, List<string> dlls)
        {
            if (dlls == null || dlls.Count == 0) return null;
            if (Path.GetFileName(cfg.CaminhoRelativoCfg).Equals("BepInEx.cfg", StringComparison.OrdinalIgnoreCase))
                return null;

            string stemCfg = NormToken(Path.GetFileNameWithoutExtension(cfg.CaminhoRelativoCfg));
            string stemGuid = NormToken(cfg.PluginGuid);
            string stemNome = NormToken(cfg.PluginNome);
            string[] partesGuid = (cfg.PluginGuid ?? "").Split(new[] { '.', '_', '-', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string ultimoGuid = partesGuid.Length > 0 ? NormToken(partesGuid[partesGuid.Length - 1]) : "";

            string melhor = null;
            int melhorScore = 0;

            foreach (string dllPath in dlls)
            {
                string dllStem = NormToken(Path.GetFileNameWithoutExtension(dllPath));
                string pastaPai = NormToken(Path.GetFileName(Path.GetDirectoryName(dllPath) ?? ""));
                if (string.IsNullOrEmpty(dllStem)) continue;

                int score = 0;
                if (dllStem == stemNome && stemNome.Length >= 3) score += 100;
                if (dllStem == ultimoGuid && ultimoGuid.Length >= 3) score += 95;
                if (dllStem == stemCfg && stemCfg.Length >= 3) score += 90;
                if (!string.IsNullOrEmpty(stemGuid) && stemGuid.Contains(dllStem) && dllStem.Length >= 4) score += 60;
                if (!string.IsNullOrEmpty(stemCfg) && stemCfg.Contains(dllStem) && dllStem.Length >= 4) score += 55;
                if (!string.IsNullOrEmpty(pastaPai) && pastaPai.Length >= 4 &&
                    (stemCfg.Contains(pastaPai) || stemGuid.Contains(pastaPai))) score += 40;

                if (score > melhorScore)
                {
                    melhorScore = score;
                    melhor = dllPath;
                }
            }

            return melhorScore >= 40 ? melhor : null;
        }

        private static string NormToken(string s)
            => Regex.Replace((s ?? "").ToLowerInvariant(), @"[^a-z0-9]", "");

        public static ArquivoCfgGitBeta ParseConteudoCfgRemoto(
            string caminhoRelativoRepo,
            string shaRemoto,
            string conteudo,
            List<RegraTravaConfig> regrasExistentes)
        {
            string normRepo = (caminhoRelativoRepo ?? "").Replace('\\', '/').TrimStart('/');
            string relCfg = normRepo.StartsWith(AppConfig.PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase)
                ? normRepo.Substring((AppConfig.PastaBepInEx + "/config/").Length)
                : normRepo;

            var arq = new ArquivoCfgGitBeta
            {
                CaminhoRelativoRepo = normRepo,
                CaminhoRelativoCfg = relCfg,
                ShaRemoto = shaRemoto ?? ""
            };

            if (Path.GetFileName(relCfg).Equals("BepInEx.cfg", StringComparison.OrdinalIgnoreCase))
            {
                arq.PluginGuid = "BepInEx";
                arq.PluginNome = "BepInEx Core";
            }

            string[] linhas = LimparBom(conteudo ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            string secaoAtual = "";
            var descLinhas = new List<string>();
            var metaLinhas = new List<string>();
            string defaultVal = "";

            foreach (string linha in linhas)
            {
                string trim = linha.Trim();
                if (trim.Length == 0) { descLinhas.Clear(); metaLinhas.Clear(); defaultVal = ""; continue; }

                if (trim.StartsWith("##"))
                {
                    string txt = trim.Substring(2).Trim();
                    if (txt.StartsWith("Settings file was created by plugin ", StringComparison.OrdinalIgnoreCase))
                        arq.PluginNome = txt.Substring("Settings file was created by plugin ".Length).Trim();
                    else if (txt.StartsWith("Plugin GUID:", StringComparison.OrdinalIgnoreCase))
                        arq.PluginGuid = txt.Substring("Plugin GUID:".Length).Trim();
                    else if (!string.IsNullOrEmpty(txt))
                        descLinhas.Add(txt);
                    continue;
                }

                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    descLinhas.Clear(); metaLinhas.Clear(); defaultVal = "";
                    continue;
                }

                if (trim.StartsWith("#") || trim.StartsWith(";"))
                {
                    string txt = trim.Substring(1).Trim();
                    if (txt.StartsWith("Default value:", StringComparison.OrdinalIgnoreCase))
                        defaultVal = txt.Substring("Default value:".Length).Trim();
                    else if (txt.StartsWith("Setting type:", StringComparison.OrdinalIgnoreCase) ||
                             txt.StartsWith("Acceptable values:", StringComparison.OrdinalIgnoreCase) ||
                             txt.StartsWith("Acceptable value range:", StringComparison.OrdinalIgnoreCase))
                        metaLinhas.Add(txt);
                    else if (!string.IsNullOrEmpty(txt) && descLinhas.Count == 0)
                        descLinhas.Add(txt);
                    continue;
                }

                int eq = linha.IndexOf('=');
                if (eq > 0)
                {
                    string chave = linha.Substring(0, eq).Trim();
                    string valor = linha.Substring(eq + 1).Trim();
                    if (!string.IsNullOrEmpty(chave))
                    {
                        arq.Chaves.Add(new ChaveCfgGitBeta
                        {
                            Secao = secaoAtual,
                            Chave = chave,
                            ValorGitBeta = valor,
                            Descricao = string.Join(Environment.NewLine, descLinhas),
                            ValorPadrao = defaultVal,
                            TipoOuAceitos = string.Join(" | ", metaLinhas),
                            Modo = ModoTravaConfig.Neutro
                        });
                    }
                }
                descLinhas.Clear(); metaLinhas.Clear(); defaultVal = "";
            }

            AplicarRegrasNoArquivo(arq, regrasExistentes);
            return arq;
        }

        private static void AplicarRegrasNoArquivo(ArquivoCfgGitBeta arq, List<RegraTravaConfig> regras)
        {
            if (regras == null || regras.Count == 0) return;

            foreach (var r in regras)
            {
                if (!RegraPertenceAoArquivo(r, arq)) continue;

                if (r.EhArquivoInteiro)
                {
                    arq.ModoArquivo = r.Modo;
                    foreach (var c in arq.Chaves) c.Modo = r.Modo;
                    continue;
                }

                foreach (var c in arq.Chaves)
                {
                    if (!string.Equals(c.Chave, r.Key, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.IsNullOrEmpty(r.Section) && r.Section != "*" &&
                        !string.Equals(c.Secao, r.Section, StringComparison.OrdinalIgnoreCase)) continue;
                    c.Modo = r.Modo;
                }
            }
        }

        public static bool RegraPertenceAoArquivo(RegraTravaConfig r, ArquivoCfgGitBeta arq)
        {
            if (!string.IsNullOrEmpty(r.Guid) && !string.IsNullOrEmpty(arq.PluginGuid) &&
                string.Equals(r.Guid, arq.PluginGuid, StringComparison.OrdinalIgnoreCase))
                return true;

            if (!string.IsNullOrEmpty(r.CfgFile))
            {
                string norm = r.CfgFile.Replace('\\', '/').TrimStart('/');
                if (string.Equals(norm, arq.CaminhoRelativoCfg, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(Path.GetFileName(norm), Path.GetFileName(arq.CaminhoRelativoCfg), StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static bool RegraCasaComCaminhoRepo(RegraTravaConfig r, string caminhoRelativoRepo)
        {
            if (string.IsNullOrEmpty(r.CfgFile) || string.IsNullOrEmpty(caminhoRelativoRepo))
                return false;

            string normRepo = caminhoRelativoRepo.Replace('\\', '/').TrimStart('/');
            string relCfg = normRepo.StartsWith(AppConfig.PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase)
                ? normRepo.Substring((AppConfig.PastaBepInEx + "/config/").Length)
                : normRepo;

            string regraNorm = r.CfgFile.Replace('\\', '/').TrimStart('/');
            return string.Equals(regraNorm, relCfg, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(Path.GetFileName(regraNorm), Path.GetFileName(relCfg), StringComparison.OrdinalIgnoreCase);
        }

        public static Dictionary<string, string> ExtrairMapaValoresSimples(string conteudo)
        {
            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] linhas = LimparBom(conteudo).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            string secaoAtual = "";

            foreach (string linha in linhas)
            {
                string trim = linha.Trim();
                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";")) continue;
                if (trim.StartsWith("[") && trim.EndsWith("]")) { secaoAtual = trim.Substring(1, trim.Length - 2).Trim(); continue; }
                int eq = linha.IndexOf('=');
                if (eq > 0) mapa[secaoAtual + "\u001F" + linha.Substring(0, eq).Trim()] = linha.Substring(eq + 1).Trim();
            }
            return mapa;
        }

        private static string LimparBom(string s)
            => (!string.IsNullOrEmpty(s) && s[0] == '\uFEFF') ? s.Substring(1) : (s ?? "");
    }

    // =========================================================================
    // EDITOR VISUAL: 100% GIT BETA + ALTERNAR "POR MOD (.DLL)" / "POR CONFIG (.CFG)"
    // =========================================================================
    internal sealed class FormGerenciarTravasConfig : Form
    {
        private static readonly Color BgWindow = Color.FromArgb(11, 14, 19);
        private static readonly Color BgCard = Color.FromArgb(19, 24, 33);
        private static readonly Color BorderCard = Color.FromArgb(44, 53, 70);
        private static readonly Color AccentOrange = Color.FromArgb(239, 68, 68);
        private static readonly Color AccentEmerald = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color AccentBlue = Color.FromArgb(56, 189, 248);
        private static readonly Color AccentCrimson = Color.FromArgb(225, 29, 72);

        private readonly string _pastaJogo;
        private readonly Action<string, string, Color> _log;

        private Label lblCommitBeta, lblArquivoSel, lblResumoRodape;
        private TextBox txtBusca;
        private CheckBox chkSoComRegras;
        private ComboBox cmbCfgDaDll;
        private ModernButton btnModoVisao, btnAtualizarGit;
        private ModernButton btnArqNeutro, btnArqImutavel, btnArqAdmin;
        private ModernButton btnSalvar, btnCancelar;
        private DataGridView gridEsquerda;
        private DataGridView gridChaves;
        private RichTextBox rtbInfoChave;

        private bool _modoPorDll; // false = Por Config (.cfg) | true = Por Mod (.dll)
        private List<RegraTravaConfig> _regrasForaDoGit = new List<RegraTravaConfig>();
        private List<ArquivoCfgGitBeta> _todosArquivos = new List<ArquivoCfgGitBeta>();
        private List<ArquivoCfgGitBeta> _arquivosVisiveis = new List<ArquivoCfgGitBeta>();
        private List<ModDllAgrupadoGitBeta> _todasDlls = new List<ModDllAgrupadoGitBeta>();
        private List<ModDllAgrupadoGitBeta> _dllsVisiveis = new List<ModDllAgrupadoGitBeta>();
        private bool _carregando;
        private bool _preenchendoChaves;
        private bool _houveEdicao;

        public bool SalvouAlteracoes { get; private set; }

        public FormGerenciarTravasConfig(string pastaJogo, Action<string, string, Color> aoLog)
        {
            _pastaJogo = pastaJogo;
            _log = aoLog;
            MontarUi();
            Shown += async (s, e) => await CarregarDoGitBetaAsync();
        }

        private void MontarUi()
        {
            Text = "Travas de Config (Git Beta) — Neutro / Imutável / Admin";
            ClientSize = new Size(1080, 676);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = BgWindow;
            ForeColor = Color.FromArgb(242, 244, 248);
            Font = new Font("Segoe UI", 9F);

            var pnlTopo = new Panel { Location = new Point(0, 0), Size = new Size(1080, 62), BackColor = Color.FromArgb(16, 20, 28) };
            pnlTopo.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 2, BackColor = AccentOrange });
            pnlTopo.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = BorderCard });

            pnlTopo.Controls.Add(new Label
            {
                Location = new Point(16, 10), Size = new Size(680, 22), ForeColor = Color.White,
                Font = new Font("Segoe UI", 11F, FontStyle.Bold), BackColor = Color.Transparent,
                Text = "Travas de Config — 100% Git Beta (" + AppConfig.GitHubRepoBeta + ")"
            });
            pnlTopo.Controls.Add(new Label
            {
                Location = new Point(16, 35), Size = new Size(710, 18), ForeColor = Color.FromArgb(158, 168, 184),
                Font = new Font("Segoe UI", 8.25F), BackColor = Color.Transparent,
                Text = "Salvo criptografado/assinado em net_rules.dat  |  Neutro = livre  |  Imutável = só Git  |  Admin = só Admin"
            });

            btnModoVisao = CriarBtn("Ver por Mod (.dll)", new Point(734, 16), new Size(162, 30), Color.FromArgb(24, 30, 42), AccentOrange);
            btnModoVisao.Click += (s, e) =>
            {
                _modoPorDll = !_modoPorDll;
                btnModoVisao.Text = _modoPorDll ? "Ver por Config (.cfg)" : "Ver por Mod (.dll)";
                btnModoVisao.Invalidate();
                AplicarFiltroEsquerda();
            };

            btnAtualizarGit = CriarBtn("↻ Atualizar Git Beta", new Point(904, 16), new Size(160, 30), Color.FromArgb(16, 33, 50), AccentBlue);
            btnAtualizarGit.Click += async (s, e) =>
            {
                if (_houveEdicao && MessageBox.Show(this, "Há alterações não salvas. Recarregar do Git Beta?", "Recarregar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
                await CarregarDoGitBetaAsync();
            };

            pnlTopo.Controls.AddRange(new Control[] { btnModoVisao, btnAtualizarGit });

            lblCommitBeta = new Label
            {
                Location = new Point(16, 75), Size = new Size(340, 18), ForeColor = Color.FromArgb(251, 191, 36),
                Font = new Font("Consolas", 8.5F, FontStyle.Bold), AutoEllipsis = true, Text = "Consultando Git Beta..."
            };

            var lblBusca = new Label { Text = "Buscar mod/chave:", Location = new Point(368, 75), AutoSize = true, ForeColor = Color.FromArgb(180, 190, 206) };
            txtBusca = new TextBox
            {
                Location = new Point(484, 72), Size = new Size(368, 23),
                BackColor = BgCard, ForeColor = Color.White, BorderStyle = BorderStyle.FixedSingle
            };
            txtBusca.TextChanged += (s, e) => AplicarFiltroEsquerda();

            chkSoComRegras = new CheckBox
            {
                Text = "Só com regras ativas", Location = new Point(868, 74), AutoSize = true,
                ForeColor = Color.FromArgb(251, 191, 36)
            };
            chkSoComRegras.CheckedChanged += (s, e) => AplicarFiltroEsquerda();

            int topCorpo = 108, altCorpo = 502;

            gridEsquerda = CriarGrid(new Point(16, topCorpo), new Size(340, altCorpo), readOnly: true);
            gridEsquerda.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Arquivo (.cfg)", FillWeight = 62 });
            gridEsquerda.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Regra", FillWeight = 38 });
            gridEsquerda.SelectionChanged += (s, e) => { if (!_carregando) AoSelecionarItemEsquerda(); };

            var cardDireita = new RoundedPanel
            {
                Location = new Point(368, topCorpo), Size = new Size(696, altCorpo),
                FillColor = BgCard, BorderColor = BorderCard, CornerRadius = 8
            };

            lblArquivoSel = new Label
            {
                Location = new Point(12, 10), Size = new Size(440, 20), ForeColor = AccentBlue,
                Font = new Font("Segoe UI", 9.25F, FontStyle.Bold), BackColor = Color.Transparent, AutoEllipsis = true
            };

            cmbCfgDaDll = new ComboBox
            {
                Location = new Point(460, 8), Size = new Size(224, 24), DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(14, 17, 24), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Visible = false
            };
            cmbCfgDaDll.SelectedIndexChanged += (s, e) => { if (!_carregando) ExibirArquivoCfg(ObterArquivoAtual()); };

            btnArqNeutro = CriarBtn("Arquivo: Neutro", new Point(12, 38), new Size(194, 28), Color.FromArgb(38, 28, 16), AccentAmber);
            btnArqNeutro.Click += (s, e) => DefinirModoArquivoInteiro(ModoTravaConfig.Neutro);

            btnArqImutavel = CriarBtn("🔒 Bloquear Arq: Imutável", new Point(214, 38), new Size(226, 28), Color.FromArgb(42, 19, 25), AccentCrimson);
            btnArqImutavel.Click += (s, e) => DefinirModoArquivoInteiro(ModoTravaConfig.Imutavel);

            btnArqAdmin = CriarBtn("👑 Bloquear Arq: Admin", new Point(448, 38), new Size(236, 28), Color.FromArgb(16, 33, 50), AccentBlue);
            btnArqAdmin.Click += (s, e) => DefinirModoArquivoInteiro(ModoTravaConfig.Admin);

            int altGrid = altCorpo - 188;
            gridChaves = CriarGrid(new Point(12, 74), new Size(672, altGrid), readOnly: false);
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Neutro", FillWeight = 10 });
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Imutável", FillWeight = 11 });
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Admin", FillWeight = 9 });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chave", FillWeight = 26, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Valor (Git Beta)", FillWeight = 20, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Efeito", FillWeight = 24, ReadOnly = true });

            gridChaves.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (gridChaves.IsCurrentCellDirty && gridChaves.CurrentCell != null && gridChaves.CurrentCell.ColumnIndex <= 2)
                    gridChaves.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            gridChaves.CellValueChanged += (s, e) =>
            {
                if (_preenchendoChaves || e.RowIndex < 0 || e.ColumnIndex > 2) return;
                AoClicarModoChave(e.RowIndex, e.ColumnIndex);
            };
            gridChaves.SelectionChanged += (s, e) =>
            {
                if (gridChaves.CurrentRow != null) MostrarDetalhesChave(gridChaves.CurrentRow.Index);
            };

            rtbInfoChave = new RichTextBox
            {
                Location = new Point(12, 74 + altGrid + 8), Size = new Size(672, 94),
                ReadOnly = true, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(11, 13, 18), ForeColor = Color.FromArgb(226, 232, 240), Font = new Font("Consolas", 8.5F)
            };

            cardDireita.Controls.AddRange(new Control[]
            {
                lblArquivoSel, cmbCfgDaDll, btnArqNeutro, btnArqImutavel, btnArqAdmin, gridChaves, rtbInfoChave
            });

            lblResumoRodape = new Label
            {
                Location = new Point(16, 630), Size = new Size(710, 22),
                ForeColor = Color.FromArgb(147, 197, 253), Font = new Font("Segoe UI", 8.75F, FontStyle.Bold), AutoEllipsis = true
            };

            btnCancelar = CriarBtn("Cancelar", new Point(740, 622), new Size(110, 36), Color.FromArgb(42, 19, 25), AccentCrimson);
            btnCancelar.Click += (s, e) => Close();

            btnSalvar = CriarBtn("✓ Salvar net_rules.dat", new Point(858, 622), new Size(206, 36), Color.FromArgb(15, 42, 28), AccentEmerald);
            btnSalvar.Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
            btnSalvar.Click += (s, e) => SalvarTudoEFechar();

            Controls.AddRange(new Control[]
            {
                pnlTopo, lblCommitBeta, lblBusca, txtBusca, chkSoComRegras,
                gridEsquerda, cardDireita, lblResumoRodape, btnCancelar, btnSalvar
            });
        }

        private async Task CarregarDoGitBetaAsync()
        {
            if (_carregando) return;
            _carregando = true;
            AlternarControles(false);
            gridEsquerda.Rows.Clear();
            gridChaves.Rows.Clear();
            rtbInfoChave.Clear();
            _todosArquivos.Clear();
            _todasDlls.Clear();
            _houveEdicao = false;
            lblCommitBeta.Text = "Consultando Git Beta...";

            try
            {
                var commit = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta);
                if (!commit.Sucesso) { lblResumoRodape.Text = "Erro Git Beta: " + commit.Erro; return; }

                var arvore = await GitHubService.ConsultarArvoreGitHubAsync(commit.TreeSha, AppConfig.GitHubRepoBeta, permitirFallbackZip: true);
                if (!arvore.Sucesso || arvore.ArquivosMod == null) { lblResumoRodape.Text = "Falha ao ler árvore do Git Beta."; return; }

                var dllsRemotas = arvore.ArquivosMod.Keys
                    .Where(k => SyncConfigService.EhItemPastaPlugins(k) && k.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var cfgsRemotos = arvore.ArquivosMod
                    .Where(kv => SyncConfigService.EhItemPastaConfig(kv.Key) && kv.Key.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                lblCommitBeta.Text = $"Git Beta @ {commit.CommitCurto} ({dllsRemotas.Count} DLLs • {cfgsRemotos.Count} .cfg)";
                var regrasSalvas = ConfigLocksAdminService.CarregarRegras(_pastaJogo, fallbackGlobalAdmin: true);

                var baixados = new ArquivoCfgGitBeta[cfgsRemotos.Count];
                int concluido = 0;

                using (var sem = new SemaphoreSlim(6))
                {
                    var tasks = new List<Task>(cfgsRemotos.Count);
                    for (int i = 0; i < cfgsRemotos.Count; i++)
                    {
                        int idx = i;
                        var par = cfgsRemotos[idx];
                        tasks.Add(Task.Run(async () =>
                        {
                            await sem.WaitAsync();
                            try
                            {
                                byte[] bytes = await GitHubService.BaixarArquivoRawAsync(commit.CommitSha, par.Key, AppConfig.GitHubRepoBeta);
                                baixados[idx] = ConfigLocksAdminService.ParseConteudoCfgRemoto(par.Key, par.Value, Encoding.UTF8.GetString(bytes), regrasSalvas);
                            }
                            catch
                            {
                                baixados[idx] = ConfigLocksAdminService.ParseConteudoCfgRemoto(par.Key, par.Value, "", regrasSalvas);
                            }
                            finally
                            {
                                int done = Interlocked.Increment(ref concluido);
                                if (!IsDisposed && IsHandleCreated)
                                {
                                    try { BeginInvoke(new Action(() => { if (!IsDisposed) lblResumoRodape.Text = $"Baixando .cfg do Git Beta: {done}/{cfgsRemotos.Count}..."; })); }
                                    catch { }
                                }
                                sem.Release();
                            }
                        }));
                    }
                    await Task.WhenAll(tasks);
                }

                _todosArquivos = baixados
                    .Where(a => a != null)
                    .OrderByDescending(a => a.TemQualquerRegra)
                    .ThenBy(a => a.CaminhoRelativoCfg, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                _todasDlls = ConfigLocksAdminService.AgruparConfigsPorDllGitBeta(dllsRemotas, _todosArquivos);

                _regrasForaDoGit = regrasSalvas
                    .Where(r => !_todosArquivos.Any(a => ConfigLocksAdminService.RegraPertenceAoArquivo(r, a)))
                    .ToList();
            }
            catch (Exception ex) { lblResumoRodape.Text = "Erro: " + ex.Message; }
            finally { _carregando = false; }

            AplicarFiltroEsquerda();
            AlternarControles(true);
        }

        private void AplicarFiltroEsquerda()
        {
            bool antes = _carregando;
            _carregando = true;
            try
            {
                string busca = (txtBusca.Text ?? "").Trim();
                bool soRegras = chkSoComRegras.Checked;
                gridEsquerda.Rows.Clear();

                if (_modoPorDll)
                {
                    gridEsquerda.Columns[0].HeaderText = "Mod (.dll no Git Beta)";
                    _dllsVisiveis = _todasDlls.Where(d =>
                    {
                        if (soRegras && !d.TemQualquerRegra) return false;
                        if (busca.Length == 0) return true;
                        return d.NomeDll.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               d.Configs.Any(c => c.CaminhoRelativoCfg.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  c.Chaves.Any(k => k.Chave.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0));
                    }).ToList();

                    for (int i = 0; i < _dllsVisiveis.Count; i++)
                    {
                        var d = _dllsVisiveis[i];
                        string resumo = $"{d.Configs.Count} cfg" + (d.TemQualquerRegra ? " ★" : "");
                        gridEsquerda.Rows.Add(d.NomeDll, resumo);
                        gridEsquerda.Rows[i].Cells[1].Style.ForeColor = d.TemQualquerRegra ? Color.FromArgb(251, 191, 36) : Color.FromArgb(148, 163, 184);
                    }
                }
                else
                {
                    gridEsquerda.Columns[0].HeaderText = "Arquivo (.cfg no Git Beta)";
                    _arquivosVisiveis = _todosArquivos.Where(a =>
                    {
                        if (soRegras && !a.TemQualquerRegra) return false;
                        if (busca.Length == 0) return true;
                        return a.CaminhoRelativoCfg.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               a.PluginGuid.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               a.DllAssociada.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               a.Chaves.Any(c => c.Chave.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0);
                    }).ToList();

                    for (int i = 0; i < _arquivosVisiveis.Count; i++)
                    {
                        gridEsquerda.Rows.Add(_arquivosVisiveis[i].CaminhoRelativoCfg, ResumoArquivo(_arquivosVisiveis[i]));
                        ColorirLinhaArquivo(i);
                    }
                }

                if (gridEsquerda.Rows.Count > 0) gridEsquerda.Rows[0].Selected = true;
            }
            finally { _carregando = antes; }

            AoSelecionarItemEsquerda();
            AtualizarResumoRodape();
        }

        private void AoSelecionarItemEsquerda()
        {
            if (_modoPorDll)
            {
                int idx = gridEsquerda.CurrentRow != null ? gridEsquerda.CurrentRow.Index : -1;
                if (idx < 0 || idx >= _dllsVisiveis.Count) { cmbCfgDaDll.Visible = false; ExibirArquivoCfg(null); return; }

                var dll = _dllsVisiveis[idx];
                _carregando = true;
                try
                {
                    cmbCfgDaDll.Items.Clear();
                    foreach (var cfg in dll.Configs) cmbCfgDaDll.Items.Add(cfg.CaminhoRelativoCfg);
                    cmbCfgDaDll.Visible = dll.Configs.Count > 1;
                    if (cmbCfgDaDll.Items.Count > 0) cmbCfgDaDll.SelectedIndex = 0;
                }
                finally { _carregando = false; }

                ExibirArquivoCfg(dll.Configs.FirstOrDefault());
            }
            else
            {
                cmbCfgDaDll.Visible = false;
                ExibirArquivoCfg(ObterArquivoAtual());
            }
        }

        private ArquivoCfgGitBeta ObterArquivoAtual()
        {
            int idx = gridEsquerda.CurrentRow != null ? gridEsquerda.CurrentRow.Index : -1;
            if (idx < 0) return null;

            if (_modoPorDll)
            {
                if (idx >= _dllsVisiveis.Count) return null;
                var dll = _dllsVisiveis[idx];
                int cIdx = cmbCfgDaDll.SelectedIndex >= 0 && cmbCfgDaDll.SelectedIndex < dll.Configs.Count ? cmbCfgDaDll.SelectedIndex : 0;
                return dll.Configs.Count > 0 ? dll.Configs[cIdx] : null;
            }

            return idx < _arquivosVisiveis.Count ? _arquivosVisiveis[idx] : null;
        }

        private void ExibirArquivoCfg(ArquivoCfgGitBeta arq)
        {
            if (arq == null)
            {
                lblArquivoSel.Text = "Nenhum arquivo selecionado";
                gridChaves.Rows.Clear();
                rtbInfoChave.Clear();
                return;
            }

            string dllInfo = string.IsNullOrEmpty(arq.DllAssociada) ? "" : $" [{arq.DllAssociada}]";
            lblArquivoSel.Text = $"{arq.CaminhoRelativoCfg}{dllInfo}";
            AtualizarBotoesArquivo(arq);

            _preenchendoChaves = true;
            try
            {
                gridChaves.Rows.Clear();
                foreach (var c in arq.Chaves)
                {
                    string rotulo = string.IsNullOrEmpty(c.Secao) ? c.Chave : $"[{c.Secao}] {c.Chave}";
                    int r = gridChaves.Rows.Add(
                        c.Modo == ModoTravaConfig.Neutro,
                        c.Modo == ModoTravaConfig.Imutavel,
                        c.Modo == ModoTravaConfig.Admin,
                        rotulo, c.ValorGitBeta, TextoEfeito(c.Modo));
                    ColorirLinhaChave(r, c.Modo);
                }
            }
            finally { _preenchendoChaves = false; }

            if (gridChaves.Rows.Count > 0) { gridChaves.Rows[0].Selected = true; MostrarDetalhesChave(0); }
            else rtbInfoChave.Clear();
        }

        private void AoClicarModoChave(int rowIdx, int colIdx)
        {
            var arq = ObterArquivoAtual();
            if (arq == null || rowIdx < 0 || rowIdx >= arq.Chaves.Count) return;

            var c = arq.Chaves[rowIdx];
            bool marcado = Convert.ToBoolean(gridChaves.Rows[rowIdx].Cells[colIdx].Value ?? false);
            ModoTravaConfig novoModo = !marcado ? ModoTravaConfig.Neutro
                : (colIdx == 1 ? ModoTravaConfig.Imutavel : (colIdx == 2 ? ModoTravaConfig.Admin : ModoTravaConfig.Neutro));

            c.Modo = novoModo;
            _houveEdicao = true;
            arq.ModoArquivo = arq.Chaves.All(x => x.Modo == arq.Chaves[0].Modo) ? arq.Chaves[0].Modo : ModoTravaConfig.Neutro;

            _preenchendoChaves = true;
            try
            {
                gridChaves.Rows[rowIdx].Cells[0].Value = novoModo == ModoTravaConfig.Neutro;
                gridChaves.Rows[rowIdx].Cells[1].Value = novoModo == ModoTravaConfig.Imutavel;
                gridChaves.Rows[rowIdx].Cells[2].Value = novoModo == ModoTravaConfig.Admin;
                gridChaves.Rows[rowIdx].Cells[5].Value = TextoEfeito(novoModo);
                ColorirLinhaChave(rowIdx, novoModo);
            }
            finally { _preenchendoChaves = false; }

            AtualizarBotoesArquivo(arq);
            AtualizarLinhaAtualEsquerda();
            MostrarDetalhesChave(rowIdx);
            AtualizarResumoRodape();
        }

        private void DefinirModoArquivoInteiro(ModoTravaConfig modo)
        {
            var arq = ObterArquivoAtual();
            if (arq == null) return;

            arq.ModoArquivo = modo;
            foreach (var c in arq.Chaves) c.Modo = modo;
            _houveEdicao = true;

            AtualizarLinhaAtualEsquerda();
            ExibirArquivoCfg(arq);
            AtualizarResumoRodape();
        }

        private void SalvarTudoEFechar()
        {
            var regrasFinais = new List<RegraTravaConfig>(_regrasForaDoGit);
            foreach (var arq in _todosArquivos)
            {
                if (arq.ModoArquivo != ModoTravaConfig.Neutro &&
                    (arq.Chaves.Count == 0 || arq.Chaves.All(c => c.Modo == arq.ModoArquivo)))
                {
                    regrasFinais.Add(new RegraTravaConfig
                    {
                        Guid = arq.PluginGuid, CfgFile = arq.CaminhoRelativoCfg,
                        Section = "*", Key = "*", Modo = arq.ModoArquivo
                    });
                }
                else
                {
                    foreach (var c in arq.Chaves)
                    {
                        if (c.Modo == ModoTravaConfig.Neutro) continue;
                        regrasFinais.Add(new RegraTravaConfig
                        {
                            Guid = arq.PluginGuid, CfgFile = arq.CaminhoRelativoCfg,
                            Section = c.Secao, Key = c.Chave, Modo = c.Modo
                        });
                    }
                }
            }

            ConfigLocksAdminService.SalvarRegras(_pastaJogo, regrasFinais, out bool salvouNoGit);
            SalvouAlteracoes = true;

            int nImut = regrasFinais.Count(r => r.Modo == ModoTravaConfig.Imutavel);
            int nAdm = regrasFinais.Count(r => r.Modo == ModoTravaConfig.Admin);
            string extraGit = salvouNoGit ? " + gravado no repo Git Beta local!" : "";
            _log?.Invoke("ADM", $"net_rules.dat assinado e salvo ({nImut} Imutável, {nAdm} Admin){extraGit}", Color.LightGreen);
            DialogResult = DialogResult.OK;
            Close();
        }

        private void AlternarControles(bool on)
        {
            btnModoVisao.Enabled = on; btnAtualizarGit.Enabled = on; txtBusca.Enabled = on; chkSoComRegras.Enabled = on;
            bool tem = _todosArquivos.Count > 0;
            btnArqNeutro.Enabled = on && tem; btnArqImutavel.Enabled = on && tem; btnArqAdmin.Enabled = on && tem;
            btnSalvar.Enabled = on && tem;
        }

        private void AtualizarLinhaAtualEsquerda()
        {
            int idx = gridEsquerda.CurrentRow != null ? gridEsquerda.CurrentRow.Index : -1;
            if (idx < 0 || idx >= gridEsquerda.Rows.Count) return;

            if (_modoPorDll && idx < _dllsVisiveis.Count)
            {
                var d = _dllsVisiveis[idx];
                gridEsquerda.Rows[idx].Cells[1].Value = $"{d.Configs.Count} cfg" + (d.TemQualquerRegra ? " ★" : "");
                gridEsquerda.Rows[idx].Cells[1].Style.ForeColor = d.TemQualquerRegra ? Color.FromArgb(251, 191, 36) : Color.FromArgb(148, 163, 184);
            }
            else if (!_modoPorDll && idx < _arquivosVisiveis.Count)
            {
                gridEsquerda.Rows[idx].Cells[1].Value = ResumoArquivo(_arquivosVisiveis[idx]);
                ColorirLinhaArquivo(idx);
            }
        }

        private void AtualizarBotoesArquivo(ArquivoCfgGitBeta arq)
        {
            btnArqNeutro.IsSelected = arq.ModoArquivo == ModoTravaConfig.Neutro && !arq.TemQualquerRegra;
            btnArqNeutro.SelectedAccentColor = AccentAmber; btnArqNeutro.Invalidate();
            btnArqImutavel.IsSelected = arq.ModoArquivo == ModoTravaConfig.Imutavel;
            btnArqImutavel.SelectedAccentColor = AccentCrimson; btnArqImutavel.Invalidate();
            btnArqAdmin.IsSelected = arq.ModoArquivo == ModoTravaConfig.Admin;
            btnArqAdmin.SelectedAccentColor = AccentBlue; btnArqAdmin.Invalidate();
        }

        private void MostrarDetalhesChave(int rowIdx)
        {
            var arq = ObterArquivoAtual();
            if (arq == null || rowIdx < 0 || rowIdx >= arq.Chaves.Count) return;
            var c = arq.Chaves[rowIdx];
            rtbInfoChave.Clear();
            Esc(rtbInfoChave, $"[{c.Secao}] {c.Chave}   ->   {TextoEfeito(c.Modo)}", AccentBlue);
            if (!string.IsNullOrWhiteSpace(c.Descricao))
                Esc(rtbInfoChave, "Descrição: " + c.Descricao.Replace("\r\n", " ").Replace("\n", " "), Color.FromArgb(203, 213, 225));
            if (!string.IsNullOrWhiteSpace(c.ValorPadrao))
                Esc(rtbInfoChave, "Padrão: " + c.ValorPadrao + (string.IsNullOrWhiteSpace(c.TipoOuAceitos) ? "" : "  |  " + c.TipoOuAceitos), Color.FromArgb(192, 132, 252));
            Esc(rtbInfoChave, "GUID: " + (string.IsNullOrEmpty(arq.PluginGuid) ? "(sem GUID)" : arq.PluginGuid) + "   |   Valor Git Beta: " + c.ValorGitBeta, Color.FromArgb(226, 232, 240));
        }

        private void ColorirLinhaArquivo(int idx)
        {
            var a = _arquivosVisiveis[idx];
            var cell = gridEsquerda.Rows[idx].Cells[1];
            bool temImut = a.ModoArquivo == ModoTravaConfig.Imutavel || a.Chaves.Any(c => c.Modo == ModoTravaConfig.Imutavel);
            bool temAdm = a.ModoArquivo == ModoTravaConfig.Admin || a.Chaves.Any(c => c.Modo == ModoTravaConfig.Admin);
            cell.Style.ForeColor = temImut ? Color.FromArgb(251, 113, 133) : (temAdm ? AccentBlue : Color.FromArgb(148, 163, 184));
            cell.Style.SelectionForeColor = cell.Style.ForeColor;
        }

        private void ColorirLinhaChave(int r, ModoTravaConfig m)
        {
            Color cor = m == ModoTravaConfig.Imutavel ? Color.FromArgb(251, 113, 133) : (m == ModoTravaConfig.Admin ? AccentBlue : Color.FromArgb(148, 163, 184));
            gridChaves.Rows[r].Cells[3].Style.ForeColor = m == ModoTravaConfig.Neutro ? Color.FromArgb(190, 200, 214) : Color.White;
            gridChaves.Rows[r].Cells[5].Style.ForeColor = cor;
            gridChaves.Rows[r].Cells[5].Style.SelectionForeColor = cor;
        }

        private void AtualizarResumoRodape()
        {
            int imut = 0, adm = 0, arqs = 0;
            foreach (var a in _todosArquivos)
            {
                if (a.TemQualquerRegra) arqs++;
                if (a.ModoArquivo == ModoTravaConfig.Imutavel) imut++;
                else if (a.ModoArquivo == ModoTravaConfig.Admin) adm++;
                else { imut += a.Chaves.Count(c => c.Modo == ModoTravaConfig.Imutavel); adm += a.Chaves.Count(c => c.Modo == ModoTravaConfig.Admin); }
            }
            lblResumoRodape.Text = $"Git Beta: {_todosArquivos.Count} .cfg  •  {arqs} com regra  •  Imutável: {imut}  |  Admin: {adm}";
        }

        private static string ResumoArquivo(ArquivoCfgGitBeta a)
        {
            if (a.ModoArquivo == ModoTravaConfig.Imutavel) return "🔒 ARQ IMUTÁVEL";
            if (a.ModoArquivo == ModoTravaConfig.Admin) return "👑 ARQ ADMIN";
            int imut = a.Chaves.Count(c => c.Modo == ModoTravaConfig.Imutavel);
            int adm = a.Chaves.Count(c => c.Modo == ModoTravaConfig.Admin);
            if (imut > 0 && adm > 0) return $"🔒{imut} | 👑{adm}";
            if (imut > 0) return $"🔒 {imut} Imutável";
            if (adm > 0) return $"👑 {adm} Admin";
            return "Neutro";
        }

        private static string TextoEfeito(ModoTravaConfig m)
            => m == ModoTravaConfig.Imutavel ? "🔒 Imutável (Só Git muda)" : (m == ModoTravaConfig.Admin ? "👑 Admin (Nem Git muda)" : "Neutro (Livre)");

        private static void Esc(RichTextBox rtb, string txt, Color cor)
        {
            rtb.SelectionStart = rtb.TextLength; rtb.SelectionLength = 0; rtb.SelectionColor = cor;
            rtb.AppendText(txt + Environment.NewLine);
        }

        private static DataGridView CriarGrid(Point loc, Size sz, bool readOnly)
        {
            var g = new DataGridView
            {
                Location = loc, Size = sz, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, ReadOnly = readOnly, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                BackgroundColor = BgCard, GridColor = Color.FromArgb(36, 43, 56),
                BorderStyle = BorderStyle.FixedSingle, EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(24, 30, 40);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(226, 232, 240);
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            g.DefaultCellStyle.BackColor = BgCard; g.DefaultCellStyle.ForeColor = Color.FromArgb(236, 240, 246);
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 46, 70); g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.RowTemplate.Height = 26;
            return g;
        }

        private static ModernButton CriarBtn(string txt, Point loc, Size sz, Color fill, Color border)
            => new ModernButton { Text = txt, Location = loc, Size = sz, FillColor = fill, BorderColor = border, Font = new Font("Segoe UI", 8.25F, FontStyle.Bold) };
    }
}
