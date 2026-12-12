using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace RepoModManager
{
    internal sealed class DadosLogLocal
    {
        public string TextoDownload { get; set; } = "";
        public string CommitSha { get; set; } = "";
        public long CommitTimestampUtc { get; set; } = 0;
    }

    internal sealed class ResumoSyncAssinado
    {
        public bool Gerado { get; set; }
        public string CaminhoArquivo { get; set; } = "";
        public string PackHash { get; set; } = "";
        public long PackTimestampUtc { get; set; }
        public int QuantidadeDlls { get; set; }
    }

    internal sealed class StatusServidorAdmin
    {
        public bool EhPublico { get; set; }
        public int QuantidadeArquivosOcultos { get; set; }
    }

    internal sealed class ResultadoAlternanciaServidor
    {
        public int ArquivosMovidos { get; set; }
        public int ArquivosMantidos { get; set; }
        public int ArquivosReativados { get; set; }
        public int TotalEntradasLista { get; set; }
    }

    internal static class SyncConfigService
    {
        public static string CaminhoPastaNoobSupremo(string pastaJogo) => RepoPaths.De(pastaJogo).NoobSupremo;
        public static string CaminhoManifestoLocal(string pastaJogo) => RepoPaths.De(pastaJogo).ManifestoTxt;
        public static string CaminhoLogLocal(string pastaJogo) => RepoPaths.De(pastaJogo).ModpackLogTxt;
        public static string CaminhoSyncAssinado(string pastaJogo) => RepoPaths.De(pastaJogo).NetSyncDat;
        public static string CaminhoPastaAdmin(string pastaJogo) => RepoPaths.De(pastaJogo).AdminDir;
        public static string CaminhoWhitelistHost(string pastaJogo) => RepoPaths.De(pastaJogo).WhitelistHostCfg;
        public static string CaminhoArquivoListaPublico(string pastaJogo) => RepoPaths.De(pastaJogo).ListaPublicoTxt;
        public static string CaminhoPastaModsPrivados(string pastaJogo) => RepoPaths.De(pastaJogo).ModsPrivados;

        public static string ExtrairCaminhoRelativoDoZip(string entryFullName)
        {
            int primeiraBarra = entryFullName.IndexOf('/');
            if (primeiraBarra < 0 || primeiraBarra == entryFullName.Length - 1)
                return null;
            return entryFullName.Substring(primeiraBarra + 1);
        }

        public static string CombinarCaminhoRelativo(string baseDir, string caminhoRelativoComBarras)
        {
            return RepoPaths.De(baseDir).CombinarRelativo(caminhoRelativoComBarras);
        }

        public static bool DeveIgnorarNoModpack(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');

            if (norm.Equals(AppConfig.PastaInstaladorRepo, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaInstaladorRepo + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaArquivosGrandesRepo, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaArquivosGrandesRepo + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.IndexOf('/') < 0 && norm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaBepInEx + "/cache", StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaBepInEx + "/cache/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaBepInEx + "/" + AppConfig.PastaAdmin, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaBepInEx + "/" + AppConfig.PastaAdmin + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (PackManifestService.EhArquivoGerenciadoNoobSupremo(norm))
                return false;

            if (norm.Equals(AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaModsPrivados, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaModsPrivados + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaModsDesativados, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaModsDesativados + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.StartsWith(".git", StringComparison.OrdinalIgnoreCase)) return true;
            if (AppConfig.ArquivosIgnoradosRepo.Contains(norm)) return true;
            if (norm.EndsWith("/" + AppConfig.ArquivoMarcadorNosso, StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.EndsWith("/" + AppConfig.ArquivoMarcadorBeta, StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.EndsWith("/" + AppConfig.ArquivoMarcadorBase, StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.Equals(AppConfig.ArquivoLog, StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.StartsWith(AppConfig.PastaDadosInternos + "/", StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.Equals(AppConfig.PastaBepInEx + "/LogOutput.log", StringComparison.OrdinalIgnoreCase) ||
                norm.Equals(AppConfig.PastaBepInEx + "/LogSmart.log", StringComparison.OrdinalIgnoreCase) ||
                norm.Equals(AppConfig.PastaBepInEx + "/" + AppConfig.ArquivoNoobLog, StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        public static bool EhArquivoConfigBepInEx(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            if (!norm.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase))
                return false;
            return norm.StartsWith(AppConfig.PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase) ||
                   PackManifestService.EhArquivoGerenciadoNoobSupremo(norm);
        }

        public static bool EhItemPastaConfig(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            return norm.StartsWith(AppConfig.PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase);
        }

        public static bool EhItemPastaPlugins(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            return norm.StartsWith(AppConfig.PastaBepInEx + "/plugins/", StringComparison.OrdinalIgnoreCase);
        }

        public static bool EhItemPastaPatchers(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            return norm.StartsWith(AppConfig.PastaBepInEx + "/patchers/", StringComparison.OrdinalIgnoreCase);
        }

        // ============================================================
        // ESTRUTURA NoobSupremo E MODO PUBLICO / PRIVADO (SO ADMIN)
        // ============================================================
        public static void MigrarEstruturaLegadaParaNoobSupremo(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return;

            var p = RepoPaths.De(pastaJogo);
            if (!Directory.Exists(p.BepInEx))
                return;

            Directory.CreateDirectory(p.NoobSupremo);
            EstadoLocalService.MigrarSeNecessario(pastaJogo, aoLog);
        }

        public static void EspelharArquivosParaCheckLibLegado(string pastaJogo)
        {
            // Legado BepInEx\cache\net_sync.dat removido na v20; garante limpeza caso sobre algo antigo.
            try
            {
                string legado = RepoPaths.De(pastaJogo).NetSyncDatLegado;
                if (File.Exists(legado))
                    GameStorageService.ExcluirArquivoSeguro(legado);
            }
            catch { }
        }

        public static void GarantirEstruturaAdmin(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            Directory.CreateDirectory(RepoPaths.De(pastaJogo).AdminDir);
            GarantirArquivoWhitelistHost(pastaJogo);
            GarantirArquivoListaPublico(pastaJogo);
            EspelharArquivosParaCheckLibLegado(pastaJogo);
        }

        public static string GarantirArquivoWhitelistHost(string pastaJogo)
        {
            string caminho = CaminhoWhitelistHost(pastaJogo);
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            if (!File.Exists(caminho))
            {
                File.WriteAllLines(caminho, new[]
                {
                    "# Whitelist secreta do Host (lida somente pelo NoobCheck no seu PC)",
                    "# Um mod permitido por linha: nome da .dll, nome sem .dll, subpasta, GUID ou Nome do plugin",
                    "# Linhas iniciadas com # ou ; são ignoradas"
                }, AppConfig.Utf8SemBom);
            }

            return caminho;
        }

        public static string GarantirArquivoListaPublico(string pastaJogo)
        {
            string caminho = CaminhoArquivoListaPublico(pastaJogo);
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            if (!File.Exists(caminho))
            {
                File.WriteAllLines(caminho, new[]
                {
                    "# Lista de itens CONFIRMADOS para o Modo Público (somente ADM)",
                    "# [Plugins] e [Patchers]: permanecem ativos no Modo Público.",
                    "# [SomentePublico]: ficam ativos APENAS no Modo Público e desativados no Privado.",
                    "",
                    "[Plugins]",
                    "",
                    "[Patchers]",
                    "",
                    "[SomentePublico]"
                }, AppConfig.Utf8SemBom);
            }

            return caminho;
        }

        public static StatusServidorAdmin ObterStatusServidorAdmin(string pastaJogo)
        {
            var status = new StatusServidorAdmin();
            if (string.IsNullOrEmpty(pastaJogo))
                return status;

            int qtd = 0;
            string pastaPrivadosRaiz = CaminhoPastaModsPrivados(pastaJogo);
            if (Directory.Exists(pastaPrivadosRaiz))
            {
                try { qtd += Directory.GetFiles(pastaPrivadosRaiz, "*.*", SearchOption.AllDirectories).Length; } catch { }
            }

            status.QuantidadeArquivosOcultos = qtd;
            status.EhPublico = qtd > 0;
            return status;
        }

        // #02: Ignora cabecalhos [Plugins]/[Patchers]/[SomentePublico] para nunca gerar falso positivo de lista cheia
        public static List<string> LerEntradasListaPublico(string pastaJogo)
        {
#if !STORE_BUILD
            var sec = PublicoAdminService.LerSecoes(pastaJogo);
            var todas = new List<string>(sec.Plugins.Count + sec.Patchers.Count);
            todas.AddRange(sec.Plugins);
            todas.AddRange(sec.Patchers);
            return todas;
#else
            var entradas = new List<string>();
            string arquivoLista = CaminhoArquivoListaPublico(pastaJogo);
            if (!File.Exists(arquivoLista))
                return entradas;

            foreach (string raw in File.ReadAllLines(arquivoLista, Encoding.UTF8))
            {
                string linha = BepInExCfgHelper.StripBom(raw).Trim().Trim('"');
                if (string.IsNullOrEmpty(linha) || linha.StartsWith("#") || linha.StartsWith(";"))
                    continue;
                if (linha.StartsWith("[") && linha.EndsWith("]"))
                    continue;

                string norm = linha.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
                if (!string.IsNullOrEmpty(norm))
                    entradas.Add(norm);
            }

            return entradas;
#endif
        }

        public static bool ArquivoConfirmadoParaPublico(string caminhoRelativoDentroPlugins, List<string> entradasConfirmadas)
        {
            if (string.IsNullOrEmpty(caminhoRelativoDentroPlugins) || entradasConfirmadas == null || entradasConfirmadas.Count == 0)
                return false;

            string rel = caminhoRelativoDentroPlugins.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
            string nomeArquivo = Path.GetFileName(rel);
            string[] segmentos = rel.Split(Path.DirectorySeparatorChar);

            foreach (string entrada in entradasConfirmadas)
            {
                if (entrada.IndexOf(Path.DirectorySeparatorChar) >= 0)
                {
                    if (string.Equals(rel, entrada, StringComparison.OrdinalIgnoreCase) ||
                        rel.StartsWith(entrada + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        return true;
                    continue;
                }

                for (int i = 0; i < segmentos.Length - 1; i++)
                {
                    if (string.Equals(segmentos[i], entrada, StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                if (entrada.IndexOf('.') >= 0 &&
                    string.Equals(nomeArquivo, entrada, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

#if STORE_BUILD
        public static ResultadoAlternanciaServidor DesabilitarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => new ResultadoAlternanciaServidor();

        public static ResultadoAlternanciaServidor RestaurarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => new ResultadoAlternanciaServidor();
#else
        public static ResultadoAlternanciaServidor DesabilitarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => PublicoAdminService.AplicarModoPublico(pastaJogo, aoLog);

        public static ResultadoAlternanciaServidor RestaurarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => PublicoAdminService.RestaurarModoCompleto(pastaJogo, aoLog);
#endif

        public static string ResolverCaminhoComDesativados(string pastaJogo, string caminhoRelativo, out bool estaDesativado)
        {
            estaDesativado = false;
            string normal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            if (File.Exists(normal))
                return normal;

            string norm = caminhoRelativo.Replace('\\', '/');
            var p = RepoPaths.De(pastaJogo);

            if (EhItemPastaPlugins(norm))
            {
                string rel = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                string cand = CombinarCaminhoRelativo(p.ModsDesativadosPlugins, rel);
                if (File.Exists(cand)) { estaDesativado = true; return cand; }
            }
            else if (EhItemPastaPatchers(norm))
            {
                string rel = norm.Substring((AppConfig.PastaBepInEx + "/patchers/").Length);
                string cand = CombinarCaminhoRelativo(p.ModsDesativadosPatchers, rel);
                if (File.Exists(cand)) { estaDesativado = true; return cand; }
            }

            return normal;
        }

        public static string ResolverCaminhoAdminNoDisco(string pastaJogo, string caminhoRelativo, out bool estaEmPrivado)
        {
            estaEmPrivado = false;
            string normal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            if (File.Exists(normal))
                return normal;

            string norm = caminhoRelativo.Replace('\\', '/');
            var p = RepoPaths.De(pastaJogo);

            if (EhItemPastaPlugins(norm))
            {
                string rel = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                string candDes = CombinarCaminhoRelativo(p.ModsDesativadosPlugins, rel);
                if (File.Exists(candDes)) { estaEmPrivado = true; return candDes; }

                string candPriv = CombinarCaminhoRelativo(p.ModsPrivadosPlugins, rel);
                if (File.Exists(candPriv)) { estaEmPrivado = true; return candPriv; }
            }
            else if (EhItemPastaPatchers(norm))
            {
                string rel = norm.Substring((AppConfig.PastaBepInEx + "/patchers/").Length);
                string candDes = CombinarCaminhoRelativo(p.ModsDesativadosPatchers, rel);
                if (File.Exists(candDes)) { estaEmPrivado = true; return candDes; }

                string candPriv = CombinarCaminhoRelativo(p.ModsPrivadosPatchers, rel);
                if (File.Exists(candPriv)) { estaEmPrivado = true; return candPriv; }
            }

            return normal;
        }

        public static bool AplicarArquivoNoModoAdmin(
            string pastaJogo,
            string caminhoRelativo,
            byte[] bytesRemotos,
            List<RegraTravaConfig> regrasTrava,
            out bool configNovaAdicionada,
            bool forcarSobrescreverAdmin = false)
        {
            configNovaAdicionada = false;

            if (EhItemPastaConfig(caminhoRelativo))
            {
                string destinoCfg = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
                if (!File.Exists(destinoCfg))
                {
                    GameStorageService.EscreverBytesSeguro(destinoCfg, bytesRemotos);
                    configNovaAdicionada = true;
                    return true;
                }

                if (forcarSobrescreverAdmin)
                {
                    GameStorageService.EscreverBytesSeguro(destinoCfg, bytesRemotos);
                    return true;
                }

                if (ConfigLocksAdminService.ArquivoInteiroProtegidoAdmin(caminhoRelativo, regrasTrava))
                    return false;

                var chavesAdmin = ConfigLocksAdminService.ObterChavesAdminDoArquivo(caminhoRelativo, regrasTrava);
                if (chavesAdmin.Count > 0 && EhArquivoConfigBepInEx(caminhoRelativo))
                {
                    string txtLocal = File.ReadAllText(destinoCfg, Encoding.UTF8);
                    string txtRemoto = Encoding.UTF8.GetString(bytesRemotos);
                    string resultado = ConfigLocksAdminService.AplicarGitPreservandoChavesAdmin(
                        txtLocal, txtRemoto, chavesAdmin, out _);
                    GameStorageService.EscreverTextoSeguro(destinoCfg, resultado);
                    return true;
                }

                GameStorageService.EscreverBytesSeguro(destinoCfg, bytesRemotos);
                return true;
            }

            string destinoFinal = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out bool estavaEmPrivado);

#if !STORE_BUILD
            if (!estavaEmPrivado && !File.Exists(destinoFinal) && ObterStatusServidorAdmin(pastaJogo).EhPublico)
            {
                string norm = caminhoRelativo.Replace('\\', '/');
                var p = RepoPaths.De(pastaJogo);
                if (EhItemPastaPlugins(norm))
                {
                    string relDentroPlugins = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                    var secoes = PublicoAdminService.LerSecoes(pastaJogo);
                    if (!ArquivoConfirmadoParaPublico(relDentroPlugins, secoes.Plugins))
                        destinoFinal = Path.Combine(p.ModsPrivadosPlugins, relDentroPlugins.Replace('/', Path.DirectorySeparatorChar));
                }
                else if (EhItemPastaPatchers(norm))
                {
                    string relDentroPatchers = norm.Substring((AppConfig.PastaBepInEx + "/patchers/").Length);
                    var secoes = PublicoAdminService.LerSecoes(pastaJogo);
                    if (!ArquivoConfirmadoParaPublico(relDentroPatchers, secoes.Patchers))
                        destinoFinal = Path.Combine(p.ModsPrivadosPatchers, relDentroPatchers.Replace('/', Path.DirectorySeparatorChar));
                }
            }
#endif

            GameStorageService.EscreverBytesSeguro(destinoFinal, bytesRemotos);
            return true;
        }

        public static void RemoverArquivoObsoletoAdmin(string pastaJogo, string caminhoRelativo, Action<string, string> aoLogRemocao)
        {
            if (EhItemPastaConfig(caminhoRelativo))
                return;

            string caminhoDisco = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out bool estavaEmPrivado);
            if (File.Exists(caminhoDisco))
            {
                GameStorageService.ExcluirArquivoSeguro(caminhoDisco);
                DiskHashCache.InvalidarArquivo(caminhoDisco);
                string sufixo = estavaEmPrivado ? " (em " + AppConfig.PastaModsPrivados + ")" : "";
                aoLogRemocao?.Invoke("DEL", "Removido conforme repositório: " + caminhoRelativo + sufixo);
            }
        }

        public static bool NetSyncJaEstaNoCommit(string pastaJogo, string commitSha, string repoEsperadoOverride = null)
        {
            if (string.IsNullOrEmpty(pastaJogo) || string.IsNullOrEmpty(commitSha))
                return false;

            string caminho = CaminhoSyncAssinado(pastaJogo);
            if (!File.Exists(caminho))
                return false;

            try
            {
                string repoEsperado = !string.IsNullOrWhiteSpace(repoEsperadoOverride)
                    ? repoEsperadoOverride
                    : (GameStorageService.CanalAtualEhBeta(pastaJogo)
                        ? AppConfig.GitHubRepoBeta
                        : AppConfig.GitHubRepo);

                bool commitBate = false;
                bool repoBate = false;
                bool temAssinatura = false;

                foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
                {
                    if (linha.StartsWith("Repo=", StringComparison.Ordinal))
                    {
                        string salvoRepo = linha.Substring("Repo=".Length).Trim();
                        repoBate = string.Equals(salvoRepo, repoEsperado, StringComparison.OrdinalIgnoreCase);
                    }
                    else if (linha.StartsWith("CommitSha=", StringComparison.Ordinal))
                    {
                        string salvo = linha.Substring("CommitSha=".Length).Trim();
                        commitBate = string.Equals(salvo, commitSha, StringComparison.OrdinalIgnoreCase);
                    }
                    else if (linha.StartsWith("Sig=", StringComparison.Ordinal) && linha.Length > 10)
                    {
                        temAssinatura = true;
                    }
                }

                return commitBate && repoBate && temAssinatura;
            }
            catch
            {
                return false;
            }
        }

        public static bool ArquivosOficiaisBatemComDiscoAdmin(string pastaJogo, Dictionary<string, string> arquivosRemotos)
        {
            if (string.IsNullOrEmpty(pastaJogo) || arquivosRemotos == null || arquivosRemotos.Count == 0)
                return false;

            int verificados = 0;
            foreach (var par in arquivosRemotos)
            {
                if (EhItemPastaConfig(par.Key))
                    continue;

                verificados++;
                string caminhoDisco = ResolverCaminhoAdminNoDisco(pastaJogo, par.Key, out _);
                if (!File.Exists(caminhoDisco))
                    return false;

                string shaDisco = DiskHashCache.CalcularGitBlobSha1(caminhoDisco);
                if (!string.Equals(shaDisco, par.Value, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return verificados > 0;
        }

        // ============================================================
        // LOG LOCAL E MANIFESTO
        // ============================================================
        public static string ResolverPastaBaseDadosLocal(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return pastaJogo;

            if (File.Exists(CaminhoManifestoLocal(pastaJogo)) || File.Exists(CaminhoLogLocal(pastaJogo)))
                return pastaJogo;

            // #18: Busca tambem nos backups de canal alem de _Modpack_NoobSupremo_OFF
            bool canalBeta = GameStorageService.CanalAtualEhBeta(pastaJogo);
            string bkp = GameStorageService.ObterPastaBackupDoCanal(pastaJogo, canalBeta);
            if (!string.IsNullOrEmpty(bkp))
                return bkp;

            return pastaJogo;
        }

        public static DadosLogLocal LerLogLocal(string pastaJogo)
        {
            var dados = new DadosLogLocal();
            if (string.IsNullOrEmpty(pastaJogo)) return dados;

            string caminho = CaminhoLogLocal(ResolverPastaBaseDadosLocal(pastaJogo));
            if (!File.Exists(caminho)) return dados;

            long fallbackData = 0;

            foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
            {
                string limpa = linha.Trim();
                if (limpa.StartsWith("Baixado em:", StringComparison.OrdinalIgnoreCase))
                {
                    dados.TextoDownload = limpa.Substring("Baixado em:".Length).Trim();
                }
                else if (limpa.StartsWith("CommitSHA=", StringComparison.OrdinalIgnoreCase))
                {
                    dados.CommitSha = limpa.Substring("CommitSHA=".Length).Trim();
                }
                else if (limpa.StartsWith("CommitTimestampUtc=", StringComparison.OrdinalIgnoreCase))
                {
                    string valor = limpa.Substring("CommitTimestampUtc=".Length).Trim();
                    if (long.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ts))
                        dados.CommitTimestampUtc = ts;
                }
                else if (limpa.StartsWith("Ultimo update do GitHub:", StringComparison.OrdinalIgnoreCase))
                {
                    string valor = limpa.Substring("Ultimo update do GitHub:".Length).Trim();
                    if (DateTime.TryParseExact(
                        valor,
                        "dd/MM/yyyy 'as' HH:mm:ss",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeLocal,
                        out DateTime dt))
                    {
                        fallbackData = new DateTimeOffset(dt).ToUniversalTime().ToUnixTimeSeconds();
                    }
                }
            }

            if (dados.CommitTimestampUtc <= 0)
                dados.CommitTimestampUtc = fallbackData;

            return dados;
        }

        public static void SalvarMarcadorELog(string pastaJogo, InfoCommitRemoto git)
        {
            string pastaNs = CaminhoPastaNoobSupremo(pastaJogo);
            Directory.CreateDirectory(pastaNs);
            EstadoLocalService.Atualizar(pastaJogo, e =>
            {
                e.ModpackAtivo = true;
                e.BaseVazia = false;
            });

            string agora = DateTime.Now.ToString("dd/MM/yyyy 'as' HH:mm:ss");
            string dataGit = git.DataLocal.ToString("dd/MM/yyyy 'as' HH:mm:ss");
            long timestampUtc = git.DataLocal.ToUniversalTime().ToUnixTimeSeconds();

            File.WriteAllLines(CaminhoLogLocal(pastaJogo), new[]
            {
                "Baixado em: " + agora,
                "Ultimo update do GitHub: " + dataGit,
                "CommitCurto: " + git.CommitCurto,
                "CommitSHA=" + git.CommitSha,
                "CommitTimestampUtc=" + timestampUtc.ToString(CultureInfo.InvariantCulture)
            }, AppConfig.Utf8SemBom);
        }

        public static Dictionary<string, string> LerManifestoLocal(string pastaJogo)
        {
            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(pastaJogo)) return mapa;

            string caminho = CaminhoManifestoLocal(ResolverPastaBaseDadosLocal(pastaJogo));
            if (!File.Exists(caminho)) return mapa;

            foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
            {
                int sep = linha.IndexOf('|');
                if (sep <= 0) continue;
                string sha = linha.Substring(0, sep).Trim();
                string path = linha.Substring(sep + 1).Trim();
                if (!string.IsNullOrEmpty(sha) && !string.IsNullOrEmpty(path))
                    mapa[path] = sha;
            }

            return mapa;
        }

        public static void SalvarManifestoLocal(string pastaJogo, Dictionary<string, string> arquivos)
        {
            string caminho = CaminhoManifestoLocal(pastaJogo);
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));

            var linhas = arquivos
                .OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
                .Select(k => k.Value + "|" + k.Key)
                .ToArray();

            File.WriteAllLines(caminho, linhas, AppConfig.Utf8SemBom);
        }

        public static bool ModpackEstaEmDiaComArvore(
            Dictionary<string, string> manifestoLocal,
            Dictionary<string, string> arquivosModRemotos)
        {
            if (manifestoLocal == null || arquivosModRemotos == null) return false;
            if (manifestoLocal.Count == 0 || arquivosModRemotos.Count == 0) return false;
            if (manifestoLocal.Count != arquivosModRemotos.Count) return false;

            foreach (var par in arquivosModRemotos)
            {
                if (!manifestoLocal.TryGetValue(par.Key, out string shaLocal))
                    return false;
                if (!string.Equals(shaLocal, par.Value, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        public static void CompararArvoresMods(
            Dictionary<string, string> arvoreA,
            Dictionary<string, string> arvoreB,
            out int diffMods,
            out int diffConfigs)
        {
            diffMods = 0;
            diffConfigs = 0;
            if (arvoreA == null || arvoreB == null)
            {
                diffMods = -1;
                diffConfigs = -1;
                return;
            }

            var todasChaves = new HashSet<string>(arvoreA.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (string k in arvoreB.Keys) todasChaves.Add(k);

            foreach (string k in todasChaves)
            {
                if (DeveIgnorarNoModpack(k)) continue;

                arvoreA.TryGetValue(k, out string shaA);
                arvoreB.TryGetValue(k, out string shaB);
                if (string.Equals(shaA, shaB, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (EhItemPastaConfig(k) || PackManifestService.EhArquivoGerenciadoNoobSupremo(k))
                    diffConfigs++;
                else
                    diffMods++;
            }
        }

        public static int ContarTotalMudancas(Dictionary<string, string> local, Dictionary<string, string> remoto)
        {
            int total = 0;
            foreach (var par in remoto)
            {
                if (!local.TryGetValue(par.Key, out string sha) ||
                    !string.Equals(sha, par.Value, StringComparison.OrdinalIgnoreCase))
                    total++;
            }
            foreach (var par in local)
            {
                if (!remoto.ContainsKey(par.Key))
                    total++;
            }
            return total;
        }

        public static int ContarDivergenciasNoDisco(
            string pastaJogo,
            Dictionary<string, string> arquivosAlvo,
            Dictionary<string, string> manifestoLocal,
            bool modoAdmin)
        {
            if (string.IsNullOrEmpty(pastaJogo) || arquivosAlvo == null || arquivosAlvo.Count == 0)
                return -1;

            string pastaBase = WorkspaceStateDetector.ResolverPastaBaseDoCanalAtivo(pastaJogo, modoAdmin);
            if (string.IsNullOrEmpty(pastaBase))
                return -1;

            int divergencias = 0;
            List<RegraTravaConfig> regrasTrava = modoAdmin
                ? ConfigLocksAdminService.CarregarRegras(pastaBase, fallbackGlobalAdmin: true)
                : null;

            foreach (var par in arquivosAlvo)
            {
                string rel = par.Key;
                string shaAlvo = par.Value;

                if (EhItemPastaConfig(rel))
                {
                    string caminhoCfg = CombinarCaminhoRelativo(pastaBase, rel);
                    if (!File.Exists(caminhoCfg))
                    {
                        divergencias++;
                        continue;
                    }

                    if (modoAdmin)
                    {
                        if (ConfigLocksAdminService.ArquivoInteiroProtegidoAdmin(rel, regrasTrava))
                            continue;

                        bool gitMudou = manifestoLocal == null ||
                                        !manifestoLocal.TryGetValue(rel, out string shaMan) ||
                                        !string.Equals(shaMan, shaAlvo, StringComparison.OrdinalIgnoreCase);

                        if (gitMudou) divergencias++;
                        continue;
                    }

                    if (manifestoLocal == null ||
                        !manifestoLocal.TryGetValue(rel, out string shaLocal) ||
                        !string.Equals(shaLocal, shaAlvo, StringComparison.OrdinalIgnoreCase))
                    {
                        divergencias++;
                    }
                    continue;
                }

                string caminhoDisco = modoAdmin
                    ? ResolverCaminhoAdminNoDisco(pastaBase, rel, out _)
                    : ResolverCaminhoComDesativados(pastaBase, rel, out _);

                if (!File.Exists(caminhoDisco))
                {
                    divergencias++;
                    continue;
                }

                string shaDisco = DiskHashCache.CalcularGitBlobSha1(caminhoDisco);
                if (!string.Equals(shaDisco, shaAlvo, StringComparison.OrdinalIgnoreCase))
                    divergencias++;
            }

            if (manifestoLocal != null)
            {
                foreach (var par in manifestoLocal)
                {
                    if (arquivosAlvo.ContainsKey(par.Key))
                        continue;

                    if (modoAdmin && EhItemPastaConfig(par.Key))
                        continue;

                    string caminhoObsoleto = modoAdmin
                        ? ResolverCaminhoAdminNoDisco(pastaBase, par.Key, out _)
                        : ResolverCaminhoComDesativados(pastaBase, par.Key, out _);

                    if (File.Exists(caminhoObsoleto))
                        divergencias++;
                }
            }

            return divergencias;
        }

        // ============================================================
        // CONTRATO ASSINADO PARA O NOOBCHECK (BepInEx\NoobSupremo\net_sync.dat)
        // ============================================================
        public static void GarantirArquivoSyncAtualizado(
            string pastaJogo,
            InfoCommitRemoto ultimoCommitRemoto,
            bool betaCompativelEstavel = false,
            InfoCommitRemoto commitEstavelRef = null,
            Dictionary<string, string> manifestoEstavelRef = null)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !GameStorageService.RaizTemNossoModpackIntegro(pastaJogo))
                return;

            var manifesto = LerManifestoLocal(pastaJogo);
            if (manifesto.Count == 0)
                return;

            var logLocal = LerLogLocal(pastaJogo);
            string commitSha = logLocal.CommitSha;
            long timestampUtc = logLocal.CommitTimestampUtc;

            if (timestampUtc <= 0 &&
                ultimoCommitRemoto != null &&
                ultimoCommitRemoto.Sucesso &&
                string.Equals(commitSha, ultimoCommitRemoto.CommitSha, StringComparison.OrdinalIgnoreCase))
            {
                timestampUtc = ultimoCommitRemoto.DataLocal.ToUniversalTime().ToUnixTimeSeconds();
                SalvarMarcadorELog(pastaJogo, ultimoCommitRemoto);
            }

            if (string.IsNullOrEmpty(commitSha))
                commitSha = "local";

            string repoOverride = null;
            var baseSync = manifesto;
            if (GameStorageService.CanalAtualEhBeta(pastaJogo) &&
                betaCompativelEstavel &&
                commitEstavelRef != null &&
                commitEstavelRef.Sucesso)
            {
                commitSha = commitEstavelRef.CommitSha;
                timestampUtc = commitEstavelRef.DataLocal.ToUniversalTime().ToUnixTimeSeconds();
                repoOverride = AppConfig.GitHubRepo;
                if (manifestoEstavelRef != null && manifestoEstavelRef.Count > 0)
                    baseSync = manifestoEstavelRef;
            }

            GerarArquivoSyncAssinado(pastaJogo, commitSha, timestampUtc, baseSync, repoOverride);
        }

        public static ResumoSyncAssinado GerarArquivoSyncAssinado(
            string pastaJogo,
            string commitSha,
            long timestampUtc,
            Dictionary<string, string> manifesto,
            string repoOverride = null)
        {
            var resumo = new ResumoSyncAssinado();
            if (string.IsNullOrEmpty(pastaJogo) || manifesto == null || manifesto.Count == 0)
                return resumo;

            // #29: Inclui qualquer .dll vinda do large_files.json no contrato net_sync.dat
            var combinado = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in manifesto)
                combinado[kv.Key.Replace('\\', '/').Trim()] = kv.Value.Trim().ToLowerInvariant();

            var dllsGrandes = LargeFilesService.ColetarDllsGrandesDoManifestoLocal(pastaJogo);
            foreach (var kv in dllsGrandes)
            {
                if (!combinado.ContainsKey(kv.Key))
                    combinado[kv.Key] = kv.Value.Trim().ToLowerInvariant();
            }

            var entradasOrdenadas = combinado
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var sbHash = new StringBuilder();
            foreach (var par in entradasOrdenadas)
            {
                sbHash.Append(par.Value);
                sbHash.Append('|');
                sbHash.Append(par.Key.ToLowerInvariant());
                sbHash.Append('\n');
            }

            string packHash;
            using (var sha256 = SHA256.Create())
            {
                byte[] hashBytes = sha256.ComputeHash(AppConfig.Utf8SemBom.GetBytes(sbHash.ToString()));
                packHash = BitConverter.ToString(hashBytes, 0, 8).Replace("-", "").ToLowerInvariant();
            }

            string repoAtivo = !string.IsNullOrWhiteSpace(repoOverride)
                ? repoOverride
                : (GameStorageService.CanalAtualEhBeta(pastaJogo)
                    ? AppConfig.GitHubRepoBeta
                    : AppConfig.GitHubRepo);

            var linhasPayload = new List<string>
            {
                "Format=1",
                "Repo=" + repoAtivo,
                "PackHash=" + packHash,
                "PackTimestampUtc=" + timestampUtc.ToString(CultureInfo.InvariantCulture),
                "CommitSha=" + (commitSha ?? "")
            };

            string prefixoGrafico = AppConfig.PastaBepInEx + "/" + GraficoService.PastaGrafico + "/";
            int qtdDlls = 0;
            foreach (var par in entradasOrdenadas)
            {
                if (par.Key.StartsWith(AppConfig.PastaBepInEx + "/plugins/", StringComparison.OrdinalIgnoreCase) &&
                    par.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    linhasPayload.Add("Dll=" + par.Value + "|" + par.Key);
                    qtdDlls++;
                }
                else if (par.Key.StartsWith(prefixoGrafico, StringComparison.OrdinalIgnoreCase) &&
                         par.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    string restoGrafico = par.Key.Substring(prefixoGrafico.Length);
                    foreach (string perfil in GraficoService.Perfis)
                    {
                        if (restoGrafico.StartsWith(perfil + "/", StringComparison.OrdinalIgnoreCase))
                        {
                            string dentroDoPerfil = restoGrafico.Substring(perfil.Length + 1);
                            linhasPayload.Add("OptionalDll=" + par.Value + "|" + AppConfig.PastaBepInEx + "/plugins/" + GraficoService.PastaGrafico + "/" + dentroDoPerfil);
                            break;
                        }
                    }
                }
            }

            string payload = string.Join("\n", linhasPayload);
            string assinatura = CalcularHmacSha256Hex(payload, AppConfig.ChaveAssinaturaSync);

            string caminhoDestino = CaminhoSyncAssinado(pastaJogo);
            string dir = Path.GetDirectoryName(caminhoDestino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            GameStorageService.EscreverTextoSeguro(caminhoDestino, payload + "\nSig=" + assinatura + "\n");
            EspelharArquivosParaCheckLibLegado(pastaJogo);

            string commitCurto = !string.IsNullOrEmpty(commitSha) && commitSha.Length >= 7
                ? commitSha.Substring(0, 7)
                : (commitSha ?? "local");
            string dataTag = timestampUtc > 0
                ? DateTimeOffset.FromUnixTimeSeconds(timestampUtc).ToLocalTime().ToString("yyyy.MM.dd-HHmm", CultureInfo.InvariantCulture)
                : "local";

            EstadoLocalService.Atualizar(pastaJogo, e =>
            {
                e.PackVersao = $"{dataTag} ({commitCurto})";
                e.PackHash = packHash;
            });

            resumo.Gerado = true;
            resumo.CaminhoArquivo = caminhoDestino;
            resumo.PackHash = packHash;
            resumo.PackTimestampUtc = timestampUtc;
            resumo.QuantidadeDlls = qtdDlls;
            return resumo;
        }

        private static string CalcularHmacSha256Hex(string texto, string chave)
        {
            byte[] keyBytes = AppConfig.Utf8SemBom.GetBytes(chave);
            byte[] dataBytes = AppConfig.Utf8SemBom.GetBytes(texto);

            using (var hmac = new HMACSHA256(keyBytes))
            {
                byte[] hash = hmac.ComputeHash(dataBytes);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static void AplicarArquivoUsuarioComum(
            string pastaJogo,
            string caminhoRelativo,
            byte[] bytesRemotos,
            List<RegraTravaConfig> regrasValidas,
            bool assinaturaValida)
        {
            string destinoFinal = EhItemPastaConfig(caminhoRelativo)
                ? CombinarCaminhoRelativo(pastaJogo, caminhoRelativo)
                : ResolverCaminhoComDesativados(pastaJogo, caminhoRelativo, out _);

            if (!EhItemPastaConfig(caminhoRelativo) || !File.Exists(destinoFinal) || !assinaturaValida || !EhArquivoConfigBepInEx(caminhoRelativo))
            {
                GameStorageService.EscreverBytesSeguro(destinoFinal, bytesRemotos);
                return;
            }

            if (ConfigLocksAdminService.ArquivoInteiroTravadoParaUsuario(caminhoRelativo, regrasValidas))
            {
                GameStorageService.EscreverBytesSeguro(destinoFinal, bytesRemotos);
                return;
            }

            var chavesTravadas = ConfigLocksAdminService.ObterChavesTravadasDoArquivo(caminhoRelativo, regrasValidas);
            if (chavesTravadas.Count > 0)
            {
                string txtLocal = File.ReadAllText(destinoFinal, Encoding.UTF8);
                string txtRemoto = Encoding.UTF8.GetString(bytesRemotos);
                string resultado = ConfigLocksAdminService.AplicarChavesTravadasPreservandoNeutras(
                    txtLocal, txtRemoto, chavesTravadas, out _);
                GameStorageService.EscreverTextoSeguro(destinoFinal, resultado);
                return;
            }
        }

        public static void RemoverArquivoObsoleto(string pastaJogo, string caminhoRelativo, Action<string, string> aoLogRemocao)
        {
            string caminhoDisco = ResolverCaminhoComDesativados(pastaJogo, caminhoRelativo, out _);
            if (File.Exists(caminhoDisco))
            {
                GameStorageService.ExcluirArquivoSeguro(caminhoDisco);
                DiskHashCache.InvalidarArquivo(caminhoDisco);
                aoLogRemocao?.Invoke("DEL", "Removido conforme repositório: " + caminhoRelativo);
            }
        }
    }
}
