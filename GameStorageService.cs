using System;
using System.Collections.Generic;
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
        // VALIDACAO E EXTRACAO DE ZIP
        // ============================================================
        public static void ValidarZipDoModpack(string caminhoZip)
        {
            bool encontrouBepInEx = false;

            using (ZipArchive archive = ZipFile.OpenRead(caminhoZip))
            {
                if (archive.Entries.Count == 0)
                    throw new Exception("O arquivo baixado esta vazio.");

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
                throw new Exception("A pasta 'BepInEx' nao foi encontrada na raiz do repositorio no GitHub.");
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
                        entry.ExtractToFile(destinoCompleto, true);

                        if (SyncConfigService.EhArquivoConfigBepInEx(rel))
                        {
                            string destinoBase = SyncConfigService.CombinarCaminhoRelativo(pastaBaseCfg, rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(destinoBase));
                            File.Copy(destinoCompleto, destinoBase, true);
                        }
                    }
                }
            }
        }

        // ============================================================
        // GERENCIAMENTO DE GAVETAS E BASE LIMPA DO BEPINEX
        // ============================================================
        public static void TrazerNossoModpackDaGavetaParaRaiz(string pastaJogo, Action<string> aoAvisoBackup)
        {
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
                    File.Copy(src, Path.Combine(destinoRaiz, arq), true);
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
                        File.Copy(cfg, Path.Combine(configDestino, nome), true);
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
                        File.Copy(arquivo, Path.Combine(pluginsDestino, nome), true);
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
                                File.Copy(arquivo, destinoArq, true);

                                if (nome.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && nomesUnicos.Add(nome))
                                    pluginsCopiados.Add(nome);
                            }
                        }
                    }
                }
            }

            File.WriteAllText(
                Path.Combine(bepDestino, AppConfig.ArquivoMarcadorBase),
                "BepInEx ativo em modo limpo (apenas menu de mods, sem mods do NoobSupremo)",
                AppConfig.Utf8SemBom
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

        public static void GuardarModsDoAmigoSeExistirem(string pastaJogo, Action<string> aoAvisoBackup)
        {
            if (RaizTemMarcadorNosso(pastaJogo)) return;
            if (!PastaTemAlgumItemDeMod(pastaJogo)) return;
            if (RaizEhApenasBaseVazia(pastaJogo)) return;

            string marcadorBase = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase);
            if (File.Exists(marcadorBase))
                File.Delete(marcadorBase);

            string pastaBackup = Path.Combine(pastaJogo, AppConfig.PastaBackupAmigo);
            if (Directory.Exists(pastaBackup))
                Directory.Delete(pastaBackup, true);

            MoverItensDeMod(pastaJogo, pastaBackup);
            aoAvisoBackup?.Invoke("Mods pessoais existentes foram guardados com seguranca em '" + AppConfig.PastaBackupAmigo + "'.");
        }

        public static void RemoverArquivosDeModDaRaiz(string pastaJogo)
        {
            string pastaBep = Path.Combine(pastaJogo, AppConfig.PastaBepInEx);
            if (Directory.Exists(pastaBep))
                Directory.Delete(pastaBep, true);

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                string caminho = Path.Combine(pastaJogo, arq);
                if (File.Exists(caminho))
                    File.Delete(caminho);
            }
        }

        public static void MoverItensDeMod(string origem, string destino)
        {
            Directory.CreateDirectory(destino);

            string bepOrigem = Path.Combine(origem, AppConfig.PastaBepInEx);
            string bepDestino = Path.Combine(destino, AppConfig.PastaBepInEx);
            if (Directory.Exists(bepOrigem))
            {
                if (Directory.Exists(bepDestino))
                    Directory.Delete(bepDestino, true);
                Directory.Move(bepOrigem, bepDestino);
            }

            foreach (string arq in AppConfig.ArquivosRaizMod)
            {
                string arqOrigem = Path.Combine(origem, arq);
                string arqDestino = Path.Combine(destino, arq);
                if (File.Exists(arqOrigem))
                {
                    if (File.Exists(arqDestino))
                        File.Delete(arqDestino);
                    File.Move(arqOrigem, arqDestino);
                }
            }
        }

        public static void CopiarDiretorioRecursivo(string origem, string destino)
        {
            Directory.CreateDirectory(destino);

            foreach (string arquivo in Directory.GetFiles(origem))
                File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)), true);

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
                    Directory.Delete(sub, false);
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
                Directory.Delete(pasta, false);
        }

        // ============================================================
        // HASH GIT E LIMPEZA DE AUTO-UPDATE DO EXECUTAVEL
        // ============================================================
        public static string CalcularGitBlobSha1(string caminhoArquivo)
        {
            if (string.IsNullOrEmpty(caminhoArquivo) || !File.Exists(caminhoArquivo))
                return "";

            byte[] conteudo = File.ReadAllBytes(caminhoArquivo);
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