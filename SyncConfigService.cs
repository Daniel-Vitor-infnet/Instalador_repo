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
        public int PastasMovidas { get; set; }
        public int ItensIgnorados { get; set; }
        public int TotalEntradasLista { get; set; }
    }

    internal static class SyncConfigService
    {
        private const string PastaConfigBackup = "ConfigBackup";
        private const int MaxBackupsConfigMantidos = 3;

        public static string CaminhoManifestoLocal(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaDadosInternos, AppConfig.ArquivoManifesto);
        }

        public static string CaminhoPastaConfigBase(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaDadosInternos, AppConfig.PastaConfigBase);
        }

        public static string CaminhoPastaConfigBackup(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaDadosInternos, PastaConfigBackup);
        }

        public static string CaminhoSyncAssinado(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "cache", AppConfig.ArquivoSyncAssinado);
        }

        public static string CaminhoPastaAdmin(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.PastaAdmin);
        }

        public static string CaminhoWhitelistHost(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaAdmin(pastaJogo), AppConfig.ArquivoWhitelistHost);
        }

        public static string CaminhoWhitelistHostLegado(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "cache", AppConfig.ArquivoWhitelistHost);
        }

        public static string CaminhoPastaCheckPublic(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaAdmin(pastaJogo), AppConfig.PastaCheckPublic);
        }

        public static string CaminhoArquivoListaPrivado(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaCheckPublic(pastaJogo), AppConfig.ArquivoListaPrivado);
        }

        public static string CaminhoPastaCheckPublicPrivado(string pastaJogo)
        {
            return Path.Combine(CaminhoPastaCheckPublic(pastaJogo), AppConfig.PastaCheckPublicPrivado);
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
            return Path.Combine(baseDir, caminhoRelativoComBarras.Replace('/', Path.DirectorySeparatorChar));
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

            if (norm.StartsWith(".git", StringComparison.OrdinalIgnoreCase)) return true;
            if (AppConfig.ArquivosIgnoradosRepo.Contains(norm)) return true;
            if (norm.EndsWith("/" + AppConfig.ArquivoMarcadorNosso, StringComparison.OrdinalIgnoreCase)) return true;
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
        public static void GarantirEstruturaAdmin(string pastaJogo, Action<string, string> aoLog = null)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            string pastaAdmin = CaminhoPastaAdmin(pastaJogo);
            string pastaCheckPublic = CaminhoPastaCheckPublic(pastaJogo);
            string pastaPrivado = CaminhoPastaCheckPublicPrivado(pastaJogo);

            Directory.CreateDirectory(pastaAdmin);
            Directory.CreateDirectory(pastaCheckPublic);
            Directory.CreateDirectory(pastaPrivado);

            // Migra automaticamente o host_allow.cfg antigo de BepInEx\cache se ainda existir
            string whitelistNova = CaminhoWhitelistHost(pastaJogo);
            string whitelistLegada = CaminhoWhitelistHostLegado(pastaJogo);
            if (!File.Exists(whitelistNova) && File.Exists(whitelistLegada))
            {
                try
                {
                    File.Copy(whitelistLegada, whitelistNova, false);
                    aoLog?.Invoke("ADM", "host_allow.cfg migrado automaticamente de BepInEx\\cache para BepInEx\\Admin.");
                }
                catch { }
            }

            GarantirArquivoWhitelistHost(pastaJogo);
            GarantirArquivoListaPrivado(pastaJogo);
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
                    "# Linhas iniciadas com # ou ; sao ignoradas",
                    "# Exemplos:",
                    "# MeuModVisual.dll",
                    "# com.autor.modclient"
                }, AppConfig.Utf8SemBom);
            }

            return caminho;
        }

        public static string GarantirArquivoListaPrivado(string pastaJogo)
        {
            string caminho = CaminhoArquivoListaPrivado(pastaJogo);
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            if (!File.Exists(caminho))
            {
                File.WriteAllLines(caminho, new[]
                {
                    "# Lista de mods/pastas movidos ao ativar 'Servidor Publico'",
                    "# Um item por linha (linhas iniciadas com # ou ; sao ignoradas):",
                    "# - Se terminar com .dll -> move apenas aquela DLL encontrada em BepInEx\\plugins",
                    "# - Se NAO terminar com .dll -> move a pasta inteira com esse nome dentro de BepInEx\\plugins",
                    "# Itens que nao existirem em plugins sao ignorados automaticamente.",
                    "# Exemplos:",
                    "# MeuModPrivado.dll",
                    "# PastaDoModPrivado"
                }, AppConfig.Utf8SemBom);
            }

            return caminho;
        }

        public static StatusServidorAdmin ObterStatusServidorAdmin(string pastaJogo)
        {
            var status = new StatusServidorAdmin();
            if (string.IsNullOrEmpty(pastaJogo))
                return status;

            string pastaPrivadoRaiz = CaminhoPastaCheckPublicPrivado(pastaJogo);
            string pastaPrivadoGaveta = Path.Combine(
                pastaJogo,
                AppConfig.PastaNossoOff,
                AppConfig.PastaBepInEx,
                AppConfig.PastaAdmin,
                AppConfig.PastaCheckPublic,
                AppConfig.PastaCheckPublicPrivado
            );

            string pastaAlvo = Directory.Exists(pastaPrivadoRaiz)
                ? pastaPrivadoRaiz
                : (Directory.Exists(pastaPrivadoGaveta) ? pastaPrivadoGaveta : null);

            if (string.IsNullOrEmpty(pastaAlvo))
                return status;

            try
            {
                int qtd = Directory.GetFiles(pastaAlvo, "*.*", SearchOption.AllDirectories).Length;
                status.QuantidadeArquivosOcultos = qtd;
                status.EhPublico = qtd > 0;
            }
            catch { }

            return status;
        }

        public static ResultadoAlternanciaServidor AplicarServidorPublico(string pastaJogo, Action<string, string> aoLog)
        {
            var resultado = new ResultadoAlternanciaServidor();
            GarantirEstruturaAdmin(pastaJogo, aoLog);

            string pastaPlugins = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");
            string pastaPrivado = CaminhoPastaCheckPublicPrivado(pastaJogo);
            string arquivoLista = CaminhoArquivoListaPrivado(pastaJogo);

            if (!Directory.Exists(pastaPlugins) || !File.Exists(arquivoLista))
                return resultado;

            var entradas = new List<string>();
            foreach (string raw in File.ReadAllLines(arquivoLista, Encoding.UTF8))
            {
                string linha = LimparBom(raw).Trim().Trim('"');
                if (string.IsNullOrEmpty(linha) || linha.StartsWith("#") || linha.StartsWith(";"))
                    continue;
                entradas.Add(linha);
            }

            resultado.TotalEntradasLista = entradas.Count;

            foreach (string entrada in entradas)
            {
                string norm = entrada.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
                if (string.IsNullOrEmpty(norm))
                    continue;

                if (norm.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    var encontrados = new List<string>();

                    if (norm.IndexOf(Path.DirectorySeparatorChar) >= 0)
                    {
                        string direto = Path.Combine(pastaPlugins, norm);
                        if (File.Exists(direto))
                            encontrados.Add(direto);
                    }
                    else
                    {
                        foreach (string arq in Directory.GetFiles(pastaPlugins, "*.dll", SearchOption.AllDirectories))
                        {
                            if (string.Equals(Path.GetFileName(arq), norm, StringComparison.OrdinalIgnoreCase))
                                encontrados.Add(arq);
                        }
                    }

                    if (encontrados.Count == 0)
                    {
                        resultado.ItensIgnorados++;
                        continue;
                    }

                    foreach (string origem in encontrados)
                    {
                        if (!File.Exists(origem)) continue;

                        string rel = GameStorageService.ObterCaminhoRelativo(pastaPlugins, origem);
                        string destino = Path.Combine(pastaPrivado, rel);
                        MoverArquivoComSobrescrita(origem, destino);
                        resultado.ArquivosMovidos++;
                        aoLog?.Invoke("PUB", "Movido para Privado: " + rel);
                    }
                }
                else
                {
                    var pastasEncontradas = new List<string>();

                    if (norm.IndexOf(Path.DirectorySeparatorChar) >= 0)
                    {
                        string dirDireto = Path.Combine(pastaPlugins, norm);
                        if (Directory.Exists(dirDireto))
                            pastasEncontradas.Add(dirDireto);
                    }
                    else
                    {
                        foreach (string dir in Directory.GetDirectories(pastaPlugins, "*", SearchOption.AllDirectories))
                        {
                            if (string.Equals(Path.GetFileName(dir), norm, StringComparison.OrdinalIgnoreCase))
                                pastasEncontradas.Add(dir);
                        }
                    }

                    if (pastasEncontradas.Count == 0)
                    {
                        resultado.ItensIgnorados++;
                        continue;
                    }

                    // Ordena pelos caminhos mais curtos primeiro para evitar subpastas de pastas ja movidas
                    pastasEncontradas = pastasEncontradas
                        .OrderBy(p => p.Length)
                        .ToList();

                    foreach (string dirOrigem in pastasEncontradas)
                    {
                        if (!Directory.Exists(dirOrigem)) continue;

                        string relDir = GameStorageService.ObterCaminhoRelativo(pastaPlugins, dirOrigem);
                        int qtdArqs = 0;

                        foreach (string arq in Directory.GetFiles(dirOrigem, "*.*", SearchOption.AllDirectories))
                        {
                            string relArq = GameStorageService.ObterCaminhoRelativo(pastaPlugins, arq);
                            string destino = Path.Combine(pastaPrivado, relArq);
                            MoverArquivoComSobrescrita(arq, destino);
                            qtdArqs++;
                            resultado.ArquivosMovidos++;
                        }

                        try
                        {
                            if (Directory.Exists(dirOrigem))
                                Directory.Delete(dirOrigem, true);
                        }
                        catch { }

                        resultado.PastasMovidas++;
                        aoLog?.Invoke("PUB", $"Pasta movida para Privado: {relDir} ({qtdArqs} arquivo(s))");
                    }
                }
            }

            GameStorageService.LimparPastasVazias(pastaPlugins);
            return resultado;
        }

        public static ResultadoAlternanciaServidor AplicarServidorPrivado(string pastaJogo, Action<string, string> aoLog)
        {
            var resultado = new ResultadoAlternanciaServidor();
            GarantirEstruturaAdmin(pastaJogo, aoLog);

            string pastaPlugins = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");
            string pastaPrivado = CaminhoPastaCheckPublicPrivado(pastaJogo);

            Directory.CreateDirectory(pastaPlugins);
            if (!Directory.Exists(pastaPrivado))
                return resultado;

            foreach (string arq in Directory.GetFiles(pastaPrivado, "*.*", SearchOption.AllDirectories))
            {
                string rel = GameStorageService.ObterCaminhoRelativo(pastaPrivado, arq);
                string destino = Path.Combine(pastaPlugins, rel);
                MoverArquivoComSobrescrita(arq, destino);
                resultado.ArquivosMovidos++;
                aoLog?.Invoke("PRIV", "Devolvido para plugins: " + rel);
            }

            GameStorageService.LimparPastasVazias(pastaPrivado);
            return resultado;
        }

        private static void MoverArquivoComSobrescrita(string origem, string destino)
        {
            string dir = Path.GetDirectoryName(destino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            if (File.Exists(destino))
                File.Delete(destino);

            File.Move(origem, destino);
        }

        // Resolve o caminho local de um arquivo oficial no Modo ADM
        // (se for um plugin temporariamente movido para Check Public\Privado, aponta para la)
        public static string ResolverCaminhoAdminNoDisco(string pastaJogo, string caminhoRelativo, out bool estaEmPrivado)
        {
            estaEmPrivado = false;
            string normal = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);

            if (File.Exists(normal) || !EhItemPastaPlugins(caminhoRelativo))
                return normal;

            string norm = caminhoRelativo.Replace('\\', '/');
            string prefixo = AppConfig.PastaBepInEx + "/plugins/";
            string relDentroPlugins = norm.Substring(prefixo.Length);
            string candidatoPrivado = CombinarCaminhoRelativo(CaminhoPastaCheckPublicPrivado(pastaJogo), relDentroPlugins);

            if (File.Exists(candidatoPrivado))
            {
                estaEmPrivado = true;
                return candidatoPrivado;
            }

            return normal;
        }

        // Aplica um arquivo baixado no Modo ADM:
        // - Itens em BepInEx/config que ja existem NUNCA sao alterados (apenas novos sao criados)
        // - Plugins/assets/patchers sao atualizados no destino ativo (inclusive se estiverem em Privado)
        public static bool AplicarArquivoNoModoAdmin(string pastaJogo, string caminhoRelativo, byte[] bytesRemotos, out bool configNovaAdicionada)
        {
            configNovaAdicionada = false;

            if (EhItemPastaConfig(caminhoRelativo))
            {
                string destinoCfg = CombinarCaminhoRelativo(pastaJogo, caminhoRelativo);
                if (File.Exists(destinoCfg))
                    return false; // Prioridade total do PC do Admin

                string dirCfg = Path.GetDirectoryName(destinoCfg);
                if (!string.IsNullOrEmpty(dirCfg))
                    Directory.CreateDirectory(dirCfg);

                File.WriteAllBytes(destinoCfg, bytesRemotos);

                if (EhArquivoConfigBepInEx(caminhoRelativo))
                {
                    string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);
                    string dirBase = Path.GetDirectoryName(caminhoBase);
                    if (!string.IsNullOrEmpty(dirBase))
                        Directory.CreateDirectory(dirBase);
                    File.WriteAllBytes(caminhoBase, bytesRemotos);
                }

                configNovaAdicionada = true;
                return true;
            }

            string destinoFinal = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out _);
            string dirDestino = Path.GetDirectoryName(destinoFinal);
            if (!string.IsNullOrEmpty(dirDestino))
                Directory.CreateDirectory(dirDestino);

            File.WriteAllBytes(destinoFinal, bytesRemotos);
            return true;
        }

        public static void RemoverArquivoObsoletoAdmin(string pastaJogo, string caminhoRelativo, Action<string, string> aoLogRemocao)
        {
            // No Modo ADM, itens da pasta config NUNCA sao removidos por updates
            if (EhItemPastaConfig(caminhoRelativo))
                return;

            string caminhoDisco = ResolverCaminhoAdminNoDisco(pastaJogo, caminhoRelativo, out bool estavaEmPrivado);
            if (File.Exists(caminhoDisco))
            {
                File.Delete(caminhoDisco);
                string sufixo = estavaEmPrivado ? " (em Check Public\\Privado)" : "";
                aoLogRemocao?.Invoke("DEL", "Removido conforme GitHub: " + caminhoRelativo + sufixo);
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
                bool commitBate = false;
                bool temAssinatura = false;

                foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
                {
                    if (linha.StartsWith("CommitSha=", StringComparison.Ordinal))
                    {
                        string salvo = linha.Substring("CommitSha=".Length).Trim();
                        commitBate = string.Equals(salvo, commitSha, StringComparison.OrdinalIgnoreCase);
                    }
                    else if (linha.StartsWith("Sig=", StringComparison.Ordinal) && linha.Length > 10)
                    {
                        temAssinatura = true;
                    }
                }

                return commitBate && temAssinatura;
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
                    try { Directory.Delete(snapshots[i], true); } catch { }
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

            string caminho = Path.Combine(pastaJogo, AppConfig.ArquivoLog);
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
            string pastaBep = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            Directory.CreateDirectory(pastaBep);
            File.WriteAllText(
                Path.Combine(pastaBep, AppConfig.ArquivoMarcadorNosso),
                "Gerenciado por RepoModManager v" + AppConfig.VersaoApp + "\r\n" + git.CommitSha,
                AppConfig.Utf8SemBom
            );

            string agora = DateTime.Now.ToString("dd/MM/yyyy 'as' HH:mm:ss");
            string dataGit = git.DataLocal.ToString("dd/MM/yyyy 'as' HH:mm:ss");
            long timestampUtc = git.DataLocal.ToUniversalTime().ToUnixTimeSeconds();

            File.WriteAllLines(Path.Combine(pastaJogo, AppConfig.ArquivoLog), new[]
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

            var linhasPayload = new List<string>
            {
                "Format=1",
                "PackHash=" + packHash,
                "PackTimestampUtc=" + timestampUtc.ToString(CultureInfo.InvariantCulture),
                "CommitSha=" + (commitSha ?? "")
            };

            int qtdDlls = 0;
            foreach (var par in entradasOrdenadas)
            {
                if (par.Key.StartsWith(AppConfig.PastaBepInEx + "/plugins/", StringComparison.OrdinalIgnoreCase) &&
                    par.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    linhasPayload.Add("Dll=" + par.Value + "|" + par.Key);
                    qtdDlls++;
                }
            }

            string payload = string.Join("\n", linhasPayload);
            string assinatura = CalcularHmacSha256Hex(payload, AppConfig.ChaveAssinaturaSync);

            string caminhoDestino = CaminhoSyncAssinado(pastaJogo);
            string dir = Path.GetDirectoryName(caminhoDestino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(caminhoDestino, payload + "\nSig=" + assinatura + "\n", AppConfig.Utf8SemBom);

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
            string dirDestino = Path.GetDirectoryName(destinoFinal);
            if (!string.IsNullOrEmpty(dirDestino))
                Directory.CreateDirectory(dirDestino);

            if (!EhArquivoConfigBepInEx(caminhoRelativo))
            {
                File.WriteAllBytes(destinoFinal, bytesRemotos);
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
                File.WriteAllText(destinoFinal, mesclado, AppConfig.Utf8SemBom);
                preservouAlgoDoUsuario = qtdPreservada > 0;
            }
            else
            {
                File.WriteAllText(destinoFinal, textoRemoto, AppConfig.Utf8SemBom);
            }

            string dirBase = Path.GetDirectoryName(caminhoBase);
            if (!string.IsNullOrEmpty(dirBase))
                Directory.CreateDirectory(dirBase);
            File.WriteAllText(caminhoBase, textoRemoto, AppConfig.Utf8SemBom);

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
                    File.WriteAllText(arquivoExtraido, mesclado, AppConfig.Utf8SemBom);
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
                File.Delete(caminhoDisco);
                string tag = EhArquivoConfigBepInEx(caminhoRelativo) ? "CFG-DEL" : "DEL";
                aoLogRemocao?.Invoke(tag, "Removido conforme GitHub: " + caminhoRelativo);
            }

            if (File.Exists(caminhoBase))
                File.Delete(caminhoBase);
        }
    }
}