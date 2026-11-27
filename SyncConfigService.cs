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

    internal static class SyncConfigService
    {
        public static string CaminhoManifestoLocal(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaDadosInternos, AppConfig.ArquivoManifesto);
        }

        public static string CaminhoPastaConfigBase(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaDadosInternos, AppConfig.PastaConfigBase);
        }

        public static string CaminhoSyncAssinado(string pastaJogo)
        {
            return Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "cache", AppConfig.ArquivoSyncAssinado);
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

        public static void GerarArquivoSyncAssinado(
            string pastaJogo,
            string commitSha,
            long timestampUtc,
            Dictionary<string, string> manifesto)
        {
            if (string.IsNullOrEmpty(pastaJogo) || manifesto == null || manifesto.Count == 0)
                return;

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

            foreach (var par in entradasOrdenadas)
            {
                if (par.Key.StartsWith(AppConfig.PastaBepInEx + "/plugins/", StringComparison.OrdinalIgnoreCase) &&
                    par.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                {
                    linhasPayload.Add("Dll=" + par.Value + "|" + par.Key);
                }
            }

            string payload = string.Join("\n", linhasPayload);
            string assinatura = CalcularHmacSha256Hex(payload, AppConfig.ChaveAssinaturaSync);

            string caminhoDestino = CaminhoSyncAssinado(pastaJogo);
            string dir = Path.GetDirectoryName(caminhoDestino);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(caminhoDestino, payload + "\nSig=" + assinatura + "\n", AppConfig.Utf8SemBom);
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
        // MERGE DE .CFG (PRIORIDADE DO GITHUB AO EDITAR/REMOVER; PRESERVA SO-AMIGO)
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

            string textoRemoto = Encoding.UTF8.GetString(bytesRemotos);
            if (textoRemoto.Length > 0 && textoRemoto[0] == '\uFEFF')
                textoRemoto = textoRemoto.Substring(1);

            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(pastaJogo), caminhoRelativo);
            bool preservouAlgoDoAmigo = false;

            if (File.Exists(destinoFinal) && File.Exists(caminhoBase))
            {
                string textoBase = File.ReadAllText(caminhoBase, Encoding.UTF8);
                string textoLocal = File.ReadAllText(destinoFinal, Encoding.UTF8);

                string mesclado = MesclarCfgBepInEx(textoBase, textoLocal, textoRemoto, out int qtdPreservada);
                File.WriteAllText(destinoFinal, mesclado, AppConfig.Utf8SemBom);
                preservouAlgoDoAmigo = qtdPreservada > 0;
            }
            else
            {
                File.WriteAllText(destinoFinal, textoRemoto, AppConfig.Utf8SemBom);
            }

            string dirBase = Path.GetDirectoryName(caminhoBase);
            if (!string.IsNullOrEmpty(dirBase))
                Directory.CreateDirectory(dirBase);
            File.WriteAllText(caminhoBase, textoRemoto, AppConfig.Utf8SemBom);

            return preservouAlgoDoAmigo;
        }

        private static string MesclarCfgBepInEx(string textoBase, string textoLocal, string textoRemoto, out int opcoesPreservadas)
        {
            opcoesPreservadas = 0;

            var mapaBase = LerChavesCfg(textoBase);
            var mapaLocal = LerChavesCfg(textoLocal);

            string[] linhasRemotas = textoRemoto.Replace("\r\n", "\n").Split('\n');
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

                bool temBase = mapaBase.TryGetValue(idCompleto, out string valorBase);
                bool temLocal = mapaLocal.TryGetValue(idCompleto, out string valorLocal);

                if (temBase && temLocal)
                {
                    bool amigoMudou = !string.Equals(valorLocal, valorBase, StringComparison.Ordinal);
                    bool githubMudou = !string.Equals(valorRemoto, valorBase, StringComparison.Ordinal);

                    if (amigoMudou && !githubMudou)
                    {
                        string prefixo = linhaOriginal.Substring(0, idxIgual + 1);
                        resultado.Add(prefixo + " " + valorLocal);
                        opcoesPreservadas++;
                        continue;
                    }
                }

                resultado.Add(linhaOriginal);
            }

            return string.Join(Environment.NewLine, resultado);
        }

        private static Dictionary<string, string> LerChavesCfg(string conteudo)
        {
            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] linhas = conteudo.Replace("\r\n", "\n").Split('\n');
            string secaoAtual = "";

            foreach (string linha in linhas)
            {
                string trim = linha.Trim();
                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";"))
                    continue;

                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    continue;
                }

                int idxIgual = linha.IndexOf('=');
                if (idxIgual <= 0) continue;

                string chave = linha.Substring(0, idxIgual).Trim();
                string valor = linha.Substring(idxIgual + 1).Trim();
                mapa[secaoAtual + "\n" + chave] = valor;
            }

            return mapa;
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