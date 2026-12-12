using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RepoModManager
{
    internal sealed class ResultadoReparoRapido
    {
        public int Corrigidos { get; set; }
        public int Avisos { get; set; }
        public List<string> Acoes { get; } = new List<string>();
        public List<string> Alertas { get; } = new List<string>();

        public string GerarResumo()
        {
            var linhas = new List<string>();
            if (Acoes.Count == 0 && Alertas.Count == 0)
            {
                linhas.Add("Tudo íntegro! Nenhum problema encontrado na pasta do R.E.P.O.");
            }
            else
            {
                if (Acoes.Count > 0)
                {
                    linhas.Add($"✓ {Acoes.Count} correção(ões) aplicada(s):");
                    foreach (string a in Acoes.Take(8))
                        linhas.Add("• " + a);
                }
                if (Alertas.Count > 0)
                {
                    if (linhas.Count > 0) linhas.Add("");
                    linhas.Add($"⚠ {Alertas.Count} aviso(s):");
                    foreach (string w in Alertas.Take(6))
                        linhas.Add("• " + w);
                }
            }
            return string.Join("\n", linhas);
        }
    }

    internal static class DiagnosticsRepairService
    {
        public static ResultadoReparoRapido ExecutarReparo(
            string pastaJogo,
            bool modoAdmin,
            InfoCommitRemoto commitAtivo,
            bool betaIgualEstavel,
            InfoCommitRemoto commitEstavel,
            Dictionary<string, string> arvoreEstavel,
            Action<string, string> aoLog)
        {
            var res = new ResultadoReparoRapido();
            if (string.IsNullOrEmpty(pastaJogo) || !File.Exists(Path.Combine(pastaJogo, "REPO.exe")))
            {
                res.Alertas.Add("Pasta do R.E.P.O. não configurada.");
                res.Avisos++;
                return res;
            }

            var p = RepoPaths.De(pastaJogo);

            // 1. Limpar arquivos temporarios perdidos (.dl_tmp, .large_tmp, .tmp) e ZIPs antigos em %TEMP%
            GitHubService.LimparZipsTemporariosAntigos();
            int tmpsLimpos = LimparTemporariosNaPasta(pastaJogo);
            if (tmpsLimpos > 0)
            {
                res.Corrigidos++;
                res.Acoes.Add($"{tmpsLimpos} arquivo(s) temporário(s) incompleto(s) removido(s).");
                aoLog?.Invoke("REPARO", $"{tmpsLimpos} arquivo(s) temporário(s) limpo(s).");
            }

            // 2. Saneamento de gavetas de backup vazias/duplicadas
            GameStorageService.SaneamentoGavetasPosBug(pastaJogo, modoAdmin, (t, m) =>
            {
                res.Corrigidos++;
                res.Acoes.Add(m);
                aoLog?.Invoke(t, m);
            });

            // 3. Estrutura NoobSupremo + estado.txt
            if (Directory.Exists(p.BepInEx))
            {
                if (!EstadoLocalService.ExisteEstado(pastaJogo))
                {
                    EstadoLocalService.MigrarSeNecessario(pastaJogo, (t, m) => aoLog?.Invoke(t, m));
                    res.Corrigidos++;
                    res.Acoes.Add("Arquivo estado.txt reconstruído.");
                }

                // 4. Checar winhttp.dll quando ModPack marcado ativo
                if (EstadoLocalService.Ler(pastaJogo).ModpackAtivo && !File.Exists(Path.Combine(pastaJogo, "winhttp.dll")))
                {
                    res.Avisos++;
                    res.Alertas.Add("winhttp.dll ausente na raiz do jogo — clique em 'Baixar / Atualizar' para restaurar.");
                }

                // 5. Perfil grafico misto ou divergente
                if (GraficoService.PastaPluginsExiste(pastaJogo))
                {
                    ModoGrafico antes = GraficoService.ObterModo(pastaJogo);
                    GraficoService.CorrigirSeBugadoOuMisto(pastaJogo, m =>
                    {
                        res.Corrigidos++;
                        res.Acoes.Add(m);
                        aoLog?.Invoke("GRÁFICO", m);
                    });
                    if (antes == ModoGrafico.Misto)
                        aoLog?.Invoke("REPARO", "Perfil gráfico misto corrigido.");
                }

                // 6. net_sync.dat (reassina se ausente ou desatualizado)
                if (GameStorageService.RaizTemNossoModpackIntegro(pastaJogo))
                {
                    bool faltavaSync = !File.Exists(p.NetSyncDat);
                    SyncConfigService.GarantirArquivoSyncAtualizado(
                        pastaJogo, commitAtivo, betaIgualEstavel, commitEstavel, arvoreEstavel);
                    if (faltavaSync && File.Exists(p.NetSyncDat))
                    {
                        res.Corrigidos++;
                        res.Acoes.Add("net_sync.dat assinado e restaurado.");
                    }
                }

                // 7. LogsConfig.txt (alinha modo rapido/diagnostico se existir)
                if (File.Exists(p.LogsConfigTxt))
                {
                    var logRes = LogConfigManager.ApplyAfterInstallOrUpdate(pastaJogo);
                    if (logRes.Success && logRes.KeysUpdated > 0)
                    {
                        res.Corrigidos++;
                        res.Acoes.Add($"Logs ajustados ({logRes.KeysUpdated} chave(s)).");
                    }
                }

                // 8. Regra [SomentePublico] (somente ADM)
#if !STORE_BUILD
                if (modoAdmin)
                {
                    bool pubAtivo = SyncConfigService.ObterStatusServidorAdmin(pastaJogo).EhPublico;
                    int movPub = PublicoAdminService.SincronizarSomentePublico(pastaJogo, pubAtivo, (t, m) => aoLog?.Invoke(t, m));
                    if (movPub > 0)
                    {
                        res.Corrigidos++;
                        res.Acoes.Add($"{movPub} item(ns) de [SomentePublico] alinhado(s).");
                    }
                }
#endif
            }

            // 9. Limpar cache de hash de disco de arquivos que nao existem mais
            DiskHashCache.FlushIfDirty();
            return res;
        }

        private static int LimparTemporariosNaPasta(string pastaJogo)
        {
            int limpos = 0;
            string[] padroes = { "*.dl_tmp", "*.large_tmp" };
            foreach (string padrao in padroes)
            {
                try
                {
                    foreach (string f in Directory.GetFiles(pastaJogo, padrao, SearchOption.AllDirectories))
                    {
                        try
                        {
                            GameStorageService.ExcluirArquivoSeguro(f);
                            limpos++;
                        }
                        catch { }
                    }
                }
                catch { }
            }
            return limpos;
        }
    }
}
