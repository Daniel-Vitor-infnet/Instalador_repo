using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RepoModManager
{
    internal sealed class SyncPlan
    {
        public List<string> ParaBaixar { get; } = new List<string>();
        public List<string> ParaRemover { get; } = new List<string>();
        public int Inalterados { get; set; }
        public int ConfigsPreservadas { get; set; }
        public PlanoSyncArquivosGrandes PlanoGrandes { get; set; } = new PlanoSyncArquivosGrandes();

        public bool NadaParaAlterar =>
            ParaBaixar.Count == 0 &&
            ParaRemover.Count == 0 &&
            (PlanoGrandes == null || PlanoGrandes.TotalMudancas == 0);
    }

    internal sealed class SyncExecutionResult
    {
        public int Baixados { get; set; }
        public int Removidos { get; set; }
        public int ConfigsNovas { get; set; }
    }

    /// <summary>
    /// Motor unificado de sincronizacao da v20 (Comum, Beta e ADM).
    /// Usa DiskHashCache para diff instantaneo e HttpDownloadService (paralelo 4x + retry + cancelamento).
    /// </summary>
    internal static class SyncEngine
    {
        public static SyncPlan CalcularPlano(
            string pastaJogo,
            Dictionary<string, string> arquivosRemotos,
            Dictionary<string, InfoArquivoGrande> arquivosGrandes,
            Dictionary<string, string> manifestoLocal,
            List<RegraTravaConfig> regrasTrava,
            bool rulesValidas,
            bool modoAdmin)
        {
            var plano = new SyncPlan();
            if (string.IsNullOrEmpty(pastaJogo) || arquivosRemotos == null)
                return plano;

            var localMan = manifestoLocal ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string relNetRules = (AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.ArquivoNetRules).Replace('\\', '/');

            foreach (var par in arquivosRemotos)
            {
                string rel = par.Key;
                string shaRemoto = par.Value;

                if (SyncConfigService.EhItemPastaConfig(rel))
                {
                    string caminhoCfg = SyncConfigService.CombinarCaminhoRelativo(pastaJogo, rel);
                    if (!File.Exists(caminhoCfg))
                    {
                        plano.ParaBaixar.Add(rel);
                        continue;
                    }

                    if (modoAdmin)
                    {
                        string shaDiscoCfg = DiskHashCache.CalcularGitBlobSha1(caminhoCfg);
                        if (string.Equals(shaDiscoCfg, shaRemoto, StringComparison.OrdinalIgnoreCase))
                        {
                            plano.Inalterados++;
                            continue;
                        }

                        if (ConfigLocksAdminService.ArquivoInteiroProtegidoAdmin(rel, regrasTrava))
                        {
                            plano.ConfigsPreservadas++;
                            continue;
                        }

                        bool gitMudou = !localMan.TryGetValue(rel, out string shaMan) ||
                                        !string.Equals(shaMan, shaRemoto, StringComparison.OrdinalIgnoreCase);
                        if (gitMudou)
                            plano.ParaBaixar.Add(rel);
                        else
                            plano.ConfigsPreservadas++;
                    }
                    else
                    {
                        bool temTrava = rulesValidas && (
                            ConfigLocksAdminService.ArquivoInteiroTravadoParaUsuario(rel, regrasTrava) ||
                            ConfigLocksAdminService.ObterChavesTravadasDoArquivo(rel, regrasTrava).Count > 0);

                        bool shaManBate = localMan.TryGetValue(rel, out string shaLocal) &&
                                          string.Equals(shaLocal, shaRemoto, StringComparison.OrdinalIgnoreCase);

                        if (shaManBate)
                        {
                            if (temTrava && !string.Equals(DiskHashCache.CalcularGitBlobSha1(caminhoCfg), shaRemoto, StringComparison.OrdinalIgnoreCase))
                                plano.ParaBaixar.Add(rel);
                            else
                                plano.Inalterados++;
                        }
                        else
                        {
                            plano.ParaBaixar.Add(rel);
                        }
                    }

                    continue;
                }

                string caminhoDisco = modoAdmin
                    ? SyncConfigService.ResolverCaminhoAdminNoDisco(pastaJogo, rel, out _)
                    : SyncConfigService.ResolverCaminhoComDesativados(pastaJogo, rel, out _);

                if (File.Exists(caminhoDisco) &&
                    string.Equals(DiskHashCache.CalcularGitBlobSha1(caminhoDisco), shaRemoto, StringComparison.OrdinalIgnoreCase))
                {
                    plano.Inalterados++;
                }
                else
                {
                    plano.ParaBaixar.Add(rel);
                }
            }

            foreach (var par in localMan)
            {
                if (arquivosRemotos.ContainsKey(par.Key))
                    continue;
                if (arquivosGrandes != null && arquivosGrandes.ContainsKey(par.Key))
                    continue;
                if (modoAdmin && SyncConfigService.EhItemPastaConfig(par.Key))
                    continue;

                plano.ParaRemover.Add(par.Key);
            }

            // Garante net_rules.dat sempre primeiro antes de qualquer .cfg
            plano.ParaBaixar.Sort((a, b) =>
            {
                bool aRules = string.Equals(a.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase);
                bool bRules = string.Equals(b.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase);
                if (aRules != bRules) return aRules ? -1 : 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });

            plano.PlanoGrandes = LargeFilesService.CalcularPlanoSync(pastaJogo, arquivosGrandes, modoAdmin);
            return plano;
        }

        public static async Task<SyncExecutionResult> AplicarPlanoAsync(
            string pastaJogo,
            string commitSha,
            string repoGitHub,
            SyncPlan plano,
            List<RegraTravaConfig> regrasTrava,
            bool rulesValidas,
            bool modoAdmin,
            Action<int, bool> aoProgresso,
            Action<string> aoDetalhe,
            Action<string, string> aoLog,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            var res = new SyncExecutionResult();
            if (plano == null)
                return res;

            string relNetRules = (AppConfig.PastaBepInEx + "/" + AppConfig.PastaNoobSupremo + "/" + AppConfig.ArquivoNetRules).Replace('\\', '/');
            int totalBaixar = plano.ParaBaixar.Count;

            if (totalBaixar > 0)
            {
                if (totalBaixar <= AppConfig.LimiteArquivosDownloadIndividual)
                {
                    aoProgresso?.Invoke(0, false);
                    var swLote = Stopwatch.StartNew();
                    long bytesAcum = 0;
                    int concluidos = 0;
                    int configsNovas = 0;

                    var restantes = new List<string>(plano.ParaBaixar);

                    // 1) Se net_rules.dat mudou, baixa e aplica primeiro antes do lote paralelo
                    int idxRules = restantes.FindIndex(r => string.Equals(r.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase));
                    if (idxRules >= 0)
                    {
                        string relRules = restantes[idxRules];
                        restantes.RemoveAt(idxRules);

                        aoDetalhe?.Invoke($"Baixando 1/{totalBaixar}: {Path.GetFileName(relRules)}");
                        byte[] bytesRules = await GitHubService.BaixarArquivoRawAsync(commitSha, relRules, repoGitHub, cancellationToken).ConfigureAwait(false);
                        bytesAcum += bytesRules != null ? bytesRules.Length : 0;

                        AplicarUmArquivo(pastaJogo, relRules, bytesRules, regrasTrava, rulesValidas, modoAdmin, out _);
                        rulesValidas = ConfigLocksAdminService.TentarCarregarRegras(pastaJogo, out regrasTrava);
                        if (modoAdmin && !rulesValidas)
                            regrasTrava = ConfigLocksAdminService.CarregarRegras(pastaJogo, fallbackGlobalAdmin: true);

                        concluidos = 1;
                        aoProgresso?.Invoke((int)Math.Round((concluidos * 100.0) / totalBaixar), false);
                    }

                    // 2) Baixa o restante em paralelo (ate 4 conexoes simultaneas com retry)
                    await HttpDownloadService.RunParallelBatchAsync(
                        restantes,
                        async (rel, ct) =>
                        {
                            byte[] bytes = await GitHubService.BaixarArquivoRawAsync(commitSha, rel, repoGitHub, ct).ConfigureAwait(false);
                            long len = bytes != null ? bytes.Length : 0;
                            long totalBytesAgora = Interlocked.Add(ref bytesAcum, len);

                            AplicarUmArquivo(pastaJogo, rel, bytes, regrasTrava, rulesValidas, modoAdmin, out bool novaCfg);
                            if (novaCfg)
                            {
                                Interlocked.Increment(ref configsNovas);
                                aoLog?.Invoke("CFG", "Config nova adicionada: " + Path.GetFileName(rel));
                            }

                            int feitos = Interlocked.Increment(ref concluidos);
                            int pct = (int)Math.Round((feitos * 100.0) / totalBaixar);
                            string tel = FormatarVelocidadeECronometro(totalBytesAgora / Math.Max(0.1, swLote.Elapsed.TotalSeconds), swLote);
                            aoDetalhe?.Invoke($"Baixando {feitos}/{totalBaixar}: {Path.GetFileName(rel)} ({tel})");
                            aoProgresso?.Invoke(pct, false);
                        },
                        maxConcurrency: 4,
                        cancellationToken: cancellationToken).ConfigureAwait(false);

                    res.Baixados = concluidos;
                    res.ConfigsNovas = configsNovas;
                }
                else
                {
                    string zipTemp = Path.Combine(Path.GetTempPath(), "repo_sync_" + Guid.NewGuid().ToString("N") + ".zip");
                    try
                    {
                        aoProgresso?.Invoke(0, false);
                        aoLog?.Invoke("INFO", $"Obtendo pacote compactado ({repoGitHub}) para aplicar {totalBaixar} diferença(s)...");
                        var swZip = Stopwatch.StartNew();

                        await GitHubService.ObterOuBaixarZipCommitComTelemetriaAsync(
                            commitSha,
                            repoGitHub,
                            zipTemp,
                            (pct, ind, rec, tot, bps) =>
                            {
                                aoProgresso?.Invoke(pct, ind);
                                double recMb = rec / (1024.0 * 1024.0);
                                string tel = FormatarVelocidadeECronometro(bps, swZip);
                                aoDetalhe?.Invoke(tot > 0
                                    ? $"Baixando pacote ({recMb:F1}/{tot / (1024.0 * 1024.0):F1} MB • {tel})"
                                    : $"Baixando pacote ({recMb:F1} MB • {tel})");
                            },
                            cancellationToken).ConfigureAwait(false);

                        cancellationToken.ThrowIfCancellationRequested();
                        aoProgresso?.Invoke(0, true);
                        aoDetalhe?.Invoke("Extraindo arquivos atualizados...");

                        var conjunto = new HashSet<string>(plano.ParaBaixar, StringComparer.OrdinalIgnoreCase);
                        int aplicadosZip = 0;
                        int novasZip = 0;

                        await Task.Run(() =>
                        {
                            using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                            {
                                var entradas = archive.Entries
                                    .Where(e => !string.IsNullOrEmpty(e.Name))
                                    .Select(e => new { Entry = e, Rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(e.FullName) })
                                    .Where(x => !string.IsNullOrEmpty(x.Rel) && conjunto.Contains(x.Rel))
                                    .OrderByDescending(x => string.Equals(x.Rel.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase))
                                    .ToList();

                                foreach (var item in entradas)
                                {
                                    cancellationToken.ThrowIfCancellationRequested();
                                    using (var ms = new MemoryStream())
                                    using (var stream = item.Entry.Open())
                                    {
                                        stream.CopyTo(ms);
                                        AplicarUmArquivo(pastaJogo, item.Rel, ms.ToArray(), regrasTrava, rulesValidas, modoAdmin, out bool novaCfg);
                                        aplicadosZip++;

                                        if (novaCfg)
                                        {
                                            novasZip++;
                                            aoLog?.Invoke("CFG", "Config nova adicionada: " + Path.GetFileName(item.Rel));
                                        }

                                        if (string.Equals(item.Rel.Replace('\\', '/'), relNetRules, StringComparison.OrdinalIgnoreCase))
                                        {
                                            rulesValidas = ConfigLocksAdminService.TentarCarregarRegras(pastaJogo, out regrasTrava);
                                            if (modoAdmin && !rulesValidas)
                                                regrasTrava = ConfigLocksAdminService.CarregarRegras(pastaJogo, fallbackGlobalAdmin: true);
                                        }
                                    }
                                }
                            }
                        }, cancellationToken).ConfigureAwait(false);

                        res.Baixados = aplicadosZip;
                        res.ConfigsNovas = novasZip;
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

            if (plano.ParaRemover.Count > 0)
            {
                await Task.Run(() =>
                {
                    foreach (string relRem in plano.ParaRemover)
                    {
                        if (modoAdmin)
                            SyncConfigService.RemoverArquivoObsoletoAdmin(pastaJogo, relRem, aoLog);
                        else
                            SyncConfigService.RemoverArquivoObsoleto(pastaJogo, relRem, aoLog);
                    }

                    var paths = RepoPaths.De(pastaJogo);
                    GameStorageService.LimparPastasVazias(paths.Plugins);
                    if (!modoAdmin)
                        GameStorageService.LimparPastasVazias(paths.Config);
                    if (modoAdmin)
                    {
                        GameStorageService.LimparPastasVazias(paths.ModsPrivados);
                        GameStorageService.RemoverPastaSeVazia(paths.ModsPrivados);
                    }
                }, cancellationToken).ConfigureAwait(false);

                res.Removidos = plano.ParaRemover.Count;
            }

            DiskHashCache.FlushIfDirty();
            return res;
        }

        private static void AplicarUmArquivo(
            string pastaJogo,
            string rel,
            byte[] bytes,
            List<RegraTravaConfig> regrasTrava,
            bool rulesValidas,
            bool modoAdmin,
            out bool configNovaAdicionada)
        {
            configNovaAdicionada = false;
            if (modoAdmin)
            {
                SyncConfigService.AplicarArquivoNoModoAdmin(
                    pastaJogo, rel, bytes, regrasTrava, out configNovaAdicionada, forcarSobrescreverAdmin: false);
            }
            else
            {
                SyncConfigService.AplicarArquivoUsuarioComum(
                    pastaJogo, rel, bytes, regrasTrava, rulesValidas);
            }

            // Invalida entrada no cache para o novo arquivo gravado
            string caminho = SyncConfigService.CombinarCaminhoRelativo(pastaJogo, rel);
            DiskHashCache.InvalidarArquivo(caminho);
        }

        private static string FormatarVelocidadeECronometro(double bytesPorSeg, Stopwatch sw)
        {
            string tempo = sw != null ? sw.Elapsed.ToString(@"mm\:ss") : "00:00";
            if (bytesPorSeg <= 0) return tempo;
            double mbps = bytesPorSeg / (1024.0 * 1024.0);
            if (mbps >= 1.0)
                return $"{mbps:F1} MB/s • {tempo}";
            double kbps = bytesPorSeg / 1024.0;
            return $"{kbps:F0} KB/s • {tempo}";
        }
    }
}
