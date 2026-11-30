using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace RepoModManager
{
    internal static class GameStorageService
    {
        // ============================================================
        // DETECCAO AUTOMATICA DA PASTA DO R.E.P.O. (C: ATE Z:)
        // ============================================================
        public static string EncontrarPastaRepo()
        {
            if (File.Exists(AppConfig.CaminhoConfigLocal))
            {
                string salvo = File.ReadAllText(AppConfig.CaminhoConfigLocal, Encoding.UTF8).Trim();
                if (!string.IsNullOrEmpty(salvo) && File.Exists(Path.Combine(salvo, "REPO.exe")))
                    return salvo;
            }

            var bibliotecas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string steamPath = ObterCaminhoSteam();
            if (!string.IsNullOrEmpty(steamPath))
            {
                bibliotecas.Add(steamPath);

                string vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    string conteudo = File.ReadAllText(vdf);
                    foreach (Match m in Regex.Matches(conteudo, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        string dir = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (Directory.Exists(dir)) bibliotecas.Add(dir);
                    }
                }
            }

            foreach (string lib in bibliotecas)
            {
                string manifest = Path.Combine(lib, "steamapps", "appmanifest_" + AppConfig.SteamAppId + ".acf");
                if (File.Exists(manifest))
                {
                    string acf = File.ReadAllText(manifest);
                    Match m = Regex.Match(acf, "\"installdir\"\\s+\"([^\"]+)\"");
                    string installDir = m.Success ? m.Groups[1].Value : "REPO";
                    string caminhoFinal = Path.Combine(lib, "steamapps", "common", installDir);

                    if (File.Exists(Path.Combine(caminhoFinal, "REPO.exe")))
                        return caminhoFinal;
                }

                string direto = Path.Combine(lib, "steamapps", "common", "REPO");
                if (File.Exists(Path.Combine(direto, "REPO.exe")))
                    return direto;
            }

            string[] subcaminhos =
            {
                @"SteamLibrary\steamapps\common\REPO",
                @"Steam\steamapps\common\REPO",
                @"Games\SteamLibrary\steamapps\common\REPO",
                @"Games\Steam\steamapps\common\REPO",
                @"Jogos\SteamLibrary\steamapps\common\REPO",
                @"Jogos\Steam\steamapps\common\REPO",
                @"Program Files (x86)\Steam\steamapps\common\REPO",
                @"Program Files\Steam\steamapps\common\REPO"
            };

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;

                foreach (string sub in subcaminhos)
                {
                    string candidato = Path.Combine(drive.RootDirectory.FullName, sub);
                    if (File.Exists(Path.Combine(candidato, "REPO.exe")))
                        return candidato;
                }
            }

            return null;
        }

        private static string ObterCaminhoSteam()
        {
            string[] chaves =
            {
                @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam|InstallPath"
            };

            foreach (string item in chaves)
            {
                string[] partes = item.Split('|');
                object valor = Registry.GetValue(partes[0], partes[1], null);
                if (valor is string caminho && !string.IsNullOrWhiteSpace(caminho))
                {
                    caminho = caminho.Replace('/', '\\');
                    if (Directory.Exists(caminho)) return caminho;
                }
            }

            return null;
        }

        public static void SalvarCaminhoLocal(string pasta)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AppConfig.CaminhoConfigLocal));
                File.WriteAllText(AppConfig.CaminhoConfigLocal, pasta, AppConfig.Utf8SemBom);
            }
            catch { }
        }

        // ============================================================
        // VALIDAÇÃO E EXTRAÇÃO DE ZIP
        // ============================================================
        public static void ValidarZipDoModpack(string caminhoZip)
        {
            bool encontrouBepInEx = false;

            using (ZipArchive archive = ZipFile.OpenRead(caminhoZip))
            {
                if (archive.Entries.Count == 0)
                    throw new Exception("O arquivo baixado está vazio.");

                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                    if (!string.IsNullOrEmpty(rel) &&
                        rel.StartsWith(AppConfig.PastaBepInEx + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        encontrouBepInEx = true;
                        break;
                    }
                }
            }

            if (!encontrouBepInEx)
                throw new Exception("A pasta 'BepInEx' não foi encontrada na raiz do repositório no GitHub.");
        }

        public static void ExtrairZipDoGitHubESalvarBase(string arquivoZip, string pastaDestino)
        {
            string raizNormalizada = Path.GetFullPath(pastaDestino);
            if (!raizNormalizada.EndsWith(Path.DirectorySeparatorChar.ToString()))
                raizNormalizada += Path.DirectorySeparatorChar;

            string pastaBaseCfg = SyncConfigService.CaminhoPastaConfigBase(pastaDestino);

            using (ZipArchive archive = ZipFile.OpenRead(arquivoZip))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                    if (string.IsNullOrEmpty(rel) || SyncConfigService.DeveIgnorarNoModpack(rel))
                        continue;

                    string destinoCompleto = Path.GetFullPath(Path.Combine(raizNormalizada, rel));
                    if (!destinoCompleto.StartsWith(raizNormalizada, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destinoCompleto);
                    }
                    else
                    {
                        string dir = Path.GetDirectoryName(destinoCompleto);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        LimparAtributosArquivo(destinoCompleto);
                        entry.ExtractToFile(destinoCompleto, true);

                        if (SyncConfigService.EhArquivoConfigBepInEx(rel))
                        {
                            string destinoBase = SyncConfigService.CombinarCaminhoRelativo(pastaBaseCfg, rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(destinoBase));
                            CopiarArquivoSeguro(destinoCompleto, destinoBase);
                        }
                    }
                }
            }
        }

        // ============================================================
        // GERENCIAMENTO DE GAVETAS, CANAIS (ESTÁVEL/BETA) E BASE LIMPA
        // ============================================================
        public static void TrazerNossoModpackDaGavetaParaRaiz(string pastaJogo, Action<string> aoAvisoBackup)
        {
            EncerrarProcessosAuxiliaresDoJogo(pastaJogo);
            GuardarModsDoAmigoSeExistirem(pastaJogo, aoAvisoBackup);
            RemoverArquivosDeModDaRaiz(pastaJogo);

            string gavetaOff = Path.Combine(pastaJogo, AppConfig.PastaNossoOff);
            MoverItensDeMod(gavetaOff, pastaJogo);
            RemoverPastaSeVazia(gavetaOff);
        }

        public static List<string> MontarBaseBepInExSemMods(string origemPack, string destinoRaiz)
        {
            var pluginsCopiados = new List<string>();
            var nomesUnicos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                string src = Path.Combine(origemPack, arq);
                if (File.Exists(src))
                    CopiarArquivoSeguro(src, Path.Combine(destinoRaiz, arq));
            }

            string bepOrigem = Path.Combine(origemPack, AppConfig.PastaBepInEx);
            string bepDestino = Path.Combine(destinoRaiz, AppConfig.PastaBepInEx);
            Directory.CreateDirectory(bepDestino);

            string coreOrigem = Path.Combine(bepOrigem, "core");
            if (Directory.Exists(coreOrigem))
                CopiarDiretorioRecursivo(coreOrigem, Path.Combine(bepDestino, "core"));

            string configOrigem = Path.Combine(bepOrigem, "config");
            string configDestino = Path.Combine(bepDestino, "config");
            Directory.CreateDirectory(configDestino);
            if (Directory.Exists(configOrigem))
            {
                foreach (string cfg in Directory.GetFiles(configOrigem))
                {
                    string nome = Path.GetFileName(cfg);
                    if (nome.Equals("BepInEx.cfg", StringComparison.OrdinalIgnoreCase) ||
                        NomePertenceAosMantidosNaBase(nome))
                    {
                        CopiarArquivoSeguro(cfg, Path.Combine(configDestino, nome));
                    }
                }
            }

            string pluginsOrigem = Path.Combine(bepOrigem, "plugins");
            string pluginsDestino = Path.Combine(bepDestino, "plugins");
            Directory.CreateDirectory(pluginsDestino);

            if (Directory.Exists(pluginsOrigem))
            {
                foreach (string arquivo in Directory.GetFiles(pluginsOrigem))
                {
                    string nome = Path.GetFileName(arquivo);
                    if (NomePertenceAosMantidosNaBase(nome))
                    {
                        CopiarArquivoSeguro(arquivo, Path.Combine(pluginsDestino, nome));
                        if (nome.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && nomesUnicos.Add(nome))
                            pluginsCopiados.Add(nome);
                    }
                }

                foreach (string subPasta in Directory.GetDirectories(pluginsOrigem))
                {
                    string nomePasta = Path.GetFileName(subPasta);
                    if (NomePertenceAosMantidosNaBase(nomePasta))
                    {
                        CopiarDiretorioRecursivo(subPasta, Path.Combine(pluginsDestino, nomePasta));
                        foreach (string dll in Directory.GetFiles(subPasta, "*.dll", SearchOption.AllDirectories))
                        {
                            string nomeDll = Path.GetFileName(dll);
                            if (nomesUnicos.Add(nomeDll))
                                pluginsCopiados.Add(nomeDll);
                        }
                    }
                    else
                    {
                        foreach (string arquivo in Directory.GetFiles(subPasta, "*.*", SearchOption.AllDirectories))
                        {
                            string nome = Path.GetFileName(arquivo);
                            if (NomePertenceAosMantidosNaBase(nome))
                            {
                                string relativo = ObterCaminhoRelativo(pluginsOrigem, arquivo);
                                string destinoArq = Path.Combine(pluginsDestino, relativo);
                                Directory.CreateDirectory(Path.GetDirectoryName(destinoArq));
                                CopiarArquivoSeguro(arquivo, destinoArq);

                                if (nome.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && nomesUnicos.Add(nome))
                                    pluginsCopiados.Add(nome);
                            }
                        }
                    }
                }
            }

            EscreverTextoSeguro(
                Path.Combine(bepDestino, AppConfig.ArquivoMarcadorBase),
                "BepInEx ativo em modo limpo (apenas menu de mods, sem mods do NoobSupremo)."
            );

            return pluginsCopiados;
        }

        public static bool NomePertenceAosMantidosNaBase(string texto)
        {
            foreach (string termo in AppConfig.PluginsMantidosNaBase)
            {
                if (texto.IndexOf(termo, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        public static bool RaizTemMarcadorNosso(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;
            return File.Exists(Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorNosso));
        }

        public static bool RaizTemNossoModpackIntegro(string pastaJogo)
        {
            return RaizTemMarcadorNosso(pastaJogo) && File.Exists(Path.Combine(pastaJogo, "winhttp.dll"));
        }

        public static bool RaizEhBeta(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;
            return File.Exists(Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBeta));
        }

        public static bool GavetaTemMarcadorBeta(string pastaGaveta)
        {
            if (string.IsNullOrEmpty(pastaGaveta)) return false;
            return File.Exists(Path.Combine(pastaGaveta, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBeta));
        }

        public static bool CanalAtualEhBeta(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;
            if (RaizEhBeta(pastaJogo)) return true;

            string gavetaOff = Path.Combine(pastaJogo, AppConfig.PastaNossoOff);
            if (!RaizTemMarcadorNosso(pastaJogo) && GavetaTemMarcadorBeta(gavetaOff))
                return true;

            return false;
        }

        public static bool TemBackupEstavel(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;
            string pasta = Path.Combine(pastaJogo, AppConfig.PastaBackupEstavel);
            return Directory.Exists(pasta) && (GavetaTemNossoModpack(pasta) || PastaTemAlgumItemDeMod(pasta));
        }

        public static bool TemBackupBeta(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;
            string pasta = Path.Combine(pastaJogo, AppConfig.PastaBackupBeta);
            return Directory.Exists(pasta) && (GavetaTemMarcadorBeta(pasta) || GavetaTemNossoModpack(pasta));
        }

        public static void MarcarOuLimparBetaNaRaiz(string pastaJogo, bool ehBeta)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return;
            string pastaBep = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            string marcadorBeta = Path.Combine(pastaBep, AppConfig.ArquivoMarcadorBeta);

            if (ehBeta)
            {
                Directory.CreateDirectory(pastaBep);
                EscreverTextoSeguro(
                    marcadorBeta,
                    "Canal BETA ativo (" + AppConfig.GitHubRepoBeta + ")"
                );
            }
            else if (File.Exists(marcadorBeta))
            {
                ExcluirArquivoSeguro(marcadorBeta);
            }
        }

        // Guarda o ambiente completo do canal atual (mods + _Modpack_Dados + _Modpack_Log.txt) numa gaveta dedicada
        public static bool GuardarCanalCompletoNaGaveta(string pastaJogo, string pastaDestinoGaveta, bool ehAdmin)
        {
            EncerrarProcessosAuxiliaresDoJogo(pastaJogo);

            string gavetaOff = Path.Combine(pastaJogo, AppConfig.PastaNossoOff);
            bool raizTemNosso = RaizTemMarcadorNosso(pastaJogo) ||
                                (ehAdmin && !RaizEhApenasBaseVazia(pastaJogo) && PastaTemAlgumItemDeMod(pastaJogo));
            bool offTemNosso = GavetaTemNossoModpack(gavetaOff);

            if (!raizTemNosso && !offTemNosso)
                return false;

            if (Directory.Exists(pastaDestinoGaveta))
                ExcluirDiretorioSeguro(pastaDestinoGaveta);

            Directory.CreateDirectory(pastaDestinoGaveta);

            if (raizTemNosso)
            {
                MoverItensDeMod(pastaJogo, pastaDestinoGaveta);
            }
            else
            {
                if (RaizEhApenasBaseVazia(pastaJogo))
                    RemoverArquivosDeModDaRaiz(pastaJogo);

                MoverItensDeMod(gavetaOff, pastaDestinoGaveta);
                RemoverPastaSeVazia(gavetaOff);
            }

            string dadosOrigem = Path.Combine(pastaJogo, AppConfig.PastaDadosInternos);
            string dadosDestino = Path.Combine(pastaDestinoGaveta, AppConfig.PastaDadosInternos);
            if (Directory.Exists(dadosOrigem))
                MoverDiretorioSeguro(dadosOrigem, dadosDestino);

            string logOrigem = Path.Combine(pastaJogo, AppConfig.ArquivoLog);
            string logDestino = Path.Combine(pastaDestinoGaveta, AppConfig.ArquivoLog);
            if (File.Exists(logOrigem))
                MoverArquivoSeguro(logOrigem, logDestino);

            return true;
        }

        // Restaura um canal completo salvo anteriormente (_Modpack_Estavel_Backup ou _Modpack_Beta_Backup) para a raiz
        public static void RestaurarCanalCompletoDaGaveta(string pastaJogo, string pastaOrigemGaveta, Action<string> aoAvisoBackup)
        {
            EncerrarProcessosAuxiliaresDoJogo(pastaJogo);
            GuardarModsDoAmigoSeExistirem(pastaJogo, aoAvisoBackup);
            RemoverArquivosDeModDaRaiz(pastaJogo);

            string dadosRaiz = Path.Combine(pastaJogo, AppConfig.PastaDadosInternos);
            if (Directory.Exists(dadosRaiz))
                ExcluirDiretorioSeguro(dadosRaiz);

            string logRaiz = Path.Combine(pastaJogo, AppConfig.ArquivoLog);
            if (File.Exists(logRaiz))
                ExcluirArquivoSeguro(logRaiz);

            MoverItensDeMod(pastaOrigemGaveta, pastaJogo);

            string dadosOrigem = Path.Combine(pastaOrigemGaveta, AppConfig.PastaDadosInternos);
            if (Directory.Exists(dadosOrigem))
                MoverDiretorioSeguro(dadosOrigem, dadosRaiz);

            string logOrigem = Path.Combine(pastaOrigemGaveta, AppConfig.ArquivoLog);
            if (File.Exists(logOrigem))
                MoverArquivoSeguro(logOrigem, logRaiz);

            RemoverPastaSeVazia(pastaOrigemGaveta);
        }

        // Para o ADM na primeira ativação do Beta: clona a estrutura estável já salva como base do Beta
        // (preservando configs, mods extras e BepInEx\Admin sem alterar o backup do Estável)
        public static void SemearBetaDoBackupEstavelAdmin(string pastaJogo)
        {
            string pastaEstavel = Path.Combine(pastaJogo, AppConfig.PastaBackupEstavel);
            if (!Directory.Exists(pastaEstavel))
                return;

            string bepEstavel = Path.Combine(pastaEstavel, AppConfig.PastaBepInEx);
            string bepRaiz = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            if (Directory.Exists(bepEstavel))
                CopiarDiretorioRecursivo(bepEstavel, bepRaiz);

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                string src = Path.Combine(pastaEstavel, arq);
                if (File.Exists(src))
                    CopiarArquivoSeguro(src, Path.Combine(pastaJogo, arq));
            }

            // Copia o manifesto do Estável como referência inicial para que mods removidos no Beta sejam limpos corretamente
            string manifestoEstavel = Path.Combine(pastaEstavel, AppConfig.PastaDadosInternos, AppConfig.ArquivoManifesto);
            if (File.Exists(manifestoEstavel))
            {
                string manifestoRaiz = SyncConfigService.CaminhoManifestoLocal(pastaJogo);
                Directory.CreateDirectory(Path.GetDirectoryName(manifestoRaiz));
                CopiarArquivoSeguro(manifestoEstavel, manifestoRaiz);
            }

            MarcarOuLimparBetaNaRaiz(pastaJogo, true);
        }

        // Garante que as listas do ADM (ModsPermitidos.cfg e Publico.txt) sejam aproveitadas caso estejam ausentes no canal ativo
        public static void CopiarListasAdminSeAusentes(string pastaOrigemCanal, string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaOrigemCanal) || !Directory.Exists(pastaOrigemCanal))
                return;

            string whitelistOrigem = Path.Combine(pastaOrigemCanal, AppConfig.PastaBepInEx, AppConfig.PastaAdmin, AppConfig.ArquivoWhitelistHost);
            string whitelistDestino = SyncConfigService.CaminhoWhitelistHost(pastaJogo);
            if (File.Exists(whitelistOrigem) && !File.Exists(whitelistDestino))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(whitelistDestino));
                CopiarArquivoSeguro(whitelistOrigem, whitelistDestino);
            }

            string publicoOrigem = Path.Combine(pastaOrigemCanal, AppConfig.PastaBepInEx, AppConfig.PastaAdmin, AppConfig.PastaCheckPublic, AppConfig.ArquivoListaPublico);
            string publicoDestino = SyncConfigService.CaminhoArquivoListaPublico(pastaJogo);
            if (File.Exists(publicoOrigem) && !File.Exists(publicoDestino))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(publicoDestino));
                CopiarArquivoSeguro(publicoOrigem, publicoDestino);
            }
        }

        public static bool RaizEhApenasBaseVazia(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo)) return false;

            string marcadorBase = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase);
            if (!File.Exists(marcadorBase)) return false;

            string pastaPlugins = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "plugins");
            if (!Directory.Exists(pastaPlugins)) return true;

            foreach (string dll in Directory.GetFiles(pastaPlugins, "*.dll", SearchOption.AllDirectories))
            {
                string relativo = ObterCaminhoRelativo(pastaPlugins, dll);
                if (!NomePertenceAosMantidosNaBase(relativo))
                    return false;
            }

            return true;
        }

        public static bool GavetaTemNossoModpack(string pastaGaveta)
        {
            return File.Exists(Path.Combine(pastaGaveta, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorNosso));
        }

        public static bool PastaTemAlgumItemDeMod(string pastaBase)
        {
            if (Directory.Exists(Path.Combine(pastaBase, AppConfig.PastaBepInEx))) return true;
            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                if (File.Exists(Path.Combine(pastaBase, arq))) return true;
            }
            return false;
        }

        public static bool RaizTemApenasPastaAdmin(string pastaBase)
        {
            if (string.IsNullOrEmpty(pastaBase)) return false;

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                if (File.Exists(Path.Combine(pastaBase, arq)))
                    return false;
            }

            string pastaBep = Path.Combine(pastaBase, AppConfig.PastaBepInEx);
            if (!Directory.Exists(pastaBep)) return false;

            if (Directory.GetFiles(pastaBep).Length > 0)
                return false;

            string[] subPastas = Directory.GetDirectories(pastaBep);
            if (subPastas.Length == 0) return true;

            foreach (string sub in subPastas)
            {
                if (!string.Equals(Path.GetFileName(sub), AppConfig.PastaAdmin, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        public static bool PastaTemModsPessoaisReais(string pastaBase)
        {
            return Directory.Exists(pastaBase) &&
                   PastaTemAlgumItemDeMod(pastaBase) &&
                   !RaizTemApenasPastaAdmin(pastaBase);
        }

        public static void GuardarModsDoAmigoSeExistirem(string pastaJogo, Action<string> aoAvisoBackup)
        {
            if (RaizTemMarcadorNosso(pastaJogo)) return;
            if (!PastaTemAlgumItemDeMod(pastaJogo)) return;
            if (RaizEhApenasBaseVazia(pastaJogo)) return;
            if (RaizTemApenasPastaAdmin(pastaJogo)) return;

            string marcadorBase = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase);
            if (File.Exists(marcadorBase))
                ExcluirArquivoSeguro(marcadorBase);

            string pastaBackup = Path.Combine(pastaJogo, AppConfig.PastaBackupAmigo);
            if (Directory.Exists(pastaBackup))
                ExcluirDiretorioSeguro(pastaBackup);

            MoverItensDeMod(pastaJogo, pastaBackup);
            aoAvisoBackup?.Invoke("Mods pessoais existentes foram guardados com segurança em '" + AppConfig.PastaBackupAmigo + "'.");
        }

        public static void RemoverArquivosDeModDaRaiz(string pastaJogo)
        {
            EncerrarProcessosAuxiliaresDoJogo(pastaJogo);

            string pastaBep = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            if (Directory.Exists(pastaBep))
                ExcluirDiretorioSeguro(pastaBep);

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                string caminho = Path.Combine(pastaJogo, arq);
                if (File.Exists(caminho))
                    ExcluirArquivoSeguro(caminho);
            }
        }

        public static void MoverItensDeMod(string origem, string destino)
        {
            EncerrarProcessosAuxiliaresDoJogo(origem);
            Directory.CreateDirectory(destino);

            string bepOrigem = Path.Combine(origem, AppConfig.PastaBepInEx);
            string bepDestino = Path.Combine(destino, AppConfig.PastaBepInEx);
            if (Directory.Exists(bepOrigem))
                MoverDiretorioSeguro(bepOrigem, bepDestino);

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                string arqOrigem = Path.Combine(origem, arq);
                string arqDestino = Path.Combine(destino, arq);
                if (File.Exists(arqOrigem))
                    MoverArquivoSeguro(arqOrigem, arqDestino);
            }
        }

        // ============================================================
        // OPERAÇÕES RESILIENTES DE ARQUIVO/PASTA (RETRY + READONLY + FALLBACK)
        // Evita erro intermitente de "acesso negado" por antivírus, Explorer ou UnityCrashHandler
        // ============================================================
        private static readonly int[] AtrasosRetryMs = { 150, 250, 400, 600, 800, 1000, 1300 };

        public static void EncerrarProcessosAuxiliaresDoJogo(string pastaBase)
        {
            if (Process.GetProcessesByName("REPO").Length > 0)
                return;

            string pastaNorm = string.IsNullOrEmpty(pastaBase) ? "" : Path.GetFullPath(pastaBase);
            string[] nomesAux = { "UnityCrashHandler64", "UnityCrashHandler32" };

            foreach (string nome in nomesAux)
            {
                try
                {
                    foreach (Process p in Process.GetProcessesByName(nome))
                    {
                        try
                        {
                            bool pertenceAoJogo = true;
                            if (!string.IsNullOrEmpty(pastaNorm))
                            {
                                try
                                {
                                    string caminhoProc = p.MainModule != null ? p.MainModule.FileName : null;
                                    if (!string.IsNullOrEmpty(caminhoProc))
                                        pertenceAoJogo = caminhoProc.StartsWith(pastaNorm, StringComparison.OrdinalIgnoreCase);
                                }
                                catch
                                {
                                    // Se não conseguir ler MainModule, evita encerrar processo de outro jogo
                                    pertenceAoJogo = false;
                                }
                            }

                            if (pertenceAoJogo && !p.HasExited)
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                            }
                        }
                        catch { }
                        finally
                        {
                            p.Dispose();
                        }
                    }
                }
                catch { }
            }
        }

        public static void LimparAtributosArquivo(string caminhoArquivo)
        {
            try
            {
                if (File.Exists(caminhoArquivo))
                {
                    FileAttributes attrs = File.GetAttributes(caminhoArquivo);
                    if ((attrs & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        File.SetAttributes(caminhoArquivo, FileAttributes.Normal);
                }
            }
            catch { }
        }

        public static void LimparAtributosRecursivo(string caminhoPasta)
        {
            if (string.IsNullOrEmpty(caminhoPasta) || !Directory.Exists(caminhoPasta))
                return;

            try
            {
                var di = new DirectoryInfo(caminhoPasta);
                if ((di.Attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                    di.Attributes = FileAttributes.Directory;
            }
            catch { }

            try
            {
                foreach (string arquivo in Directory.GetFiles(caminhoPasta))
                    LimparAtributosArquivo(arquivo);
            }
            catch { }

            try
            {
                foreach (string sub in Directory.GetDirectories(caminhoPasta))
                    LimparAtributosRecursivo(sub);
            }
            catch { }
        }

        public static void EscreverBytesSeguro(string destino, byte[] dados)
        {
            string dir = Path.GetDirectoryName(destino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            Exception ultimoErro = null;
            for (int i = 0; i <= AtrasosRetryMs.Length; i++)
            {
                try
                {
                    LimparAtributosArquivo(destino);
                    File.WriteAllBytes(destino, dados);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    if (i < AtrasosRetryMs.Length)
                        Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            throw CriarErroAcessoDetalhado("gravar o arquivo", destino, ultimoErro);
        }

        public static void EscreverTextoSeguro(string destino, string conteudo)
        {
            string dir = Path.GetDirectoryName(destino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            Exception ultimoErro = null;
            for (int i = 0; i <= AtrasosRetryMs.Length; i++)
            {
                try
                {
                    LimparAtributosArquivo(destino);
                    File.WriteAllText(destino, conteudo, AppConfig.Utf8SemBom);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    if (i < AtrasosRetryMs.Length)
                        Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            throw CriarErroAcessoDetalhado("gravar o arquivo", destino, ultimoErro);
        }

        public static void CopiarArquivoSeguro(string origem, string destino)
        {
            string dir = Path.GetDirectoryName(destino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            Exception ultimoErro = null;
            for (int i = 0; i <= AtrasosRetryMs.Length; i++)
            {
                try
                {
                    LimparAtributosArquivo(destino);
                    File.Copy(origem, destino, true);
                    LimparAtributosArquivo(destino);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    if (i < AtrasosRetryMs.Length)
                        Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            throw CriarErroAcessoDetalhado("copiar o arquivo", origem, ultimoErro);
        }

        public static void ExcluirArquivoSeguro(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || !File.Exists(caminho))
                return;

            Exception ultimoErro = null;
            for (int i = 0; i <= AtrasosRetryMs.Length; i++)
            {
                try
                {
                    LimparAtributosArquivo(caminho);
                    File.Delete(caminho);
                    return;
                }
                catch (FileNotFoundException)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    if (i < AtrasosRetryMs.Length)
                        Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            throw CriarErroAcessoDetalhado("remover o arquivo", caminho, ultimoErro);
        }

        public static void MoverArquivoSeguro(string origem, string destino)
        {
            if (string.IsNullOrEmpty(origem) || !File.Exists(origem))
                return;

            string dir = Path.GetDirectoryName(destino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            Exception ultimoErro = null;
            for (int i = 0; i <= AtrasosRetryMs.Length; i++)
            {
                try
                {
                    LimparAtributosArquivo(origem);
                    if (File.Exists(destino))
                        ExcluirArquivoSeguro(destino);

                    File.Move(origem, destino);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    if (i < AtrasosRetryMs.Length)
                        Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            // Fallback: cópia segura + remoção da origem
            try
            {
                CopiarArquivoSeguro(origem, destino);
                ExcluirArquivoSeguro(origem);
                return;
            }
            catch (Exception exFallback)
            {
                throw CriarErroAcessoDetalhado("mover o arquivo", origem, exFallback ?? ultimoErro);
            }
        }

        public static void ExcluirDiretorioSeguro(string pasta)
        {
            if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta))
                return;

            LimparAtributosRecursivo(pasta);

            Exception ultimoErro = null;
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    Directory.Delete(pasta, true);
                    return;
                }
                catch (DirectoryNotFoundException)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            // Remoção granular arquivo por arquivo para vencer travas parciais ou apontar exatamente qual arquivo está em uso
            foreach (string arquivo in Directory.GetFiles(pasta, "*.*", SearchOption.AllDirectories))
                ExcluirArquivoSeguro(arquivo);

            string[] subPastas = Directory.GetDirectories(pasta, "*", SearchOption.AllDirectories);
            Array.Sort(subPastas, (a, b) => b.Length.CompareTo(a.Length));
            foreach (string sub in subPastas)
                ExcluirPastaVaziaComRetry(sub);

            ExcluirPastaVaziaComRetry(pasta, ultimoErro);
        }

        private static void ExcluirPastaVaziaComRetry(string pasta, Exception erroAnterior = null)
        {
            if (!Directory.Exists(pasta))
                return;

            Exception ultimoErro = erroAnterior;
            for (int i = 0; i <= AtrasosRetryMs.Length; i++)
            {
                try
                {
                    var di = new DirectoryInfo(pasta);
                    if ((di.Attributes & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        di.Attributes = FileAttributes.Directory;

                    Directory.Delete(pasta, false);
                    return;
                }
                catch (DirectoryNotFoundException)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    if (i < AtrasosRetryMs.Length)
                        Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            throw CriarErroAcessoDetalhado("remover a pasta", pasta, ultimoErro);
        }

        public static void MoverDiretorioSeguro(string origem, string destino)
        {
            if (string.IsNullOrEmpty(origem) || !Directory.Exists(origem))
                return;

            LimparAtributosRecursivo(origem);

            string paiDestino = Path.GetDirectoryName(destino);
            if (!string.IsNullOrEmpty(paiDestino))
                Directory.CreateDirectory(paiDestino);

            if (Directory.Exists(destino))
                ExcluirDiretorioSeguro(destino);

            Exception ultimoErro = null;
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    Directory.Move(origem, destino);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ultimoErro = ex;
                    Thread.Sleep(AtrasosRetryMs[i]);
                }
            }

            // Fallback seguro: se o Explorer ou antivírus manteve handle na pasta raiz impedindo rename,
            // copia todo o conteúdo com retry e depois limpa a origem com retry.
            try
            {
                CopiarDiretorioRecursivo(origem, destino);
                ExcluirDiretorioSeguro(origem);
            }
            catch (Exception exFallback)
            {
                throw CriarErroAcessoDetalhado("mover a pasta", origem, exFallback ?? ultimoErro);
            }
        }

        private static Exception CriarErroAcessoDetalhado(string operacao, string caminho, Exception causa)
        {
            if (causa is IOException &&
                !string.IsNullOrEmpty(causa.Message) &&
                causa.Message.StartsWith("Não foi possível ", StringComparison.Ordinal))
            {
                return causa;
            }

            string detalhe = causa != null ? causa.Message : "Acesso negado.";
            return new IOException(
                $"Não foi possível {operacao} '{caminho}'. " +
                "Verifique se algum arquivo/pasta de mods está aberto no Explorer, Bloco de Notas ou sendo verificado pelo antivírus, " +
                "ou execute o instalador como Administrador. Detalhe: " + detalhe,
                causa
            );
        }

        public static void CopiarDiretorioRecursivo(string origem, string destino)
        {
            Directory.CreateDirectory(destino);

            foreach (string arquivo in Directory.GetFiles(origem))
                CopiarArquivoSeguro(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)));

            foreach (string subPasta in Directory.GetDirectories(origem))
                CopiarDiretorioRecursivo(subPasta, Path.Combine(destino, Path.GetFileName(subPasta)));
        }

        public static void LimparPastasVazias(string pastaRaiz)
        {
            if (!Directory.Exists(pastaRaiz)) return;

            foreach (string sub in Directory.GetDirectories(pastaRaiz))
            {
                LimparPastasVazias(sub);
                if (Directory.GetFileSystemEntries(sub).Length == 0)
                {
                    try { ExcluirPastaVaziaComRetry(sub); } catch { }
                }
            }
        }

        public static string ObterCaminhoRelativo(string pastaBase, string caminhoCompleto)
        {
            string baseNorm = Path.GetFullPath(pastaBase);
            if (!baseNorm.EndsWith(Path.DirectorySeparatorChar.ToString()))
                baseNorm += Path.DirectorySeparatorChar;

            string fullNorm = Path.GetFullPath(caminhoCompleto);
            if (fullNorm.StartsWith(baseNorm, StringComparison.OrdinalIgnoreCase))
                return fullNorm.Substring(baseNorm.Length);

            return Path.GetFileName(fullNorm);
        }

        public static void RemoverPastaSeVazia(string pasta)
        {
            if (Directory.Exists(pasta) && Directory.GetFileSystemEntries(pasta).Length == 0)
            {
                try { ExcluirPastaVaziaComRetry(pasta); } catch { }
            }
        }

        // ============================================================
        // HASH GIT E LIMPEZA DE AUTO-UPDATE DO EXECUTAVEL
        // ============================================================
        public static string CalcularGitBlobSha1(string caminhoArquivo)
        {
            if (string.IsNullOrEmpty(caminhoArquivo) || !File.Exists(caminhoArquivo))
                return "";

            return CalcularGitBlobSha1(File.ReadAllBytes(caminhoArquivo));
        }

        public static string CalcularGitBlobSha1(byte[] conteudo)
        {
            if (conteudo == null)
                return "";

            byte[] cabecalho = Encoding.ASCII.GetBytes("blob " + conteudo.Length + "\0");

            using (var sha1 = SHA1.Create())
            {
                sha1.TransformBlock(cabecalho, 0, cabecalho.Length, null, 0);
                sha1.TransformFinalBlock(conteudo, 0, conteudo.Length);

                var sb = new StringBuilder(40);
                foreach (byte b in sha1.Hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool ValidarExecutavelBaixado(string caminhoTemp, string shaEsperado)
        {
            if (!File.Exists(caminhoTemp)) return false;
            var fi = new FileInfo(caminhoTemp);
            if (fi.Length < 4096) return false;

            byte[] cabecalho = new byte[2];
            using (var fs = File.OpenRead(caminhoTemp))
            {
                if (fs.Read(cabecalho, 0, 2) != 2) return false;
            }
            if (cabecalho[0] != 0x4D || cabecalho[1] != 0x5A) return false; // Assinatura MZ

            string shaBaixado = CalcularGitBlobSha1(caminhoTemp);
            return string.Equals(shaBaixado, shaEsperado, StringComparison.OrdinalIgnoreCase);
        }

        public static void LimparExecutaveisAntigos(string[] argsInicio, string executablePath)
        {
            var candidatos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < argsInicio.Length - 1; i++)
            {
                if (argsInicio[i].Equals("--limpar-antigo", StringComparison.OrdinalIgnoreCase))
                    candidatos.Add(argsInicio[i + 1].Trim('"'));
            }

            try
            {
                string pastaExe = Path.GetDirectoryName(executablePath);
                if (!string.IsNullOrEmpty(pastaExe) && Directory.Exists(pastaExe))
                {
                    foreach (string arq in Directory.GetFiles(pastaExe, "*.old_update"))
                        candidatos.Add(arq);
                }
            }
            catch { }

            foreach (string arquivo in candidatos)
            {
                if (string.IsNullOrEmpty(arquivo) || !File.Exists(arquivo)) continue;

                for (int tentativa = 0; tentativa < 15; tentativa++)
                {
                    try
                    {
                        File.Delete(arquivo);
                        break;
                    }
                    catch
                    {
                        Thread.Sleep(250);
                    }
                }
            }
        }
    }
}