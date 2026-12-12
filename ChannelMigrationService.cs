using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace RepoModManager
{
    internal enum AcaoMigracaoItem
    {
        Pendente = 0,   // Nenhum marcado -> volta a perguntar na proxima vez
        Manter = 1,     // Mantem destino -> grava (Origem, Destino) e so volta a perguntar se algum valor mudar
        Substituir = 2  // Aplica origem -> grava e aplica na hora
    }

    internal sealed class DirecaoMigracaoCanal
    {
        public bool OrigemEhBeta { get; set; }
        public string PastaOrigem { get; set; } = "";
        public string PastaDestino { get; set; } = "";
        public string NomeOrigem => OrigemEhBeta ? "BETA" : "ESTÁVEL";
        public string NomeDestino => OrigemEhBeta ? "ESTÁVEL" : "BETA";
        public string ChaveDirecao => OrigemEhBeta ? "B2E" : "E2B";
    }

    internal sealed class DiffChaveMigracao
    {
        public string Secao { get; set; } = "";
        public string Chave { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string ValorPadrao { get; set; } = "";
        public string ValorDestinoAtual { get; set; } = "";
        public string ValorOrigemNovo { get; set; } = "";
        public ModoTravaConfig Regra { get; set; } = ModoTravaConfig.Neutro;
        public AcaoMigracaoItem Acao { get; set; } = AcaoMigracaoItem.Pendente;
        public bool JaDecididoAntes { get; set; }
        public bool Irrelevante { get; set; }

        public bool Aplicar => !Irrelevante && Acao == AcaoMigracaoItem.Substituir;
    }

    internal sealed class ItemDiffMigracao
    {
        public string CaminhoRelativoRepo { get; set; } = "";
        public string NomeCurto { get; set; } = "";
        public bool EhCfg { get; set; }
        public bool EhNovoNoDestino { get; set; }
        public ModoTravaConfig RegraArquivo { get; set; } = ModoTravaConfig.Neutro;
        public byte[] BytesOrigem { get; set; }
        public List<DiffChaveMigracao> Chaves { get; set; } = new List<DiffChaveMigracao>();
        public AcaoMigracaoItem AcaoArquivoInteiro { get; set; } = AcaoMigracaoItem.Pendente;
        public bool ArquivoJaDecididoAntes { get; set; }
        public bool ArquivoIrrelevante { get; set; }

        public bool EhPorChaves => EhCfg && !EhNovoNoDestino && Chaves.Count > 0;

        public bool TemAlteracaoMarcada =>
            ArquivoIrrelevante
                ? false
                : (EhPorChaves
                    ? Chaves.Any(c => c.Aplicar)
                    : AcaoArquivoInteiro == AcaoMigracaoItem.Substituir);

        public bool TudoIrrelevante =>
            ArquivoIrrelevante || (EhPorChaves && Chaves.All(c => c.Irrelevante));

        public bool TudoJaDecidido =>
            !TudoIrrelevante &&
            (EhPorChaves
                ? Chaves.Where(c => !c.Irrelevante).All(c => c.JaDecididoAntes)
                : ArquivoJaDecididoAntes);
    }

    /// <summary>
    /// Persiste no settings.json tanto os itens Irrelevantes quanto as decisoes Manter / Substituir
    /// por (Direcao | Etapa | Arquivo | Secao | Chave) + par (ValorOrigem, ValorDestino).
    /// Se o valor de origem ou destino mudar no futuro, a decisao expira e volta a perguntar.
    /// </summary>
    internal sealed class MigracaoMemoriaStore
    {
        private readonly HashSet<string> _arquivosIrrel;
        private readonly HashSet<string> _chavesIrrel;
        private readonly Dictionary<string, MigrationDecisionRecord> _decisoes;

        private static string NormArq(string nomeCurto) => (nomeCurto ?? "").Trim().Replace('\\', '/').TrimStart('/');
        private static string ChaveIrrelId(string nomeCurto, string secao, string chave)
            => NormArq(nomeCurto) + "|" + (secao ?? "").Trim() + "|" + (chave ?? "").Trim();

        private static string ChaveDecisaoId(string direcao, string etapaId, string nomeCurto, string secao, string chave)
            => $"{direcao}|{etapaId}|{NormArq(nomeCurto)}|{(secao ?? "").Trim()}|{(chave ?? "").Trim()}";

        private MigracaoMemoriaStore(
            IEnumerable<string> arqsIrrel,
            IEnumerable<string> chavesIrrel,
            Dictionary<string, MigrationDecisionRecord> decisoes)
        {
            _arquivosIrrel = new HashSet<string>(arqsIrrel ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _chavesIrrel = new HashSet<string>(chavesIrrel ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _decisoes = new Dictionary<string, MigrationDecisionRecord>(
                decisoes ?? new Dictionary<string, MigrationDecisionRecord>(StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);
        }

        public static MigracaoMemoriaStore Carregar()
        {
            var s = AppSettingsStore.Load();
            return new MigracaoMemoriaStore(
                s.MigrationIrrelevantFiles,
                s.MigrationIrrelevantKeys,
                s.MigrationDecisions);
        }

        public void Salvar()
        {
            AppSettingsStore.Update(s =>
            {
                s.MigrationIrrelevantFiles = _arquivosIrrel.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                s.MigrationIrrelevantKeys = _chavesIrrel.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
                s.MigrationDecisions = new Dictionary<string, MigrationDecisionRecord>(_decisoes, StringComparer.OrdinalIgnoreCase);
            });
        }

        public bool ArquivoEhIrrelevante(string nomeCurto) => _arquivosIrrel.Contains(NormArq(nomeCurto));

        public bool ChaveEhIrrelevante(string nomeCurto, string secao, string chave)
            => ArquivoEhIrrelevante(nomeCurto) || _chavesIrrel.Contains(ChaveIrrelId(nomeCurto, secao, chave));

        public void DefinirArquivoIrrelevante(string nomeCurto, bool valor)
        {
            string a = NormArq(nomeCurto);
            if (a.Length == 0) return;
            if (valor) _arquivosIrrel.Add(a);
            else _arquivosIrrel.Remove(a);
            Salvar();
        }

        public void DefinirChaveIrrelevante(string nomeCurto, string secao, string chave, bool valor)
        {
            string id = ChaveIrrelId(nomeCurto, secao, chave);
            if (valor) _chavesIrrel.Add(id);
            else _chavesIrrel.Remove(id);
            Salvar();
        }

        public bool TentarObterDecisaoValida(
            string direcao,
            string etapaId,
            string nomeCurto,
            string secao,
            string chave,
            string valorOrigemAtual,
            string valorDestinoAtual,
            out AcaoMigracaoItem acaoSalva)
        {
            acaoSalva = AcaoMigracaoItem.Pendente;
            string id = ChaveDecisaoId(direcao, etapaId, nomeCurto, secao, chave);
            if (!_decisoes.TryGetValue(id, out var rec) || rec == null)
                return false;

            bool mesmoOrigem = BepInExCfgHelper.ValuesEquivalent(rec.SourceValue, valorOrigemAtual);
            bool mesmoDestino = BepInExCfgHelper.ValuesEquivalent(rec.TargetValue, valorDestinoAtual);
            if (!mesmoOrigem || !mesmoDestino)
                return false;

            if (string.Equals(rec.Action, "Keep", StringComparison.OrdinalIgnoreCase))
            {
                acaoSalva = AcaoMigracaoItem.Manter;
                return true;
            }
            if (string.Equals(rec.Action, "Replace", StringComparison.OrdinalIgnoreCase))
            {
                acaoSalva = AcaoMigracaoItem.Substituir;
                return true;
            }

            return false;
        }

        public void RegistrarDecisoesDaEtapa(string direcao, string etapaId, List<ItemDiffMigracao> itens)
        {
            if (itens == null) return;
            string agora = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

            foreach (var it in itens)
            {
                if (it.ArquivoIrrelevante) continue;

                if (it.EhPorChaves)
                {
                    foreach (var c in it.Chaves)
                    {
                        if (c.Irrelevante) continue;
                        string id = ChaveDecisaoId(direcao, etapaId, it.NomeCurto, c.Secao, c.Chave);
                        if (c.Acao == AcaoMigracaoItem.Pendente)
                        {
                            _decisoes.Remove(id);
                        }
                        else
                        {
                            _decisoes[id] = new MigrationDecisionRecord
                            {
                                Action = c.Acao == AcaoMigracaoItem.Substituir ? "Replace" : "Keep",
                                SourceValue = c.ValorOrigemNovo ?? "",
                                TargetValue = c.ValorDestinoAtual ?? "",
                                DecidedAtUtc = agora
                            };
                        }
                    }
                }
                else
                {
                    string id = ChaveDecisaoId(direcao, etapaId, it.NomeCurto, "*", "*");
                    string shaOrig = it.BytesOrigem != null ? GameStorageService.CalcularGitBlobSha1(it.BytesOrigem) : "";
                    string markerDest = it.EhNovoNoDestino ? "(novo)" : "(existente)";

                    if (it.AcaoArquivoInteiro == AcaoMigracaoItem.Pendente)
                    {
                        _decisoes.Remove(id);
                    }
                    else
                    {
                        _decisoes[id] = new MigrationDecisionRecord
                        {
                            Action = it.AcaoArquivoInteiro == AcaoMigracaoItem.Substituir ? "Replace" : "Keep",
                            SourceValue = shaOrig,
                            TargetValue = markerDest,
                            DecidedAtUtc = agora
                        };
                    }
                }
            }

            Salvar();
        }
    }

    internal static class ChannelMigrationService
    {
        public static List<ItemDiffMigracao> ColetarDiffConfigsLocal(
            string pastaOrigem,
            string pastaDestino,
            List<RegraTravaConfig> regras)
        {
            var itens = new List<ItemDiffMigracao>();
            string dirCfgOrig = RepoPaths.De(pastaOrigem).Config;
            if (!Directory.Exists(dirCfgOrig)) return itens;

            foreach (string arqOrig in Directory.GetFiles(dirCfgOrig, "*.*", SearchOption.AllDirectories))
            {
                string relDentro = GameStorageService.ObterCaminhoRelativo(dirCfgOrig, arqOrig).Replace('\\', '/');
                string relRepo = AppConfig.PastaBepInEx + "/config/" + relDentro;
                string arqDest = Path.Combine(RepoPaths.De(pastaDestino).Config, relDentro.Replace('/', Path.DirectorySeparatorChar));

                if (File.Exists(arqDest) &&
                    string.Equals(DiskHashCache.CalcularGitBlobSha1(arqOrig), DiskHashCache.CalcularGitBlobSha1(arqDest), StringComparison.OrdinalIgnoreCase))
                    continue;

                byte[] bytesOrig = File.ReadAllBytes(arqOrig);
                var item = ConstruirItemDiff(relRepo, relDentro, bytesOrig, arqDest, regras, sugerirImutavelMarcado: false);
                if (item != null) itens.Add(item);
            }

            return itens.OrderBy(i => i.NomeCurto, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<ItemDiffMigracao> ColetarDiffConfigsComGit(
            string pastaDestino,
            Dictionary<string, byte[]> bytesPorCaminhoGit,
            List<RegraTravaConfig> regras,
            bool sugerirImutavelMarcado = true)
        {
            var itens = new List<ItemDiffMigracao>();
            if (bytesPorCaminhoGit == null) return itens;

            foreach (var kv in bytesPorCaminhoGit.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                string relRepo = kv.Key.Replace('\\', '/').TrimStart('/');
                string relDentro = relRepo.StartsWith(AppConfig.PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase)
                    ? relRepo.Substring((AppConfig.PastaBepInEx + "/config/").Length)
                    : relRepo;
                string arqDest = SyncConfigService.CombinarCaminhoRelativo(pastaDestino, relRepo);

                if (File.Exists(arqDest) &&
                    string.Equals(DiskHashCache.CalcularGitBlobSha1(arqDest), GameStorageService.CalcularGitBlobSha1(kv.Value), StringComparison.OrdinalIgnoreCase))
                    continue;

                var item = ConstruirItemDiff(relRepo, relDentro, kv.Value, arqDest, regras, sugerirImutavelMarcado);
                if (item != null) itens.Add(item);
            }

            return itens.OrderBy(i => i.NomeCurto, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static ItemDiffMigracao ConstruirItemDiff(
            string relRepo,
            string nomeCurto,
            byte[] bytesOrig,
            string caminhoDest,
            List<RegraTravaConfig> regras,
            bool sugerirImutavelMarcado)
        {
            bool existeDest = File.Exists(caminhoDest);
            bool ehCfg = relRepo.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);
            ModoTravaConfig regraArq = ObterRegraArquivoInteiro(relRepo, regras);

            var item = new ItemDiffMigracao
            {
                CaminhoRelativoRepo = relRepo,
                NomeCurto = nomeCurto,
                EhCfg = ehCfg,
                EhNovoNoDestino = !existeDest,
                RegraArquivo = regraArq,
                BytesOrigem = bytesOrig
            };

            if (ehCfg && existeDest)
            {
                string txtDest = File.ReadAllText(caminhoDest, Encoding.UTF8);
                string txtOrig = Encoding.UTF8.GetString(bytesOrig);
                var mapaDest = BepInExCfgHelper.ExtractValueMap(txtDest);
                var parsedOrig = ConfigLocksAdminService.ParseConteudoCfgRemoto(relRepo, "", txtOrig, regras);

                foreach (var cOrig in parsedOrig.Chaves)
                {
                    string lookup = BepInExCfgHelper.MakeSectionKeyId(cOrig.Secao, cOrig.Chave);
                    bool temDest = mapaDest.TryGetValue(lookup, out string valDest);
                    if (temDest && BepInExCfgHelper.ValuesEquivalent(valDest, cOrig.ValorGitBeta))
                        continue;

                    ModoTravaConfig regraEfetiva = regraArq != ModoTravaConfig.Neutro
                        ? regraArq
                        : ConfigLocksAdminService.ObterModoEfetivoChave(relRepo, cOrig.Secao, cOrig.Chave, regras);

                    AcaoMigracaoItem acaoInicial = (sugerirImutavelMarcado && regraEfetiva == ModoTravaConfig.Imutavel)
                        ? AcaoMigracaoItem.Substituir
                        : AcaoMigracaoItem.Pendente;

                    item.Chaves.Add(new DiffChaveMigracao
                    {
                        Secao = cOrig.Secao,
                        Chave = cOrig.Chave,
                        Descricao = cOrig.Descricao,
                        ValorPadrao = cOrig.ValorPadrao,
                        ValorDestinoAtual = temDest ? valDest : "(não existe)",
                        ValorOrigemNovo = cOrig.ValorGitBeta,
                        Regra = regraEfetiva,
                        Acao = acaoInicial
                    });
                }

                if (item.Chaves.Count == 0)
                    return null;
            }
            else
            {
                item.AcaoArquivoInteiro = (sugerirImutavelMarcado && regraArq == ModoTravaConfig.Imutavel)
                    ? AcaoMigracaoItem.Substituir
                    : AcaoMigracaoItem.Pendente;
            }

            return item;
        }

        public static int AplicarItensEscolhidos(string pastaDestino, List<ItemDiffMigracao> itens)
        {
            int alterados = 0;
            foreach (var it in itens)
            {
                if (it.ArquivoIrrelevante || !it.TemAlteracaoMarcada) continue;
                string dest = SyncConfigService.CombinarCaminhoRelativo(pastaDestino, it.CaminhoRelativoRepo);

                if (it.EhPorChaves && File.Exists(dest))
                {
                    var linhas = BepInExCfgHelper.SplitLines(File.ReadAllText(dest, Encoding.UTF8));
                    bool mudou = false;
                    foreach (var c in it.Chaves)
                    {
                        if (!c.Aplicar) continue;
                        if (BepInExCfgHelper.SetOrInsertKey(linhas, c.Secao, c.Chave, c.ValorOrigemNovo, insertIfMissing: true))
                            mudou = true;
                    }

                    if (mudou)
                    {
                        GameStorageService.EscreverTextoSeguro(dest, string.Join(Environment.NewLine, linhas) + Environment.NewLine);
                        DiskHashCache.InvalidarArquivo(dest);
                        alterados++;
                    }
                }
                else if (it.BytesOrigem != null)
                {
                    GameStorageService.EscreverBytesSeguro(dest, it.BytesOrigem);
                    DiskHashCache.InvalidarArquivo(dest);
                    alterados++;
                }
            }
            return alterados;
        }

        // #25: Usa a logica esperta (leva apenas mods extras fora do manifesto oficial do Beta, sem sobrescrever oficiais do Estavel)
        public static int CopiarModsExtrasBetaParaEstavel(
            string pastaBeta,
            string pastaEstavel,
            Dictionary<string, string> arquivosGitEstavel,
            Action<string, string> aoLog)
        {
            return GameStorageService.SincronizarModsExtrasAdminEntreCanais(
                pastaBeta, pastaEstavel, arquivosGitEstavel, aoLog);
        }

        private static ModoTravaConfig ObterRegraArquivoInteiro(string relRepo, List<RegraTravaConfig> regras)
        {
            if (regras == null) return ModoTravaConfig.Neutro;
            foreach (var r in regras)
                if (r.EhArquivoInteiro && ConfigLocksAdminService.RegraCasaComCaminhoRepo(r, relRepo))
                    return r.Modo;
            return ModoTravaConfig.Neutro;
        }
    }

    // =========================================================================
    // DIALOGO 1: ESCOLHER DIRECAO DA MIGRACAO
    // =========================================================================
    internal sealed class FormEscolherDirecaoMigracao : Form
    {
        public bool? EscolheuBetaParaEstavel { get; private set; }

        public FormEscolherDirecaoMigracao(string statusEstavel, string statusBeta, bool temEstavel, bool temBeta)
        {
            DialogThemeHelper.AplicarTemaForm(this, "Migrar Arquivos Entre Versões (ADM)", new Size(560, 326));
            var topo = DialogThemeHelper.CriarCabecalho(
                560, 58,
                "Escolha a direção da migração",
                "Sua versão ativa atual NÃO será trocada; decisões Manter/Substituir ficam salvas por etapa.",
                DialogThemeHelper.AccentRed);

            var cardInfo = new RoundedPanel
            {
                Location = new Point(18, 72),
                Size = new Size(524, 66),
                FillColor = DialogThemeHelper.BgCard,
                BorderColor = DialogThemeHelper.BorderCard,
                CornerRadius = 8
            };
            cardInfo.Controls.Add(new Label
            {
                Location = new Point(14, 10),
                Size = new Size(496, 20),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                BackColor = Color.Transparent,
                Text = "Estável: " + statusEstavel
            });
            cardInfo.Controls.Add(new Label
            {
                Location = new Point(14, 34),
                Size = new Size(496, 20),
                ForeColor = Color.FromArgb(251, 191, 36),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                BackColor = Color.Transparent,
                Text = "Beta:     " + statusBeta
            });

            var btnEstParaBeta = DialogThemeHelper.CriarBotao(
                "ESTÁVEL  →  BETA\n1) Estável Local  →  2) Git Estável  →  3) Git Beta",
                new Point(18, 152), new Size(254, 96),
                DialogThemeHelper.FillDarkBlue, DialogThemeHelper.AccentBlue, 9.5F);
            btnEstParaBeta.Enabled = temEstavel && temBeta;
            btnEstParaBeta.Click += (s, e) => { EscolheuBetaParaEstavel = false; DialogResult = DialogResult.OK; Close(); };

            var btnBetaParaEst = DialogThemeHelper.CriarBotao(
                "BETA  →  ESTÁVEL\n1) Beta Local  →  2) Git Beta  →  3) Git Estável (+ extras)",
                new Point(288, 152), new Size(254, 96),
                DialogThemeHelper.FillDarkAmber, DialogThemeHelper.AccentRed, 9.5F);
            btnBetaParaEst.Enabled = temEstavel && temBeta;
            btnBetaParaEst.Click += (s, e) => { EscolheuBetaParaEstavel = true; DialogResult = DialogResult.OK; Close(); };

            var btnCancelar = DialogThemeHelper.CriarBotao(
                "Cancelar", new Point(422, 266), new Size(120, 38),
                DialogThemeHelper.FillNeutral, DialogThemeHelper.BorderCard);
            btnCancelar.DialogResult = DialogResult.Cancel;

            if (!temEstavel || !temBeta)
            {
                Controls.Add(new Label
                {
                    Text = "Baixe primeiro as duas versões (Estável e Beta) em 'Versão e Gráficos' para usar a migração.",
                    Location = new Point(18, 266),
                    Size = new Size(394, 38),
                    ForeColor = Color.FromArgb(248, 113, 113),
                    Font = new Font("Segoe UI", 8.25F, FontStyle.Bold)
                });
            }

            Controls.AddRange(new Control[] { topo, cardInfo, btnEstParaBeta, btnBetaParaEst, btnCancelar });
            CancelButton = btnCancelar;
        }
    }

    // =========================================================================
    // DIALOGO 2: REVISAO INTERATIVA (MANTER / SUBSTITUIR / IRRELEVANTE + MEMORIA POR VALOR)
    // =========================================================================
    internal sealed class FormRevisaoMigracaoConfigs : Form
    {
        private readonly string _chaveDirecao;
        private readonly string _etapaId;
        private readonly List<ItemDiffMigracao> _itens;
        private readonly MigracaoMemoriaStore _memoria;
        private readonly string _rotuloOrigem;
        private readonly string _rotuloDestino;
        private readonly string _etapaTitulo;
        private readonly string _textoAcaoFinal;

        private List<ItemDiffMigracao> _itensVisiveis = new List<ItemDiffMigracao>();
        private List<DiffChaveMigracao> _chavesVisiveis = new List<DiffChaveMigracao>();

        private CheckBox chkForcarTravados, chkOcultarIrrelevantes, chkOcultarDecididos;
        private DataGridView gridArquivos;
        private DataGridView gridChaves;
        private RichTextBox rtbInfo;
        private Label lblArqSel, lblResumo;
        private ModernButton btnMarcarTodos, btnManterTodos, btnArqIrrelevante, btnAplicar;
        private bool _preenchendo;

        public bool Confirmado { get; private set; }

        public FormRevisaoMigracaoConfigs(
            string chaveDirecao,
            string etapaId,
            string etapaTitulo,
            string rotuloOrigem,
            string rotuloDestino,
            List<ItemDiffMigracao> itens,
            string textoAcaoFinal = "Aplicar e Avançar")
        {
            _chaveDirecao = chaveDirecao ?? "E2B";
            _etapaId = etapaId ?? "E1";
            _etapaTitulo = etapaTitulo;
            _rotuloOrigem = rotuloOrigem;
            _rotuloDestino = rotuloDestino;
            _itens = itens ?? new List<ItemDiffMigracao>();
            _memoria = MigracaoMemoriaStore.Carregar();
            _textoAcaoFinal = string.IsNullOrWhiteSpace(textoAcaoFinal) ? "Aplicar e Avançar" : textoAcaoFinal;
            SincronizarMemoriaNosItens();
            MontarUi();
            PreencherArquivos();
        }

        private void SincronizarMemoriaNosItens()
        {
            foreach (var it in _itens)
            {
                it.ArquivoIrrelevante = _memoria.ArquivoEhIrrelevante(it.NomeCurto);
                if (it.ArquivoIrrelevante)
                    it.AcaoArquivoInteiro = AcaoMigracaoItem.Pendente;

                if (it.EhPorChaves)
                {
                    foreach (var c in it.Chaves)
                    {
                        c.Irrelevante = _memoria.ChaveEhIrrelevante(it.NomeCurto, c.Secao, c.Chave);
                        if (c.Irrelevante)
                        {
                            c.Acao = AcaoMigracaoItem.Pendente;
                            c.JaDecididoAntes = false;
                            continue;
                        }

                        if (_memoria.TentarObterDecisaoValida(
                            _chaveDirecao, _etapaId, it.NomeCurto, c.Secao, c.Chave,
                            c.ValorOrigemNovo, c.ValorDestinoAtual, out AcaoMigracaoItem salva))
                        {
                            c.Acao = salva;
                            c.JaDecididoAntes = true;
                        }
                    }
                }
                else if (!it.ArquivoIrrelevante)
                {
                    string shaOrig = it.BytesOrigem != null ? GameStorageService.CalcularGitBlobSha1(it.BytesOrigem) : "";
                    string markerDest = it.EhNovoNoDestino ? "(novo)" : "(existente)";
                    if (_memoria.TentarObterDecisaoValida(
                        _chaveDirecao, _etapaId, it.NomeCurto, "*", "*",
                        shaOrig, markerDest, out AcaoMigracaoItem salva))
                    {
                        it.AcaoArquivoInteiro = salva;
                        it.ArquivoJaDecididoAntes = true;
                    }
                }
            }
        }

        public bool TemAlgumItemPendenteVisivel()
        {
            return _itens.Any(i => !i.TudoIrrelevante && !i.TudoJaDecidido);
        }

        private void MontarUi()
        {
            DialogThemeHelper.AplicarTemaForm(
                this,
                $"{_etapaTitulo} — DE {_rotuloOrigem}  →  PARA {_rotuloDestino}",
                new Size(1120, 682));

            var topo = DialogThemeHelper.CriarCabecalho(
                1120, 74,
                $"{_etapaTitulo}   |   DE: {_rotuloOrigem}   →   PARA: {_rotuloDestino}",
                "Marque SUBSTITUIR (traz da origem), MANTER (salva decisão até o valor mudar) ou deixe em branco (pendente).",
                DialogThemeHelper.AccentRed);

            chkForcarTravados = new CheckBox
            {
                Text = "Forçar Imutável/Admin",
                Location = new Point(796, 8),
                AutoSize = true,
                ForeColor = Color.FromArgb(251, 191, 36),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            chkOcultarDecididos = new CheckBox
            {
                Text = "Ocultar já decididos (0)",
                Location = new Point(796, 29),
                AutoSize = true,
                Checked = true,
                ForeColor = Color.FromArgb(74, 222, 128),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            chkOcultarDecididos.CheckedChanged += (s, e) => { if (!_preenchendo) PreencherArquivos(); };

            chkOcultarIrrelevantes = new CheckBox
            {
                Text = "Ocultar irrelevantes (0)",
                Location = new Point(796, 50),
                AutoSize = true,
                Checked = true,
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            chkOcultarIrrelevantes.CheckedChanged += (s, e) => { if (!_preenchendo) PreencherArquivos(); };
            topo.Controls.AddRange(new Control[] { chkForcarTravados, chkOcultarDecididos, chkOcultarIrrelevantes });

            btnMarcarTodos = DialogThemeHelper.CriarBotao(
                $"✓ Substituir tudo ({_rotuloOrigem})",
                new Point(16, 84), new Size(242, 28),
                DialogThemeHelper.FillDarkGreen, DialogThemeHelper.AccentGreen);
            btnMarcarTodos.Click += (s, e) => DefinirTodos(AcaoMigracaoItem.Substituir);

            btnManterTodos = DialogThemeHelper.CriarBotao(
                $"◆ Manter tudo ({_rotuloDestino})",
                new Point(266, 84), new Size(242, 28),
                DialogThemeHelper.FillDarkAmber, DialogThemeHelper.AccentAmber);
            btnManterTodos.Click += (s, e) => DefinirTodos(AcaoMigracaoItem.Manter);

            gridArquivos = DialogThemeHelper.CriarGrid(new Point(16, 120), new Size(320, 494), readOnly: true);
            gridArquivos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Arquivo (.cfg)", FillWeight = 62 });
            gridArquivos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Decisão", FillWeight = 38 });
            gridArquivos.SelectionChanged += (s, e) => { if (!_preenchendo) ExibirSelecionado(); };

            var cardDir = new RoundedPanel
            {
                Location = new Point(348, 120),
                Size = new Size(756, 494),
                FillColor = DialogThemeHelper.BgCard,
                BorderColor = DialogThemeHelper.BorderCard,
                CornerRadius = 8
            };

            lblArqSel = new Label
            {
                Location = new Point(12, 10),
                Size = new Size(732, 20),
                ForeColor = DialogThemeHelper.AccentBlue,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };

            var btnArqSub = DialogThemeHelper.CriarBotao("✓ Substituir arq.", new Point(12, 36), new Size(146, 26), DialogThemeHelper.FillDarkGreen, DialogThemeHelper.AccentGreen);
            btnArqSub.Click += (s, e) => DefinirAtual(AcaoMigracaoItem.Substituir);

            var btnArqManter = DialogThemeHelper.CriarBotao("◆ Manter arq.", new Point(166, 36), new Size(134, 26), DialogThemeHelper.FillDarkAmber, DialogThemeHelper.AccentAmber);
            btnArqManter.Click += (s, e) => DefinirAtual(AcaoMigracaoItem.Manter);

            var btnArqLimpar = DialogThemeHelper.CriarBotao("↺ Deixar pendente", new Point(308, 36), new Size(144, 26), DialogThemeHelper.FillNeutral, DialogThemeHelper.BorderCard);
            btnArqLimpar.Click += (s, e) => DefinirAtual(AcaoMigracaoItem.Pendente);

            btnArqIrrelevante = DialogThemeHelper.CriarBotao("⊘ Ocultar (Irrelevante)", new Point(460, 36), new Size(204, 26), Color.FromArgb(26, 30, 42), Color.FromArgb(148, 163, 184));
            btnArqIrrelevante.Click += (s, e) => AlternarArquivoIrrelevanteAtual();

            gridChaves = DialogThemeHelper.CriarGrid(new Point(12, 70), new Size(732, 318), readOnly: false);
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Subst.", FillWeight = 8 });
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Manter", FillWeight = 8 });
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Irrel.", FillWeight = 7 });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Regra", FillWeight = 11, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chave", FillWeight = 20, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"ATUAL ({_rotuloDestino})", FillWeight = 15, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"ORIGEM ({_rotuloOrigem})", FillWeight = 15, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "RESULTADO", FillWeight = 16, ReadOnly = true });

            gridChaves.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (gridChaves.IsCurrentCellDirty) gridChaves.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            gridChaves.CellValueChanged += (s, e) =>
            {
                if (_preenchendo || e.RowIndex < 0) return;
                if (e.ColumnIndex == 0) AoMudarAcaoChave(e.RowIndex, AcaoMigracaoItem.Substituir);
                else if (e.ColumnIndex == 1) AoMudarAcaoChave(e.RowIndex, AcaoMigracaoItem.Manter);
                else if (e.ColumnIndex == 2) AoMudarIrrelevanteChave(e.RowIndex);
            };
            gridChaves.SelectionChanged += (s, e) =>
            {
                if (gridChaves.CurrentRow != null) MostrarInfoChave(gridChaves.CurrentRow.Index);
            };

            rtbInfo = new RichTextBox
            {
                Location = new Point(12, 396),
                Size = new Size(732, 86),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = DialogThemeHelper.BgInput,
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Consolas", 8.5F)
            };

            cardDir.Controls.AddRange(new Control[]
            {
                lblArqSel, btnArqSub, btnArqManter, btnArqLimpar, btnArqIrrelevante, gridChaves, rtbInfo
            });

            lblResumo = new Label
            {
                Location = new Point(16, 634),
                Size = new Size(730, 22),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold)
            };

            var btnPular = DialogThemeHelper.CriarBotao("Pular Etapa →", new Point(760, 628), new Size(134, 36), DialogThemeHelper.FillDarkAmber, DialogThemeHelper.AccentAmber);
            btnPular.Click += (s, e) => { DialogResult = DialogResult.Ignore; Close(); };

            btnAplicar = DialogThemeHelper.CriarBotao("✓ Confirmar e Aplicar", new Point(902, 628), new Size(202, 36), DialogThemeHelper.FillDarkGreen, DialogThemeHelper.AccentGreen);
            btnAplicar.Click += (s, e) =>
            {
                _memoria.RegistrarDecisoesDaEtapa(_chaveDirecao, _etapaId, _itens);
                Confirmado = true;
                DialogResult = DialogResult.OK;
                Close();
            };

            Controls.AddRange(new Control[] { topo, btnMarcarTodos, btnManterTodos, gridArquivos, cardDir, lblResumo, btnPular, btnAplicar });
        }

        private void PreencherArquivos(string preservarNomeCurto = null)
        {
            string nomeAntes = preservarNomeCurto ?? Atual(out _)?.NomeCurto;
            bool ocultarIrrel = chkOcultarIrrelevantes != null && chkOcultarIrrelevantes.Checked;
            bool ocultarDec = chkOcultarDecididos != null && chkOcultarDecididos.Checked;

            _preenchendo = true;
            try
            {
                gridArquivos.Rows.Clear();
                _itensVisiveis = _itens.Where(i =>
                {
                    if (ocultarIrrel && i.TudoIrrelevante) return false;
                    if (ocultarDec && i.TudoJaDecidido) return false;
                    return true;
                }).ToList();

                int idxSel = 0;
                for (int i = 0; i < _itensVisiveis.Count; i++)
                {
                    var it = _itensVisiveis[i];
                    string nomeExib = it.TudoIrrelevante ? ("⊘ " + it.NomeCurto)
                        : (it.TudoJaDecidido ? ("✓ " + it.NomeCurto) : it.NomeCurto);
                    gridArquivos.Rows.Add(nomeExib, ResumoItem(it));
                    ColorirLinhaArquivo(i);
                    if (!string.IsNullOrEmpty(nomeAntes) && string.Equals(it.NomeCurto, nomeAntes, StringComparison.OrdinalIgnoreCase))
                        idxSel = i;
                }
                if (gridArquivos.Rows.Count > 0)
                {
                    gridArquivos.Rows[idxSel].Selected = true;
                    gridArquivos.CurrentCell = gridArquivos.Rows[idxSel].Cells[0];
                }
            }
            finally { _preenchendo = false; }

            ExibirSelecionado();
            AtualizarResumo();
        }

        private ItemDiffMigracao Atual(out int idx)
        {
            idx = gridArquivos.CurrentRow != null ? gridArquivos.CurrentRow.Index : -1;
            return (idx >= 0 && idx < _itensVisiveis.Count) ? _itensVisiveis[idx] : null;
        }

        private void ExibirSelecionado()
        {
            var it = Atual(out _);
            _chavesVisiveis.Clear();

            if (it == null)
            {
                lblArqSel.Text = "Nenhum item pendente visível nesta etapa (desmarque os filtros no topo para revisar itens decididos/irrelevantes).";
                btnArqIrrelevante.Enabled = false;
                gridChaves.Rows.Clear();
                rtbInfo.Clear();
                return;
            }

            btnArqIrrelevante.Enabled = true;
            btnArqIrrelevante.Text = it.ArquivoIrrelevante ? "↺ Reexibir arquivo" : "⊘ Ocultar (Irrelevante)";
            btnArqIrrelevante.BorderColor = it.ArquivoIrrelevante ? DialogThemeHelper.AccentBlue : Color.FromArgb(148, 163, 184);
            btnArqIrrelevante.Invalidate();

            lblArqSel.Text = $"{it.NomeCurto}   |   DE {_rotuloOrigem}  →  PARA {_rotuloDestino}" +
                             (it.RegraArquivo != ModoTravaConfig.Neutro ? $"   [{TextoRegra(it.RegraArquivo)}]" : "") +
                             (it.ArquivoIrrelevante ? "   [IRRELEVANTE]" : "");

            bool ocultarIrrel = chkOcultarIrrelevantes != null && chkOcultarIrrelevantes.Checked;
            bool ocultarDec = chkOcultarDecididos != null && chkOcultarDecididos.Checked;

            _preenchendo = true;
            try
            {
                gridChaves.Rows.Clear();
                if (it.EhPorChaves)
                {
                    foreach (var c in it.Chaves)
                    {
                        if (ocultarIrrel && c.Irrelevante) continue;
                        if (ocultarDec && c.JaDecididoAntes) continue;

                        _chavesVisiveis.Add(c);
                        string k = string.IsNullOrEmpty(c.Secao) ? c.Chave : $"[{c.Secao}] {c.Chave}";
                        int r = gridChaves.Rows.Add(
                            c.Acao == AcaoMigracaoItem.Substituir,
                            c.Acao == AcaoMigracaoItem.Manter,
                            c.Irrelevante,
                            TextoRegra(c.Regra),
                            k,
                            c.ValorDestinoAtual,
                            c.ValorOrigemNovo,
                            TextoFinal(c));
                        ColorirLinhaChave(r, c);
                    }
                }
                else
                {
                    string fin = it.ArquivoIrrelevante
                        ? "⊘ Irrelevante"
                        : (it.AcaoArquivoInteiro == AcaoMigracaoItem.Substituir
                            ? $"✓ Substitui ({_rotuloOrigem})"
                            : (it.AcaoArquivoInteiro == AcaoMigracaoItem.Manter ? $"◆ Mantém ({_rotuloDestino})" : "Pendente"));

                    int r = gridChaves.Rows.Add(
                        it.AcaoArquivoInteiro == AcaoMigracaoItem.Substituir,
                        it.AcaoArquivoInteiro == AcaoMigracaoItem.Manter,
                        it.ArquivoIrrelevante,
                        TextoRegra(it.RegraArquivo),
                        "(Arquivo inteiro)",
                        it.EhNovoNoDestino ? "(não existe)" : "Existente",
                        "Novo/Alterado",
                        fin);
                    if (it.ArquivoIrrelevante)
                        gridChaves.Rows[r].DefaultCellStyle.ForeColor = Color.FromArgb(110, 120, 136);
                }
            }
            finally { _preenchendo = false; }

            if (gridChaves.Rows.Count > 0) MostrarInfoChave(0);
            else rtbInfo.Clear();
        }

        private void AlternarArquivoIrrelevanteAtual()
        {
            var it = Atual(out _);
            if (it == null) return;

            bool novoEstado = !it.ArquivoIrrelevante;
            _memoria.DefinirArquivoIrrelevante(it.NomeCurto, novoEstado);
            SincronizarMemoriaNosItens();
            PreencherArquivos(novoEstado && chkOcultarIrrelevantes.Checked ? null : it.NomeCurto);
        }

        private void AoMudarIrrelevanteChave(int r)
        {
            var it = Atual(out _);
            if (it == null) return;

            bool marcarIrrel = Convert.ToBoolean(gridChaves.Rows[r].Cells[2].Value ?? false);

            if (it.EhPorChaves)
            {
                if (r < 0 || r >= _chavesVisiveis.Count) return;
                var c = _chavesVisiveis[r];

                if (!marcarIrrel && it.ArquivoIrrelevante)
                    _memoria.DefinirArquivoIrrelevante(it.NomeCurto, false);

                _memoria.DefinirChaveIrrelevante(it.NomeCurto, c.Secao, c.Chave, marcarIrrel);
                SincronizarMemoriaNosItens();
                PreencherArquivos(it.NomeCurto);
            }
            else
            {
                _memoria.DefinirArquivoIrrelevante(it.NomeCurto, marcarIrrel);
                SincronizarMemoriaNosItens();
                PreencherArquivos(marcarIrrel && chkOcultarIrrelevantes.Checked ? null : it.NomeCurto);
            }
        }

        private void AoMudarAcaoChave(int r, AcaoMigracaoItem alvo)
        {
            var it = Atual(out int arqIdx);
            if (it == null) return;

            int colClicada = alvo == AcaoMigracaoItem.Substituir ? 0 : 1;
            bool marcado = Convert.ToBoolean(gridChaves.Rows[r].Cells[colClicada].Value ?? false);
            AcaoMigracaoItem novaAcao = marcado ? alvo : AcaoMigracaoItem.Pendente;

            if (it.EhPorChaves)
            {
                if (r < 0 || r >= _chavesVisiveis.Count) return;
                var c = _chavesVisiveis[r];

                if (novaAcao != AcaoMigracaoItem.Pendente && c.Irrelevante)
                {
                    AtualizarCellsAcao(r, AcaoMigracaoItem.Pendente);
                    lblResumo.Text = "Chave marcada como Irrelevante — desmarque 'Irrel.' primeiro.";
                    return;
                }
                if (novaAcao == AcaoMigracaoItem.Substituir && c.Regra != ModoTravaConfig.Neutro && !chkForcarTravados.Checked)
                {
                    AtualizarCellsAcao(r, c.Acao);
                    lblResumo.Text = $"Chave {TextoRegra(c.Regra)} — marque 'Forçar Imutável/Admin' no topo para substituir.";
                    return;
                }

                c.Acao = novaAcao;
                c.JaDecididoAntes = false;
                AtualizarCellsAcao(r, novaAcao);
                gridChaves.Rows[r].Cells[7].Value = TextoFinal(c);
                ColorirLinhaChave(r, c);
                MostrarInfoChave(r);
            }
            else
            {
                if (novaAcao == AcaoMigracaoItem.Substituir && it.RegraArquivo != ModoTravaConfig.Neutro && !chkForcarTravados.Checked)
                {
                    AtualizarCellsAcao(r, it.AcaoArquivoInteiro);
                    lblResumo.Text = $"Arquivo {TextoRegra(it.RegraArquivo)} — marque 'Forçar Imutável/Admin' no topo para substituir.";
                    return;
                }

                it.AcaoArquivoInteiro = novaAcao;
                it.ArquivoJaDecididoAntes = false;
                AtualizarCellsAcao(r, novaAcao);
                gridChaves.Rows[r].Cells[7].Value = novaAcao == AcaoMigracaoItem.Substituir
                    ? $"✓ Substitui ({_rotuloOrigem})"
                    : (novaAcao == AcaoMigracaoItem.Manter ? $"◆ Mantém ({_rotuloDestino})" : "Pendente");
            }

            gridArquivos.Rows[arqIdx].Cells[1].Value = ResumoItem(it);
            ColorirLinhaArquivo(arqIdx);
            AtualizarResumo();
        }

        private void AtualizarCellsAcao(int r, AcaoMigracaoItem acao)
        {
            _preenchendo = true;
            try
            {
                gridChaves.Rows[r].Cells[0].Value = acao == AcaoMigracaoItem.Substituir;
                gridChaves.Rows[r].Cells[1].Value = acao == AcaoMigracaoItem.Manter;
            }
            finally { _preenchendo = false; }
        }

        private void DefinirAtual(AcaoMigracaoItem acao)
        {
            var it = Atual(out int idx);
            if (it == null) return;
            AplicarAcaoNoItem(it, acao, chkForcarTravados.Checked);
            gridArquivos.Rows[idx].Cells[1].Value = ResumoItem(it);
            ColorirLinhaArquivo(idx);
            ExibirSelecionado();
            AtualizarResumo();
        }

        private void DefinirTodos(AcaoMigracaoItem acao)
        {
            for (int i = 0; i < _itensVisiveis.Count; i++)
            {
                AplicarAcaoNoItem(_itensVisiveis[i], acao, chkForcarTravados.Checked);
                gridArquivos.Rows[i].Cells[1].Value = ResumoItem(_itensVisiveis[i]);
                ColorirLinhaArquivo(i);
            }
            ExibirSelecionado();
            AtualizarResumo();
        }

        private static void AplicarAcaoNoItem(ItemDiffMigracao it, AcaoMigracaoItem acao, bool forcar)
        {
            if (it.ArquivoIrrelevante) return;

            if (it.EhPorChaves)
            {
                foreach (var c in it.Chaves)
                {
                    if (c.Irrelevante || c.JaDecididoAntes) continue;
                    if (acao == AcaoMigracaoItem.Substituir && !forcar && c.Regra != ModoTravaConfig.Neutro)
                        continue;
                    c.Acao = acao;
                }
            }
            else if (!it.ArquivoJaDecididoAntes)
            {
                if (acao == AcaoMigracaoItem.Substituir && !forcar && it.RegraArquivo != ModoTravaConfig.Neutro)
                    return;
                it.AcaoArquivoInteiro = acao;
            }
        }

        private void MostrarInfoChave(int r)
        {
            var it = Atual(out _);
            if (it == null || !it.EhPorChaves || r < 0 || r >= _chavesVisiveis.Count)
            {
                rtbInfo.Text = it != null ? $"Arquivo: {it.CaminhoRelativoRepo}" : "";
                return;
            }
            var c = _chavesVisiveis[r];
            rtbInfo.Clear();
            Esc(rtbInfo, $"[{c.Secao}] {c.Chave}   |   Regra: {TextoRegra(c.Regra)}" + (c.Irrelevante ? "   |   ⊘ IRRELEVANTE" : ""), DialogThemeHelper.AccentBlue);
            if (!string.IsNullOrWhiteSpace(c.Descricao))
                Esc(rtbInfo, "Descrição: " + c.Descricao.Replace("\r\n", " ").Replace("\n", " "), Color.FromArgb(203, 213, 225));
            Esc(rtbInfo, $"ATUAL ({_rotuloDestino}): {c.ValorDestinoAtual}   →   ORIGEM ({_rotuloOrigem}): {c.ValorOrigemNovo}", Color.FromArgb(226, 232, 240));
            Color corFim = c.Acao == AcaoMigracaoItem.Substituir ? DialogThemeHelper.AccentGreen
                : (c.Acao == AcaoMigracaoItem.Manter ? DialogThemeHelper.AccentAmber : DialogThemeHelper.TextSecondary);
            Esc(rtbInfo, "DECISÃO: " + TextoFinal(c), corFim);
        }

        private void AtualizarResumo()
        {
            int marcadosSub = _itens.Count(i => i.TemAlteracaoMarcada);
            int qtdIrrel = 0, qtdDec = 0;

            foreach (var it in _itens)
            {
                if (it.ArquivoIrrelevante) qtdIrrel++;
                else if (it.EhPorChaves)
                {
                    qtdIrrel += it.Chaves.Count(c => c.Irrelevante);
                    qtdDec += it.Chaves.Count(c => !c.Irrelevante && c.JaDecididoAntes);
                }
                else if (it.ArquivoJaDecididoAntes) qtdDec++;
            }

            if (chkOcultarIrrelevantes != null)
                chkOcultarIrrelevantes.Text = $"Ocultar irrelevantes ({qtdIrrel})";
            if (chkOcultarDecididos != null)
                chkOcultarDecididos.Text = $"Ocultar já decididos ({qtdDec})";

            lblResumo.Text = $"DE {_rotuloOrigem} → PARA {_rotuloDestino}  •  {marcadosSub} arquivo(s) para substituir  •  {qtdDec} já decidido(s) anteriormente";
            btnAplicar.Text = marcadosSub > 0
                ? $"✓ {_textoAcaoFinal} ({marcadosSub})"
                : $"✓ Salvar Decisões e {_textoAcaoFinal}";
            btnAplicar.Invalidate();
        }

        private void ColorirLinhaArquivo(int idx)
        {
            var it = _itensVisiveis[idx];
            var cell0 = gridArquivos.Rows[idx].Cells[0];
            var cell1 = gridArquivos.Rows[idx].Cells[1];
            if (it.TudoIrrelevante)
            {
                cell0.Style.ForeColor = Color.FromArgb(110, 120, 136);
                cell1.Style.ForeColor = Color.FromArgb(110, 120, 136);
            }
            else if (it.TudoJaDecidido)
            {
                cell0.Style.ForeColor = Color.FromArgb(148, 163, 184);
                cell1.Style.ForeColor = DialogThemeHelper.AccentGreen;
            }
            else
            {
                cell0.Style.ForeColor = Color.FromArgb(236, 240, 246);
                cell1.Style.ForeColor = it.TemAlteracaoMarcada ? DialogThemeHelper.AccentGreen : Color.FromArgb(251, 191, 36);
            }
            cell1.Style.SelectionForeColor = cell1.Style.ForeColor;
        }

        private void ColorirLinhaChave(int r, DiffChaveMigracao c)
        {
            if (c.Irrelevante)
            {
                Color muted = Color.FromArgb(108, 118, 134);
                for (int col = 3; col <= 7; col++)
                    gridChaves.Rows[r].Cells[col].Style.ForeColor = muted;
                return;
            }
            gridChaves.Rows[r].Cells[3].Style.ForeColor = c.Regra == ModoTravaConfig.Imutavel
                ? Color.FromArgb(251, 113, 133)
                : (c.Regra == ModoTravaConfig.Admin ? DialogThemeHelper.AccentBlue : Color.FromArgb(148, 163, 184));

            gridChaves.Rows[r].Cells[7].Style.ForeColor = c.Acao == AcaoMigracaoItem.Substituir
                ? DialogThemeHelper.AccentGreen
                : (c.Acao == AcaoMigracaoItem.Manter ? DialogThemeHelper.AccentAmber : Color.FromArgb(190, 200, 214));
        }

        private static string ResumoItem(ItemDiffMigracao it)
        {
            if (it.TudoIrrelevante) return "⊘ Irrelev.";
            if (it.TudoJaDecidido) return "✓ Decidido";
            if (it.EhPorChaves)
            {
                int sub = it.Chaves.Count(c => !c.Irrelevante && c.Acao == AcaoMigracaoItem.Substituir);
                int man = it.Chaves.Count(c => !c.Irrelevante && c.Acao == AcaoMigracaoItem.Manter);
                int vis = it.Chaves.Count(c => !c.Irrelevante);
                if (sub == 0 && man == 0) return $"Pendente ({vis})";
                return $"✓{sub} ◆{man}/{vis}";
            }
            return it.AcaoArquivoInteiro == AcaoMigracaoItem.Substituir ? "✓ Substituir"
                : (it.AcaoArquivoInteiro == AcaoMigracaoItem.Manter ? "◆ Manter" : "Pendente");
        }

        private static string TextoRegra(ModoTravaConfig m)
            => m == ModoTravaConfig.Imutavel ? "🔒 Imutável" : (m == ModoTravaConfig.Admin ? "👑 Admin" : "Neutro");

        private static string TextoFinal(DiffChaveMigracao c)
        {
            if (c.Irrelevante) return "⊘ Irrelevante";
            if (c.Acao == AcaoMigracaoItem.Substituir) return $"✓ {c.ValorOrigemNovo}";
            if (c.Acao == AcaoMigracaoItem.Manter) return $"◆ Mantém ({c.ValorDestinoAtual})";
            return "Pendente";
        }

        private static void Esc(RichTextBox rtb, string txt, Color cor)
        {
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionColor = cor;
            rtb.AppendText(txt + Environment.NewLine);
        }
    }
}
