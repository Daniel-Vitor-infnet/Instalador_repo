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
    internal sealed class DirecaoMigracaoCanal
    {
        public bool OrigemEhBeta { get; set; }
        public string PastaOrigem { get; set; } = "";
        public string PastaDestino { get; set; } = "";
        public string NomeOrigem => OrigemEhBeta ? "BETA" : "ESTÁVEL";
        public string NomeDestino => OrigemEhBeta ? "ESTÁVEL" : "BETA";
        public string RepoGitOrigem => OrigemEhBeta ? AppConfig.GitHubRepoBeta : AppConfig.GitHubRepo;
        public string BranchGitOrigem => OrigemEhBeta ? AppConfig.GitHubBranchBeta : AppConfig.GitHubBranch;
        public string RepoGitDestino => OrigemEhBeta ? AppConfig.GitHubRepo : AppConfig.GitHubRepoBeta;
        public string BranchGitDestino => OrigemEhBeta ? AppConfig.GitHubBranch : AppConfig.GitHubBranchBeta;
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
        public bool Aplicar { get; set; }
        public bool Irrelevante { get; set; }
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
        public bool AplicarArquivoInteiro { get; set; }
        public bool ArquivoIrrelevante { get; set; }

        public bool TemAlteracaoMarcada =>
            ArquivoIrrelevante
                ? false
                : ((EhCfg && !EhNovoNoDestino && Chaves.Count > 0)
                    ? Chaves.Any(c => c.Aplicar && !c.Irrelevante)
                    : AplicarArquivoInteiro);

        public bool TudoIrrelevante =>
            ArquivoIrrelevante ||
            (EhCfg && !EhNovoNoDestino && Chaves.Count > 0 && Chaves.All(c => c.Irrelevante));
    }

    internal sealed class MigracaoIrrelevantesStore
    {
        private readonly HashSet<string> _arquivos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _chaves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private static string NormArq(string nomeCurto) => (nomeCurto ?? "").Trim().Replace('\\', '/').TrimStart('/');
        private static string ChaveId(string nomeCurto, string secao, string chave)
            => NormArq(nomeCurto) + "|" + (secao ?? "").Trim() + "|" + (chave ?? "").Trim();

        public static MigracaoIrrelevantesStore Carregar()
        {
            var store = new MigracaoIrrelevantesStore();
            try
            {
                if (!File.Exists(AppConfig.CaminhoMigracaoIrrelevantes))
                    return store;

                foreach (string raw in File.ReadAllLines(AppConfig.CaminhoMigracaoIrrelevantes, Encoding.UTF8))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.StartsWith("#") || l.StartsWith(";")) continue;
                    string[] p = l.Split('|');
                    if (p.Length == 2 && p[1].Trim() == "*")
                    {
                        string a = NormArq(p[0]);
                        if (a.Length > 0) store._arquivos.Add(a);
                    }
                    else if (p.Length >= 3)
                    {
                        string a = NormArq(p[0]);
                        string s = p[1].Trim();
                        string k = string.Join("|", p.Skip(2)).Trim();
                        if (a.Length > 0 && k.Length > 0) store._chaves.Add(a + "|" + s + "|" + k);
                    }
                }
            }
            catch { }
            return store;
        }

        public void Salvar()
        {
            try
            {
                Directory.CreateDirectory(AppConfig.PastaDadosAppLocal);
                var linhas = new List<string>
                {
                    "# Itens irrelevantes na migracao Estavel <-> Beta (exclusivo ADM local)",
                    "# Formatos: Arquivo.cfg|*   OU   Arquivo.cfg|Secao|Chave"
                };
                foreach (string a in _arquivos.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    linhas.Add(a + "|*");
                foreach (string c in _chaves.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                    linhas.Add(c);

                File.WriteAllLines(AppConfig.CaminhoMigracaoIrrelevantes, linhas, AppConfig.Utf8SemBom);
            }
            catch { }
        }

        public bool ArquivoEhIrrelevante(string nomeCurto) => _arquivos.Contains(NormArq(nomeCurto));

        public bool ChaveEhIrrelevante(string nomeCurto, string secao, string chave)
            => ArquivoEhIrrelevante(nomeCurto) || _chaves.Contains(ChaveId(nomeCurto, secao, chave));

        public void DefinirArquivoIrrelevante(string nomeCurto, bool valor)
        {
            string a = NormArq(nomeCurto);
            if (a.Length == 0) return;
            if (valor) _arquivos.Add(a);
            else _arquivos.Remove(a);
            Salvar();
        }

        public void DefinirChaveIrrelevante(string nomeCurto, string secao, string chave, bool valor)
        {
            string id = ChaveId(nomeCurto, secao, chave);
            if (valor) _chaves.Add(id);
            else _chaves.Remove(id);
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
            string dirCfgOrig = Path.Combine(pastaOrigem, AppConfig.PastaBepInEx, "config");
            if (!Directory.Exists(dirCfgOrig)) return itens;

            foreach (string arqOrig in Directory.GetFiles(dirCfgOrig, "*.*", SearchOption.AllDirectories))
            {
                string relDentro = GameStorageService.ObterCaminhoRelativo(dirCfgOrig, arqOrig).Replace('\\', '/');
                string relRepo = AppConfig.PastaBepInEx + "/config/" + relDentro;
                string arqDest = Path.Combine(pastaDestino, AppConfig.PastaBepInEx, "config", relDentro.Replace('/', Path.DirectorySeparatorChar));

                if (File.Exists(arqDest) &&
                    string.Equals(GameStorageService.CalcularGitBlobSha1(arqOrig), GameStorageService.CalcularGitBlobSha1(arqDest), StringComparison.OrdinalIgnoreCase))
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
                    string.Equals(GameStorageService.CalcularGitBlobSha1(arqDest), GameStorageService.CalcularGitBlobSha1(kv.Value), StringComparison.OrdinalIgnoreCase))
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
                var mapaDest = ConfigLocksAdminService.ExtrairMapaValoresSimples(txtDest);
                var parsedOrig = ConfigLocksAdminService.ParseConteudoCfgRemoto(relRepo, "", txtOrig, regras);

                foreach (var cOrig in parsedOrig.Chaves)
                {
                    string lookup = cOrig.Secao + "\u001F" + cOrig.Chave;
                    bool temDest = mapaDest.TryGetValue(lookup, out string valDest);
                    if (temDest && ValoresEquivalentes(valDest, cOrig.ValorGitBeta))
                        continue;

                    ModoTravaConfig regraEfetiva = regraArq != ModoTravaConfig.Neutro
                        ? regraArq
                        : ConfigLocksAdminService.ObterModoEfetivoChave(relRepo, cOrig.Secao, cOrig.Chave, regras);

                    // Sugestao inteligente: no Git Destino, Imutavel ja vem marcado (so Git muda) e Admin desmarcado
                    bool sugerirMarcar = sugerirImutavelMarcado && regraEfetiva == ModoTravaConfig.Imutavel;

                    item.Chaves.Add(new DiffChaveMigracao
                    {
                        Secao = cOrig.Secao,
                        Chave = cOrig.Chave,
                        Descricao = cOrig.Descricao,
                        ValorPadrao = cOrig.ValorPadrao,
                        ValorDestinoAtual = temDest ? valDest : "(não existe)",
                        ValorOrigemNovo = cOrig.ValorGitBeta,
                        Regra = regraEfetiva,
                        Aplicar = sugerirMarcar
                    });
                }

                if (item.Chaves.Count == 0)
                    return null;
            }
            else
            {
                item.AplicarArquivoInteiro = sugerirImutavelMarcado && regraArq == ModoTravaConfig.Imutavel;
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

                if (it.EhCfg && !it.EhNovoNoDestino && it.Chaves.Count > 0 && File.Exists(dest))
                {
                    string txtDest = File.ReadAllText(dest, Encoding.UTF8);
                    string resultado = AplicarChavesNoCfg(txtDest, it.Chaves);
                    GameStorageService.EscreverTextoSeguro(dest, resultado);
                    alterados++;
                }
                else if (it.BytesOrigem != null)
                {
                    GameStorageService.EscreverBytesSeguro(dest, it.BytesOrigem);
                    alterados++;
                }
            }
            return alterados;
        }

        // Copia mods/plugins/patchers do Beta -> Estavel (so usado no sentido Beta -> Estavel)
        public static int CopiarModsExtrasBetaParaEstavel(
            string pastaBeta,
            string pastaEstavel,
            Dictionary<string, string> arquivosGitEstavel,
            Action<string, string> aoLog)
        {
            int copiados = 0;
            string[] subpastas = { AppConfig.PastaBepInEx + "/plugins/", AppConfig.PastaBepInEx + "/patchers/" };

            foreach (string pref in subpastas)
            {
                string dirOrig = SyncConfigService.CombinarCaminhoRelativo(pastaBeta, pref.TrimEnd('/'));
                if (!Directory.Exists(dirOrig)) continue;

                foreach (string arq in Directory.GetFiles(dirOrig, "*.*", SearchOption.AllDirectories))
                {
                    string relDentro = GameStorageService.ObterCaminhoRelativo(dirOrig, arq).Replace('\\', '/');
                    if (pref.EndsWith("/plugins/", StringComparison.OrdinalIgnoreCase) &&
                        relDentro.StartsWith(GraficoService.PastaGrafico + "/", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string relRepo = pref + relDentro;
                    string dest = SyncConfigService.CombinarCaminhoRelativo(pastaEstavel, relRepo);

                    if (!File.Exists(dest) ||
                        !string.Equals(GameStorageService.CalcularGitBlobSha1(arq), GameStorageService.CalcularGitBlobSha1(dest), StringComparison.OrdinalIgnoreCase))
                    {
                        GameStorageService.CopiarArquivoSeguro(arq, dest);
                        copiados++;
                    }
                }
            }

            // Remove arquivos oficiais do Beta que nao pertencem ao Estavel (evita incompatibilidade!)
            var manifestBeta = SyncConfigService.LerManifestoLocal(pastaBeta);
            int removidosIncomp = 0;
            foreach (var par in manifestBeta)
            {
                string rel = par.Key;
                if (SyncConfigService.EhItemPastaConfig(rel)) continue;
                if (arquivosGitEstavel != null && arquivosGitEstavel.ContainsKey(rel)) continue;

                string dest = SyncConfigService.CombinarCaminhoRelativo(pastaEstavel, rel);
                if (File.Exists(dest))
                {
                    GameStorageService.ExcluirArquivoSeguro(dest);
                    removidosIncomp++;
                    aoLog?.Invoke("MIGRAR", "Removido exclusivo do Beta (compatibilidade Estável): " + rel);
                }
            }

            if (copiados > 0 || removidosIncomp > 0)
                aoLog?.Invoke("MIGRAR", $"Mods Beta → Estável: {copiados} copiado(s), {removidosIncomp} exclusivo(s) do Beta limpo(s).");

            return copiados;
        }

        private static string AplicarChavesNoCfg(string textoDestino, List<DiffChaveMigracao> chaves)
        {
            var porId = new Dictionary<string, DiffChaveMigracao>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in chaves)
                if (c.Aplicar && !c.Irrelevante) porId[c.Secao + "\u001F" + c.Chave] = c;

            var linhas = new List<string>(textoDestino.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace("\r", "\n").Split('\n'));
            var aplicadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string secaoAtual = "";

            for (int i = 0; i < linhas.Count; i++)
            {
                string trim = linhas[i].Trim();
                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";")) continue;
                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    continue;
                }
                int eq = linhas[i].IndexOf('=');
                if (eq <= 0) continue;

                string chave = linhas[i].Substring(0, eq).Trim();
                string id = secaoAtual + "\u001F" + chave;
                if (porId.TryGetValue(id, out var d))
                {
                    string pref = linhas[i].Substring(0, eq).TrimEnd();
                    linhas[i] = string.IsNullOrEmpty(d.ValorOrigemNovo) ? (pref + " =") : (pref + " = " + d.ValorOrigemNovo);
                    aplicadas.Add(id);
                }
            }

            // Insere chaves novas que ainda nao existiam no destino
            foreach (var kv in porId)
            {
                if (aplicadas.Contains(kv.Key)) continue;
                var d = kv.Value;
                InserirChaveNaSecao(linhas, d.Secao, d.Chave, d.ValorOrigemNovo);
            }

            return string.Join(Environment.NewLine, linhas) + Environment.NewLine;
        }

        private static void InserirChaveNaSecao(List<string> linhas, string secao, string chave, string valor)
        {
            string linhaNova = string.IsNullOrEmpty(valor) ? (chave + " =") : (chave + " = " + valor);
            if (string.IsNullOrEmpty(secao))
            {
                linhas.Add(linhaNova);
                return;
            }

            int idxSec = -1, idxProx = linhas.Count;
            for (int i = 0; i < linhas.Count; i++)
            {
                string t = linhas[i].Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    string nome = t.Substring(1, t.Length - 2).Trim();
                    if (idxSec < 0)
                    {
                        if (string.Equals(nome, secao, StringComparison.OrdinalIgnoreCase)) idxSec = i;
                    }
                    else
                    {
                        idxProx = i;
                        break;
                    }
                }
            }

            if (idxSec >= 0)
                linhas.Insert(idxProx, linhaNova);
            else
            {
                linhas.Add("");
                linhas.Add("[" + secao + "]");
                linhas.Add(linhaNova);
            }
        }

        private static ModoTravaConfig ObterRegraArquivoInteiro(string relRepo, List<RegraTravaConfig> regras)
        {
            if (regras == null) return ModoTravaConfig.Neutro;
            foreach (var r in regras)
                if (r.EhArquivoInteiro && ConfigLocksAdminService.RegraCasaComCaminhoRepo(r, relRepo))
                    return r.Modo;
            return ModoTravaConfig.Neutro;
        }

        private static bool ValoresEquivalentes(string a, string b)
        {
            string na = (a ?? "").Trim();
            string nb = (b ?? "").Trim();
            if (string.Equals(na, nb, StringComparison.Ordinal)) return true;
            if (bool.TryParse(na, out bool ba) && bool.TryParse(nb, out bool bb)) return ba == bb;
            if (decimal.TryParse(na, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal da) &&
                decimal.TryParse(nb, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal db))
                return da == db;
            return false;
        }
    }

    // =========================================================================
    // DIALOGO 1: ESCOLHER DIRECAO DA MIGRACAO (ESTAVEL -> BETA ou BETA -> ESTAVEL)
    // =========================================================================
    internal sealed class FormEscolherDirecaoMigracao : Form
    {
        public bool? EscolheuBetaParaEstavel { get; private set; }

        public FormEscolherDirecaoMigracao(string statusEstavel, string statusBeta, bool temEstavel, bool temBeta)
        {
            Text = "Migrar Arquivos Entre Versões (ADM)";
            ClientSize = new Size(560, 326);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(11, 14, 19);
            ForeColor = Color.FromArgb(242, 244, 248);
            Font = new Font("Segoe UI", 9.25F);

            var topo = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.FromArgb(18, 22, 30) };
            topo.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 2, BackColor = Color.FromArgb(239, 68, 68) });
            topo.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(44, 51, 64) });
            topo.Controls.Add(new Label
            {
                Text = "Escolha a direção da migração (sua versão ativa atual NÃO será trocada)",
                Location = new Point(16, 18),
                Size = new Size(528, 22),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.75F, FontStyle.Bold),
                BackColor = Color.Transparent
            });

            var cardInfo = new RoundedPanel
            {
                Location = new Point(18, 72),
                Size = new Size(524, 66),
                FillColor = Color.FromArgb(19, 24, 33),
                BorderColor = Color.FromArgb(44, 53, 70),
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

            var btnEstParaBeta = new ModernButton
            {
                Text = "ESTÁVEL  →  BETA\n1) Estável Local  →  2) Git Estável  →  3) Git Beta",
                Location = new Point(18, 152),
                Size = new Size(254, 96),
                FillColor = Color.FromArgb(22, 32, 46),
                BorderColor = Color.FromArgb(56, 189, 248),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Enabled = temEstavel && temBeta
            };
            btnEstParaBeta.Click += (s, e) => { EscolheuBetaParaEstavel = false; DialogResult = DialogResult.OK; Close(); };

            var btnBetaParaEst = new ModernButton
            {
                Text = "BETA  →  ESTÁVEL\n1) Beta Local  →  2) Git Beta  →  3) Git Estável (+ mods)",
                Location = new Point(288, 152),
                Size = new Size(254, 96),
                FillColor = Color.FromArgb(36, 26, 16),
                BorderColor = Color.FromArgb(239, 68, 68),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Enabled = temEstavel && temBeta
            };
            btnBetaParaEst.Click += (s, e) => { EscolheuBetaParaEstavel = true; DialogResult = DialogResult.OK; Close(); };

            var btnCancelar = new ModernButton
            {
                Text = "Cancelar",
                Location = new Point(422, 266),
                Size = new Size(120, 38),
                FillColor = Color.FromArgb(24, 29, 38),
                BorderColor = Color.FromArgb(64, 74, 92),
                DialogResult = DialogResult.Cancel
            };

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
    // DIALOGO 2: REVISAO INTERATIVA DE CONFIGS (ETAPA 1 LOCAL / ETAPA 2 ONLINE)
    // =========================================================================
    internal sealed class FormRevisaoMigracaoConfigs : Form
    {
        private readonly List<ItemDiffMigracao> _itens;
        private readonly MigracaoIrrelevantesStore _irrelevantes;
        private readonly string _rotuloOrigem;
        private readonly string _rotuloDestino;
        private readonly string _etapaTitulo;
        private readonly string _textoAcaoFinal;

        private List<ItemDiffMigracao> _itensVisiveis = new List<ItemDiffMigracao>();
        private List<DiffChaveMigracao> _chavesVisiveis = new List<DiffChaveMigracao>();

        private CheckBox chkForcarTravados, chkOcultarIrrelevantes;
        private DataGridView gridArquivos;
        private DataGridView gridChaves;
        private RichTextBox rtbInfo;
        private Label lblArqSel, lblResumo;
        private ModernButton btnMarcarTodos, btnDesmarcarTodos, btnArqIrrelevante, btnAplicar;
        private bool _preenchendo;

        public bool Confirmado { get; private set; }

        public FormRevisaoMigracaoConfigs(
            string etapaTitulo,
            string rotuloOrigem,
            string rotuloDestino,
            List<ItemDiffMigracao> itens,
            string textoAcaoFinal = "Aplicar e Avançar")
        {
            _etapaTitulo = etapaTitulo;
            _rotuloOrigem = rotuloOrigem;
            _rotuloDestino = rotuloDestino;
            _itens = itens ?? new List<ItemDiffMigracao>();
            _irrelevantes = MigracaoIrrelevantesStore.Carregar();
            _textoAcaoFinal = string.IsNullOrWhiteSpace(textoAcaoFinal) ? "Aplicar e Avançar" : textoAcaoFinal;
            SincronizarIrrelevantesNosItens();
            MontarUi();
            PreencherArquivos();
        }

        private void SincronizarIrrelevantesNosItens()
        {
            foreach (var it in _itens)
            {
                it.ArquivoIrrelevante = _irrelevantes.ArquivoEhIrrelevante(it.NomeCurto);
                if (it.ArquivoIrrelevante)
                    it.AplicarArquivoInteiro = false;

                foreach (var c in it.Chaves)
                {
                    c.Irrelevante = _irrelevantes.ChaveEhIrrelevante(it.NomeCurto, c.Secao, c.Chave);
                    if (c.Irrelevante)
                        c.Aplicar = false;
                }
            }
        }

        private void MontarUi()
        {
            Text = $"{_etapaTitulo} — DE {_rotuloOrigem}  →  PARA {_rotuloDestino}";
            ClientSize = new Size(1100, 668);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(11, 14, 19);
            ForeColor = Color.FromArgb(242, 244, 248);
            Font = new Font("Segoe UI", 9F);

            var topo = new Panel { Location = new Point(0, 0), Size = new Size(1100, 68), BackColor = Color.FromArgb(18, 22, 30) };
            topo.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 2, BackColor = Color.FromArgb(239, 68, 68) });
            topo.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.FromArgb(44, 51, 64) });

            topo.Controls.Add(new Label
            {
                Location = new Point(16, 10),
                Size = new Size(760, 22),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.75F, FontStyle.Bold),
                BackColor = Color.Transparent,
                Text = $"{_etapaTitulo}   |   DE: {_rotuloOrigem}   →   PARA: {_rotuloDestino}"
            });
            topo.Controls.Add(new Label
            {
                Location = new Point(16, 36),
                Size = new Size(760, 18),
                ForeColor = Color.FromArgb(158, 168, 184),
                Font = new Font("Segoe UI", 8.25F),
                BackColor = Color.Transparent,
                Text = "Veja a coluna 'RESULTADO FINAL' para saber exatamente como vai ficar. Chaves desmarcadas mantêm o valor atual do destino."
            });

            chkForcarTravados = new CheckBox
            {
                Text = "Permitir forçar Imutável / Admin",
                Location = new Point(814, 12),
                AutoSize = true,
                ForeColor = Color.FromArgb(251, 191, 36),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            chkOcultarIrrelevantes = new CheckBox
            {
                Text = "Ocultar irrelevantes (0)",
                Location = new Point(814, 38),
                AutoSize = true,
                Checked = true,
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            chkOcultarIrrelevantes.CheckedChanged += (s, e) => { if (!_preenchendo) PreencherArquivos(); };
            topo.Controls.AddRange(new Control[] { chkForcarTravados, chkOcultarIrrelevantes });

            btnMarcarTodos = CriarBtn($"✓ Trazer tudo de {_rotuloOrigem}", new Point(16, 78), new Size(236, 28), Color.FromArgb(15, 42, 28), Color.FromArgb(34, 197, 94));
            btnMarcarTodos.Click += (s, e) => DefinirTodos(true);

            btnDesmarcarTodos = CriarBtn($"✕ Manter tudo de {_rotuloDestino}", new Point(260, 78), new Size(236, 28), Color.FromArgb(36, 28, 16), Color.FromArgb(245, 158, 11));
            btnDesmarcarTodos.Click += (s, e) => DefinirTodos(false);

            gridArquivos = CriarGrid(new Point(16, 114), new Size(320, 490), readOnly: true);
            gridArquivos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Arquivo (.cfg)", FillWeight = 62 });
            gridArquivos.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Resultado", FillWeight = 38 });
            gridArquivos.SelectionChanged += (s, e) => { if (!_preenchendo) ExibirSelecionado(); };

            var cardDir = new RoundedPanel
            {
                Location = new Point(348, 114),
                Size = new Size(736, 490),
                FillColor = Color.FromArgb(19, 24, 33),
                BorderColor = Color.FromArgb(44, 53, 70),
                CornerRadius = 8
            };

            lblArqSel = new Label
            {
                Location = new Point(12, 10),
                Size = new Size(712, 20),
                ForeColor = Color.FromArgb(56, 189, 248),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };

            var btnArqSim = CriarBtn("✓ Marcar arquivo", new Point(12, 36), new Size(156, 26), Color.FromArgb(15, 42, 28), Color.FromArgb(34, 197, 94));
            btnArqSim.Click += (s, e) => DefinirAtual(true);
            var btnArqNao = CriarBtn("✕ Desmarcar arquivo", new Point(176, 36), new Size(164, 26), Color.FromArgb(36, 28, 16), Color.FromArgb(245, 158, 11));
            btnArqNao.Click += (s, e) => DefinirAtual(false);
            btnArqIrrelevante = CriarBtn("⊘ Ocultar arquivo (Irrelevante)", new Point(348, 36), new Size(228, 26), Color.FromArgb(26, 30, 42), Color.FromArgb(148, 163, 184));
            btnArqIrrelevante.Click += (s, e) => AlternarArquivoIrrelevanteAtual();

            gridChaves = CriarGrid(new Point(12, 70), new Size(712, 314), readOnly: false);
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Mudar", FillWeight = 8 });
            gridChaves.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Irrel.", FillWeight = 8 });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Regra", FillWeight = 12, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Chave", FillWeight = 21, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"ATUAL ({_rotuloDestino})", FillWeight = 16, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = $"ORIGEM ({_rotuloOrigem})", FillWeight = 16, ReadOnly = true });
            gridChaves.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "RESULTADO FINAL", FillWeight = 19, ReadOnly = true });

            gridChaves.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (gridChaves.IsCurrentCellDirty) gridChaves.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            gridChaves.CellValueChanged += (s, e) =>
            {
                if (_preenchendo || e.RowIndex < 0) return;
                if (e.ColumnIndex == 0) AoMudarCheckboxChave(e.RowIndex);
                else if (e.ColumnIndex == 1) AoMudarIrrelevanteChave(e.RowIndex);
            };
            gridChaves.SelectionChanged += (s, e) =>
            {
                if (gridChaves.CurrentRow != null) MostrarInfoChave(gridChaves.CurrentRow.Index);
            };

            rtbInfo = new RichTextBox
            {
                Location = new Point(12, 392),
                Size = new Size(712, 86),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(11, 13, 18),
                ForeColor = Color.FromArgb(226, 232, 240),
                Font = new Font("Consolas", 8.5F)
            };

            cardDir.Controls.AddRange(new Control[] { lblArqSel, btnArqSim, btnArqNao, btnArqIrrelevante, gridChaves, rtbInfo });

            lblResumo = new Label
            {
                Location = new Point(16, 622),
                Size = new Size(710, 22),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold)
            };

            var btnPular = CriarBtn("Pular Etapa →", new Point(740, 616), new Size(134, 36), Color.FromArgb(36, 28, 16), Color.FromArgb(245, 158, 11));
            btnPular.Click += (s, e) => { DialogResult = DialogResult.Ignore; Close(); };

            btnAplicar = CriarBtn("✓ Confirmar e Aplicar", new Point(882, 616), new Size(202, 36), Color.FromArgb(15, 42, 28), Color.FromArgb(34, 197, 94));
            btnAplicar.Click += (s, e) => { Confirmado = true; DialogResult = DialogResult.OK; Close(); };

            Controls.AddRange(new Control[] { topo, btnMarcarTodos, btnDesmarcarTodos, gridArquivos, cardDir, lblResumo, btnPular, btnAplicar });
        }

        private void PreencherArquivos(string preservarNomeCurto = null)
        {
            string nomeAntes = preservarNomeCurto ?? Atual(out _)?.NomeCurto;
            bool ocultar = chkOcultarIrrelevantes != null && chkOcultarIrrelevantes.Checked;

            _preenchendo = true;
            try
            {
                gridArquivos.Rows.Clear();
                _itensVisiveis = ocultar
                    ? _itens.Where(i => !i.TudoIrrelevante).ToList()
                    : new List<ItemDiffMigracao>(_itens);

                int idxSel = 0;
                for (int i = 0; i < _itensVisiveis.Count; i++)
                {
                    var it = _itensVisiveis[i];
                    string nomeExib = it.TudoIrrelevante ? ("⊘ " + it.NomeCurto) : it.NomeCurto;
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
                lblArqSel.Text = "Todos os itens desta etapa estão ocultos como irrelevantes (desmarque 'Ocultar irrelevantes' acima para ver).";
                btnArqIrrelevante.Enabled = false;
                gridChaves.Rows.Clear();
                rtbInfo.Clear();
                return;
            }

            btnArqIrrelevante.Enabled = true;
            btnArqIrrelevante.Text = it.ArquivoIrrelevante ? "↺ Reexibir arquivo (Irrelevante)" : "⊘ Ocultar arquivo (Irrelevante)";
            btnArqIrrelevante.BorderColor = it.ArquivoIrrelevante ? Color.FromArgb(56, 189, 248) : Color.FromArgb(148, 163, 184);
            btnArqIrrelevante.Invalidate();

            lblArqSel.Text = $"{it.NomeCurto}   |   DE {_rotuloOrigem}  →  PARA {_rotuloDestino}" +
                             (it.RegraArquivo != ModoTravaConfig.Neutro ? $"   [{TextoRegra(it.RegraArquivo)}]" : "") +
                             (it.ArquivoIrrelevante ? "   [IRRELEVANTE]" : "");

            bool ocultar = chkOcultarIrrelevantes != null && chkOcultarIrrelevantes.Checked;

            _preenchendo = true;
            try
            {
                gridChaves.Rows.Clear();
                if (it.EhCfg && !it.EhNovoNoDestino && it.Chaves.Count > 0)
                {
                    foreach (var c in it.Chaves)
                    {
                        if (ocultar && c.Irrelevante) continue;
                        _chavesVisiveis.Add(c);
                        string k = string.IsNullOrEmpty(c.Secao) ? c.Chave : $"[{c.Secao}] {c.Chave}";
                        int r = gridChaves.Rows.Add(c.Aplicar, c.Irrelevante, TextoRegra(c.Regra), k, c.ValorDestinoAtual, c.ValorOrigemNovo, TextoFinal(c));
                        ColorirLinhaChave(r, c);
                    }
                }
                else
                {
                    string fin = it.ArquivoIrrelevante
                        ? "⊘ Irrelevante (Ignorado)"
                        : (it.AplicarArquivoInteiro ? $"✓ Vem de {_rotuloOrigem}" : $"Mantém {_rotuloDestino}");
                    int r = gridChaves.Rows.Add(it.AplicarArquivoInteiro, it.ArquivoIrrelevante, TextoRegra(it.RegraArquivo), "(Arquivo inteiro)", it.EhNovoNoDestino ? "(não existe)" : "Existente", "Novo/Alterado", fin);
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
            _irrelevantes.DefinirArquivoIrrelevante(it.NomeCurto, novoEstado);
            SincronizarIrrelevantesNosItens();
            PreencherArquivos(novoEstado && chkOcultarIrrelevantes.Checked ? null : it.NomeCurto);
        }

        private void AoMudarIrrelevanteChave(int r)
        {
            var it = Atual(out _);
            if (it == null) return;

            bool marcarIrrel = Convert.ToBoolean(gridChaves.Rows[r].Cells[1].Value ?? false);

            if (it.EhCfg && !it.EhNovoNoDestino && it.Chaves.Count > 0)
            {
                if (r < 0 || r >= _chavesVisiveis.Count) return;
                var c = _chavesVisiveis[r];

                if (!marcarIrrel && it.ArquivoIrrelevante)
                    _irrelevantes.DefinirArquivoIrrelevante(it.NomeCurto, false);

                _irrelevantes.DefinirChaveIrrelevante(it.NomeCurto, c.Secao, c.Chave, marcarIrrel);
                SincronizarIrrelevantesNosItens();
                PreencherArquivos(it.NomeCurto);
            }
            else
            {
                _irrelevantes.DefinirArquivoIrrelevante(it.NomeCurto, marcarIrrel);
                SincronizarIrrelevantesNosItens();
                PreencherArquivos(marcarIrrel && chkOcultarIrrelevantes.Checked ? null : it.NomeCurto);
            }
        }

        private void AoMudarCheckboxChave(int r)
        {
            var it = Atual(out int arqIdx);
            if (it == null) return;

            bool quer = Convert.ToBoolean(gridChaves.Rows[r].Cells[0].Value ?? false);

            if (it.EhCfg && !it.EhNovoNoDestino && it.Chaves.Count > 0)
            {
                if (r < 0 || r >= _chavesVisiveis.Count) return;
                var c = _chavesVisiveis[r];
                if (quer && c.Irrelevante)
                {
                    _preenchendo = true;
                    try { gridChaves.Rows[r].Cells[0].Value = false; }
                    finally { _preenchendo = false; }
                    lblResumo.Text = "Chave marcada como Irrelevante — desmarque 'Irrel.' primeiro se quiser migrar.";
                    return;
                }
                if (quer && c.Regra != ModoTravaConfig.Neutro && !chkForcarTravados.Checked)
                {
                    _preenchendo = true;
                    try { gridChaves.Rows[r].Cells[0].Value = false; }
                    finally { _preenchendo = false; }
                    lblResumo.Text = $"Chave marcada como {TextoRegra(c.Regra)} — ative 'Permitir forçar Imutável / Admin' no topo para sobrescrever.";
                    return;
                }

                c.Aplicar = quer;
                gridChaves.Rows[r].Cells[6].Value = TextoFinal(c);
                ColorirLinhaChave(r, c);
                MostrarInfoChave(r);
            }
            else
            {
                if (quer && it.ArquivoIrrelevante)
                {
                    _preenchendo = true;
                    try { gridChaves.Rows[r].Cells[0].Value = false; }
                    finally { _preenchendo = false; }
                    lblResumo.Text = "Arquivo marcado como Irrelevante — clique em 'Reexibir arquivo' primeiro se quiser migrar.";
                    return;
                }
                if (quer && it.RegraArquivo != ModoTravaConfig.Neutro && !chkForcarTravados.Checked)
                {
                    _preenchendo = true;
                    try { gridChaves.Rows[r].Cells[0].Value = false; }
                    finally { _preenchendo = false; }
                    lblResumo.Text = $"Arquivo marcado como {TextoRegra(it.RegraArquivo)} — ative 'Permitir forçar Imutável / Admin' no topo para sobrescrever.";
                    return;
                }
                it.AplicarArquivoInteiro = quer;
                gridChaves.Rows[r].Cells[6].Value = quer ? $"✓ Vem de {_rotuloOrigem}" : $"Mantém {_rotuloDestino}";
            }

            gridArquivos.Rows[arqIdx].Cells[1].Value = ResumoItem(it);
            ColorirLinhaArquivo(arqIdx);
            AtualizarResumo();
        }

        private void DefinirAtual(bool marcar)
        {
            var it = Atual(out int idx);
            if (it == null) return;
            AplicarMarcacaoNoItem(it, marcar, chkForcarTravados.Checked);
            gridArquivos.Rows[idx].Cells[1].Value = ResumoItem(it);
            ColorirLinhaArquivo(idx);
            ExibirSelecionado();
            AtualizarResumo();
        }

        private void DefinirTodos(bool marcar)
        {
            for (int i = 0; i < _itensVisiveis.Count; i++)
            {
                AplicarMarcacaoNoItem(_itensVisiveis[i], marcar, chkForcarTravados.Checked);
                gridArquivos.Rows[i].Cells[1].Value = ResumoItem(_itensVisiveis[i]);
                ColorirLinhaArquivo(i);
            }
            ExibirSelecionado();
            AtualizarResumo();
        }

        private static void AplicarMarcacaoNoItem(ItemDiffMigracao it, bool marcar, bool forcar)
        {
            if (it.ArquivoIrrelevante)
            {
                it.AplicarArquivoInteiro = false;
                foreach (var c in it.Chaves) c.Aplicar = false;
                return;
            }

            if (it.EhCfg && !it.EhNovoNoDestino && it.Chaves.Count > 0)
            {
                foreach (var c in it.Chaves)
                    c.Aplicar = marcar && !c.Irrelevante && (forcar || c.Regra == ModoTravaConfig.Neutro);
            }
            else
            {
                it.AplicarArquivoInteiro = marcar && (forcar || it.RegraArquivo == ModoTravaConfig.Neutro);
            }
        }

        private void MostrarInfoChave(int r)
        {
            var it = Atual(out _);
            if (it == null || !it.EhCfg || it.EhNovoNoDestino || r < 0 || r >= _chavesVisiveis.Count)
            {
                rtbInfo.Text = it != null ? $"Arquivo: {it.CaminhoRelativoRepo}" : "";
                return;
            }
            var c = _chavesVisiveis[r];
            rtbInfo.Clear();
            Esc(rtbInfo, $"[{c.Secao}] {c.Chave}   |   Regra: {TextoRegra(c.Regra)}" + (c.Irrelevante ? "   |   ⊘ IRRELEVANTE" : ""), Color.FromArgb(56, 189, 248));
            if (!string.IsNullOrWhiteSpace(c.Descricao))
                Esc(rtbInfo, "Descrição: " + c.Descricao.Replace("\r\n", " ").Replace("\n", " "), Color.FromArgb(203, 213, 225));
            Esc(rtbInfo, $"ATUAL ({_rotuloDestino}): {c.ValorDestinoAtual}   →   ORIGEM ({_rotuloOrigem}): {c.ValorOrigemNovo}", Color.FromArgb(226, 232, 240));
            Esc(rtbInfo, "RESULTADO FINAL: " + TextoFinal(c), c.Irrelevante ? Color.FromArgb(148, 163, 184) : (c.Aplicar ? Color.FromArgb(74, 222, 128) : Color.FromArgb(251, 191, 36)));
        }

        private void AtualizarResumo()
        {
            int marcados = _itens.Count(i => i.TemAlteracaoMarcada);
            int qtdIrrel = 0;
            foreach (var it in _itens)
            {
                if (it.ArquivoIrrelevante) qtdIrrel++;
                else qtdIrrel += it.Chaves.Count(c => c.Irrelevante);
            }
            if (chkOcultarIrrelevantes != null)
                chkOcultarIrrelevantes.Text = $"Ocultar irrelevantes ({qtdIrrel})";

            string extraOcultos = (chkOcultarIrrelevantes != null && chkOcultarIrrelevantes.Checked && qtdIrrel > 0)
                ? $"  •  {qtdIrrel} irrelevante(s) oculto(s)"
                : "";
            lblResumo.Text = $"DE {_rotuloOrigem} → PARA {_rotuloDestino}  •  {marcados} de {_itensVisiveis.Count} arquivo(s) serão alterados{extraOcultos}";
            btnAplicar.Text = marcados > 0
                ? $"✓ {_textoAcaoFinal} ({marcados})"
                : $"✓ Manter e {_textoAcaoFinal}";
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
            else
            {
                cell0.Style.ForeColor = Color.FromArgb(236, 240, 246);
                cell1.Style.ForeColor = it.TemAlteracaoMarcada ? Color.FromArgb(74, 222, 128) : Color.FromArgb(148, 163, 184);
            }
            cell1.Style.SelectionForeColor = cell1.Style.ForeColor;
        }

        private void ColorirLinhaChave(int r, DiffChaveMigracao c)
        {
            if (c.Irrelevante)
            {
                Color muted = Color.FromArgb(108, 118, 134);
                for (int col = 2; col <= 6; col++)
                    gridChaves.Rows[r].Cells[col].Style.ForeColor = muted;
                return;
            }
            gridChaves.Rows[r].Cells[2].Style.ForeColor = c.Regra == ModoTravaConfig.Imutavel
                ? Color.FromArgb(251, 113, 133)
                : (c.Regra == ModoTravaConfig.Admin ? Color.FromArgb(56, 189, 248) : Color.FromArgb(148, 163, 184));
            gridChaves.Rows[r].Cells[6].Style.ForeColor = c.Aplicar ? Color.FromArgb(74, 222, 128) : Color.FromArgb(190, 200, 214);
        }

        private static string ResumoItem(ItemDiffMigracao it)
        {
            if (it.TudoIrrelevante) return "⊘ Irrelev.";
            if (it.EhCfg && !it.EhNovoNoDestino && it.Chaves.Count > 0)
            {
                int vis = it.Chaves.Count(c => !c.Irrelevante);
                int m = it.Chaves.Count(c => c.Aplicar && !c.Irrelevante);
                return m == 0 ? "Mantém" : $"✓ {m}/{vis} ch.";
            }
            return it.AplicarArquivoInteiro ? "✓ Aplicar" : "Mantém";
        }

        private static string TextoRegra(ModoTravaConfig m)
            => m == ModoTravaConfig.Imutavel ? "🔒 Imutável" : (m == ModoTravaConfig.Admin ? "👑 Admin" : "Neutro");

        private static string TextoFinal(DiffChaveMigracao c)
            => c.Irrelevante ? "⊘ Irrelevante (Ignorado)" : (c.Aplicar ? $"✓ {c.ValorOrigemNovo} (Muda)" : $"{c.ValorDestinoAtual} (Mantém)");

        private static void Esc(RichTextBox rtb, string txt, Color cor)
        {
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionColor = cor;
            rtb.AppendText(txt + Environment.NewLine);
        }

        private static DataGridView CriarGrid(Point loc, Size sz, bool readOnly)
        {
            var g = new DataGridView
            {
                Location = loc, Size = sz, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, ReadOnly = readOnly, RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                BackgroundColor = Color.FromArgb(19, 24, 33), GridColor = Color.FromArgb(36, 43, 56),
                BorderStyle = BorderStyle.FixedSingle, EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(24, 30, 40);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(226, 232, 240);
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            g.DefaultCellStyle.BackColor = Color.FromArgb(19, 24, 33);
            g.DefaultCellStyle.ForeColor = Color.FromArgb(236, 240, 246);
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 46, 70);
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.RowTemplate.Height = 26;
            return g;
        }

        private static ModernButton CriarBtn(string txt, Point loc, Size sz, Color fill, Color border)
            => new ModernButton { Text = txt, Location = loc, Size = sz, FillColor = fill, BorderColor = border, Font = new Font("Segoe UI", 8.25F, FontStyle.Bold) };
    }
}
