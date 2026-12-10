using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RepoModManager
{
    internal sealed class PlanoPromocaoBeta
    {
        public string PastaRepoEstavel { get; set; } = "";
        public InfoCommitRemoto CommitBeta { get; set; }
        public Dictionary<string, string> ArquivosBeta { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public List<string> Adicionados { get; set; } = new List<string>();
        public List<string> ModificadosMod { get; set; } = new List<string>();
        public List<string> ModificadosConfig { get; set; } = new List<string>();
        public List<string> Removidos { get; set; } = new List<string>();
        public int Inalterados { get; set; }
        public int ProtegidosIgnorados { get; set; }

        public int TotalParaBaixar => Adicionados.Count + ModificadosMod.Count + ModificadosConfig.Count;
        public int TotalMudancas => TotalParaBaixar + Removidos.Count;
    }

    internal sealed class ResultadoComandoGit
    {
        public int ExitCode { get; set; }
        public string StdOut { get; set; } = "";
        public string StdErr { get; set; } = "";
        public bool Sucesso => ExitCode == 0;
    }

    internal static class RepoPromotionService
    {
        public static string ObterPastaRepoEstavelSalvaOuPadrao()
        {
            try
            {
                if (File.Exists(AppConfig.CaminhoConfigRepoEstavelLocal))
                {
                    string salvo = File.ReadAllText(AppConfig.CaminhoConfigRepoEstavelLocal, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(salvo) && Directory.Exists(salvo))
                        return salvo;
                }
            }
            catch { }

            if (Directory.Exists(AppConfig.PastaRepoEstavelPadrao))
                return AppConfig.PastaRepoEstavelPadrao;

            return "";
        }

        public static void SalvarPastaRepoEstavel(string pasta)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pasta)) return;
                Directory.CreateDirectory(AppConfig.PastaDadosAppLocal);
                File.WriteAllText(AppConfig.CaminhoConfigRepoEstavelLocal, pasta.Trim(), AppConfig.Utf8SemBom);
            }
            catch { }
        }

        public static bool ValidarPastaRepoEstavel(string pasta, out string erro, out string remoteUrl)
        {
            erro = null;
            remoteUrl = "";

            if (string.IsNullOrWhiteSpace(pasta) || !Directory.Exists(pasta))
            {
                erro = "A pasta local do repositório Estável não foi encontrada.";
                return false;
            }

            if (!Directory.Exists(Path.Combine(pasta, ".git")))
            {
                erro = "A pasta selecionada não é um repositório Git válido (pasta .git ausente).";
                return false;
            }

            var resGit = ExecutarGit(pasta, "remote get-url origin");
            if (!resGit.Sucesso)
            {
                erro = "Não foi possível consultar o remote Git (verifique se o Git está instalado no Windows): " +
                       (string.IsNullOrWhiteSpace(resGit.StdErr) ? resGit.StdOut : resGit.StdErr);
                return false;
            }

            remoteUrl = resGit.StdOut.Trim();

            // Proteção explícita: nunca deixar promover por engano em cima do próprio repositório BETA
            if (remoteUrl.IndexOf(AppConfig.GitHubRepoBeta, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                erro = "A pasta selecionada aponta para o repositório BETA (" + remoteUrl + "), não para o Estável (" + AppConfig.GitHubRepo + ").";
                return false;
            }

            if (remoteUrl.IndexOf(AppConfig.GitHubRepo, StringComparison.OrdinalIgnoreCase) < 0)
            {
                erro = "O remote 'origin' da pasta (" + remoteUrl + ") não corresponde ao repositório Estável esperado (" + AppConfig.GitHubRepo + ").";
                return false;
            }

            return true;
        }

        // Itens exclusivos do repositorio Estavel (NUNCA baixar do Beta e NUNCA apagar do Estavel)
        public static bool DeveProtegerNoEstavel(string caminhoRelativo)
        {
            if (string.IsNullOrWhiteSpace(caminhoRelativo))
                return true;

            string norm = caminhoRelativo.Replace('\\', '/').TrimStart('/');

            if (norm.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(".git/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals(AppConfig.PastaInstaladorRepo, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(AppConfig.PastaInstaladorRepo + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.Equals("PRIVACIDADE.md", StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        // Lixo de runtime, cache, logs, backups e pasta Admin (NUNCA vem do Beta e E REMOVIDO se sobrar no Estavel)
        public static bool EhLixoProibidoNaPromocao(string caminhoRelativo)
        {
            if (string.IsNullOrWhiteSpace(caminhoRelativo))
                return true;

            string norm = caminhoRelativo.Replace('\\', '/').TrimStart('/');

            string[] prefixosPasta =
            {
                AppConfig.PastaBepInEx + "/cache",
                AppConfig.PastaBepInEx + "/" + AppConfig.PastaAdmin,
                AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.PastaAdmin,
                AppConfig.PastaModsPrivados,
                AppConfig.PastaNossoOff,
                AppConfig.PastaNossoOffLegado,
                AppConfig.PastaBackupEstavel,
                AppConfig.PastaBackupBeta,
                AppConfig.PastaBackupAmigo,
                AppConfig.PastaDadosInternos,
                AppConfig.PastaArquivosGrandesRepo
            };

            foreach (string pref in prefixosPasta)
            {
                if (norm.Equals(pref, StringComparison.OrdinalIgnoreCase) ||
                    norm.StartsWith(pref + "/", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            string ns = AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/";
            string[] arquivosExatos =
            {
                ns + AppConfig.ArquivoEstado,
                ns + AppConfig.ArquivoManifesto,
                ns + AppConfig.ArquivoManifestoGrandesLocal,
                ns + AppConfig.ArquivoSyncAssinado,
                ns + AppConfig.ArquivoLog,
                AppConfig.ArquivoLog,
                AppConfig.PastaBepInEx + "/LogOutput.log",
                AppConfig.PastaBepInEx + "/LogSmart.log",
                AppConfig.PastaBepInEx + "/" + AppConfig.ArquivoNoobLog
            };

            foreach (string arq in arquivosExatos)
            {
                if (norm.Equals(arq, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (norm.StartsWith(ns + AppConfig.PastaNoobLog + "/", StringComparison.OrdinalIgnoreCase) &&
                norm.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.EndsWith("/" + AppConfig.ArquivoMarcadorNosso, StringComparison.OrdinalIgnoreCase) ||
                norm.EndsWith("/" + AppConfig.ArquivoMarcadorBeta, StringComparison.OrdinalIgnoreCase) ||
                norm.EndsWith("/" + AppConfig.ArquivoMarcadorBase, StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                norm.EndsWith(".large_tmp", StringComparison.OrdinalIgnoreCase) ||
                norm.EndsWith(".bak", StringComparison.OrdinalIgnoreCase) ||
                norm.EndsWith(".old_update", StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        public static bool DeveIgnorarNaPromocaoGit(string caminhoRelativo)
        {
            return DeveProtegerNoEstavel(caminhoRelativo) || EhLixoProibidoNaPromocao(caminhoRelativo);
        }

        public static PlanoPromocaoBeta CalcularPlanoPromocao(
            string pastaRepoEstavel,
            InfoCommitRemoto commitBeta,
            Dictionary<string, string> arquivosBeta)
        {
            var plano = new PlanoPromocaoBeta
            {
                PastaRepoEstavel = pastaRepoEstavel,
                CommitBeta = commitBeta,
                ArquivosBeta = new Dictionary<string, string>(arquivosBeta, StringComparer.OrdinalIgnoreCase)
            };

            // 1. Mapeia todos os arquivos de modpack existentes no repositório Estável local
            //    (arquivos ignorados como .git, RepoModManager.exe, .gitignore, README, Admin etc. NUNCA entram no diff)
            var arquivosLocais = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (string arquivoDisco in Directory.GetFiles(pastaRepoEstavel, "*.*", SearchOption.AllDirectories))
            {
                string relWin = GameStorageService.ObterCaminhoRelativo(pastaRepoEstavel, arquivoDisco);
                string rel = relWin.Replace('\\', '/');

                if (DeveProtegerNoEstavel(rel))
                {
                    plano.ProtegidosIgnorados++;
                    continue;
                }

                if (EhLixoProibidoNaPromocao(rel))
                {
                    plano.Removidos.Add(rel);
                    continue;
                }

                arquivosLocais[rel] = arquivoDisco;
            }

            // 2. Compara cada arquivo do Beta (online) com o Estável local via SHA-1 de blob Git
            foreach (var par in arquivosBeta.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                string rel = par.Key.Replace('\\', '/');
                if (DeveIgnorarNaPromocaoGit(rel))
                    continue;

                string shaBeta = par.Value;

                if (!arquivosLocais.TryGetValue(rel, out string caminhoLocal) || !File.Exists(caminhoLocal))
                {
                    plano.Adicionados.Add(rel);
                    continue;
                }

                string shaLocal = GameStorageService.CalcularGitBlobSha1(caminhoLocal);
                if (string.Equals(shaLocal, shaBeta, StringComparison.OrdinalIgnoreCase))
                {
                    plano.Inalterados++;
                }
                else if (SyncConfigService.EhItemPastaConfig(rel))
                {
                    plano.ModificadosConfig.Add(rel);
                }
                else
                {
                    plano.ModificadosMod.Add(rel);
                }
            }

            // 3. Identifica arquivos de modpack que existem no Estável mas foram removidos do Beta
            foreach (var par in arquivosLocais.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!arquivosBeta.ContainsKey(par.Key))
                    plano.Removidos.Add(par.Key);
            }

            return plano;
        }

        public static string GerarMensagemCommitSugerida(PlanoPromocaoBeta plano, out string corpoDetalhado)
        {
            string curto = plano.CommitBeta != null && !string.IsNullOrEmpty(plano.CommitBeta.CommitCurto)
                ? plano.CommitBeta.CommitCurto
                : "beta";

            var partes = new List<string>();
            if (plano.Adicionados.Count > 0) partes.Add($"+{plano.Adicionados.Count} adicionado(s)");
            if (plano.ModificadosMod.Count > 0) partes.Add($"{plano.ModificadosMod.Count} mod(s)/arquivo(s) atualizado(s)");
            if (plano.ModificadosConfig.Count > 0) partes.Add($"{plano.ModificadosConfig.Count} config(s) atualizada(s)");
            if (plano.Removidos.Count > 0) partes.Add($"-{plano.Removidos.Count} removido(s)");

            string resumo = partes.Count > 0 ? string.Join(", ", partes) : "sincronizacao com o canal Beta";
            string titulo = $"Promove updates do Beta ({curto}): {resumo}";

            var sb = new StringBuilder();
            sb.AppendLine($"Origem: {AppConfig.GitHubRepoBeta} @ {curto}");
            if (plano.CommitBeta != null && !string.IsNullOrWhiteSpace(plano.CommitBeta.Mensagem))
                sb.AppendLine($"Ultimo commit Beta: {plano.CommitBeta.Mensagem.Trim()}");
            sb.AppendLine();

            AnexarSecaoResumo(sb, "Adicionados", plano.Adicionados, 25);
            AnexarSecaoResumo(sb, "Atualizados (mods/arquivos)", plano.ModificadosMod, 25);
            AnexarSecaoResumo(sb, "Atualizados (configs)", plano.ModificadosConfig, 25);
            AnexarSecaoResumo(sb, "Removidos", plano.Removidos, 25);

            corpoDetalhado = sb.ToString().Trim();
            return titulo;
        }

        private static void AnexarSecaoResumo(StringBuilder sb, string titulo, List<string> itens, int limite)
        {
            if (itens == null || itens.Count == 0) return;
            sb.AppendLine($"{titulo} ({itens.Count}):");
            int qtd = Math.Min(itens.Count, limite);
            for (int i = 0; i < qtd; i++)
                sb.AppendLine("- " + itens[i]);
            if (itens.Count > limite)
                sb.AppendLine($"- ... e mais {itens.Count - limite} arquivo(s)");
            sb.AppendLine();
        }

        public static async Task AplicarPlanoNoDiscoAsync(
            PlanoPromocaoBeta plano,
            Action<int, bool> aoProgresso,
            Action<string, string> aoLog)
        {
            var paraBaixar = new List<string>();
            paraBaixar.AddRange(plano.Adicionados);
            paraBaixar.AddRange(plano.ModificadosMod);
            paraBaixar.AddRange(plano.ModificadosConfig);

            if (paraBaixar.Count > 0)
            {
                if (paraBaixar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
                {
                    aoProgresso?.Invoke(0, false);
                    for (int i = 0; i < paraBaixar.Count; i++)
                    {
                        string rel = paraBaixar[i];
                        byte[] bytes = await GitHubService.BaixarArquivoRawAsync(plano.CommitBeta.CommitSha, rel, AppConfig.GitHubRepoBeta);
                        string destino = SyncConfigService.CombinarCaminhoRelativo(plano.PastaRepoEstavel, rel);
                        await Task.Run(() => GameStorageService.EscreverBytesSeguro(destino, bytes));

                        int pct = (int)Math.Round(((i + 1) * 100.0) / paraBaixar.Count);
                        aoProgresso?.Invoke(pct, false);
                    }
                }
                else
                {
                    string zipTemp = Path.Combine(Path.GetTempPath(), "repo_promote_beta_" + Guid.NewGuid().ToString("N") + ".zip");
                    try
                    {
                        aoProgresso?.Invoke(0, false);
                        aoLog?.Invoke("INFO", $"Baixando pacote Beta ({AppConfig.GitHubRepoBeta}) para aplicar {paraBaixar.Count} arquivo(s)...");
                        await GitHubService.ObterOuBaixarZipCommitAsync(
                            plano.CommitBeta.CommitSha,
                            AppConfig.GitHubRepoBeta,
                            zipTemp,
                            aoProgresso);

                        aoProgresso?.Invoke(0, true);
                        var conjunto = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);

                        await Task.Run(() =>
                        {
                            using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                            {
                                foreach (ZipArchiveEntry entry in archive.Entries)
                                {
                                    if (string.IsNullOrEmpty(entry.Name)) continue;

                                    string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                    if (string.IsNullOrEmpty(rel) || !conjunto.Contains(rel))
                                        continue;

                                    if (DeveIgnorarNaPromocaoGit(rel))
                                        continue;

                                    using (var ms = new MemoryStream())
                                    using (var stream = entry.Open())
                                    {
                                        stream.CopyTo(ms);
                                        string destino = SyncConfigService.CombinarCaminhoRelativo(plano.PastaRepoEstavel, rel);
                                        GameStorageService.EscreverBytesSeguro(destino, ms.ToArray());
                                    }
                                }
                            }
                        });
                    }
                    finally
                    {
                        if (File.Exists(zipTemp))
                        {
                            try { GameStorageService.ExcluirArquivoSeguro(zipTemp); } catch { }
                        }
                    }
                }
            }

            await Task.Run(() =>
            {
                foreach (string relRem in plano.Removidos)
                {
                    if (DeveProtegerNoEstavel(relRem))
                        continue;

                    string caminho = SyncConfigService.CombinarCaminhoRelativo(plano.PastaRepoEstavel, relRem);
                    if (File.Exists(caminho))
                    {
                        GameStorageService.ExcluirArquivoSeguro(caminho);
                        aoLog?.Invoke("DEL", "Removido do Estável: " + relRem);
                    }
                }

                foreach (string sub in Directory.GetDirectories(plano.PastaRepoEstavel))
                {
                    string nomeSub = Path.GetFileName(sub);
                    if (nomeSub.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
                        nomeSub.Equals(AppConfig.PastaInstaladorRepo, StringComparison.OrdinalIgnoreCase))
                        continue;

                    GameStorageService.LimparPastasVazias(sub);
                    GameStorageService.RemoverPastaSeVazia(sub);
                }
            });
        }

        public static string ObterStatusCurtoGit(string pastaRepo)
        {
            var res = ExecutarGit(pastaRepo, "status --porcelain");
            return res.Sucesso ? res.StdOut.Trim() : "";
        }

        public static ResultadoComandoGit ReverterAlteracoesLocais(string pastaRepoEstavel)
        {
            var resCheckout = ExecutarGit(pastaRepoEstavel, "checkout -- .");
            if (!resCheckout.Sucesso)
                return resCheckout;

            return ExecutarGit(pastaRepoEstavel, "clean -fd -e Instalador/ -e *.exe -e PRIVACIDADE.md");
        }

        public static ResultadoComandoGit TentarPullSeLimpo(string pastaRepoEstavel, Action<string, string> aoLog)
        {
            var status = ExecutarGit(pastaRepoEstavel, "status --porcelain");
            if (!status.Sucesso)
                return status;

            if (!string.IsNullOrWhiteSpace(status.StdOut))
            {
                aoLog?.Invoke("AVISO", "repo_mods_git possui alterações locais não commitadas; pulando sincronização automática antes do diff.");
                return new ResultadoComandoGit { ExitCode = 0, StdOut = "Working tree com alterações locais." };
            }

            string branch = AppConfig.GitHubBranch;
            aoLog?.Invoke("GIT", "Consultando origin/" + branch + " no repositório Estável (git fetch)...");
            var fetchRes = ExecutarGit(pastaRepoEstavel, "fetch origin " + branch);
            if (!fetchRes.Sucesso)
                return fetchRes;

            var headRes = ExecutarGit(pastaRepoEstavel, "rev-parse HEAD");
            var remoteRes = ExecutarGit(pastaRepoEstavel, "rev-parse FETCH_HEAD");
            if (headRes.Sucesso && remoteRes.Sucesso)
            {
                string headSha = headRes.StdOut.Trim();
                string fetchSha = remoteRes.StdOut.Trim();

                if (string.Equals(headSha, fetchSha, StringComparison.OrdinalIgnoreCase))
                {
                    aoLog?.Invoke("GIT", "repo_mods_git já está sincronizado com origin/" + branch + ".");
                    return new ResultadoComandoGit { ExitCode = 0, StdOut = "Already up to date." };
                }

                // Se FETCH_HEAD já é ancestral de HEAD, o repo local está à frente (commits prontos para push)
                var localAhead = ExecutarGit(pastaRepoEstavel, "merge-base --is-ancestor FETCH_HEAD HEAD");
                if (localAhead.Sucesso)
                {
                    aoLog?.Invoke("GIT", "repo_mods_git já contém origin/" + branch + " (commits locais à frente).");
                    return new ResultadoComandoGit { ExitCode = 0, StdOut = "Local branch ahead of origin." };
                }

                // Se HEAD é ancestral de FETCH_HEAD, fast-forward limpo é seguro
                var canFf = ExecutarGit(pastaRepoEstavel, "merge-base --is-ancestor HEAD FETCH_HEAD");
                if (canFf.Sucesso)
                {
                    aoLog?.Invoke("GIT", "Atualizando repo_mods_git com origin/" + branch + " (git merge --ff-only)...");
                    return ExecutarGit(pastaRepoEstavel, "merge --ff-only FETCH_HEAD");
                }

                return new ResultadoComandoGit
                {
                    ExitCode = 1,
                    StdErr = "O repositório Estável local divergiu de origin/" + branch +
                             " (há commits diferentes no local e no GitHub). Resolva a divergência no Git antes de promover."
                };
            }

            aoLog?.Invoke("GIT", "Sincronizando repo_mods_git com origin/" + branch + " (git pull --ff-only)...");
            return ExecutarGit(pastaRepoEstavel, "pull --ff-only origin " + branch);
        }

        public static ResultadoComandoGit ExecutarCommitEPush(
            string pastaRepoEstavel,
            PlanoPromocaoBeta plano,
            string tituloCommit,
            string corpoCommit,
            Action<string, string> aoLog)
        {
            // 1. Stage de TODA a raiz do repositório (incluindo .gitignore e large_files.json), exceto .exe e Instalador/
            var addRes = ExecutarGit(pastaRepoEstavel, "add -A -- . \":(exclude)*.exe\" \":(exclude)Instalador/\"");
            if (!addRes.Sucesso)
                return addRes;

            // Verifica se realmente há algo em stage para commitar
            var diffCached = ExecutarGit(pastaRepoEstavel, "diff --cached --name-only");
            if (!diffCached.Sucesso)
                return diffCached;

            if (string.IsNullOrWhiteSpace(diffCached.StdOut))
            {
                // Se não havia nada novo em stage, verifica se há commits locais ainda não enviados (ahead)
                var aheadRes = ExecutarGit(pastaRepoEstavel, "rev-list --count origin/" + AppConfig.GitHubBranch + "..HEAD");
                if (aheadRes.Sucesso && int.TryParse(aheadRes.StdOut.Trim(), out int ahead) && ahead > 0)
                {
                    aoLog?.Invoke("GIT", $"Enviando {ahead} commit(s) local(is) pendente(s) para origin/{AppConfig.GitHubBranch}...");
                    return ExecutarGit(pastaRepoEstavel, "push origin " + AppConfig.GitHubBranch);
                }

                return new ResultadoComandoGit
                {
                    ExitCode = 0,
                    StdOut = "Nenhuma alteração pendente para commit no Git."
                };
            }

            // 3. Commit via arquivo temporário UTF-8 para preservar acentos pt-BR com 100% de fidelidade
            string msgTemp = Path.Combine(Path.GetTempPath(), "repo_git_msg_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                string mensagemCompleta = string.IsNullOrWhiteSpace(corpoCommit)
                    ? tituloCommit.Trim()
                    : tituloCommit.Trim() + "\n\n" + corpoCommit.Trim();

                File.WriteAllText(msgTemp, mensagemCompleta, AppConfig.Utf8SemBom);
                aoLog?.Invoke("GIT", "Criando commit em repo_mods_git...");

                var commitRes = ExecutarGit(pastaRepoEstavel, "commit -F \"" + msgTemp + "\"");
                if (!commitRes.Sucesso)
                    return commitRes;

                if (!string.IsNullOrWhiteSpace(commitRes.StdOut))
                    aoLog?.Invoke("GIT", commitRes.StdOut.Trim().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Commit criado.");
            }
            finally
            {
                if (File.Exists(msgTemp))
                {
                    try { File.Delete(msgTemp); } catch { }
                }
            }

            // 4. Push para origin/main
            aoLog?.Invoke("GIT", "Enviando alterações para GitHub (origin/" + AppConfig.GitHubBranch + ")...");
            return ExecutarGit(pastaRepoEstavel, "push origin " + AppConfig.GitHubBranch);
        }

        public static ResultadoComandoGit ExecutarGit(string workingDir, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = workingDir,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        return new ResultadoComandoGit
                        {
                            ExitCode = -1,
                            StdErr = "Não foi possível iniciar o processo git."
                        };
                    }

                    var taskErr = Task.Run(() => proc.StandardError.ReadToEnd());
                    string stdOut = proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit(120000))
                    {
                        try { proc.Kill(); } catch { }
                        return new ResultadoComandoGit
                        {
                            ExitCode = -1,
                            StdErr = "Tempo limite excedido ao executar: git " + arguments
                        };
                    }

                    string stdErr = "";
                    try
                    {
                        if (taskErr.Wait(5000))
                            stdErr = taskErr.Result ?? "";
                    }
                    catch { }

                    stdOut = stdOut ?? "";
                    if (proc.ExitCode != 0 && PareceErroPermissaoGit(stdErr, stdOut))
                    {
                        stdErr = (stdErr + "\n\nDica: erro de permissão NTFS na pasta .git (arquivos criados anteriormente como Administrador). " +
                                  "Execute o RepoModManager como Administrador ou garanta permissão herdável de Controle Total ao seu usuário na pasta do repositório.").Trim();
                    }

                    return new ResultadoComandoGit
                    {
                        ExitCode = proc.ExitCode,
                        StdOut = stdOut,
                        StdErr = stdErr
                    };
                }
            }
            catch (Exception ex)
            {
                return new ResultadoComandoGit
                {
                    ExitCode = -1,
                    StdErr = ex.Message
                };
            }
        }

        private static bool PareceErroPermissaoGit(string stdErr, string stdOut)
        {
            string texto = (stdErr ?? "") + "\n" + (stdOut ?? "");
            return texto.IndexOf("update_ref failed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("couldn't set", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("dubious ownership", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("Permission denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("Access is denied", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("unable to unlink", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("unable to create file", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   texto.IndexOf("could not lock", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
