using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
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
        public bool DataConfiavel { get; set; }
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
        public bool AtingiuLimiteApi { get; set; }
        public bool VeioDoCacheOuZip { get; set; }
        public InfoInstaladorRemoto Instalador { get; set; }
        public string LargeFilesJsonSha { get; set; }
        public Dictionary<string, string> ArquivosMod { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    internal static class GitHubService
    {
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, string> CacheZipPorChave = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, InfoCommitRemoto> CacheCommitDetalhePorSha = new Dictionary<string, InfoCommitRemoto>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, InfoCommitRemoto> CacheCommitModpackPorChave = new Dictionary<string, InfoCommitRemoto>(StringComparer.OrdinalIgnoreCase);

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

        public static void InvalidarCacheCommits()
        {
            lock (CacheLock)
            {
                CacheCommitDetalhePorSha.Clear();
                CacheCommitModpackPorChave.Clear();
            }
        }

        public static void LimparZipsTemporariosAntigos()
        {
            try
            {
                string tempDir = Path.GetTempPath();
                foreach (string f in Directory.GetFiles(tempDir, "repomodmgr_zip_*.zip"))
                {
                    try { File.Delete(f); } catch { }
                }
                foreach (string f in Directory.GetFiles(tempDir, "repomodmgr_zip_*.part"))
                {
                    try { File.Delete(f); } catch { }
                }
                foreach (string f in Directory.GetFiles(tempDir, "repo_*_*.zip"))
                {
                    try
                    {
                        if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalMinutes > 30)
                            File.Delete(f);
                    }
                    catch { }
                }
            }
            catch { }
        }

        // ============================================================
        // 1. CONSULTA DE ÚLTIMO COMMIT (1 pedido leve info/refs + cache por SHA)
        // ============================================================
        public static async Task<InfoCommitRemoto> ConsultarUltimoCommitAsync(
            string repo = AppConfig.GitHubRepo,
            string branch = AppConfig.GitHubBranch,
            CancellationToken ct = default(CancellationToken))
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string nomeBranch = string.IsNullOrEmpty(branch) ? AppConfig.GitHubBranch : branch;

            // 1) Git Smart HTTP info/refs (~200 bytes, sempre em tempo real e 0 cota na API REST)
            var viaGitRefs = await TentarConsultarCommitViaInfoRefsAsync(nomeRepo, nomeBranch, ct).ConfigureAwait(false);
            if (viaGitRefs != null && viaGitRefs.Sucesso)
            {
                string chaveSha = nomeRepo + "|" + viaGitRefs.CommitSha;
                lock (CacheLock)
                {
                    if (CacheCommitDetalhePorSha.TryGetValue(chaveSha, out var cached) && cached.Sucesso && cached.DataConfiavel)
                        return cached;
                }

                // Busca metadados (mensagem + data exata) apenas 1 vez por commit SHA novo
                var viaAtom = await TentarConsultarCommitViaAtomAsync(nomeRepo, nomeBranch, ct).ConfigureAwait(false);
                if (viaAtom != null && viaAtom.Sucesso &&
                    string.Equals(viaAtom.CommitSha, viaGitRefs.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    lock (CacheLock) { CacheCommitDetalhePorSha[chaveSha] = viaAtom; }
                    return viaAtom;
                }

                var viaApi = await ConsultarCommitViaApiRestAsync(nomeRepo, nomeBranch, ct).ConfigureAwait(false);
                if (viaApi != null && viaApi.Sucesso &&
                    string.Equals(viaApi.CommitSha, viaGitRefs.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    lock (CacheLock) { CacheCommitDetalhePorSha[chaveSha] = viaApi; }
                    return viaApi;
                }

                return viaGitRefs;
            }

            // 2) Fallback: Feed Atom
            var atomFallback = await TentarConsultarCommitViaAtomAsync(nomeRepo, nomeBranch, ct).ConfigureAwait(false);
            if (atomFallback != null && atomFallback.Sucesso)
            {
                lock (CacheLock) { CacheCommitDetalhePorSha[nomeRepo + "|" + atomFallback.CommitSha] = atomFallback; }
                return atomFallback;
            }

            // 3) Fallback final: API REST
            var apiFallback = await ConsultarCommitViaApiRestAsync(nomeRepo, nomeBranch, ct).ConfigureAwait(false);
            if (apiFallback != null && apiFallback.Sucesso)
            {
                lock (CacheLock) { CacheCommitDetalhePorSha[nomeRepo + "|" + apiFallback.CommitSha] = apiFallback; }
            }
            return apiFallback;
        }

        // Consulta a data real do ultimo commit que alterou o MODPACK (BepInEx ou large_files.json),
        // ignorando commits apenas de .exe, Instalador/, PRIVACIDADE.md, README.md etc.
        public static async Task<InfoCommitRemoto> ConsultarUltimoCommitModpackAsync(
            string repo,
            string branch,
            string headCommitSha,
            CancellationToken ct = default(CancellationToken))
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string nomeBranch = string.IsNullOrEmpty(branch) ? AppConfig.GitHubBranch : branch;
            string chaveCache = !string.IsNullOrEmpty(headCommitSha) ? (nomeRepo + "|" + headCommitSha) : null;

            if (chaveCache != null)
            {
                lock (CacheLock)
                {
                    if (CacheCommitModpackPorChave.TryGetValue(chaveCache, out var cached))
                        return cached;
                }
            }

            string[] caminhosModpack = { AppConfig.PastaBepInEx, AppConfig.ArquivoManifestoGrandes };
            InfoCommitRemoto maisRecente = null;

            foreach (string caminho in caminhosModpack)
            {
                InfoCommitRemoto atual = await TentarConsultarCommitCaminhoViaAtomAsync(nomeRepo, nomeBranch, caminho, ct).ConfigureAwait(false);
                if ((atual == null || !atual.DataConfiavel) &&
                    string.Equals(caminho, AppConfig.PastaBepInEx, StringComparison.OrdinalIgnoreCase))
                {
                    atual = await TentarConsultarCommitCaminhoViaApiRestAsync(nomeRepo, nomeBranch, caminho, ct).ConfigureAwait(false);
                }

                if (atual != null && atual.Sucesso && atual.DataConfiavel)
                {
                    if (maisRecente == null || atual.DataLocal.ToUniversalTime() > maisRecente.DataLocal.ToUniversalTime())
                        maisRecente = atual;
                }
            }

            var resultado = maisRecente ?? new InfoCommitRemoto { Sucesso = false, DataConfiavel = false };

            if (chaveCache != null && resultado.Sucesso && resultado.DataConfiavel)
            {
                lock (CacheLock)
                {
                    CacheCommitModpackPorChave[chaveCache] = resultado;
                }
            }

            return resultado;
        }

        private static async Task<InfoCommitRemoto> TentarConsultarCommitCaminhoViaAtomAsync(
            string nomeRepo, string nomeBranch, string caminho, CancellationToken ct)
        {
            try
            {
                string caminhoEscapado = string.Join("/", caminho.Split('/').Select(Uri.EscapeDataString));
                string url = $"https://github.com/{AppConfig.GitHubUsuario}/{nomeRepo}/commits/{nomeBranch}/{caminhoEscapado}.atom";
                string xml = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 18, maxRetries: 2, cancellationToken: ct).ConfigureAwait(false);
                var entradas = ExtrairEntradasAtom(xml);
                if (entradas.Count == 0 || string.IsNullOrEmpty(entradas[0].Sha) || !entradas[0].DataConfiavel)
                    return null;

                var e = entradas[0];
                return new InfoCommitRemoto
                {
                    Sucesso = true,
                    CommitSha = e.Sha,
                    TreeSha = e.Sha,
                    CommitCurto = e.Sha.Length >= 7 ? e.Sha.Substring(0, 7) : e.Sha,
                    Mensagem = e.Titulo ?? "",
                    DataLocal = e.DataLocal,
                    DataConfiavel = true
                };
            }
            catch { return null; }
        }

        private static async Task<InfoCommitRemoto> TentarConsultarCommitCaminhoViaApiRestAsync(
            string nomeRepo, string nomeBranch, string caminho, CancellationToken ct)
        {
            try
            {
                string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/commits?sha={Uri.EscapeDataString(nomeBranch)}&path={Uri.EscapeDataString(caminho)}&per_page=1";
                string json = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 18, maxRetries: 1, cancellationToken: ct).ConfigureAwait(false);
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var arr = serializer.DeserializeObject(json) as object[];
                if (arr == null || arr.Length == 0) return null;

                var root = arr[0] as Dictionary<string, object>;
                string sha = ObterString(root, "sha");
                var commitObj = ObterDict(root, "commit");
                var committerObj = ObterDict(commitObj, "committer");
                string dataUtc = ObterString(committerObj, "date");
                if (string.IsNullOrEmpty(sha) || string.IsNullOrEmpty(dataUtc)) return null;

                DateTimeOffset dataLocal = DateTimeOffset.Parse(
                    dataUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToLocalTime();

                return new InfoCommitRemoto
                {
                    Sucesso = true,
                    CommitSha = sha,
                    TreeSha = sha,
                    CommitCurto = sha.Length >= 7 ? sha.Substring(0, 7) : sha,
                    Mensagem = (ObterString(commitObj, "message") ?? "").Split('\n')[0].Trim(),
                    DataLocal = dataLocal,
                    DataConfiavel = true
                };
            }
            catch { return null; }
        }

#if !STORE_BUILD
        // Lê TODOS os arquivos da raiz, pastas e subpastas do repositório (ignora apenas .git e .exe)
        public static async Task<Dictionary<string, string>> ConsultarArvoreCompletaRepoAsync(
            string commitSha,
            string repo,
            Action<string> aoAvisoFallback = null,
            Action<int, bool> aoProgressoZip = null,
            CancellationToken ct = default(CancellationToken))
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;

            try
            {
                string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/git/trees/{commitSha}?recursive=1";
                string json = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 25, maxRetries: 2, cancellationToken: ct).ConfigureAwait(false);
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                if (!ObterBool(root, "truncated"))
                {
                    object[] itens = ObterArray(root, "tree");
                    if (itens != null)
                    {
                        var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        foreach (object obj in itens)
                        {
                            var item = obj as Dictionary<string, object>;
                            if (!string.Equals(ObterString(item, "type"), "blob", StringComparison.OrdinalIgnoreCase))
                                continue;

                            string path = (ObterString(item, "path") ?? "").Replace('\\', '/').TrimStart('/');
                            string sha = ObterString(item, "sha");
                            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(sha)) continue;
                            if (RepoPromotionService.DeveIgnorarNaPromocaoGit(path)) continue;

                            mapa[path] = sha;
                        }
                        if (mapa.Count > 0)
                            return mapa;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { }

            aoAvisoFallback?.Invoke("API do GitHub indisponível/truncada; lendo árvore completa via ZIP direto...");
            string zipCache = ObterCaminhoZipCache(nomeRepo, commitSha);
            if (!File.Exists(zipCache) || new FileInfo(zipCache).Length < 256)
            {
                LimparZipsCacheAntigos(nomeRepo, zipCache);
                await BaixarArquivoAsync(ObterUrlZipCommit(commitSha, nomeRepo), zipCache, aoProgressoZip, ct).ConfigureAwait(false);
            }

            lock (CacheLock) { CacheZipPorChave[nomeRepo + "|" + commitSha] = zipCache; }

            return await Task.Run(() =>
            {
                var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                using (ZipArchive archive = ZipFile.OpenRead(zipCache))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                        if (string.IsNullOrEmpty(rel)) continue;
                        rel = rel.Replace('\\', '/').TrimStart('/');
                        if (RepoPromotionService.DeveIgnorarNaPromocaoGit(rel)) continue;

                        using (var stream = entry.Open())
                        {
                            string sha = GameStorageService.CalcularGitBlobSha1(stream, entry.Length);
                            if (!string.IsNullOrEmpty(sha))
                                mapa[rel] = sha;
                        }
                    }
                }
                return mapa;
            }, ct).ConfigureAwait(false);
        }
#endif

        private static async Task<InfoCommitRemoto> TentarConsultarCommitViaAtomAsync(
            string nomeRepo, string nomeBranch, CancellationToken ct)
        {
            try
            {
                string url = $"https://github.com/{AppConfig.GitHubUsuario}/{nomeRepo}/commits/{nomeBranch}.atom";
                string xml = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 18, maxRetries: 2, cancellationToken: ct).ConfigureAwait(false);
                var entradas = ExtrairEntradasAtom(xml);
                if (entradas.Count == 0 || string.IsNullOrEmpty(entradas[0].Sha))
                    return null;

                var maisRecente = entradas[0];
                return new InfoCommitRemoto
                {
                    Sucesso = true,
                    CommitSha = maisRecente.Sha,
                    TreeSha = maisRecente.Sha,
                    CommitCurto = maisRecente.Sha.Length >= 7 ? maisRecente.Sha.Substring(0, 7) : maisRecente.Sha,
                    Mensagem = maisRecente.Titulo ?? "",
                    DataLocal = maisRecente.DataLocal,
                    DataConfiavel = maisRecente.DataConfiavel
                };
            }
            catch { return null; }
        }

        private static async Task<InfoCommitRemoto> TentarConsultarCommitViaInfoRefsAsync(
            string nomeRepo, string nomeBranch, CancellationToken ct)
        {
            try
            {
                string url = $"https://github.com/{AppConfig.GitHubUsuario}/{nomeRepo}.git/info/refs?service=git-upload-pack";
                string texto = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 15, maxRetries: 2, userAgentOverride: "git/2.40.0", cancellationToken: ct).ConfigureAwait(false);
                string refAlvo = "refs/heads/" + nomeBranch;

                var m = Regex.Match(
                    texto,
                    @"([0-9a-f]{40})\s+" + Regex.Escape(refAlvo) + @"(?:\0|\r|\n|$)",
                    RegexOptions.IgnoreCase);

                if (!m.Success)
                {
                    m = Regex.Match(
                        texto,
                        @"([0-9a-f]{40})\s+HEAD(?:\0|\r|\n|\s)",
                        RegexOptions.IgnoreCase);
                }

                if (!m.Success)
                    return null;

                string sha = m.Groups[1].Value.ToLowerInvariant();
                return new InfoCommitRemoto
                {
                    Sucesso = true,
                    CommitSha = sha,
                    TreeSha = sha,
                    CommitCurto = sha.Substring(0, 7),
                    Mensagem = "Última atualização do repositório",
                    DataLocal = DateTimeOffset.Now,
                    DataConfiavel = false
                };
            }
            catch { return null; }
        }

        private static async Task<InfoCommitRemoto> ConsultarCommitViaApiRestAsync(
            string nomeRepo, string nomeBranch, CancellationToken ct)
        {
            try
            {
                string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/commits/{nomeBranch}";
                string json = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 20, maxRetries: 1, cancellationToken: ct).ConfigureAwait(false);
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
                    DataLocal = dataLocal,
                    DataConfiavel = true
                };
            }
            catch (HttpRequestException ex)
            {
                if (ex.Message.IndexOf("403", StringComparison.OrdinalIgnoreCase) >= 0)
                    return new InfoCommitRemoto { Sucesso = false, Erro = "Limite temporário de consultas do GitHub." };
                if (ex.Message.IndexOf("404", StringComparison.OrdinalIgnoreCase) >= 0)
                    return new InfoCommitRemoto { Sucesso = false, Erro = "Repositório ou branch não encontrados." };
                return new InfoCommitRemoto { Sucesso = false, Erro = "Sem conexão com a internet." };
            }
            catch (Exception ex)
            {
                return new InfoCommitRemoto { Sucesso = false, Erro = ex.Message };
            }
        }

        // ============================================================
        // 2. HISTÓRICO DE COMMITS (PRIORIZA FEED ATOM — 0 CHAMADAS API)
        // ============================================================
        public static async Task<ResumoCommits> ConsultarHistoricoCommitsAsync(
            string shaAntigo,
            string shaNovo,
            string repo = AppConfig.GitHubRepo,
            string branch = AppConfig.GitHubBranch,
            CancellationToken ct = default(CancellationToken))
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string nomeBranch = string.IsNullOrEmpty(branch) ? AppConfig.GitHubBranch : branch;
            var resumo = new ResumoCommits();

            try
            {
                string urlAtom = $"https://github.com/{AppConfig.GitHubUsuario}/{nomeRepo}/commits/{nomeBranch}.atom";
                string xml = await HttpDownloadService.GetStringAsync(urlAtom, timeoutSeconds: 18, maxRetries: 1, cancellationToken: ct).ConfigureAwait(false);
                var entradas = ExtrairEntradasAtom(xml);
                if (entradas.Count > 0)
                {
                    bool encontrouAntigo = false;
                    foreach (var e in entradas)
                    {
                        if (!string.IsNullOrEmpty(shaAntigo) &&
                            string.Equals(e.Sha, shaAntigo, StringComparison.OrdinalIgnoreCase))
                        {
                            encontrouAntigo = true;
                            break;
                        }

                        if (!string.IsNullOrEmpty(e.Titulo))
                            resumo.Mensagens.Add(e.Titulo);
                    }

                    if (encontrouAntigo && resumo.Mensagens.Count > 0)
                    {
                        resumo.TotalCommits = resumo.Mensagens.Count;
                        resumo.Sucesso = true;
                        return resumo;
                    }
                }
            }
            catch { }

            resumo.Mensagens.Clear();
            try
            {
                string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/compare/{shaAntigo}...{shaNovo}";
                string json = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 18, maxRetries: 1, cancellationToken: ct).ConfigureAwait(false);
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
            catch { }
            return resumo;
        }

        // ============================================================
        // 3. CONSULTA DE ÁRVORE DE ARQUIVOS:
        //    Cache local por CommitSha -> API git/trees -> Fallback ZIP direto!
        // ============================================================
        public static async Task<ResultadoArvore> ConsultarArvoreGitHubAsync(
            string treeOuCommitSha,
            string repo = AppConfig.GitHubRepo,
            bool permitirFallbackZip = true,
            Action<string> aoAvisoFallback = null,
            Action<int, bool> aoProgressoZip = null,
            CancellationToken ct = default(CancellationToken))
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;

            var doCache = TentarLerArvoreDoCache(nomeRepo, treeOuCommitSha);
            if (doCache != null && doCache.Sucesso)
                return doCache;

            var viaApi = await ConsultarArvoreViaApiRestAsync(treeOuCommitSha, nomeRepo, ct).ConfigureAwait(false);
            if (viaApi.Sucesso)
            {
                SalvarArvoreNoCache(nomeRepo, treeOuCommitSha, viaApi);
                return viaApi;
            }

            if (permitirFallbackZip && !string.IsNullOrEmpty(treeOuCommitSha))
            {
                aoAvisoFallback?.Invoke("API do GitHub no limite temporário; obtendo arquivos pelo modo direto (sem limite)...");
                var viaZip = await ConstruirArvoreViaZipDiretoAsync(treeOuCommitSha, nomeRepo, aoProgressoZip, ct).ConfigureAwait(false);
                if (viaZip != null && viaZip.Sucesso)
                {
                    SalvarArvoreNoCache(nomeRepo, treeOuCommitSha, viaZip);
                    return viaZip;
                }
            }

            return viaApi;
        }

        private static async Task<ResultadoArvore> ConsultarArvoreViaApiRestAsync(
            string treeOuCommitSha, string nomeRepo, CancellationToken ct)
        {
            var resultado = new ResultadoArvore();
            InfoInstaladorRemoto exeNaPasta = null;
            InfoInstaladorRemoto exeNaRaiz = null;
            string largeFilesJsonSha = null;

            try
            {
                string url = $"https://api.github.com/repos/{AppConfig.GitHubUsuario}/{nomeRepo}/git/trees/{treeOuCommitSha}?recursive=1";
                string json = await HttpDownloadService.GetStringAsync(url, timeoutSeconds: 25, maxRetries: 1, cancellationToken: ct).ConfigureAwait(false);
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

                    RegistrarItemNaArvore(path, sha, resultado.ArquivosMod, ref exeNaPasta, ref exeNaRaiz, ref largeFilesJsonSha);
                }

                resultado.Instalador = exeNaPasta ?? exeNaRaiz;
                resultado.LargeFilesJsonSha = largeFilesJsonSha;
                resultado.Sucesso = resultado.ArquivosMod.Count > 0 || resultado.Instalador != null;
            }
            catch (HttpRequestException ex)
            {
                if (ex.Message.IndexOf("403", StringComparison.OrdinalIgnoreCase) >= 0)
                    resultado.AtingiuLimiteApi = true;
            }
            catch (OperationCanceledException) { throw; }
            catch { }

            return resultado;
        }

        private static async Task<ResultadoArvore> ConstruirArvoreViaZipDiretoAsync(
            string commitSha,
            string nomeRepo,
            Action<int, bool> aoProgressoZip,
            CancellationToken ct)
        {
            string chave = nomeRepo + "|" + commitSha;
            string zipCache = ObterCaminhoZipCache(nomeRepo, commitSha);

            try
            {
                if (!File.Exists(zipCache) || new FileInfo(zipCache).Length < 256)
                {
                    LimparZipsCacheAntigos(nomeRepo, zipCache);
                    string urlZip = ObterUrlZipCommit(commitSha, nomeRepo);
                    await BaixarArquivoAsync(urlZip, zipCache, aoProgressoZip, ct).ConfigureAwait(false);
                }

                lock (CacheLock)
                {
                    CacheZipPorChave[chave] = zipCache;
                }

                return await Task.Run(() => LerArvoreDeZipLocal(zipCache), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                try { if (File.Exists(zipCache)) File.Delete(zipCache); } catch { }
                return null;
            }
        }

        private static ResultadoArvore LerArvoreDeZipLocal(string caminhoZip)
        {
            var resultado = new ResultadoArvore { VeioDoCacheOuZip = true };
            InfoInstaladorRemoto exeNaPasta = null;
            InfoInstaladorRemoto exeNaRaiz = null;
            string largeFilesJsonSha = null;

            using (ZipArchive archive = ZipFile.OpenRead(caminhoZip))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                        continue;

                    string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                    if (string.IsNullOrEmpty(rel))
                        continue;

                    bool ehLargeJson = rel.Equals(AppConfig.ArquivoManifestoGrandes, StringComparison.OrdinalIgnoreCase);
#if STORE_BUILD
                    if (!ehLargeJson && SyncConfigService.DeveIgnorarNoModpack(rel))
                        continue;
#else
                    bool ehCandidatoExe = rel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        (rel.IndexOf('/') < 0 || rel.StartsWith(AppConfig.PastaInstaladorRepo + "/", StringComparison.OrdinalIgnoreCase));

                    if (!ehCandidatoExe && !ehLargeJson && SyncConfigService.DeveIgnorarNoModpack(rel))
                        continue;
#endif

                    string sha;
                    using (var stream = entry.Open())
                        sha = GameStorageService.CalcularGitBlobSha1(stream, entry.Length);
                    if (string.IsNullOrEmpty(sha))
                        continue;

                    RegistrarItemNaArvore(rel, sha, resultado.ArquivosMod, ref exeNaPasta, ref exeNaRaiz, ref largeFilesJsonSha);
                }
            }

            resultado.Instalador = exeNaPasta ?? exeNaRaiz;
            resultado.LargeFilesJsonSha = largeFilesJsonSha;
            resultado.Sucesso = resultado.ArquivosMod.Count > 0 || resultado.Instalador != null;
            return resultado;
        }

        private static bool RegistrarItemNaArvore(
            string path,
            string sha,
            Dictionary<string, string> arquivosMod,
            ref InfoInstaladorRemoto exeNaPasta,
            ref InfoInstaladorRemoto exeNaRaiz,
            ref string largeFilesJsonSha)
        {
            if (path.Equals(AppConfig.ArquivoManifestoGrandes, StringComparison.OrdinalIgnoreCase))
            {
                largeFilesJsonSha = sha;
                return true;
            }
#if !STORE_BUILD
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
                    return true;
                }

                if (path.IndexOf('/') < 0 && exeNaRaiz == null)
                {
                    exeNaRaiz = new InfoInstaladorRemoto
                    {
                        Path = path,
                        FileName = path,
                        Sha = sha
                    };
                    return true;
                }
            }
#endif

            if (SyncConfigService.DeveIgnorarNoModpack(path))
                return true;

            arquivosMod[path] = sha;
            return false;
        }

        // ============================================================
        // 4. CHECAGEM DIRETA DO INSTALADOR VIA RAW (0 API CALLS)
        // ============================================================
#if !STORE_BUILD
        public static async Task<InfoInstaladorRemoto> ConsultarInstaladorDiretoRawAsync(
            string commitSha,
            string repo = AppConfig.GitHubRepo,
            CancellationToken ct = default(CancellationToken))
        {
            if (string.IsNullOrEmpty(commitSha))
                return null;

            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string[] candidatos =
            {
                AppConfig.PastaInstaladorRepo + "/RepoModManager.exe",
                "RepoModManager.exe"
            };

            foreach (string rel in candidatos)
            {
                try
                {
                    byte[] bytes = await BaixarArquivoRawAsync(commitSha, rel, nomeRepo, ct).ConfigureAwait(false);
                    if (bytes != null && bytes.Length >= 4096 && bytes[0] == 0x4D && bytes[1] == 0x5A)
                    {
                        return new InfoInstaladorRemoto
                        {
                            Path = rel,
                            FileName = rel.Split('/').Last(),
                            Sha = GameStorageService.CalcularGitBlobSha1(bytes)
                        };
                    }
                }
                catch { }
            }

            return null;
        }
#endif

        // ============================================================
        // 5. DOWNLOAD UNIFICADO VIA HttpDownloadService
        // ============================================================
        public static async Task<byte[]> BaixarArquivoRawAsync(
            string commitSha,
            string caminhoRelativo,
            string repo = AppConfig.GitHubRepo,
            CancellationToken ct = default(CancellationToken))
        {
            string url = ObterUrlArquivoRaw(commitSha, caminhoRelativo, repo);
            return await HttpDownloadService.GetBytesAsync(url, timeoutSeconds: 35, maxRetries: 3, cancellationToken: ct).ConfigureAwait(false);
        }

        public static async Task ObterOuBaixarZipCommitAsync(
            string commitSha,
            string repo,
            string destino,
            Action<int, bool> aoProgresso,
            CancellationToken ct = default(CancellationToken))
        {
            await ObterOuBaixarZipCommitComTelemetriaAsync(
                commitSha,
                repo,
                destino,
                (pct, ind, rec, tot, bps) => aoProgresso?.Invoke(pct, ind),
                ct).ConfigureAwait(false);
        }

        public static async Task ObterOuBaixarZipCommitComTelemetriaAsync(
            string commitSha,
            string repo,
            string destino,
            Action<int, bool, long, long, double> aoProgresso,
            CancellationToken ct = default(CancellationToken))
        {
            string nomeRepo = string.IsNullOrEmpty(repo) ? AppConfig.GitHubRepo : repo;
            string chave = nomeRepo + "|" + commitSha;
            string emCache = null;

            lock (CacheLock)
            {
                CacheZipPorChave.TryGetValue(chave, out emCache);
            }

            if (string.IsNullOrEmpty(emCache))
            {
                string candidato = ObterCaminhoZipCache(nomeRepo, commitSha);
                if (File.Exists(candidato) && new FileInfo(candidato).Length >= 256)
                    emCache = candidato;
            }

            if (!string.IsNullOrEmpty(emCache) && File.Exists(emCache))
            {
                long tam = new FileInfo(emCache).Length;
                aoProgresso?.Invoke(100, false, tam, tam, 0);
                await Task.Run(() => File.Copy(emCache, destino, true), ct).ConfigureAwait(false);
                return;
            }

            string urlZip = ObterUrlZipCommit(commitSha, nomeRepo);
            await BaixarArquivoComTelemetriaAsync(urlZip, destino, aoProgresso, ct).ConfigureAwait(false);
        }

        public static async Task BaixarArquivoComTelemetriaAsync(
            string url,
            string destino,
            Action<int, bool, long, long, double> aoProgresso,
            CancellationToken ct = default(CancellationToken))
        {
            await HttpDownloadService.DownloadFileAsync(
                url,
                destino,
                info => aoProgresso?.Invoke(info.Percent, info.Indeterminate, info.BytesReceived, info.TotalBytes, info.BytesPerSecond),
                idleTimeoutSeconds: 45,
                maxRetries: 3,
                cancellationToken: ct).ConfigureAwait(false);
        }

        public static async Task BaixarArquivoAsync(
            string url,
            string destino,
            Action<int, bool> aoProgresso,
            CancellationToken ct = default(CancellationToken))
        {
            await HttpDownloadService.DownloadFileAsync(
                url,
                destino,
                info => aoProgresso?.Invoke(info.Percent, info.Indeterminate),
                idleTimeoutSeconds: 45,
                maxRetries: 3,
                cancellationToken: ct).ConfigureAwait(false);
        }

        // ============================================================
        // CACHE PERSISTENTE DE ÁRVORE EM DISCO (POR REPO + COMMIT SHA)
        // ============================================================
        private static string PastaCacheArvores => Path.Combine(AppConfig.PastaDadosAppLocal, "cache_arvores");

        private static string ObterCaminhoCacheArvore(string nomeRepo, string sha)
        {
            string repoLimpo = Regex.Replace(nomeRepo ?? "repo", @"[^a-zA-Z0-9_\-]", "_");
            string shaCurto = (sha ?? "").Length >= 12 ? sha.Substring(0, 12) : (sha ?? "");
            return Path.Combine(PastaCacheArvores, $"{repoLimpo}_{shaCurto}.txt");
        }

        private static string ObterCaminhoZipCache(string nomeRepo, string sha)
        {
            string repoLimpo = Regex.Replace(nomeRepo ?? "repo", @"[^a-zA-Z0-9_\-]", "_");
            string shaCurto = (sha ?? "").Length >= 12 ? sha.Substring(0, 12) : (sha ?? "");
            return Path.Combine(Path.GetTempPath(), $"repomodmgr_zip_{repoLimpo}_{shaCurto}.zip");
        }

        private static void LimparZipsCacheAntigos(string nomeRepo, string manterCaminho)
        {
            try
            {
                string repoLimpo = Regex.Replace(nomeRepo ?? "repo", @"[^a-zA-Z0-9_\-]", "_");
                foreach (string f in Directory.GetFiles(Path.GetTempPath(), $"repomodmgr_zip_{repoLimpo}_*.zip"))
                {
                    if (!string.Equals(f, manterCaminho, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(f); } catch { }
                    }
                }
            }
            catch { }
        }

        private static ResultadoArvore TentarLerArvoreDoCache(string nomeRepo, string sha)
        {
            if (string.IsNullOrEmpty(sha)) return null;

            try
            {
                string caminho = ObterCaminhoCacheArvore(nomeRepo, sha);
                if (!File.Exists(caminho)) return null;

                var resultado = new ResultadoArvore { VeioDoCacheOuZip = true };
                bool formatoV4 = false;
                foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
                {
                    if (string.IsNullOrWhiteSpace(linha)) continue;
                    if (linha == "V4") { formatoV4 = true; continue; }
                    if (linha.StartsWith("LARGEJSON|", StringComparison.Ordinal))
                    {
                        resultado.LargeFilesJsonSha = linha.Substring("LARGEJSON|".Length).Trim();
                        continue;
                    }

#if !STORE_BUILD
                    if (linha.StartsWith("EXE|", StringComparison.Ordinal))
                    {
                        string[] p = linha.Split('|');
                        if (p.Length >= 4)
                        {
                            resultado.Instalador = new InfoInstaladorRemoto
                            {
                                Path = p[1],
                                FileName = p[2],
                                Sha = p[3]
                            };
                        }
                    }
                    else
#endif
                    if (linha.StartsWith("FILE|", StringComparison.Ordinal))
                    {
                        string[] p = linha.Split('|');
                        if (p.Length >= 3 && !string.IsNullOrEmpty(p[1]) && !string.IsNullOrEmpty(p[2]) &&
                            !SyncConfigService.DeveIgnorarNoModpack(p[1]))
                            resultado.ArquivosMod[p[1]] = p[2];
                    }
                }

                if (!formatoV4) return null;
                resultado.Sucesso = resultado.ArquivosMod.Count > 0 || resultado.Instalador != null;
                return resultado.Sucesso ? resultado : null;
            }
            catch
            {
                return null;
            }
        }

        private static void SalvarArvoreNoCache(string nomeRepo, string sha, ResultadoArvore arvore)
        {
            if (arvore == null || !arvore.Sucesso || string.IsNullOrEmpty(sha))
                return;

            try
            {
                Directory.CreateDirectory(PastaCacheArvores);
                string caminho = ObterCaminhoCacheArvore(nomeRepo, sha);

                string repoLimpo = Regex.Replace(nomeRepo ?? "repo", @"[^a-zA-Z0-9_\-]", "_");
                foreach (string antigo in Directory.GetFiles(PastaCacheArvores, $"{repoLimpo}_*.txt"))
                {
                    if (!string.Equals(antigo, caminho, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(antigo); } catch { }
                    }
                }

                var linhas = new List<string>(arvore.ArquivosMod.Count + 4);
                linhas.Add("V4");
                if (!string.IsNullOrEmpty(arvore.LargeFilesJsonSha))
                    linhas.Add("LARGEJSON|" + arvore.LargeFilesJsonSha);
#if !STORE_BUILD
                if (arvore.Instalador != null)
                {
                    linhas.Add($"EXE|{arvore.Instalador.Path}|{arvore.Instalador.FileName}|{arvore.Instalador.Sha}");
                }
#endif

                foreach (var kv in arvore.ArquivosMod)
                {
                    linhas.Add($"FILE|{kv.Key}|{kv.Value}");
                }

                File.WriteAllLines(caminho, linhas, AppConfig.Utf8SemBom);
            }
            catch { }
        }

        // ============================================================
        // PARSER LEVE DO FEED ATOM DO GITHUB
        // ============================================================
        private sealed class EntradaAtom
        {
            public string Sha;
            public string Titulo;
            public DateTimeOffset DataLocal;
            public bool DataConfiavel;
        }

        private static List<EntradaAtom> ExtrairEntradasAtom(string xml)
        {
            var lista = new List<EntradaAtom>();
            if (string.IsNullOrEmpty(xml)) return lista;

            var matches = Regex.Matches(xml, @"<entry\b[^>]*>(.*?)</entry>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            foreach (Match m in matches)
            {
                string bloco = m.Groups[1].Value;

                var mSha = Regex.Match(bloco, @"Commit/([0-9a-f]{40})", RegexOptions.IgnoreCase);
                if (!mSha.Success)
                    mSha = Regex.Match(bloco, @"/commit/([0-9a-f]{40})", RegexOptions.IgnoreCase);
                if (!mSha.Success) continue;

                var mTitle = Regex.Match(bloco, @"<title[^>]*>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                var mUpdated = Regex.Match(bloco, @"<updated[^>]*>(.*?)</updated>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

                string titulo = mTitle.Success ? DecodificarXml(mTitle.Groups[1].Value).Trim() : "";
                DateTimeOffset dataLocal = DateTimeOffset.Now;
                bool dataConfiavel = false;
                if (mUpdated.Success && DateTimeOffset.TryParse(
                    mUpdated.Groups[1].Value.Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,
                    out DateTimeOffset parsed))
                {
                    dataLocal = parsed.ToLocalTime();
                    dataConfiavel = true;
                }

                lista.Add(new EntradaAtom
                {
                    Sha = mSha.Groups[1].Value.ToLowerInvariant(),
                    Titulo = titulo,
                    DataLocal = dataLocal,
                    DataConfiavel = dataConfiavel
                });
            }

            return lista;
        }

        private static string DecodificarXml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&amp;", "&")
                    .Replace("&lt;", "<")
                    .Replace("&gt;", ">")
                    .Replace("&quot;", "\"")
                    .Replace("&#39;", "'")
                    .Replace("&apos;", "'");
        }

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
