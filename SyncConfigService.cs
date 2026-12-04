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
        private const string PastaConfigBackup = "ConfigBackup";
        private const int MaxBackupsConfigMantidos = 3;

        public static string CaminhoPastaNoobSupremo(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.PastaNoobSupremo);
        }

        public static string CaminhoManifestoLocal(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), AppConfig.ArquivoManifesto);
        }

        public static string CaminhoPastaConfigBase(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), AppConfig.PastaConfigBase);
        }

        public static string CaminhoPastaConfigBackup(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaNoobSupremo(pastaJogo), PastaConfigBackup);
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

            if (norm.IndexOf('/') < 0 && norm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaBepInEx + "/cache", StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaBepInEx + "/cache/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaBepInEx + "/" + AppConfig.PastaAdmin, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaBepInEx + "/" + AppConfig.PastaAdmin + "/", StringComparison.OrdinalIgnoreCase))
                return true;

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
            return false;
        }

        public static bool EhArquivoConfigBepInEx(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            return norm.StartsWith(AppConfig.PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase) &&
                   norm.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);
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
                MoverPastaSeAusente(Path.Combine(dadosAntigo, AppConfig.PastaConfigBase), CaminhoPastaConfigBase(pastaJogo));
                MoverPastaSeAusente(Path.Combine(dadosAntigo, PastaConfigBackup), CaminhoPastaConfigBackup(pastaJogo));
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

        private static void MoverPastaSeAusente(string origem, string destino)
        {
            if (!Directory.Exists(origem)) return;
            if (!Directory.Exists(destino))
                GameStorageService.MoverDiretorioSeguro(origem, destino);
            else
                GameStorageService.ExcluirDiretorioSeguro(origem);
        }

        // Espelho temporário para manter o CheckLib atual funcionando até o próximo ajuste dele
        public static void EspelharArquivosParaCheckLibLegado(string pastaJogo)
        {
            try
            {
                string syncNovo = CaminhoSyncAssinado(pastaJogo);
                if (File.Exists(syncNovo))
                    GameStorageService.CopiarArquivoSeguro(syncNovo, CaminhoSyncAssinadoLegado(pastaJogo));

                string wlNova = CaminhoWhitelistHost(pastaJogo);
                if (File.Exists(wlNova))
                    GameStorageService.CopiarArquivoSeguro(wlNova, CaminhoWhitelistHostLegado(pastaJogo));
            }
            catch { }
        }

        public static void GarantirEstruturaAdmin(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            string pastaAdmin = CaminhoPastaAdmin(pastaJogo);

            Directory.CreateDirectory(pastaAdmin);

            // Migra automaticamente o arquivo de whitelist antigo de BepInEx\cache se ainda existir
            string whitelistNova = CaminhoWhitelistHost(pastaJogo);
            string whitelistLegada = CaminhoWhitelistHostLegado(pastaJogo);
            if (!File.Exists(whitelistNova) && File.Exists(whitelistLegada))
            {
                try
                {
                    GameStorageService.CopiarArquivoSeguro(whitelistLegada, whitelistNova);
                    aoLog?.Invoke("ADM", AppConfig.ArquivoWhitelistHost + " migrado automaticamente de BepInEx\\cache para BepInEx\\Admin.");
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
                    MoverArquivoComSobrescrita(arq, Path.Combine(pastaPrivados, rel));
                }
                aoLog?.Invoke("ADM", $"{arquivos.Length} arquivo(s) migrado(s) de Check Public\\Privado para {AppConfig.PastaModsPrivados}.");
            }

            GameStorageService.LimparPastasVazias(pastaLegada);
            GameStorageService.RemoverPastaSeVazia(pastaLegada);
        }

        // Modo Público (ADM): mantém em BepInEx\plugins APENAS os mods confirmados em Publico.txt.
        // Tudo que não estiver na lista é movido automaticamente para REPO\_Mods_Privados.
        public static ResultadoAlternanciaServidor DesabilitarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
        {
            var resultado = new ResultadoAlternanciaServidor();
            GarantirEstruturaAdmin(pastaJogo, aoLog);
            MigrarPrivadosLegadosSeExistirem(pastaJogo, aoLog);

            string pastaPlugins = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");
            string pastaPrivado = CaminhoPastaModsPrivados(pastaJogo);
            Directory.CreateDirectory(pastaPlugins);
            Directory.CreateDirectory(pastaPrivado);

            List<string> confirmados = LerEntradasListaPublico(pastaJogo);
            resultado.TotalEntradasLista = confirmados.Count;

            // 1. Move para REPO\_Mods_Privados tudo em plugins que NÃO está confirmado em Publico.txt
            foreach (string arq in Directory.GetFiles(pastaPlugins, "*.*", SearchOption.AllDirectories))
            {
                string rel = GameStorageService.ObterCaminhoRelativo(pastaPlugins, arq);
                if (ArquivoConfirmadoParaPublico(rel, confirmados))
                {
                    resultado.ArquivosMantidos++;
                    continue;
                }

                string destino = Path.Combine(pastaPrivado, rel);
                MoverArquivoComSobrescrita(arq, destino);
                resultado.ArquivosMovidos++;
                aoLog?.Invoke("PRIV-OFF", "Movido p/ " + AppConfig.PastaModsPrivados + ": " + rel);
            }

            // 2. Se algum arquivo em REPO\_Mods_Privados passou a constar em Publico.txt, devolve para plugins
            foreach (string arq in Directory.GetFiles(pastaPrivado, "*.*", SearchOption.AllDirectories))
            {
                string rel = GameStorageService.ObterCaminhoRelativo(pastaPrivado, arq);
                if (!ArquivoConfirmadoParaPublico(rel, confirmados))
                    continue;

                string destino = Path.Combine(pastaPlugins, rel);
                MoverArquivoComSobrescrita(arq, destino);
                resultado.ArquivosReativados++;
                resultado.ArquivosMantidos++;
                aoLog?.Invoke("PUB-ON", "Reativado (confirmado em Publico.txt): " + rel);
            }

            GameStorageService.LimparPastasVazias(pastaPlugins);
            GameStorageService.LimparPastasVazias(pastaPrivado);
            GameStorageService.RemoverPastaSeVazia(pastaPrivado);
            bool ficouPublico = ObterStatusServidorAdmin(pastaJogo).EhPublico;
            EstadoLocalService.Atualizar(pastaJogo, e => e.ModoServidor = ficouPublico ? "Publico" : "Privado");
            return resultado;
        }

        // Devolve TODOS os mods privados de REPO\_Mods_Privados (e eventual pasta legada) para BepInEx\plugins
        public static ResultadoAlternanciaServidor RestaurarModsPrivadosAdmin(string pastaJogo, Action<string, string> aoLog)
        {
            var resultado = new ResultadoAlternanciaServidor();
            if (string.IsNullOrEmpty(pastaJogo))
                return resultado;

            string pastaPlugins = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");
            string[] origens =
            {
                CaminhoPastaModsPrivados(pastaJogo),
                CaminhoPastaCheckPublicPrivado(pastaJogo) // Legado
            };

            foreach (string origem in origens)
            {
                if (!Directory.Exists(origem))
                    continue;

                string[] arquivos = Directory.GetFiles(origem, "*.*", SearchOption.AllDirectories);
                if (arquivos.Length > 0)
                    Directory.CreateDirectory(pastaPlugins);

                foreach (string arq in arquivos)
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(origem, arq);
                    string destino = Path.Combine(pastaPlugins, rel);
                    MoverArquivoComSobrescrita(arq, destino);
                    resultado.ArquivosMovidos++;
                    aoLog?.Invoke("PRIV-ON", "Restaurado p/ plugins: " + rel);
                }

                GameStorageService.LimparPastasVazias(origem);
                GameStorageService.RemoverPastaSeVazia(origem);
            }

            EstadoLocalService.Atualizar(pastaJogo, e => e.ModoServidor = "Privado");
            return resultado;
        }

        private static void MoverArquivoComSobrescrita(string origem, string destino)
        {
            GameStorageService.MoverArquivoSeguro(origem, destino);
        }

        // Resolve o caminho local de um arquivo oficial no Modo ADM
        // (se for um plugin temporariamente movido para REPO\_Mods_Privados, aponta para lá)
        public static string ResolverCaminhoAdminNoDisco(string pastaJogo, string caminhoRelativo, out bool estaEmPrivado)
        {
            estaEmPrivado = false;
            string normal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);

            if (File.Exists(normal) || !EhItemPastaPlugins(caminhoRelativo))
                return normal;

            string norm = caminhoRelativo.Replace('\\', '/');
            string prefixo = AppConfig.PastaBepInEx + "/plugins/";
            string relDentroPlugins = norm.Substring(prefixo.Length);

            string candidatoPrivado = CombinarCaminhoRelativo(CaminhoPastaModsPrivados(pastaJogo), relDentroPlugins);
            if (File.Exists(candidatoPrivado))
            {
                estaEmPrivado = true;
                return candidatoPrivado;
            }

            string candidatoLegado = CombinarCaminhoRelativo(CaminhoPastaCheckPublicPrivado(pastaJogo), relDentroPlugins);
            if (File.Exists(candidatoLegado))
            {
                estaEmPrivado = true;
                return candidatoLegado;
            }

            return normal;
        }

        // Aplica um arquivo baixado no Modo ADM:
        // - Itens em BepInEx/config que já existem NUNCA são alterados (apenas novos são criados)
        // - Plugins/assets/patchers são atualizados no destino ativo (inclusive se estiverem em Privado)
        public static bool AplicarArquivoNoModoAdmin(string pastaJogo, string caminhoRelativo, byte[] bytesRemotos, out bool configNovaAdicionada)
        {
            configNovaAdicionada = false;

            if (EhItemPastaConfig(caminhoRelativo))
            {
                string destinoCfg = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
                if (File.Exists(destinoCfg))
                    return false; // Prioridade total do PC do Admin

                GameStorageService.EscreverBytesSeguro(destinoCfg, bytesRemotos);

                if (EhArquivoConfigBepInEx(caminhoRelativo))
                {
                    string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);
                    GameStorageService.EscreverBytesSeguro(caminhoBase, bytesRemotos);
                }

                configNovaAdicionada = true;
                return true;
            }

            string destinoFinal = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out bool estavaEmPrivado);

            if (!estavaEmPrivado && !File.Exists(destinoFinal) && EhItemPastaPlugins(caminhoRelativo) &&
                ObterStatusServidorAdmin(pastaJogo).EhPublico)
            {
                string norm = caminhoRelativo.Replace('\\', '/');
                string relDentroPlugins = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                var confirmados = LerEntradasListaPublico(pastaJogo);
                if (!ArquivoConfirmadoParaPublico(relDentroPlugins, confirmados))
                    destinoFinal = Path.Combine(CaminhoPastaModsPrivados(pastaJogo), relDentroPlugins.Replace('/', Path.DirectorySeparatorChar));
            }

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
        // BACKUP AUTOMATICO DE CONFIGS (USUARIO COMUM - LIMITE DE 3)
        // ============================================================
        public static string CriarBackupConfigsLocais(string pastaJogo, bool permitirFallbackGavetaOff = true)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return null;

            string origemConfig = null;
            string configRaiz = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "config");
            string configGaveta = Path.Combine(pastaJogo, AppConfig.PastaNossoOff, AppConfig.PastaBepInEx, "config");

            bool raizEhBaseVazia = GameStorageService.RaizEhApenasBaseVazia(pastaJogo);

            if (!raizEhBaseVazia && PastaTemArquivos(configRaiz))
            {
                origemConfig = configRaiz;
            }
            else if (permitirFallbackGavetaOff && PastaTemArquivos(configGaveta))
            {
                origemConfig = configGaveta;
            }
            else if (PastaTemArquivos(configRaiz))
            {
                origemConfig = configRaiz;
            }

            if (string.IsNullOrEmpty(origemConfig))
                return null;

            string pastaBackups = CaminhoPastaConfigBackup(pastaJogo);
            Directory.CreateDirectory(pastaBackups);

            string nomeSnapshot = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
            string destinoSnapshot = Path.Combine(pastaBackups, nomeSnapshot);
            if (Directory.Exists(destinoSnapshot))
                destinoSnapshot += "_" + Guid.NewGuid().ToString("N").Substring(0, 4);

            GameStorageService.CopiarDiretorioRecursivo(origemConfig, destinoSnapshot);
            LimparBackupsConfigsAntigos(pastaBackups);

            return destinoSnapshot;
        }

        private static bool PastaTemArquivos(string pasta)
        {
            return !string.IsNullOrEmpty(pasta) &&
                   Directory.Exists(pasta) &&
                   Directory.GetFiles(pasta, "*.*", SearchOption.AllDirectories).Length > 0;
        }

        private static void LimparBackupsConfigsAntigos(string pastaBackups)
        {
            try
            {
                var snapshots = Directory.GetDirectories(pastaBackups)
                    .OrderByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
                    .ToList();

                for (int i = MaxBackupsConfigMantidos; i < snapshots.Count; i++)
                {
                    try { GameStorageService.ExcluirDiretorioSeguro(snapshots[i]); } catch { }
                }
            }
            catch { }
        }

        // ============================================================
        // LOG LOCAL E MANIFESTO
        // ============================================================
        public static DadosLogLocal LerLogLocal(string pastaJogo)
        {
            var dados = new DadosLogLocal();
            if (string.IsNullOrEmpty(pastaJogo)) return dados;

            string caminho = CaminhoLogLocal(pastaJogo);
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

            string caminho = CaminhoManifestoLocal(pastaJogo);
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

                    if (!modoAdmin)
                    {
                        if (manifestoLocal == null ||
                            !manifestoLocal.TryGetValue(rel, out string shaLocal) ||
                            !string.Equals(shaLocal, shaAlvo, StringComparison.OrdinalIgnoreCase))
                        {
                            divergencias++;
                        }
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

            resumo.Gerado = true;
            resumo.CaminhoArquivo = caminhoDestino;
            resumo.PackHash = packHash;
            resumo.PackTimestampUtc = timestampUtc;
            resumo.QuantidadeDlls = qtdDlls;
            return resumo;
        }

        public static void RegistrarConfigBaseSeIgualAoRemoto(string pastaJogo, string caminhoRelativo, string caminhoDisco)
        {
            if (!EhArquivoConfigBepInEx(caminhoRelativo) || !File.Exists(caminhoDisco))
                return;

            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);
            string dirBase = Path.GetDirectoryName(caminhoBase);
            if (!string.IsNullOrEmpty(dirBase))
                Directory.CreateDirectory(dirBase);

            File.Copy(caminhoDisco, caminhoBase, true);
        }

        public static void GarantirConfigBaseSeAusenteEIgual(string pastaJogo, string caminhoRelativo, string shaRemoto)
        {
            if (!EhArquivoConfigBepInEx(caminhoRelativo))
                return;

            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);
            if (File.Exists(caminhoBase))
                return;

            string caminhoDisco = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            if (!File.Exists(caminhoDisco))
                return;

            string shaDisco = GameStorageService.CalcularGitBlobSha1(caminhoDisco);
            if (string.Equals(shaDisco, shaRemoto, StringComparison.OrdinalIgnoreCase))
                RegistrarConfigBaseSeIgualAoRemoto(pastaJogo, caminhoRelativo, caminhoDisco);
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

        // ============================================================
        // MERGE 3-VIAS DE .CFG (USUARIO COMUM)
        // ============================================================
        public static bool AplicarArquivoBaixadoComMerge(string pastaJogo, string caminhoRelativo, byte[] bytesRemotos)
        {
            string destinoFinal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);

            if (!EhArquivoConfigBepInEx(caminhoRelativo))
            {
                GameStorageService.EscreverBytesSeguro(destinoFinal, bytesRemotos);
                return false;
            }

            string textoRemoto = LimparBom(Encoding.UTF8.GetString(bytesRemotos));
            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);
            bool preservouAlgoDoUsuario = false;

            if (File.Exists(destinoFinal))
            {
                string textoBase = File.Exists(caminhoBase) ? File.ReadAllText(caminhoBase, Encoding.UTF8) : null;
                string textoLocal = File.ReadAllText(destinoFinal, Encoding.UTF8);

                string mesclado = MesclarCfgBepInEx(textoBase, textoLocal, textoRemoto, out int qtdPreservada);
                GameStorageService.EscreverTextoSeguro(destinoFinal, mesclado);
                preservouAlgoDoUsuario = qtdPreservada > 0;
            }
            else
            {
                GameStorageService.EscreverTextoSeguro(destinoFinal, textoRemoto);
            }

            GameStorageService.EscreverTextoSeguro(caminhoBase, textoRemoto);

            return preservouAlgoDoUsuario;
        }

        public static int AplicarMergePosExtracaoZip(
            string pastaJogo,
            string pastaBackupConfigs,
            string pastaBackupBase,
            Action<string, string> aoLog)
        {
            if (string.IsNullOrEmpty(pastaBackupConfigs) || !Directory.Exists(pastaBackupConfigs))
                return 0;

            string pastaCfgDestino = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "config");
            if (!Directory.Exists(pastaCfgDestino))
                return 0;

            int configsPreservadas = 0;

            foreach (string arquivoExtraido in Directory.GetFiles(pastaCfgDestino, "*.cfg", SearchOption.AllDirectories))
            {
                string relDentroConfig = GameStorageService.ObterCaminhoRelativo(pastaCfgDestino, arquivoExtraido);
                string arquivoLocalAntigo = Path.Combine(pastaBackupConfigs, relDentroConfig);

                if (!File.Exists(arquivoLocalAntigo))
                    continue;

                string textoRemoto = File.ReadAllText(arquivoExtraido, Encoding.UTF8);
                string textoLocal = File.ReadAllText(arquivoLocalAntigo, Encoding.UTF8);

                string textoBase = null;
                if (!string.IsNullOrEmpty(pastaBackupBase))
                {
                    string arquivoBaseAntigo = Path.Combine(pastaBackupBase, AppConfig.PastaBepInEx, "config", relDentroConfig);
                    if (File.Exists(arquivoBaseAntigo))
                        textoBase = File.ReadAllText(arquivoBaseAntigo, Encoding.UTF8);
                }

                string mesclado = MesclarCfgBepInEx(textoBase, textoLocal, textoRemoto, out int qtdPreservada);
                if (qtdPreservada > 0)
                {
                    GameStorageService.EscreverTextoSeguro(arquivoExtraido, mesclado);
                    configsPreservadas++;
                    aoLog?.Invoke("CFG", "Config mesclada (mantidos seus ajustes): " + Path.GetFileName(arquivoExtraido));
                }
            }

            return configsPreservadas;
        }

        private static string MesclarCfgBepInEx(string textoBase, string textoLocal, string textoRemoto, out int opcoesPreservadas)
        {
            opcoesPreservadas = 0;

            Dictionary<string, string> mapaBase = null;
            if (!string.IsNullOrEmpty(textoBase))
                LerChavesEDefaultsCfg(textoBase, out mapaBase, out _);

            LerChavesEDefaultsCfg(textoLocal, out var mapaLocal, out _);
            LerChavesEDefaultsCfg(textoRemoto, out _, out var mapaDefaultsRemoto);

            string remotoNormalizado = NormalizarQuebras(LimparBom(textoRemoto));
            string[] linhasRemotas = remotoNormalizado.Split('\n');
            var resultado = new List<string>(linhasRemotas.Length);
            string secaoAtual = "";

            foreach (string linhaOriginal in linhasRemotas)
            {
                string trim = linhaOriginal.Trim();

                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";"))
                {
                    resultado.Add(linhaOriginal);
                    continue;
                }

                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    resultado.Add(linhaOriginal);
                    continue;
                }

                int idxIgual = linhaOriginal.IndexOf('=');
                if (idxIgual <= 0)
                {
                    resultado.Add(linhaOriginal);
                    continue;
                }

                string chave = linhaOriginal.Substring(0, idxIgual).Trim();
                string valorRemoto = linhaOriginal.Substring(idxIgual + 1).Trim();
                string idCompleto = secaoAtual + "\n" + chave;

                if (mapaLocal.TryGetValue(idCompleto, out string valorLocal) &&
                    !ValoresCfgEquivalentes(valorLocal, valorRemoto))
                {
                    bool temBase = false;
                    string valorBase = null;

                    if (mapaBase != null && mapaBase.TryGetValue(idCompleto, out valorBase))
                    {
                        temBase = true;
                    }
                    else if (mapaDefaultsRemoto.TryGetValue(idCompleto, out valorBase))
                    {
                        temBase = true;
                    }

                    if (temBase)
                    {
                        bool usuarioMudou = !ValoresCfgEquivalentes(valorLocal, valorBase);
                        bool githubMudou = !ValoresCfgEquivalentes(valorRemoto, valorBase);

                        if (usuarioMudou && !githubMudou)
                        {
                            string prefixo = linhaOriginal.Substring(0, idxIgual + 1);
                            resultado.Add(string.IsNullOrEmpty(valorLocal) ? prefixo : prefixo + " " + valorLocal);
                            opcoesPreservadas++;
                            continue;
                        }
                    }
                }

                resultado.Add(linhaOriginal);
            }

            return string.Join(Environment.NewLine, resultado);
        }

        private static void LerChavesEDefaultsCfg(
            string conteudo,
            out Dictionary<string, string> mapaValores,
            out Dictionary<string, string> mapaDefaults)
        {
            mapaValores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            mapaDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrEmpty(conteudo))
                return;

            string[] linhas = NormalizarQuebras(LimparBom(conteudo)).Split('\n');
            string secaoAtual = "";
            string defaultPendente = null;

            foreach (string linha in linhas)
            {
                string trim = linha.Trim();
                if (trim.Length == 0)
                {
                    defaultPendente = null;
                    continue;
                }

                if (trim.StartsWith("#") || trim.StartsWith(";"))
                {
                    if (trim.StartsWith("# Default value:", StringComparison.OrdinalIgnoreCase))
                        defaultPendente = trim.Substring("# Default value:".Length).Trim();
                    continue;
                }

                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    defaultPendente = null;
                    continue;
                }

                int idxIgual = linha.IndexOf('=');
                if (idxIgual <= 0)
                {
                    defaultPendente = null;
                    continue;
                }

                string chave = linha.Substring(0, idxIgual).Trim();
                string valor = linha.Substring(idxIgual + 1).Trim();
                string idCompleto = secaoAtual + "\n" + chave;

                mapaValores[idCompleto] = valor;
                if (defaultPendente != null)
                    mapaDefaults[idCompleto] = defaultPendente;

                defaultPendente = null;
            }
        }

        private static bool ValoresCfgEquivalentes(string a, string b)
        {
            string na = (a ?? "").Trim();
            string nb = (b ?? "").Trim();

            if (string.Equals(na, nb, StringComparison.Ordinal))
                return true;

            if (bool.TryParse(na, out bool ba) && bool.TryParse(nb, out bool bb))
                return ba == bb;

            const NumberStyles estiloNum = NumberStyles.Float;
            if (decimal.TryParse(na, estiloNum, CultureInfo.InvariantCulture, out decimal da) &&
                decimal.TryParse(nb, estiloNum, CultureInfo.InvariantCulture, out decimal db))
            {
                return da == db;
            }

            return false;
        }

        private static string LimparBom(string texto)
        {
            if (!string.IsNullOrEmpty(texto) && texto[0] == '\uFEFF')
                return texto.Substring(1);
            return texto ?? "";
        }

        private static string NormalizarQuebras(string texto)
        {
            return texto.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        public static void RemoverArquivoObsoleto(string pastaJogo, string caminhoRelativo, Action<string, string> aoLogRemocao)
        {
            string caminhoDisco = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);

            if (File.Exists(caminhoDisco))
            {
                GameStorageService.ExcluirArquivoSeguro(caminhoDisco);
                string tag = EhArquivoConfigBepInEx(caminhoRelativo) ? "CFG-DEL" : "DEL";
                aoLogRemocao?.Invoke(tag, "Removido conforme repositório: " + caminhoRelativo);
            }

            if (File.Exists(caminhoBase))
                GameStorageService.ExcluirArquivoSeguro(caminhoBase);
        }
    }
}