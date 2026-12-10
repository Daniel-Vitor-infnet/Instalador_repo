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
        public static string CaminhoPastaNoobSupremo(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.PastaNoobSupremo);
        }

        public static string CaminhoManifestoLocal(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), AppConfig.ArquivoManifesto);
        }

        public static string CaminhoLogLocal(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), AppConfig.ArquivoLog);
        }

        public static string CaminhoSyncAssinado(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), AppConfig.ArquivoSyncAssinado);
        }

        public static string CaminhoSyncAssinadoLegado(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "cache", AppConfig.ArquivoSyncAssinado);
        }

        public static string CaminhoPastaAdmin(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), AppConfig.PastaAdmin);
        }

        public static string CaminhoWhitelistHost(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaAdmin(pastaJogo), AppConfig.ArquivoWhitelistHost);
        }

        public static string CaminhoWhitelistHostLegado(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.PastaAdmin, AppConfig.ArquivoWhitelistHost);
        }

        public static string CaminhoArquivoListaPublico(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaAdmin(pastaJogo), AppConfig.ArquivoListaPublico);
        }

        public static string CaminhoPastaCheckPublicPrivado(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.PastaAdmin, AppConfig.PastaCheckPublic, AppConfig.PastaCheckPublicPrivado);
        }

        public static string CaminhoPastaModsPrivados(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaModsPrivados);
        }

        public static string ExtrairCaminhoRelativoDoZip(string entryFullName)
        {
            int primeiraBarra = entryFullName.IndexOf('/');
            if (primeiraBarra < 0 || primeiraBarra == entryFullName.Length - 1)
                return null;
            return entryFullName.Substring(primeiraBarra + 1);
        }

        public static string CombinarCaminhoRelativo(string baseDir, string caminhoRelativoComBarras)
        {
            return GraficoService.CombinarCaminhoRelativoComModoGrafico(baseDir, caminhoRelativoComBarras);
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

        // ============================================================
        // PASTA BepInEx\Admin E SERVIDOR PUBLICO / PRIVADO (SO ADMIN)
        // ============================================================
        public static void MigrarEstruturaLegadaParaNoobSupremo(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return;

            string pastaNs = CaminhoPastaNoobSupremo(pastaJogo);
            string pastaBep = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            if (!Directory.Exists(pastaBep))
                return;

            Directory.CreateDirectory(pastaNs);

            // 1. _Modpack_Dados -> BepInEx\NoobSupremo
            string dadosAntigo = Path.Combine(pastaJogo, AppConfig.PastaDadosInternos);
            if (Directory.Exists(dadosAntigo))
            {
                MoverSeAusente(Path.Combine(dadosAntigo, AppConfig.ArquivoManifesto), CaminhoManifestoLocal(pastaJogo));
                GameStorageService.LimparPastasVazias(dadosAntigo);
                GameStorageService.RemoverPastaSeVazia(dadosAntigo);
            }

            // 2. _Modpack_Log.txt na raiz -> BepInEx\NoobSupremo\_Modpack_Log.txt
            MoverSeAusente(Path.Combine(pastaJogo, AppConfig.ArquivoLog), CaminhoLogLocal(pastaJogo));

            // 3. Marcadores em BepInEx\ -> BepInEx\NoobSupremo\
            string[] marcadores = { AppConfig.ArquivoMarcadorNosso, AppConfig.ArquivoMarcadorBeta, AppConfig.ArquivoMarcadorBase };
            foreach (string m in marcadores)
                MoverSeAusente(Path.Combine(pastaBep, m), Path.Combine(pastaNs, m));

            // 4. BepInEx\Admin antigo -> BepInEx\NoobSupremo\Admin (e Check Public\Privado -> REPO\_Mods_Privados)
            string adminAntigo = Path.Combine(pastaBep, AppConfig.PastaAdmin);
            if (Directory.Exists(adminAntigo))
            {
                Directory.CreateDirectory(CaminhoPastaAdmin(pastaJogo));
                MoverSeAusente(Path.Combine(adminAntigo, AppConfig.ArquivoWhitelistHost), CaminhoWhitelistHost(pastaJogo));
                MoverSeAusente(Path.Combine(adminAntigo, AppConfig.PastaCheckPublic, AppConfig.ArquivoListaPublico), CaminhoArquivoListaPublico(pastaJogo));
                MigrarPrivadosLegadosSeExistirem(pastaJogo, aoLog);
                GameStorageService.LimparPastasVazias(adminAntigo);
                GameStorageService.RemoverPastaSeVazia(adminAntigo);
            }

            EstadoLocalService.MigrarSeNecessario(pastaJogo, aoLog);
        }

        private static void MoverSeAusente(string origem, string destino)
        {
            if (!File.Exists(origem)) return;
            if (!File.Exists(destino))
                GameStorageService.MoverArquivoSeguro(origem, destino);
            else
                GameStorageService.ExcluirArquivoSeguro(origem);
        }

        // Espelho temporário apenas do net_sync.dat caso o CheckLib ainda leia em BepInEx\cache
        // (ModsPermitidos.cfg já fica exclusivamente em BepInEx\NoobSupremo\Admin)
        public static void EspelharArquivosParaCheckLibLegado(string pastaJogo)
        {
            try
            {
                string legado = CaminhoSyncAssinadoLegado(pastaJogo);
                if (File.Exists(legado))
                    GameStorageService.ExcluirArquivoSeguro(legado);
            }
            catch { }
        }

        public static void GarantirEstruturaAdmin(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            string pastaAdmin = CaminhoPastaAdmin(pastaJogo);
            Directory.CreateDirectory(pastaAdmin);

            // Move eventual ModsPermitidos.cfg antigo de BepInEx\Admin para BepInEx\NoobSupremo\Admin e remove a cópia antiga
            string whitelistNova = CaminhoWhitelistHost(pastaJogo);
            string whitelistLegada = CaminhoWhitelistHostLegado(pastaJogo);
            if (File.Exists(whitelistLegada))
            {
                try
                {
                    if (!File.Exists(whitelistNova))
                    {
                        GameStorageService.MoverArquivoSeguro(whitelistLegada, whitelistNova);
                        aoLog?.Invoke("ADM", AppConfig.ArquivoWhitelistHost + " movido de BepInEx\\Admin para BepInEx\\NoobSupremo\\Admin.");
                    }
                    else
                    {
                        GameStorageService.ExcluirArquivoSeguro(whitelistLegada);
                    }

                    string pastaAdminLegada = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.PastaAdmin);
                    GameStorageService.LimparPastasVazias(pastaAdminLegada);
                    GameStorageService.RemoverPastaSeVazia(pastaAdminLegada);
                }
                catch { }
            }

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
                    "# Whitelist secreta do Host (lida somente pelo CheckLib no seu PC)",
                    "# Um mod permitido por linha: nome da .dll, nome sem .dll, subpasta, GUID ou Nome do plugin",
                    "# Linhas iniciadas com # ou ; são ignoradas",
                    "# Exemplos:",
                    "# MeuModVisual.dll",
                    "# com.autor.modclient"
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
                    "# Lista de mods/pastas CONFIRMADOS para o Modo Público (client-side / host-only)",
                    "# Tudo que NÃO estiver listado aqui será movido para a pasta '" + AppConfig.PastaModsPrivados + "' na raiz do jogo.",
                    "# Ao voltar para Estável ou Beta, todos os mods de '" + AppConfig.PastaModsPrivados + "' voltam para BepInEx\\plugins.",
                    "# Um item por linha (linhas iniciadas com # ou ; são ignoradas):",
                    "# - Nome do arquivo (ex.: REPOConfig.dll) -> mantém aquele arquivo em BepInEx\\plugins",
                    "# - Nome sem extensão ou nome de pasta (ex.: REPOConfig ou MoreHead) -> mantém a DLL/pasta inteira",
                    "# - Caminho relativo dentro de plugins (ex.: MoreHead\\MoreHead.dll) -> mantém o item/pasta específica",
                    "# Exemplos:",
                    "# REPOConfig.dll",
                    "# MenuLib.dll",
                    "# MoreHead"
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

            string pastaLegada = CaminhoPastaCheckPublicPrivado(pastaJogo);
            if (Directory.Exists(pastaLegada))
            {
                try { qtd += Directory.GetFiles(pastaLegada, "*.*", SearchOption.AllDirectories).Length; } catch { }
            }

            status.QuantidadeArquivosOcultos = qtd;
            // Se o estado.txt disser Publico mas a pasta estiver vazia (ou vice-versa), prevalece a realidade do disco
            status.EhPublico = qtd > 0;
            return status;
        }

        public static List<string> LerEntradasListaPublico(string pastaJogo)
        {
            var entradas = new List<string>();
            string arquivoLista = CaminhoArquivoListaPublico(pastaJogo);
            if (!File.Exists(arquivoLista))
                return entradas;

            foreach (string raw in File.ReadAllLines(arquivoLista, Encoding.UTF8))
            {
                string linha = LimparBom(raw).Trim().Trim('"');
                if (string.IsNullOrEmpty(linha) || linha.StartsWith("#") || linha.StartsWith(";"))
                    continue;

                string norm = linha.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
                if (!string.IsNullOrEmpty(norm))
                    entradas.Add(norm);
            }

            return entradas;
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
                // 1. Caminho relativo explícito (ex.: MoreHead\MoreHead.dll ou assets\minecart)
                if (entrada.IndexOf(Path.DirectorySeparatorChar) >= 0)
                {
                    if (string.Equals(rel, entrada, StringComparison.OrdinalIgnoreCase) ||
                        rel.StartsWith(entrada + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        return true;
                    continue;
                }

                // 2. Pasta em qualquer nível (cobre "grafico", "MoreHead" e pastas Thunderstore com ponto no nome)
                for (int i = 0; i < segmentos.Length - 1; i++)
                {
                    if (string.Equals(segmentos[i], entrada, StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                // 3. Arquivo específico (somente quando a entrada informa extensão, ex.: REPOConfig.dll ou mod.repobundle)
                if (entrada.IndexOf('.') >= 0 &&
                    string.Equals(nomeArquivo, entrada, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static void MigrarPrivadosLegadosSeExistirem(string pastaJogo, Action<string, string> aoLog)
        {
            string pastaLegada = CaminhoPastaCheckPublicPrivado(pastaJogo);
            if (!Directory.Exists(pastaLegada))
                return;

            string pastaPrivados = CaminhoPastaModsPrivados(pastaJogo);
            string[] arquivos = Directory.GetFiles(pastaLegada, "*.*", SearchOption.AllDirectories);
            if (arquivos.Length > 0)
            {
                Directory.CreateDirectory(pastaPrivados);
                foreach (string arq in arquivos)
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(pastaLegada, arq);
                    GameStorageService.MoverArquivoSeguro(arq, Path.Combine(pastaPrivados, rel));
                }
                aoLog?.Invoke("ADM", $"{arquivos.Length} arquivo(s) migrado(s) de Check Public\\Privado para {AppConfig.PastaModsPrivados}.");
            }

            GameStorageService.LimparPastasVazias(pastaLegada);
            GameStorageService.RemoverPastaSeVazia(pastaLegada);
        }

#if STORE_BUILD
        public static ResultadoAlternanciaServidor DesabilitarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => new ResultadoAlternanciaServidor();

        public static ResultadoAlternanciaServidor RestaurarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => new ResultadoAlternanciaServidor();
#else
        // Modo Público (ADM): delega para PublicoAdminService (plugins + patchers + recursos)
        public static ResultadoAlternanciaServidor DesabilitarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => PublicoAdminService.AplicarModoPublico(pastaJogo, aoLog);

        // Devolve TODOS os mods privados de REPO\_Mods_Privados (plugins/patchers/recursos e legado)
        public static ResultadoAlternanciaServidor RestaurarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
            => PublicoAdminService.RestaurarModoCompleto(pastaJogo, aoLog);
#endif

        public static bool EhItemPastaPatchers(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            return norm.StartsWith(AppConfig.PastaBepInEx + "/patchers/", StringComparison.OrdinalIgnoreCase);
        }

        // Resolve o caminho local de um arquivo oficial no Modo ADM
        // (se for um plugin/patcher temporariamente movido para REPO\_Mods_Privados, aponta para lá)
        public static string ResolverCaminhoAdminNoDisco(string pastaJogo, string caminhoRelativo, out bool estaEmPrivado)
        {
            estaEmPrivado = false;
            string normal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            if (File.Exists(normal))
                return normal;

            string norm = caminhoRelativo.Replace('\\', '/');
            string pastaPriv = CaminhoPastaModsPrivados(pastaJogo);

            if (EhItemPastaPlugins(norm))
            {
                string rel = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                string[] cands =
                {
                    CombinarCaminhoRelativo(Path.Combine(pastaPriv, "plugins"), rel),
                    CombinarCaminhoRelativo(pastaPriv, rel),
                    CombinarCaminhoRelativo(CaminhoPastaCheckPublicPrivado(pastaJogo), rel)
                };
                foreach (string c in cands)
                {
                    if (File.Exists(c)) { estaEmPrivado = true; return c; }
                }
            }
            else if (EhItemPastaPatchers(norm))
            {
                string rel = norm.Substring((AppConfig.PastaBepInEx + "/patchers/").Length);
                string cand = CombinarCaminhoRelativo(Path.Combine(pastaPriv, "patchers"), rel);
                if (File.Exists(cand)) { estaEmPrivado = true; return cand; }
            }

            return normal;
        }

        // Aplica um arquivo baixado no Modo ADM:
        // - Itens em BepInEx/config respeitam net_rules.dat:
        //   * Arquivo inteiro Admin -> ignora (nem o Git muda, salvo se forcarSobrescreverAdmin == true)
        //   * Chaves individuais Admin -> aplica do Git preservando apenas as chaves Admin do disco
        //   * Neutro ou Imutavel -> sobrescreve direto com o valor do Git
        // - Plugins/assets/patchers são atualizados no destino ativo (inclusive se estiverem em Privado)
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

                // Arquivo inteiro marcado como Admin -> nem o Git altera
                if (ConfigLocksAdminService.ArquivoInteiroProtegidoAdmin(caminhoRelativo, regrasTrava))
                    return false;

                // Chaves individuais marcadas como Admin -> atualiza o resto pelo Git e preserva so as chaves Admin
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

                // Neutro ou Imutavel -> Git sobrescreve direto
                GameStorageService.EscreverBytesSeguro(destinoCfg, bytesRemotos);
                return true;
            }

            string destinoFinal = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out bool estavaEmPrivado);

#if !STORE_BUILD
            if (!estavaEmPrivado && !File.Exists(destinoFinal) && ObterStatusServidorAdmin(pastaJogo).EhPublico)
            {
                string norm = caminhoRelativo.Replace('\\', '/');
                if (EhItemPastaPlugins(norm))
                {
                    string relDentroPlugins = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                    var secoes = PublicoAdminService.LerSecoes(pastaJogo);
                    if (!ArquivoConfirmadoParaPublico(relDentroPlugins, secoes.Plugins))
                        destinoFinal = Path.Combine(CaminhoPastaModsPrivados(pastaJogo), "plugins", relDentroPlugins.Replace('/', Path.DirectorySeparatorChar));
                }
                else if (EhItemPastaPatchers(norm))
                {
                    string relDentroPatchers = norm.Substring((AppConfig.PastaBepInEx + "/patchers/").Length);
                    var secoes = PublicoAdminService.LerSecoes(pastaJogo);
                    if (!ArquivoConfirmadoParaPublico(relDentroPatchers, secoes.Patchers))
                        destinoFinal = Path.Combine(CaminhoPastaModsPrivados(pastaJogo), "patchers", relDentroPatchers.Replace('/', Path.DirectorySeparatorChar));
                }
            }
#endif

            GameStorageService.EscreverBytesSeguro(destinoFinal, bytesRemotos);
            return true;
        }

        public static void RemoverArquivoObsoletoAdmin(string pastaJogo, string caminhoRelativo, Action<string, string> aoLogRemocao)
        {
            // No Modo ADM, itens da pasta config NUNCA são removidos por updates
            if (EhItemPastaConfig(caminhoRelativo))
                return;

            string caminhoDisco = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out bool estavaEmPrivado);
            if (File.Exists(caminhoDisco))
            {
                GameStorageService.ExcluirArquivoSeguro(caminhoDisco);
                string sufixo = estavaEmPrivado ? " (em " + AppConfig.PastaModsPrivados + ")" : "";
                aoLogRemocao?.Invoke("DEL", "Removido conforme repositório: " + caminhoRelativo + sufixo);
            }
        }

        public static bool NetSyncJaEstaNoCommit(string pastaJogo, string commitSha)
        {
            if (string.IsNullOrEmpty(pastaJogo) || string.IsNullOrEmpty(commitSha))
                return false;

            string caminho = CaminhoSyncAssinado(pastaJogo);
            if (!File.Exists(caminho))
                return false;

            try
            {
                string repoEsperado = GameStorageService.CanalAtualEhBeta(pastaJogo)
                    ? AppConfig.GitHubRepoBeta
                    : AppConfig.GitHubRepo;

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
            // Pasta config tem prioridade do Admin, entao nao bloqueia o auto-carimbo
            if (EhItemPastaConfig(par.Key))
                continue;

            verificados++;
            string caminhoDisco = ResolverCaminhoAdminNoDisco(pastaJogo, par.Key, out _);
            if (!File.Exists(caminhoDisco))
                return false;

            string shaDisco = GameStorageService.CalcularGitBlobSha1(caminhoDisco);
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

            string gavetaOff = Path.Combine(pastaJogo, AppConfig.PastaNossoOff);
            if (!GameStorageService.RaizTemNossoModpackIntegro(pastaJogo) &&
                GameStorageService.GavetaTemNossoModpack(gavetaOff))
                return gavetaOff;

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
            EstadoLocalService.LimparMarcadoresOcultosAntigos(pastaJogo);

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

        // Compara os arquivos reais no disco (SHA-1 Git blob) contra o repositório alvo.
        // Detecta qualquer DLL/asset oficial numa versão diferente (inclusive na frente por engano) ou ausente.
        // Retorna -1 se o modpack ainda não estiver instalado na raiz nem na gaveta OFF.
        public static int ContarDivergenciasNoDisco(
            string pastaJogo,
            Dictionary<string, string> arquivosAlvo,
            Dictionary<string, string> manifestoLocal,
            bool modoAdmin)
        {
            if (string.IsNullOrEmpty(pastaJogo) || arquivosAlvo == null || arquivosAlvo.Count == 0)
                return -1;

            string gavetaOff = Path.Combine(pastaJogo, AppConfig.PastaNossoOff);
            string pastaBase = null;

            bool raizAtiva = GameStorageService.RaizTemNossoModpackIntegro(pastaJogo) ||
                             (modoAdmin &&
                              Directory.Exists(Path.Combine(pastaJogo, AppConfig.PastaBepInEx)) &&
                              !GameStorageService.RaizEhApenasBaseVazia(pastaJogo) &&
                              !GameStorageService.RaizTemApenasPastaAdmin(pastaJogo));

            if (raizAtiva)
                pastaBase = pastaJogo;
            else if (GameStorageService.GavetaTemNossoModpack(gavetaOff))
                pastaBase = gavetaOff;
            else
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
                        // Arquivo inteiro Admin: Git nunca mexe e nunca acusa divergencia
                        if (ConfigLocksAdminService.ArquivoInteiroProtegidoAdmin(rel, regrasTrava))
                            continue;

                        bool gitMudou = manifestoLocal == null ||
                                        !manifestoLocal.TryGetValue(rel, out string shaMan) ||
                                        !string.Equals(shaMan, shaAlvo, StringComparison.OrdinalIgnoreCase);

                        bool temChaveAdmin = ConfigLocksAdminService.ObterChavesAdminDoArquivo(rel, regrasTrava).Count > 0;
                        if (temChaveAdmin)
                        {
                            // Evita loop infinito: so conta divergencia se o Git publicou um commit novo nesse arquivo
                            if (gitMudou) divergencias++;
                            continue;
                        }

                        // Imutavel: so conta divergencia se o Git publicou um commit diferente do manifestoLocal
                        // (o NoobCheck ja protege a chave em memoria no jogo, evitando falso positivo quando o jogo regrava o .cfg)
                        if (ConfigLocksAdminService.ArquivoTemAlgumaRegraImutavel(rel, regrasTrava))
                        {
                            if (gitMudou) divergencias++;
                            continue;
                        }

                        // 100% Neutro no Admin: so conta se o Git mudou o arquivo
                        if (gitMudou) divergencias++;
                        continue;
                    }

                    // Jogador comum: Git pode atualizar tudo (Neutro, Imutavel e Admin) sempre que o Git mudar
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
                    : CombinarCaminhoRelativo(pastaBase, rel);

                if (!File.Exists(caminhoDisco))
                {
                    divergencias++;
                    continue;
                }

                string shaDisco = GameStorageService.CalcularGitBlobSha1(caminhoDisco);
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
                        : CombinarCaminhoRelativo(pastaBase, par.Key);

                    if (File.Exists(caminhoObsoleto))
                        divergencias++;
                }
            }

            return divergencias;
        }

        // ============================================================
        // CONTRATO ASSINADO PARA O CHECKLIB (BepInEx\cache\net_sync.dat)
        // ============================================================
        public static void GarantirArquivoSyncAtualizado(string pastaJogo, InfoCommitRemoto ultimoCommitRemoto)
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

            GerarArquivoSyncAssinado(pastaJogo, commitSha, timestampUtc, manifesto);
        }

        public static ResumoSyncAssinado GerarArquivoSyncAssinado(
            string pastaJogo,
            string commitSha,
            long timestampUtc,
            Dictionary<string, string> manifesto)
        {
            var resumo = new ResumoSyncAssinado();
            if (string.IsNullOrEmpty(pastaJogo) || manifesto == null || manifesto.Count == 0)
                return resumo;

            var entradasOrdenadas = manifesto
                .Select(kv => new KeyValuePair<string, string>(
                    kv.Key.Replace('\\', '/').Trim(),
                    kv.Value.Trim().ToLowerInvariant()))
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

            string repoAtivo = GameStorageService.CanalAtualEhBeta(pastaJogo)
                ? AppConfig.GitHubRepoBeta
                : AppConfig.GitHubRepo;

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

        public static void AplicarArquivoBaixado(string pastaJogo, string caminhoRelativo, byte[] bytesRemotos)
        {
            string destinoFinal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            GameStorageService.EscreverBytesSeguro(destinoFinal, bytesRemotos);
        }

        // Aplica um arquivo baixado para o usuário comum respeitando net_rules.dat:
        // - Arquivos novos: grava direto do Git.
        // - Assinatura HMAC inválida/ausente: fallback seguro (sobrescreve do Git).
        // - Arquivo inteiro Imutável ou Admin: Git sobrescreve direto silenciosamente.
        // - Chaves individuais Imutável/Admin: aplica essas chaves do Git e preserva as Neutras do jogador.
        // - 100% Neutro: mantém o arquivo local intacto (preferências do jogador preservadas).
        public static void AplicarArquivoUsuarioComum(
            string pastaJogo,
            string caminhoRelativo,
            byte[] bytesRemotos,
            List<RegraTravaConfig> regrasValidas,
            bool assinaturaValida)
        {
            string destinoFinal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);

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

            // 100% Neutro e já existe no PC do jogador -> preserva as escolhas pessoais do jogador
        }

        private static string LimparBom(string texto)
        {
            if (!string.IsNullOrEmpty(texto) && texto[0] == '\uFEFF')
                return texto.Substring(1);
            return texto ?? "";
        }

        public static void RemoverArquivoObsoleto(string pastaJogo, string caminhoRelativo, Action<string, string> aoLogRemocao)
        {
            string caminhoDisco = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            if (File.Exists(caminhoDisco))
            {
                GameStorageService.ExcluirArquivoSeguro(caminhoDisco);
                aoLogRemocao?.Invoke("DEL", "Removido conforme repositório: " + caminhoRelativo);
            }
        }
    }
}