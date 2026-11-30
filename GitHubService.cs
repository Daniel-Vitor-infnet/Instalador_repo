using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RepoModManager
{
    internal sealed class InfoCommitRemoto
    {
        public bool Sucesso { get; set; }
        public string CommitSha { get; set; }
        public string TreeSha { get; set; }
        public string CommitCurto { get; set; }
        public string Mensagem { get; set; }
        public DateTimeOffset DataLocal { get; set; }
        public string Erro { get; set; }
    }

    internal sealed class InfoInstaladorRemoto
    {
        public string Path { get; set; }
        public string FileName { get; set; }
        public string Sha { get; set; }
    }

    internal sealed class ResumoCommits
    {
        public bool Sucesso { get; set; }
        public int TotalCommits { get; set; }
        public List<string> Mensagens { get; set; } = new List<string>();
    }

    internal sealed class ResultadoArvore
    {
        public bool Sucesso { get; set; }
        public bool Truncada { get; set; }
        public InfoInstaladorRemoto Instalador { get; set; }
        public Dictionary<string, string> ArquivosMod { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class GitHubService
    {
        private static WebClient CriarWebClient()
        {
            var client = new WebClient
            {
                CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore)
            };
            client.Headers.Add("User-Agent", "RepoModManager/" + AppConfig.VersaoApp);
            return client;
        }

        public static string ObterUrlZipCommit(string commitSha, string repo = AppConfig.GitHubRepo)
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            return $"https://github.com/{AppConfig.GitHubUsuario}/{nomeRepo}/archive/{commitSha}.zip";
        }

        public static string ObterUrlArquivoRaw(string commitSha, string caminhoRelativo, string repo = AppConfig.GitHubRepo)
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string caminhoEscapado = string.Join("/", caminhoRelativo.Split('/').Select(Uri.EscapeDataString));
            return $"https://raw.githubusercontent.com/{AppConfig.GitHubUsuario}/{nomeRepo}/{commitSha}/{caminhoEscapado}";
        }

        public static async Task<InfoCommitRemoto> ConsultarUltimoCommitAsync(
            string repo = AppConfig.GitHubRepo,
            string branch = AppConfig.GitHubBranch)
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string nomeBranch = string.IsNullOrEmpty(branch) ? AppConfig.GitHubBranch : branch;

            return await Task.Run(() =>
            {
                try
                {
                    string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/commits/{nomeBranch}";
                    using (var client = CriarWebClient())
                    {
                        string json = client.DownloadString(url);
                        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var root = serializer.DeserializeObject(json) as Dictionary<string, object>;

                        string sha = ObterString(root, "sha");
                        var commitObj = ObterDict(root, "commit");
                        var treeObj = ObterDict(commitObj, "tree");
                        var committerObj = ObterDict(commitObj, "committer");

                        string treeSha = ObterString(treeObj, "sha");
                        string dataUtc = ObterString(committerObj, "date");
                        string msg = (ObterString(commitObj, "message") ?? "").Split('\n')[0].Trim();

                        if (string.IsNullOrEmpty(sha) || string.IsNullOrEmpty(treeSha))
                            return new InfoCommitRemoto { Sucesso = false, Erro = "Resposta incompleta do GitHub." };

                        DateTimeOffset dataLocal = DateTimeOffset.Parse(
                            dataUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToLocalTime();

                        return new InfoCommitRemoto
                        {
                            Sucesso = true,
                            CommitSha = sha,
                            TreeSha = treeSha,
                            CommitCurto = sha.Length >= 7 ? sha.Substring(0, 7) : sha,
                            Mensagem = msg,
                            DataLocal = dataLocal
                        };
                    }
                }
                catch (WebException ex)
                {
                    if (ex.Response is HttpWebResponse resp && (int)resp.StatusCode == 403)
                        return new InfoCommitRemoto { Sucesso = false, Erro = "Limite temporário de consultas do GitHub." };
                    if (ex.Response is HttpWebResponse resp404 && (int)resp404.StatusCode == 404)
                        return new InfoCommitRemoto { Sucesso = false, Erro = "Repositório ou branch não encontrados." };

                    return new InfoCommitRemoto { Sucesso = false, Erro = "Sem conexão com a internet." };
                }
                catch (Exception ex)
                {
                    return new InfoCommitRemoto { Sucesso = false, Erro = ex.Message };
                }
            });
        }

        public static async Task<ResumoCommits> ConsultarHistoricoCommitsAsync(
            string shaAntigo,
            string shaNovo,
            string repo = AppConfig.GitHubRepo)
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;

            return await Task.Run(() =>
            {
                var resumo = new ResumoCommits();
                try
                {
                    string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/compare/{shaAntigo}...{shaNovo}";
                    using (var client = CriarWebClient())
                    {
                        string json = client.DownloadString(url);
                        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                        object[] commits = ObterArray(root, "commits");

                        if (commits != null)
                        {
                            resumo.TotalCommits = commits.Length;
                            for (int i = commits.Length - 1; i >= 0; i--)
                            {
                                var item = commits[i] as Dictionary<string, object>;
                                var commitObj = ObterDict(item, "commit");
                                string msg = (ObterString(commitObj, "message") ?? "").Split('\n')[0].Trim();
                                if (!string.IsNullOrEmpty(msg))
                                    resumo.Mensagens.Add(msg);
                            }
                            resumo.Sucesso = true;
                        }
                    }
                }
                catch { }
                return resumo;
            });
        }

        public static async Task<ResultadoArvore> ConsultarArvoreGitHubAsync(
            string treeSha,
            string repo = AppConfig.GitHubRepo)
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;

            return await Task.Run(() =>
            {
                var resultado = new ResultadoArvore();
                InfoInstaladorRemoto exeNaPasta = null;
                InfoInstaladorRemoto exeNaRaiz = null;

                try
                {
                    string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/git/trees/{treeSha}?recursive=1";
                    using (var client = CriarWebClient())
                    {
                        string json = client.DownloadString(url);
                        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var root = serializer.DeserializeObject(json) as Dictionary<string, object>;

                        resultado.Truncada = ObterBool(root, "truncated");
                        object[] itens = ObterArray(root, "tree");
                        if (itens == null) return resultado;

                        foreach (object obj in itens)
                        {
                            var item = obj as Dictionary<string, object>;
                            if (!string.Equals(ObterString(item, "type"), "blob", StringComparison.OrdinalIgnoreCase))
                                continue;

                            string path = ObterString(item, "path");
                            string sha = ObterString(item, "sha");

                            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(sha)) continue;

                            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                string prefixoInstalador = AppConfig.PastaInstaladorRepo + "/";
                                if (path.StartsWith(prefixoInstalador, StringComparison.OrdinalIgnoreCase) && exeNaPasta == null)
                                {
                                    exeNaPasta = new InfoInstaladorRemoto
                                    {
                                        Path = path,
                                        FileName = path.Split('/').Last(),
                                        Sha = sha
                                    };
                                    continue;
                                }

                                if (path.IndexOf('/') < 0 && exeNaRaiz == null)
                                {
                                    exeNaRaiz = new InfoInstaladorRemoto
                                    {
                                        Path = path,
                                        FileName = path,
                                        Sha = sha
                                    };
                                    continue;
                                }
                            }

                            if (SyncConfigService.DeveIgnorarNoModpack(path)) continue;

                            resultado.ArquivosMod[path] = sha;
                        }

                        resultado.Instalador = exeNaPasta ?? exeNaRaiz;
                        resultado.Sucesso = resultado.ArquivosMod.Count > 0 || resultado.Instalador != null;
                    }
                }
                catch { }
                return resultado;
            });
        }

        public static async Task<byte[]> BaixarArquivoRawAsync(
            string commitSha,
            string caminhoRelativo,
            string repo = AppConfig.GitHubRepo)
        {
            string url = ObterUrlArquivoRaw(commitSha, caminhoRelativo, repo);
            using (var client = CriarWebClient())
            {
                return await client.DownloadDataTaskAsync(new Uri(url));
            }
        }

        public static async Task BaixarArquivoAsync(string url, string destino, Action<int, bool> aoProgresso)
        {
            var tcs = new TaskCompletionSource<bool>();

            using (var client = CriarWebClient())
            {
                var cronometro = Stopwatch.StartNew();

                client.DownloadProgressChanged += (s, e) =>
                {
                    if (cronometro.ElapsedMilliseconds < 150 && e.ProgressPercentage < 100)
                        return;
                    cronometro.Restart();

                    if (e.TotalBytesToReceive > 0)
                        aoProgresso?.Invoke(Math.Min(100, e.ProgressPercentage), false);
                    else
                        aoProgresso?.Invoke(0, true);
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

        // ============================================================
        // AUXILIARES JSON (SEM LIBS EXTERNAS)
        // ============================================================
        private static Dictionary<string, object> ObterDict(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v))
                return v as Dictionary<string, object>;
            return null;
        }

        private static string ObterString(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v) && v != null)
                return v.ToString();
            return null;
        }

        private static object[] ObterArray(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v))
                return v as object[];
            return null;
        }

        private static bool ObterBool(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v) && v is bool b)
                return b;
            return false;
        }
    }
}