using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RepoModManager
{
    internal sealed class InfoArquivoGrande
    {
        public string Path { get; set; } = "";
        public string Url { get; set; } = "";
        public long Size { get; set; }
        public string Sha256 { get; set; } = "";
    }

    internal sealed class RegistroArquivoGrandeLocal
    {
        public string Path { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public long Size { get; set; }
        public long LastWriteUtcTicks { get; set; }
    }

    internal sealed class ResultadoManifestoGrandes
    {
        public bool Sucesso { get; set; }
        public Dictionary<string, InfoArquivoGrande> Arquivos { get; set; } =
            new Dictionary<string, InfoArquivoGrande>(StringComparer.OrdinalIgnoreCase);
        public string Erro { get; set; } = "";
    }

    internal sealed class PlanoSyncArquivosGrandes
    {
        public List<InfoArquivoGrande> ParaBaixar { get; set; } = new List<InfoArquivoGrande>();
        public List<string> ParaRemover { get; set; } = new List<string>();
        public int Inalterados { get; set; }
        public int TotalMudancas => ParaBaixar.Count + ParaRemover.Count;
    }

    internal static class LargeFilesService
    {
        private static string PastaCacheManifestos =>
            Path.Combine(AppConfig.PastaDadosAppLocal, "cache_large_json");

        public static string CaminhoManifestoGrandesLocal(string pastaBase)
        {
            return Path.Combine(
                SyncConfigService.CaminhoPastaNoobSupremo(pastaBase),
                AppConfig.ArquivoManifestoGrandesLocal);
        }

        // ============================================================
        // 1. LEITURA DO large_files.json REMOTO (0 CHAMADAS API REST)
        // ============================================================
        public static async Task<ResultadoManifestoGrandes> ObterManifestoRemotoAsync(
            string commitSha,
            string repo,
            string largeFilesJsonSha)
        {
            // Repositório sem large_files.json -> válido e vazio (0 requisições)
            if (string.IsNullOrEmpty(largeFilesJsonSha))
                return new ResultadoManifestoGrandes { Sucesso = true };

            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string caminhoCache = ObterCaminhoCacheJson(nomeRepo, largeFilesJsonSha);

            try
            {
                string json = null;

                if (File.Exists(caminhoCache))
                {
                    json = File.ReadAllText(caminhoCache, Encoding.UTF8);
                }
                else
                {
                    byte[] bytes = await GitHubService.BaixarArquivoRawAsync(
                        commitSha,
                        AppConfig.ArquivoManifestoGrandes,
                        nomeRepo);
                    json = Encoding.UTF8.GetString(bytes);

                    try
                    {
                        Directory.CreateDirectory(PastaCacheManifestos);
                        LimparCachesAntigos(nomeRepo, caminhoCache);
                        File.WriteAllText(caminhoCache, json, AppConfig.Utf8SemBom);
                    }
                    catch { }
                }

                var mapa = ParseManifestoJson(json);
                return new ResultadoManifestoGrandes
                {
                    Sucesso = true,
                    Arquivos = mapa
                };
            }
            catch (Exception ex)
            {
                return new ResultadoManifestoGrandes
                {
                    Sucesso = false,
                    Erro = "Falha ao ler " + AppConfig.ArquivoManifestoGrandes + ": " + ex.Message
                };
            }
        }

        private static Dictionary<string, InfoArquivoGrande> ParseManifestoJson(string json)
        {
            var mapa = new Dictionary<string, InfoArquivoGrande>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(json))
                return mapa;

            string limpo = json[0] == '\uFEFF' ? json.Substring(1) : json;
            var ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = ser.DeserializeObject(limpo) as Dictionary<string, object>;
            if (root == null || !root.TryGetValue("files", out object filesObj) || filesObj == null)
                return mapa;

            var itens = new List<Dictionary<string, object>>();
            if (filesObj is object[] arr)
            {
                foreach (object o in arr)
                    if (o is Dictionary<string, object> d) itens.Add(d);
            }
            else if (filesObj is IEnumerable enumerable && !(filesObj is Dictionary<string, object>))
            {
                foreach (object o in enumerable)
                    if (o is Dictionary<string, object> d) itens.Add(d);
            }
            else if (filesObj is Dictionary<string, object> unico)
            {
                itens.Add(unico);
            }

            foreach (var d in itens)
            {
                string path = ObterString(d, "path");
                string url = ObterString(d, "url");
                string sha256 = (ObterString(d, "sha256") ?? "").Trim().ToLowerInvariant();
                long size = ObterLong(d, "size");

                if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(url))
                    continue;

                string normPath = path.Replace('\\', '/').Trim().TrimStart('/');
                if (string.IsNullOrEmpty(normPath) || normPath.Contains(".."))
                    continue;

                mapa[normPath] = new InfoArquivoGrande
                {
                    Path = normPath,
                    Url = url.Trim(),
                    Size = size,
                    Sha256 = sha256
                };
            }

            return mapa;
        }

        // ============================================================
        // 2. MANIFESTO LOCAL (BepInEx\NoobSupremo\large_manifest.txt)
        // ============================================================
        public static Dictionary<string, RegistroArquivoGrandeLocal> LerManifestoLocal(string pastaBase)
        {
            var mapa = new Dictionary<string, RegistroArquivoGrandeLocal>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(pastaBase))
                return mapa;

            string caminho = CaminhoManifestoGrandesLocal(pastaBase);
            if (!File.Exists(caminho))
                return mapa;

            try
            {
                foreach (string raw in File.ReadAllLines(caminho, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string[] p = raw.Split('|');
                    if (p.Length < 4) continue;

                    string sha = p[0].Trim().ToLowerInvariant();
                    long.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long size);
                    long.TryParse(p[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks);
                    string path = string.Join("|", p.Skip(3)).Trim().Replace('\\', '/');

                    if (!string.IsNullOrEmpty(path))
                    {
                        mapa[path] = new RegistroArquivoGrandeLocal
                        {
                            Path = path,
                            Sha256 = sha,
                            Size = size,
                            LastWriteUtcTicks = ticks
                        };
                    }
                }
            }
            catch { }

            return mapa;
        }

        public static void SalvarManifestoLocal(
            string pastaJogo,
            Dictionary<string, InfoArquivoGrande> arquivosGrandes,
            bool modoAdmin)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return;

            string caminho = CaminhoManifestoGrandesLocal(pastaJogo);
            if (arquivosGrandes == null || arquivosGrandes.Count == 0)
            {
                if (File.Exists(caminho))
                    GameStorageService.ExcluirArquivoSeguro(caminho);
                return;
            }

            var linhas = new List<string>(arquivosGrandes.Count);
            foreach (var par in arquivosGrandes.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                var info = par.Value;
                string caminhoDisco = ResolverCaminhoNoDisco(pastaJogo, info.Path, modoAdmin);
                long size = info.Size;
                long ticks = 0;

                if (File.Exists(caminhoDisco))
                {
                    var fi = new FileInfo(caminhoDisco);
                    size = fi.Length;
                    ticks = fi.LastWriteTimeUtc.Ticks;
                }

                linhas.Add($"{info.Sha256}|{size.ToString(CultureInfo.InvariantCulture)}|{ticks.ToString(CultureInfo.InvariantCulture)}|{info.Path}");
            }

            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            GameStorageService.EscreverTextoSeguro(caminho, string.Join(Environment.NewLine, linhas) + Environment.NewLine);
        }

        // ============================================================
        // 3. DIFF E CONTAGEM DE DIVERGÊNCIAS (SEM RELER 200MB TODA HORA)
        // ============================================================
        public static int ContarDivergenciasNoDisco(
            string pastaJogo,
            Dictionary<string, InfoArquivoGrande> arquivosAlvo,
            bool modoAdmin)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return -1;

            string gavetaOff = Path.Combine(pastaJogo, AppConfig.PastaNossoOff);
            string pastaBase;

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

            var plano = CalcularPlanoSync(pastaBase, arquivosAlvo, modoAdmin);
            return plano.TotalMudancas;
        }

        public static PlanoSyncArquivosGrandes CalcularPlanoSync(
            string pastaBase,
            Dictionary<string, InfoArquivoGrande> arquivosAlvo,
            bool modoAdmin)
        {
            var plano = new PlanoSyncArquivosGrandes();
            var alvo = arquivosAlvo ?? new Dictionary<string, InfoArquivoGrande>(StringComparer.OrdinalIgnoreCase);
            var local = LerManifestoLocal(pastaBase);

            foreach (var par in alvo.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                var info = par.Value;
                string caminhoDisco = ResolverCaminhoNoDisco(pastaBase, info.Path, modoAdmin);

                if (modoAdmin && SyncConfigService.EhItemPastaConfig(info.Path) && File.Exists(caminhoDisco))
                {
                    plano.Inalterados++;
                    continue;
                }

                if (!File.Exists(caminhoDisco))
                {
                    plano.ParaBaixar.Add(info);
                    continue;
                }

                var fi = new FileInfo(caminhoDisco);
                if (info.Size > 0 && fi.Length != info.Size)
                {
                    plano.ParaBaixar.Add(info);
                    continue;
                }

                // Atalho rápido: se SHA-256 + tamanho + timestamp batem com o último sync verificado, não re-hasheia o arquivo inteiro
                if (local.TryGetValue(info.Path, out var reg) &&
                    string.Equals(reg.Sha256, info.Sha256, StringComparison.OrdinalIgnoreCase) &&
                    reg.Size == fi.Length &&
                    reg.LastWriteUtcTicks == fi.LastWriteTimeUtc.Ticks)
                {
                    plano.Inalterados++;
                    continue;
                }

                // Verificação real em streaming (baixo uso de RAM)
                string shaDisco = CalcularSha256Streaming(caminhoDisco);
                if (string.IsNullOrEmpty(info.Sha256) ||
                    string.Equals(shaDisco, info.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    plano.Inalterados++;
                }
                else
                {
                    plano.ParaBaixar.Add(info);
                }
            }

            foreach (var par in local)
            {
                if (alvo.ContainsKey(par.Key))
                    continue;

                if (modoAdmin && SyncConfigService.EhItemPastaConfig(par.Key))
                    continue;

                string caminhoObsoleto = ResolverCaminhoNoDisco(pastaBase, par.Key, modoAdmin);
                if (File.Exists(caminhoObsoleto))
                    plano.ParaRemover.Add(par.Key);
            }

            return plano;
        }

        // ============================================================
        // 4. DOWNLOAD STREAMING + VALIDAÇÃO SHA-256 + REMOÇÃO SEGURA
        // ============================================================
        public static async Task BaixarEInstalarArquivoGrandeAsync(
            string pastaJogo,
            InfoArquivoGrande info,
            bool modoAdmin,
            Action<int, long, long> aoProgresso)
        {
            string destinoFinal = ResolverDestinoGravacao(pastaJogo, info.Path, modoAdmin);
            string dir = Path.GetDirectoryName(destinoFinal);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tempPath = destinoFinal + ".large_tmp";
            if (File.Exists(tempPath))
            {
                try { GameStorageService.ExcluirArquivoSeguro(tempPath); } catch { }
            }

            try
            {
                await BaixarArquivoComBytesAsync(info.Url, tempPath, aoProgresso);

                await Task.Run(() =>
                {
                    var fi = new FileInfo(tempPath);
                    if (info.Size > 0 && fi.Length != info.Size)
                        throw new IOException($"Tamanho divergente em '{info.Path}' (esperado {info.Size} bytes, baixado {fi.Length} bytes).");

                    if (!string.IsNullOrEmpty(info.Sha256))
                    {
                        string shaBaixado = CalcularSha256Streaming(tempPath);
                        if (!string.Equals(shaBaixado, info.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new IOException($"Falha de integridade (SHA-256) ao baixar '{info.Path}'.");
                    }

                    GameStorageService.MoverArquivoSeguro(tempPath, destinoFinal);
                });
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { GameStorageService.ExcluirArquivoSeguro(tempPath); } catch { }
                }
            }
        }

        public static void RemoverArquivoGrandeObsoleto(
            string pastaJogo,
            string caminhoRelativo,
            bool modoAdmin,
            Action<string, string> aoLog)
        {
            if (modoAdmin && SyncConfigService.EhItemPastaConfig(caminhoRelativo))
                return;

            string caminhoDisco = ResolverCaminhoNoDisco(pastaJogo, caminhoRelativo, modoAdmin);
            if (File.Exists(caminhoDisco))
            {
                GameStorageService.ExcluirArquivoSeguro(caminhoDisco);
                aoLog?.Invoke("DEL", "Arquivo grande removido conforme repositório: " + caminhoRelativo);
            }
        }

        // ============================================================
        // AUXILIARES
        // ============================================================
        private static string NormalizarCaminhoGraficoGrande(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            // Se o large_files.json apontar para BepInEx/plugins/grafico/Desempenho/... ou Qualidade/...,
            // redireciona a origem para BepInEx/grafico/<Perfil>/... para nunca misturar os dois em plugins
            string prefixoPluginsGraf = AppConfig.PastaBepInEx + "/plugins/" + GraficoService.PastaGrafico + "/";
            if (norm.StartsWith(prefixoPluginsGraf, StringComparison.OrdinalIgnoreCase))
            {
                string resto = norm.Substring(prefixoPluginsGraf.Length);
                foreach (string perfil in GraficoService.Perfis)
                {
                    if (resto.StartsWith(perfil + "/", StringComparison.OrdinalIgnoreCase))
                        return AppConfig.PastaBepInEx + "/" + GraficoService.PastaGrafico + "/" + resto;
                }
            }
            return norm;
        }

        private static string ResolverCaminhoNoDisco(string pastaBase, string caminhoRelativo, bool modoAdmin)
        {
            string norm = NormalizarCaminhoGraficoGrande(caminhoRelativo);
            return modoAdmin
                ? SyncConfigService.ResolverCaminhoAdminNoDisco(pastaBase, norm, out _)
                : SyncConfigService.CombinarCaminhoRelativo(pastaBase, norm);
        }

        private static string ResolverDestinoGravacao(string pastaJogo, string caminhoRelativo, bool modoAdmin)
        {
            string norm = NormalizarCaminhoGraficoGrande(caminhoRelativo);
            if (!modoAdmin)
                return SyncConfigService.CombinarCaminhoRelativo(pastaJogo, norm);

            string destinoFinal = SyncConfigService.ResolverCaminhoAdminNoDisco(pastaJogo, norm, out bool estavaEmPrivado);

#if !STORE_BUILD
            if (!estavaEmPrivado &&
                !File.Exists(destinoFinal) &&
                SyncConfigService.ObterStatusServidorAdmin(pastaJogo).EhPublico)
            {
                var secoes = PublicoAdminService.LerSecoes(pastaJogo);
                if (SyncConfigService.EhItemPastaPlugins(norm))
                {
                    string relDentroPlugins = norm.Substring((AppConfig.PastaBepInEx + "/plugins/").Length);
                    if (!SyncConfigService.ArquivoConfirmadoParaPublico(relDentroPlugins, secoes.Plugins))
                        destinoFinal = Path.Combine(
                            SyncConfigService.CaminhoPastaModsPrivados(pastaJogo),
                            "plugins",
                            relDentroPlugins.Replace('/', Path.DirectorySeparatorChar));
                }
                else if (SyncConfigService.EhItemPastaPatchers(norm))
                {
                    string relDentroPatchers = norm.Substring((AppConfig.PastaBepInEx + "/patchers/").Length);
                    if (!SyncConfigService.ArquivoConfirmadoParaPublico(relDentroPatchers, secoes.Patchers))
                        destinoFinal = Path.Combine(
                            SyncConfigService.CaminhoPastaModsPrivados(pastaJogo),
                            "patchers",
                            relDentroPatchers.Replace('/', Path.DirectorySeparatorChar));
                }
            }
#endif

            return destinoFinal;
        }

        private static async Task BaixarArquivoComBytesAsync(
            string url,
            string destino,
            Action<int, long, long> aoProgresso)
        {
            var tcs = new TaskCompletionSource<bool>();

            using (var client = new WebClient
            {
                Encoding = Encoding.UTF8,
                CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore)
            })
            {
                client.Headers.Add("User-Agent", "RepoModManager/" + AppConfig.VersaoApp);
                var cronometro = Stopwatch.StartNew();

                client.DownloadProgressChanged += (s, e) =>
                {
                    if (cronometro.ElapsedMilliseconds < 250 && e.ProgressPercentage < 100)
                        return;
                    cronometro.Restart();

                    int pct = e.TotalBytesToReceive > 0
                        ? Math.Min(100, (int)Math.Round((e.BytesReceived * 100.0) / e.TotalBytesToReceive))
                        : 0;
                    aoProgresso?.Invoke(pct, e.BytesReceived, e.TotalBytesToReceive);
                };

                client.DownloadFileCompleted += (s, e) =>
                {
                    if (e.Error != null) tcs.TrySetException(e.Error);
                    else if (e.Cancelled) tcs.TrySetCanceled();
                    else tcs.TrySetResult(true);
                };

                client.DownloadFileAsync(new Uri(url), destino);
                await tcs.Task;
            }
        }

        private static string CalcularSha256Streaming(string caminhoArquivo)
        {
            using (var fs = new FileStream(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024))
            using (var sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(fs);
                var sb = new StringBuilder(64);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string ObterCaminhoCacheJson(string nomeRepo, string sha)
        {
            string repoLimpo = Regex.Replace(nomeRepo ?? "repo", @"[^a-zA-Z0-9_\-]", "_");
            string shaCurto = (sha ?? "").Length >= 12 ? sha.Substring(0, 12) : (sha ?? "");
            return Path.Combine(PastaCacheManifestos, $"{repoLimpo}_{shaCurto}.json");
        }

        private static void LimparCachesAntigos(string nomeRepo, string manter)
        {
            try
            {
                string repoLimpo = Regex.Replace(nomeRepo ?? "repo", @"[^a-zA-Z0-9_\-]", "_");
                foreach (string f in Directory.GetFiles(PastaCacheManifestos, $"{repoLimpo}_*.json"))
                {
                    if (!string.Equals(f, manter, StringComparison.OrdinalIgnoreCase))
                        try { File.Delete(f); } catch { }
                }
            }
            catch { }
        }

        private static string ObterString(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v) && v != null)
                return v.ToString();
            return null;
        }

        private static long ObterLong(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v) && v != null)
            {
                try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
                catch { }
            }
            return 0;
        }
    }
}
