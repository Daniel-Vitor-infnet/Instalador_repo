using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed partial class ModManagerController
    {
        public bool DefinirModPublicoAdmin(ModItemInfo item, bool ehPublico)
            => DefinirModoPublicoModAdmin(item, ehPublico ? ModoPublicoMod.Publico : ModoPublicoMod.Privado);

        public bool DefinirModoPublicoModAdmin(ModItemInfo item, ModoPublicoMod novoModo)
        {
#if STORE_BUILD
            return false;
#else
            if (!ModoAdmin || item == null || string.IsNullOrEmpty(_pastaJogo))
                return false;

            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                var sec = PublicoAdminService.LerSecoes(_pastaJogo);
                var listaSecao = item.Tipo == ModTipo.Patcher ? sec.Patchers : sec.Plugins;

                string entradaRel = item.CaminhoRelativoSecao.Replace('/', Path.DirectorySeparatorChar);
                string entradaNome = item.EntradaDisco;

                Predicate<string> casa = x =>
                    string.Equals(x, entradaRel, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(x, entradaNome, StringComparison.OrdinalIgnoreCase);

                listaSecao.RemoveAll(casa);
                sec.SomentePublico.RemoveAll(casa);

                if (novoModo == ModoPublicoMod.Publico)
                    listaSecao.Add(entradaRel);
                else if (novoModo == ModoPublicoMod.SomentePublico)
                    sec.SomentePublico.Add(entradaRel);

                PublicoAdminService.SalvarSecoes(_pastaJogo, sec);
                item.ModoPublico = novoModo;

                if (!JogoEstaAbertoNoWindows() && !JogoEstaAbrindo())
                    SincronizarSomentePublicoSeAdmin();

                string rotulo = novoModo == ModoPublicoMod.SomentePublico
                    ? "SOMENTE PÚBLICO"
                    : (novoModo == ModoPublicoMod.Publico ? "PÚBLICO" : "PRIVADO");
                Log("ADM", $"Publico.txt atualizado: {entradaRel} -> {rotulo}", Color.Cyan);
                return true;
            }
            catch (Exception ex)
            {
                Log("ERRO", "Erro ao atualizar Publico.txt: " + ex.Message, Color.Salmon);
                return false;
            }
#endif
        }

        public void AbrirEditorTravasConfigAdmin(IWin32Window owner = null)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "As Travas de Config (ADM) estão disponíveis apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado) { AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela."); return; }
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                return;
            }
            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                using (var dlg = new FormGerenciarTravasConfig(_pastaJogo, (tag, msg, cor) => Log(tag, msg, cor)))
                    dlg.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir o gerenciador de travas de config: " + ex.Message, Color.Salmon);
            }
#endif
        }

        public void AbrirEditarWhitelistHost(IWin32Window owner = null)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A Whitelist do Host (ADM) está disponível apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado) { AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela."); return; }
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                return;
            }
            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                string caminho = SyncConfigService.CaminhoWhitelistHost(_pastaJogo);
                Log("ADM", "Abrindo whitelist secreta do Host: " + caminho, Color.Gold);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir " + AppConfig.ArquivoWhitelistHost + ": " + ex.Message, Color.Salmon);
            }
#endif
        }

        public void AbrirEditarListaPublico(IWin32Window owner = null)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "O arquivo Publico.txt está disponível apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado) { AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela."); return; }
            if (!ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O.", Color.Salmon);
                return;
            }
            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                string caminho = SyncConfigService.CaminhoArquivoListaPublico(_pastaJogo);
                Log("ADM", "Abrindo Publico.txt: " + caminho, Color.Cyan);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Não foi possível abrir Publico.txt: " + ex.Message, Color.Salmon);
            }
#endif
        }

        public void SalvarEstadoManualAdmin(IWin32Window owner, string versaoModpack, string perfilGrafico, string modoLobbyAdm, string estadoInstalacao, bool logsDiagnostico)
        {
            if (EstaOcupado || !ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo) || !Directory.Exists(_pastaJogo))
            {
                AvisoInterno("Sem pasta", "Selecione a pasta do jogo antes de salvar o estado.txt.");
                return;
            }

            // #03: Preserva PackVersao, PackHash e Reset1 existentes
            EstadoLocal novo = EstadoLocalService.Atualizar(_pastaJogo, e =>
            {
                e.VersaoModpack = versaoModpack;
                e.PerfilGrafico = perfilGrafico;
                e.ModoLobbyAdm = modoLobbyAdm;
                e.GravarModoLobbyAdm = true;
                e.EstadoInstalacao = EstadoLocalService.NormalizarEstadoInstalacao(estadoInstalacao);
                e.LogsDiagnostico = logsDiagnostico;
                e.TemChaveLogsDiagnostico = true;
            }, incluirCamposAdmin: true);

            GraficoService.SalvarPreferenciaGlobal(novo.ObterModoGraficoEnum());
            EstadoLocalService.SalvarLogsGlobal(logsDiagnostico);

            string rulesTxt = LogConfigManager.GetRulesTxtPath(_pastaJogo);
            if (File.Exists(rulesTxt))
            {
                if (Process.GetProcessesByName("REPO").Length == 0)
                {
                    var resLogs = LogConfigManager.ApplyLogsMode(LogConfigManager.GetConfigDir(_pastaJogo), rulesTxt, logsDiagnostico);
                    Log(resLogs.Success ? "LOGS" : "AVISO", "[ADM estado.txt] " + resLogs.Summary, resLogs.Success ? Color.Cyan : Color.Orange);
                }
                else
                {
                    Log("AVISO", "estado.txt salvo com LogsDiagnostico=" + logsDiagnostico + ", mas o R.E.P.O. está aberto.", Color.Gold);
                }
            }

            Log("ADM", $"estado.txt salvo manualmente: VersaoModpack={novo.VersaoModpack} | PerfilGrafico={novo.PerfilGrafico} | EstadoInstalacao={novo.EstadoInstalacao} | ModoLobbyAdm={novo.ModoLobbyAdm} | LogsDiagnostico={novo.LogsDiagnostico}", Color.LightGreen);
            NotificarEstado();
            _ = RecalcularCacheDiscoAsync().ContinueWith(_ => NotificarEstado());
        }

        public void AbrirEstadoTxtAdmin(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "O editor de estado.txt (ADM) está disponível apenas no executável (.exe) oficial.");
            return;
#else
            if (EstaOcupado || !ModoAdmin) return;
            if (string.IsNullOrEmpty(_pastaJogo)) { AvisoInterno("Sem pasta", "Selecione a pasta do jogo primeiro."); return; }
            try
            {
                EstadoLocalService.MigrarSeNecessario(_pastaJogo);
                string caminho = EstadoLocalService.CaminhoEstado(_pastaJogo);
                if (!File.Exists(caminho)) EstadoLocalService.Salvar(_pastaJogo, new EstadoLocal());
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                AvisoInterno("Erro", "Não foi possível abrir estado.txt:\n" + ex.Message);
            }
#endif
        }

        public Task AbrirMigracaoCanalAdminAsync(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A migração de canais (ADM) está disponível apenas no executável (.exe) oficial.");
            return Task.CompletedTask;
#else
            if (!ModoAdmin) return Task.CompletedTask;
            if (EstaOcupado) { AvisoInterno("Aguarde", "Aguarde a operação atual terminar antes de abrir esta janela."); return Task.CompletedTask; }
            return ExecutarComTravaAsync(() => MigrarCanalAdminInternoAsync(owner), owner, "Migrando Configs entre Canais");
#endif
        }

        public Task AuditarPackAdminAsync(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A auditoria de ModPack (ADM) está disponível apenas no executável (.exe) oficial.");
            return Task.CompletedTask;
#else
            return ExecutarComTravaAsync(() => AuditarPackAdminInternoAsync(owner), owner, "Auditando integridade do ModPack");
#endif
        }

        public Task PromoverBetaParaEstavelGitAsync(IWin32Window owner)
        {
#if STORE_BUILD
            AvisoInterno("Função apenas do .exe oficial", "A promoção Beta → Estável via Git local está disponível apenas no executável (.exe) oficial.");
            return Task.CompletedTask;
#else
            return ExecutarComTravaAsync(() => PromoverBetaInternoAsync(owner), owner, "Promovendo Beta → Estável (Git)");
#endif
        }

#if !STORE_BUILD
        private async Task MigrarCanalAdminInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: true)) return;

            await Task.Run(() => GameStorageService.SaneamentoGavetasPosBug(_pastaJogo, true, (t, m) => Log(t, m, Color.Gold)));

            string pastaEst = GameStorageService.ResolverPastaRealDoCanal(_pastaJogo, false, true);
            string pastaBet = GameStorageService.ResolverPastaRealDoCanal(_pastaJogo, true, true);
            bool temEst = !string.IsNullOrEmpty(pastaEst);
            bool temBet = !string.IsNullOrEmpty(pastaBet);

            string stEst = !temEst ? "Não baixado" : (string.Equals(pastaEst, _pastaJogo, StringComparison.OrdinalIgnoreCase) ? "Ativo na raiz do jogo" : "Salvo em backup local");
            string stBet = !temBet ? "Não baixado" : (string.Equals(pastaBet, _pastaJogo, StringComparison.OrdinalIgnoreCase) ? "Ativo na raiz do jogo" : "Salvo em backup local");

            bool betaParaEstavel;
            using (var dlgDir = new FormEscolherDirecaoMigracao(stEst, stBet, temEst, temBet))
            {
                if (dlgDir.ShowDialog(owner) != DialogResult.OK || !dlgDir.EscolheuBetaParaEstavel.HasValue)
                    return;
                betaParaEstavel = dlgDir.EscolheuBetaParaEstavel.Value;
            }

            var dir = new DirecaoMigracaoCanal
            {
                OrigemEhBeta = betaParaEstavel,
                PastaOrigem = betaParaEstavel ? pastaBet : pastaEst,
                PastaDestino = betaParaEstavel ? pastaEst : pastaBet
            };

            var regras = ConfigLocksAdminService.CarregarRegras(_pastaJogo, fallbackGlobalAdmin: true);
            Log("MIGRAR", $"=== MIGRAÇÃO ADM (3 ETAPAS): {dir.NomeOrigem} → {dir.NomeDestino} ===", Color.Gold);

            // ETAPA 1/3 — LOCAL
            DefinirStatusOperacao($"Etapa 1/3 — {dir.NomeOrigem} Local → {dir.NomeDestino}", "Comparando configs locais...");
            var itensLocal = await Task.Run(() => ChannelMigrationService.ColetarDiffConfigsLocal(dir.PastaOrigem, dir.PastaDestino, regras));
            int aplicadosLocal = 0;

            if (itensLocal.Count > 0)
            {
                using (var dlg1 = new FormRevisaoMigracaoConfigs(
                    dir.ChaveDirecao, "E1_LOCAL", "Etapa 1/3 — Local",
                    dir.NomeOrigem + " (Local)", dir.NomeDestino, itensLocal, "Aplicar e Avançar"))
                {
                    if (!dlg1.TemAlgumItemPendenteVisivel())
                    {
                        Log("MIGRAR", "Etapa 1/3 (Local): todas as diferenças já tinham decisão salva (Manter/Irrelevante).", Color.Silver);
                    }
                    else
                    {
                        var res1 = dlg1.ShowDialog(owner);
                        if (res1 == DialogResult.Cancel) { Log("MIGRAR", "Migração cancelada na Etapa 1/3.", Color.Gold); return; }
                        if (res1 == DialogResult.OK && dlg1.Confirmado)
                        {
                            aplicadosLocal = await Task.Run(() => ChannelMigrationService.AplicarItensEscolhidos(dir.PastaDestino, itensLocal));
                            Log("MIGRAR", $"Etapa 1/3 aplicada: {aplicadosLocal} config(s) de {dir.NomeOrigem} Local → {dir.NomeDestino}.", Color.LightGreen);
                        }
                    }
                }
            }
            else
            {
                Log("MIGRAR", $"Etapa 1/3 (Local): nenhuma diferença entre {dir.NomeOrigem} Local e {dir.NomeDestino}.", Color.Silver);
            }

            // ETAPA 2/3 — GIT ORIGEM
            DefinirStatusOperacao($"Etapa 2/3 — GitHub {dir.NomeOrigem} → {dir.NomeDestino}", $"Consultando GitHub {dir.NomeOrigem}...");
            var fonteOrigem = await ObterFonteModpackAsync(paraBeta: betaParaEstavel);
            int aplicadosGitOrigem = 0;

            if (fonteOrigem.Sucesso && fonteOrigem.Arquivos != null)
            {
                var res2 = await ExecutarEtapaGitMigracaoAsync(
                    owner, dir.ChaveDirecao, "E2_GITORIG", "Etapa 2/3 — Git Origem",
                    $"GitHub {dir.NomeOrigem}", dir.NomeDestino, dir.PastaDestino, fonteOrigem, regras,
                    sugerirImutavelMarcado: false, textoAcaoFinal: "Aplicar e Avançar");
                if (res2.CancelouTudo) { Log("MIGRAR", "Migração cancelada na Etapa 2/3.", Color.Gold); return; }
                aplicadosGitOrigem = res2.Aplicados;
            }
            else
            {
                Log("AVISO", $"Etapa 2/3 pulada: falha ao consultar GitHub {dir.NomeOrigem} ({fonteOrigem.Erro}).", Color.Orange);
            }

            // ETAPA 3/3 — GIT DESTINO
            DefinirStatusOperacao($"Etapa 3/3 — GitHub {dir.NomeDestino} → {dir.NomeDestino}", $"Consultando GitHub {dir.NomeDestino}...");
            var fonteDest = await ObterFonteModpackAsync(paraBeta: !betaParaEstavel);
            int aplicadosGitDestino = 0;

            if (fonteDest.Sucesso && fonteDest.Arquivos != null)
            {
                if (betaParaEstavel)
                {
                    DefinirStatusOperacao("Etapa 3/3 — Mods Extras", "Levando apenas mods extras fora do manifesto Beta...");
                    await Task.Run(() => ChannelMigrationService.CopiarModsExtrasBetaParaEstavel(
                        dir.PastaOrigem, dir.PastaDestino, fonteDest.Arquivos, (t, m) => Log(t, m, Color.Cyan)));
                }

                var res3 = await ExecutarEtapaGitMigracaoAsync(
                    owner, dir.ChaveDirecao, "E3_GITDEST", "Etapa 3/3 — Git Destino",
                    $"GitHub {dir.NomeDestino}", dir.NomeDestino, dir.PastaDestino, fonteDest, regras,
                    sugerirImutavelMarcado: true, textoAcaoFinal: "Aplicar e Concluir");
                if (res3.CancelouTudo) { Log("MIGRAR", "Migração encerrada na Etapa 3/3.", Color.Gold); return; }
                aplicadosGitDestino = res3.Aplicados;
            }
            else
            {
                Log("AVISO", $"Etapa 3/3 pulada: falha ao consultar GitHub {dir.NomeDestino} ({fonteDest.Erro}).", Color.Orange);
            }

            string resumo =
                $"Etapa 1 ({dir.NomeOrigem} Local): {aplicadosLocal} config(s)\n" +
                $"Etapa 2 (GitHub {dir.NomeOrigem}): {aplicadosGitOrigem} config(s)\n" +
                $"Etapa 3 (GitHub {dir.NomeDestino}): {aplicadosGitDestino} config(s)\n\n" +
                "Decisões salvas por etapa em settings.json. Sua versão ativa atual permaneceu inalterada.";

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", $"Migração {dir.NomeOrigem} → {dir.NomeDestino} concluída (Local: {aplicadosLocal} | Git Origem: {aplicadosGitOrigem} | Git Destino: {aplicadosGitDestino}).", Color.LightGreen);
            RegistrarConclusao($"Migração {dir.NomeOrigem} → {dir.NomeDestino} Concluída!", resumo);
        }

        private sealed class ResultadoEtapaGitMigracao
        {
            public bool CancelouTudo;
            public int Aplicados;
        }

        private async Task<ResultadoEtapaGitMigracao> ExecutarEtapaGitMigracaoAsync(
            IWin32Window owner,
            string chaveDirecao,
            string etapaId,
            string tituloEtapa,
            string rotuloGit,
            string rotuloDestino,
            string pastaDestino,
            FonteModpack fonteGit,
            List<RegraTravaConfig> regras,
            bool sugerirImutavelMarcado,
            string textoAcaoFinal)
        {
            var res = new ResultadoEtapaGitMigracao();

            var cfgsDivergentes = fonteGit.Arquivos
                .Where(kv => SyncConfigService.EhItemPastaConfig(kv.Key))
                .Where(kv =>
                {
                    string c = SyncConfigService.CombinarCaminhoRelativo(pastaDestino, kv.Key);
                    return !File.Exists(c) || !string.Equals(DiskHashCache.CalcularGitBlobSha1(c), kv.Value, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            if (cfgsDivergentes.Count == 0)
            {
                Log("MIGRAR", $"{tituloEtapa}: nenhuma diferença em relação a {rotuloGit}.", Color.Silver);
                return res;
            }

            var bytesGit = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            DefinirProgresso(0, ProgressBarStyle.Continuous);
            for (int i = 0; i < cfgsDivergentes.Count; i++)
            {
                TokenOperacaoAtual.ThrowIfCancellationRequested();
                DefinirStatusOperacao(tituloEtapa, $"Lendo config de {rotuloGit}: {i + 1}/{cfgsDivergentes.Count} ({Path.GetFileName(cfgsDivergentes[i].Key)})");
                bytesGit[cfgsDivergentes[i].Key] = await GitHubService.BaixarArquivoRawAsync(fonteGit.Commit.CommitSha, cfgsDivergentes[i].Key, fonteGit.RepoGitHub, TokenOperacaoAtual);
                DefinirProgresso((int)Math.Round(((i + 1) * 100.0) / cfgsDivergentes.Count), ProgressBarStyle.Continuous);
            }

            var itensGit = await Task.Run(() => ChannelMigrationService.ColetarDiffConfigsComGit(pastaDestino, bytesGit, regras, sugerirImutavelMarcado));
            if (itensGit.Count == 0)
            {
                Log("MIGRAR", $"{tituloEtapa}: chaves já idênticas a {rotuloGit}.", Color.Silver);
                return res;
            }

            using (var dlg = new FormRevisaoMigracaoConfigs(chaveDirecao, etapaId, tituloEtapa, rotuloGit, rotuloDestino, itensGit, textoAcaoFinal))
            {
                if (!dlg.TemAlgumItemPendenteVisivel())
                {
                    Log("MIGRAR", $"{tituloEtapa}: todas as diferenças já tinham decisão salva (Manter/Irrelevante).", Color.Silver);
                    return res;
                }

                var r = dlg.ShowDialog(owner);
                if (r == DialogResult.Cancel) { res.CancelouTudo = true; return res; }
                if (r == DialogResult.OK && dlg.Confirmado)
                {
                    res.Aplicados = await Task.Run(() => ChannelMigrationService.AplicarItensEscolhidos(pastaDestino, itensGit));
                    Log("MIGRAR", $"{tituloEtapa} aplicada: {res.Aplicados} config(s) de {rotuloGit} → {rotuloDestino}.", Color.LightGreen);
                }
            }

            return res;
        }

        private async Task AuditarPackAdminInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(owner, exigirJogoFechado: false)) return;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao("Fiscal de Integridade", "Auditando BepInEx, gráficos, configs, perfis e listas ADM...");
            Log("AUDITORIA", "Iniciando auditoria de integridade em: " + _pastaJogo, Color.Gold);

            RelatorioAuditoriaPack relatorio = await Task.Run(() =>
                PackIntegrityAuditor.AuditarPasta(_pastaJogo, incluirListasAdmin: true));

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log(relatorio.TotalErros > 0 ? "ERRO" : (relatorio.TotalAvisos > 0 ? "AVISO" : "OK"),
                $"Auditoria concluída: {relatorio.TotalErros} erro(s), {relatorio.TotalAvisos} aviso(s), {relatorio.Itens.Count} item(ns).",
                relatorio.TotalErros > 0 ? Color.Salmon : (relatorio.TotalAvisos > 0 ? Color.Gold : Color.LightGreen));

            using (var dlg = new FormAuditoriaPack(relatorio, modoPreFlight: false))
                dlg.ShowDialog(owner);
        }

        private async Task PromoverBetaInternoAsync(IWin32Window owner)
        {
            if (!ModoAdmin) return;
            Log("ADM", "--- PROMOVER BETA (GITHUB) -> REPO ESTÁVEL LOCAL (GIT) ---", Color.Gold);

            string pastaRepoEstavel = RepoPromotionService.ObterPastaRepoEstavelSalvaOuPadrao();
            string erroValidacao, remoteUrl;

            while (!RepoPromotionService.ValidarPastaRepoEstavel(pastaRepoEstavel, out erroValidacao, out remoteUrl))
            {
                Log("AVISO", erroValidacao, Color.Gold);
                bool escolherManual = await ConfirmarInternoAsync(
                    "Repositório Estável não localizado",
                    erroValidacao + "\n\nDeseja selecionar manualmente a pasta do repositório Estável?",
                    "Selecionar pasta", "Cancelar", alerta: true);
                if (!escolherManual) return;

                string escolhida = SelecionarPastaRepoEstavelLocal(owner, pastaRepoEstavel);
                if (string.IsNullOrEmpty(escolhida)) return;
                pastaRepoEstavel = escolhida;
            }

            RepoPromotionService.SalvarPastaRepoEstavel(pastaRepoEstavel);
            DefinirProgresso(0, ProgressBarStyle.Marquee);
            var pullRes = await Task.Run(() => RepoPromotionService.TentarPullSeLimpo(pastaRepoEstavel, (t, m) => Log(t, m, Color.LightSkyBlue)));
            if (!pullRes.Sucesso)
            {
                string det = string.IsNullOrWhiteSpace(pullRes.StdErr) ? pullRes.StdOut : pullRes.StdErr;
                Log("ERRO", "Falha no git pull: " + det.Trim(), Color.Salmon);
                RegistrarConclusao("Erro Git", "Erro no git pull:\n\n" + det.Trim(), sucesso: false);
                return;
            }

            var commitBeta = await GitHubService.ConsultarUltimoCommitAsync(AppConfig.GitHubRepoBeta, AppConfig.GitHubBranchBeta, TokenOperacaoAtual);
            if (!commitBeta.Sucesso)
            {
                Log("ERRO", "Falha ao consultar último commit do Beta no GitHub: " + commitBeta.Erro, Color.Salmon);
                return;
            }

            var arquivosBetaCompletos = await GitHubService.ConsultarArvoreCompletaRepoAsync(
                commitBeta.CommitSha, AppConfig.GitHubRepoBeta,
                aoAvisoFallback: msg => Log("AVISO", msg, Color.Gold),
                aoProgressoZip: (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous),
                ct: TokenOperacaoAtual);

            if (arquivosBetaCompletos == null || arquivosBetaCompletos.Count == 0)
            {
                Log("ERRO", "Não foi possível ler a árvore completa do repositório Beta no GitHub.", Color.Salmon);
                return;
            }

            PlanoPromocaoBeta plano = await Task.Run(() =>
                RepoPromotionService.CalcularPlanoPromocao(pastaRepoEstavel, commitBeta, arquivosBetaCompletos));

            string statusGitAtual = await Task.Run(() => RepoPromotionService.ObterStatusCurtoGit(pastaRepoEstavel));
            if (plano.TotalMudancas == 0 && string.IsNullOrWhiteSpace(statusGitAtual))
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "O repositório Estável local já está 100% igual ao Beta online!", Color.LightGreen);
                RegistrarConclusao("Já sincronizado", "O repositório Estável já está 100% idêntico ao Beta online!", sucesso: true);
                return;
            }

            string tituloSugerido = RepoPromotionService.GerarMensagemCommitSugerida(plano, out string corpoDetalhado);
            string tituloFinal = tituloSugerido;
            bool fazerGitPush = true;

            using (var dlgProm = new FormConfirmarPromocao(plano, tituloSugerido))
            {
                if (dlgProm.ShowDialog(owner) != DialogResult.OK)
                {
                    if (dlgProm.AlterarPasta)
                    {
                        string novaPasta = SelecionarPastaRepoEstavelLocal(owner, pastaRepoEstavel);
                        if (!string.IsNullOrEmpty(novaPasta)) RepoPromotionService.SalvarPastaRepoEstavel(novaPasta);
                    }
                    return;
                }
                tituloFinal = dlgProm.TituloFinal;
                fazerGitPush = dlgProm.FazerGitCommitPush;
            }

            if (plano.TotalMudancas > 0)
            {
                await RepoPromotionService.AplicarPlanoNoDiscoAsync(plano,
                    (pct, ind) => DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous),
                    (t, m) => Log(t, m, t == "DEL" ? Color.Silver : Color.LightSkyBlue));
            }

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            DefinirStatusOperacao("Fiscal Pré-Push", "Auditando integridade do repositório Estável antes do Git Push...");
            RelatorioAuditoriaPack aud = await Task.Run(() =>
                PackIntegrityAuditor.AuditarPasta(pastaRepoEstavel, incluirListasAdmin: false));

            if (aud.TotalErros > 0 || aud.TotalAvisos > 0)
            {
                Log(aud.TotalErros > 0 ? "ERRO" : "AVISO",
                    $"Fiscal Pré-Push detectou {aud.TotalErros} erro(s) e {aud.TotalAvisos} aviso(s) no repositório Estável.",
                    aud.TotalErros > 0 ? Color.Salmon : Color.Gold);

                using (var dlgAud = new FormAuditoriaPack(aud, modoPreFlight: true))
                {
                    if (dlgAud.ShowDialog(owner) != DialogResult.OK)
                    {
                        Log("AVISO", "Git Commit & Push abortado pelo Fiscal Pré-Push.", Color.Gold);
                        bool reverter = await ConfirmarInternoAsync(
                            "Reverter alterações no Estável?",
                            "O push foi cancelado pelo Fiscal Pré-Push.\n\nDeseja reverter/limpar as alterações locais em repo_mods_git para não deixar sujeira pendente?",
                            "Sim, limpar repo_mods_git", "Manter para corrigir", alerta: true);
                        if (reverter)
                        {
                            var revRes = await Task.Run(() => RepoPromotionService.ReverterAlteracoesLocais(pastaRepoEstavel));
                            Log(revRes.Sucesso ? "GIT" : "ERRO",
                                revRes.Sucesso ? "Alterações locais revertidas em repo_mods_git." : ("Falha ao reverter: " + revRes.StdErr),
                                revRes.Sucesso ? Color.LightSkyBlue : Color.Salmon);
                        }
                        return;
                    }
                }
            }
            else
            {
                Log("OK", "Fiscal Pré-Push aprovado (0 erros, 0 avisos).", Color.LightGreen);
            }

            if (fazerGitPush)
            {
                DefinirProgresso(0, ProgressBarStyle.Marquee);
                string msgTitulo = string.IsNullOrWhiteSpace(tituloFinal) ? tituloSugerido : tituloFinal.Trim();
                var resGit = await Task.Run(() => RepoPromotionService.ExecutarCommitEPush(pastaRepoEstavel, plano, msgTitulo, corpoDetalhado, (t, m) => Log(t, m, Color.Cyan)));
                if (!resGit.Sucesso)
                {
                    string err = string.IsNullOrWhiteSpace(resGit.StdErr) ? resGit.StdOut : resGit.StdErr;
                    Log("ERRO", "Erro no Git: " + err.Trim(), Color.Salmon);
                    RegistrarConclusao("Erro Git", "Erro no Git:\n\n" + err.Trim(), sucesso: false);
                    return;
                }
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Promoção Beta -> Estável enviada ao GitHub com sucesso!", Color.LightGreen);
                await SincronizarEstadoRemotoAsync(silencioso: true);
                await TentarAutoCarimbarAdminAsync(consultarOrigemAntes: false);
                RegistrarConclusao("Promoção Concluída!", "Beta promovido para o Estável e enviado ao GitHub!");
            }
            else
            {
                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Diff aplicado localmente em '" + pastaRepoEstavel + "' (sem commit/push).", Color.LightGreen);
                RegistrarConclusao("Promoção Concluída!", "Diff aplicado localmente no repositório Estável.");
            }
        }

        private string SelecionarPastaRepoEstavelLocal(IWin32Window owner, string caminhoInicial)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Selecione a pasta local do repositório Git ESTÁVEL (repo_mods_git)";
                if (!string.IsNullOrEmpty(caminhoInicial) && Directory.Exists(caminhoInicial))
                    dlg.SelectedPath = caminhoInicial;
                return dlg.ShowDialog(owner) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath)
                    ? dlg.SelectedPath.Trim() : null;
            }
        }
#endif
    }
}
