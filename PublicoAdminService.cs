using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace RepoModManager
{
    internal sealed class ConfigPublicoSecoes
    {
        public List<string> Plugins { get; } = new List<string>();
        public List<string> Patchers { get; } = new List<string>();
        public List<string> Recursos { get; } = new List<string>();

        public int TotalEntradas => Plugins.Count + Patchers.Count + Recursos.Count;
    }

    internal sealed class ItemEscaneadoPublico
    {
        public string Secao { get; set; } = "Plugins"; // Plugins | Patchers | Recursos
        public string Entrada { get; set; } = "";
        public string Descricao { get; set; } = "";
        public bool EhPasta { get; set; }
        public int QtdArquivos { get; set; }
        public bool MarcadoPublico { get; set; }

        public override string ToString()
        {
            string tipo = EhPasta ? $"[PASTA · {QtdArquivos} arq]" : "[ARQ]";
            return $"{tipo}  {Entrada}" + (string.IsNullOrEmpty(Descricao) ? "" : "  —  " + Descricao);
        }
    }

    internal static class PublicoAdminService
    {
        public static ConfigPublicoSecoes LerSecoes(string pastaJogo)
        {
            var cfg = new ConfigPublicoSecoes();
            string caminho = RepoPaths.De(pastaJogo).ListaPublicoTxt;
            if (!File.Exists(caminho))
                return cfg;

            string secaoAtual = "Plugins"; // retrocompatibilidade com Publico.txt sem [Secao]

            foreach (string raw in File.ReadAllLines(caminho, Encoding.UTF8))
            {
                string linha = raw;
                if (!string.IsNullOrEmpty(linha) && linha[0] == '\uFEFF')
                    linha = linha.Substring(1);
                linha = linha.Trim().Trim('"');

                if (string.IsNullOrEmpty(linha) || linha.StartsWith("#") || linha.StartsWith(";"))
                    continue;

                if (linha.StartsWith("[") && linha.EndsWith("]"))
                {
                    string sec = linha.Substring(1, linha.Length - 2).Trim();
                    if (sec.Equals("Patchers", StringComparison.OrdinalIgnoreCase)) secaoAtual = "Patchers";
                    else if (sec.Equals("Recursos", StringComparison.OrdinalIgnoreCase)) secaoAtual = "Recursos";
                    else secaoAtual = "Plugins";
                    continue;
                }

                string norm = linha.Replace('/', Path.DirectorySeparatorChar).Trim(Path.DirectorySeparatorChar);
                if (string.IsNullOrEmpty(norm)) continue;

                List<string> alvo = secaoAtual == "Patchers" ? cfg.Patchers
                    : (secaoAtual == "Recursos" ? cfg.Recursos : cfg.Plugins);

                if (!alvo.Contains(norm, StringComparer.OrdinalIgnoreCase))
                    alvo.Add(norm);
            }

            return cfg;
        }

        public static void SalvarSecoes(string pastaJogo, ConfigPublicoSecoes cfg)
        {
            string caminho = RepoPaths.De(pastaJogo).ListaPublicoTxt;
            string dir = Path.GetDirectoryName(caminho);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var sb = new StringBuilder();
            sb.AppendLine("# Lista de itens CONFIRMADOS para o Modo Publico (somente ADM)");
            sb.AppendLine("# Tudo que NAO estiver listado aqui sera movido para '" + AppConfig.PastaModsPrivados + "' (separado por plugins/patchers/recursos).");
            sb.AppendLine("# Pastas inteiras levam automaticamente todas as DLLs, .repobundle, assets e subpastas internas.");
            sb.AppendLine();

            sb.AppendLine("[Plugins]");
            foreach (string item in cfg.Plugins.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(item);
            sb.AppendLine();

            sb.AppendLine("[Patchers]");
            foreach (string item in cfg.Patchers.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(item);
            sb.AppendLine();

            sb.AppendLine("[Recursos]");
            foreach (string item in cfg.Recursos.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                sb.AppendLine(item);

            GameStorageService.EscreverTextoSeguro(caminho, sb.ToString());
        }

        // Migra arquivos soltos do formato legado (_Mods_Privados\Mod.dll) para _Mods_Privados\plugins\Mod.dll
        public static void MigrarLayoutPrivadosLegado(string pastaJogo)
        {
            string pastaPriv = RepoPaths.De(pastaJogo).ModsPrivados;
            if (!Directory.Exists(pastaPriv)) return;

            string subPlugins = Path.Combine(pastaPriv, "plugins");

            foreach (string arq in Directory.GetFiles(pastaPriv))
            {
                string nome = Path.GetFileName(arq);
                GameStorageService.MoverArquivoSeguro(arq, Path.Combine(subPlugins, nome));
            }

            foreach (string sub in Directory.GetDirectories(pastaPriv))
            {
                string nome = Path.GetFileName(sub);
                if (nome.Equals("plugins", StringComparison.OrdinalIgnoreCase) ||
                    nome.Equals("patchers", StringComparison.OrdinalIgnoreCase) ||
                    nome.Equals("recursos", StringComparison.OrdinalIgnoreCase))
                    continue;

                GameStorageService.MoverDiretorioSeguro(sub, Path.Combine(subPlugins, nome));
            }
        }

        public static ResultadoAlternanciaServidor AplicarModoPublico(string pastaJogo, Action<string, string> aoLog)
        {
            var res = new ResultadoAlternanciaServidor();
            SyncConfigService.GarantirEstruturaAdmin(pastaJogo, aoLog);
            MigrarLayoutPrivadosLegado(pastaJogo);

            var p = RepoPaths.De(pastaJogo);
            var cfg = LerSecoes(pastaJogo);
            res.TotalEntradasLista = cfg.TotalEntradas;

            // 1. BepInEx\plugins <-> _Mods_Privados\plugins
            ProcessarRaizComLista(
                p.Plugins,
                Path.Combine(p.ModsPrivados, "plugins"),
                cfg.Plugins,
                "plugins",
                res,
                aoLog);

            // 2. BepInEx\patchers <-> _Mods_Privados\patchers
            string dirPatchers = Path.Combine(p.BepInEx, "patchers");
            if (Directory.Exists(dirPatchers) || Directory.Exists(Path.Combine(p.ModsPrivados, "patchers")))
            {
                ProcessarRaizComLista(
                    dirPatchers,
                    Path.Combine(p.ModsPrivados, "patchers"),
                    cfg.Patchers,
                    "patchers",
                    res,
                    aoLog);
            }

            GameStorageService.LimparPastasVazias(p.Plugins);
            GameStorageService.LimparPastasVazias(dirPatchers);
            GameStorageService.LimparPastasVazias(p.ModsPrivados);
            GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);

            bool ficouPublico = SyncConfigService.ObterStatusServidorAdmin(pastaJogo).EhPublico;
            EstadoLocalService.Atualizar(pastaJogo, e =>
            {
                e.ModoLobbyAdm = ficouPublico ? "Publico" : "Completo";
                e.GravarModoLobbyAdm = true;
            }, incluirCamposAdmin: true);

            return res;
        }

        public static ResultadoAlternanciaServidor RestaurarModoCompleto(string pastaJogo, Action<string, string> aoLog)
        {
            var res = new ResultadoAlternanciaServidor();
            if (string.IsNullOrEmpty(pastaJogo)) return res;

            MigrarLayoutPrivadosLegado(pastaJogo);
            var p = RepoPaths.De(pastaJogo);

            RestaurarSubarvore(Path.Combine(p.ModsPrivados, "plugins"), p.Plugins, res, aoLog);
            RestaurarSubarvore(Path.Combine(p.ModsPrivados, "patchers"), Path.Combine(p.BepInEx, "patchers"), res, aoLog);
            RestaurarSubarvore(Path.Combine(p.ModsPrivados, "recursos"), p.BepInEx, res, aoLog);

            // Legado Check Public\Privado
            RestaurarSubarvore(p.CheckPublicPrivadoLegado, p.Plugins, res, aoLog);

            GameStorageService.LimparPastasVazias(p.ModsPrivados);
            GameStorageService.RemoverPastaSeVazia(p.ModsPrivados);

            EstadoLocalService.Atualizar(pastaJogo, e =>
            {
                e.ModoLobbyAdm = "Completo";
                e.GravarModoLobbyAdm = true;
            }, incluirCamposAdmin: true);

            return res;
        }

        private static void ProcessarRaizComLista(
            string pastaAtiva,
            string pastaPrivada,
            List<string> confirmados,
            string rotulo,
            ResultadoAlternanciaServidor res,
            Action<string, string> aoLog)
        {
            if (Directory.Exists(pastaAtiva))
            {
                foreach (string arq in Directory.GetFiles(pastaAtiva, "*.*", SearchOption.AllDirectories))
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(pastaAtiva, arq);
                    if (SyncConfigService.ArquivoConfirmadoParaPublico(rel, confirmados))
                    {
                        res.ArquivosMantidos++;
                        continue;
                    }

                    string destino = Path.Combine(pastaPrivada, rel);
                    GameStorageService.MoverArquivoSeguro(arq, destino);
                    res.ArquivosMovidos++;
                    aoLog?.Invoke("PRIV-OFF", $"[{rotulo}] Movido p/ privados: {rel}");
                }
            }

            if (Directory.Exists(pastaPrivada))
            {
                foreach (string arq in Directory.GetFiles(pastaPrivada, "*.*", SearchOption.AllDirectories))
                {
                    string rel = GameStorageService.ObterCaminhoRelativo(pastaPrivada, arq);
                    if (!SyncConfigService.ArquivoConfirmadoParaPublico(rel, confirmados))
                        continue;

                    string destino = Path.Combine(pastaAtiva, rel);
                    GameStorageService.MoverArquivoSeguro(arq, destino);
                    res.ArquivosReativados++;
                    res.ArquivosMantidos++;
                    aoLog?.Invoke("PUB-ON", $"[{rotulo}] Reativado: {rel}");
                }
            }
        }

        private static void RestaurarSubarvore(
            string origem,
            string destinoBase,
            ResultadoAlternanciaServidor res,
            Action<string, string> aoLog)
        {
            if (!Directory.Exists(origem)) return;

            string[] arquivos = Directory.GetFiles(origem, "*.*", SearchOption.AllDirectories);
            if (arquivos.Length > 0) Directory.CreateDirectory(destinoBase);

            foreach (string arq in arquivos)
            {
                string rel = GameStorageService.ObterCaminhoRelativo(origem, arq);
                GameStorageService.MoverArquivoSeguro(arq, Path.Combine(destinoBase, rel));
                res.ArquivosMovidos++;
                aoLog?.Invoke("PRIV-ON", "Restaurado: " + rel);
            }

            GameStorageService.LimparPastasVazias(origem);
            GameStorageService.RemoverPastaSeVazia(origem);
        }

        // Escaneia plugins, patchers e recursos (ativos + _Mods_Privados) para a janela visual
        public static List<ItemEscaneadoPublico> EscanearItensParaUi(string pastaJogo)
        {
            var lista = new List<ItemEscaneadoPublico>();
            var p = RepoPaths.De(pastaJogo);
            var cfg = LerSecoes(pastaJogo);
            MigrarLayoutPrivadosLegado(pastaJogo);

            ColetarItensSecao(lista, "Plugins", p.Plugins, Path.Combine(p.ModsPrivados, "plugins"), cfg.Plugins, expandirPastaContainer: "holy");
            ColetarItensSecao(lista, "Patchers", Path.Combine(p.BepInEx, "patchers"), Path.Combine(p.ModsPrivados, "patchers"), cfg.Patchers, expandirPastaContainer: null);

            // Extras em Recursos (qualquer entrada já listada)
            foreach (string r in cfg.Recursos)
            {
                lista.Add(new ItemEscaneadoPublico
                {
                    Secao = "Recursos",
                    Entrada = r,
                    EhPasta = Directory.Exists(Path.Combine(p.BepInEx, r)),
                    QtdArquivos = 1,
                    MarcadoPublico = true
                });
            }

            return lista
                .OrderBy(i => i.Secao)
                .ThenByDescending(i => i.MarcadoPublico)
                .ThenBy(i => i.Entrada, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void ColetarItensSecao(
            List<ItemEscaneadoPublico> destino,
            string secao,
            string dirAtivo,
            string dirPrivado,
            List<string> listaAtual,
            string expandirPastaContainer)
        {
            var contagemPorItem = new Dictionary<string, Tuple<bool, int, string>>(StringComparer.OrdinalIgnoreCase);

            Action<string> registrarRaiz = raiz =>
            {
                if (!Directory.Exists(raiz)) return;

                foreach (string arq in Directory.GetFiles(raiz))
                {
                    string nome = Path.GetFileName(arq);
                    contagemPorItem[nome] = Tuple.Create(false, 1, "");
                }

                foreach (string sub in Directory.GetDirectories(raiz))
                {
                    string nomePasta = Path.GetFileName(sub);
                    // Se for pasta container com DLLs individuais (ex.: "holy"), lista cada item interno se o usuário já lista individualmente
                    if (!string.IsNullOrEmpty(expandirPastaContainer) &&
                        nomePasta.Equals(expandirPastaContainer, StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (string arqInterno in Directory.GetFiles(sub))
                        {
                            string nomeInt = Path.GetFileName(arqInterno);
                            contagemPorItem[nomeInt] = Tuple.Create(false, 1, "em " + nomePasta + "\\");
                        }
                        foreach (string subInterna in Directory.GetDirectories(sub))
                        {
                            string subNome = Path.GetFileName(subInterna);
                            int qtdSub = Directory.GetFiles(subInterna, "*.*", SearchOption.AllDirectories).Length;
                            contagemPorItem[subNome] = Tuple.Create(true, qtdSub, "em " + nomePasta + "\\");
                        }
                        continue;
                    }

                    int qtd = Directory.GetFiles(sub, "*.*", SearchOption.AllDirectories).Length;
                    int bundles = Directory.GetFiles(sub, "*.repobundle", SearchOption.AllDirectories).Length;
                    string desc = bundles > 0 ? $"{bundles} bundle(s)" : "";
                    if (contagemPorItem.TryGetValue(nomePasta, out var prev))
                        contagemPorItem[nomePasta] = Tuple.Create(true, prev.Item2 + qtd, string.IsNullOrEmpty(desc) ? prev.Item3 : desc);
                    else
                        contagemPorItem[nomePasta] = Tuple.Create(true, qtd, desc);
                }
            };

            registrarRaiz(dirAtivo);
            registrarRaiz(dirPrivado);

            foreach (var kv in contagemPorItem)
            {
                bool marcado = listaAtual.Contains(kv.Key, StringComparer.OrdinalIgnoreCase);
                destino.Add(new ItemEscaneadoPublico
                {
                    Secao = secao,
                    Entrada = kv.Key,
                    EhPasta = kv.Value.Item1,
                    QtdArquivos = kv.Value.Item2,
                    Descricao = kv.Value.Item3,
                    MarcadoPublico = marcado
                });
            }

            // Mantém visíveis entradas que estão no Publico.txt mesmo se temporariamente ausentes do disco
            foreach (string ent in listaAtual)
            {
                if (!contagemPorItem.ContainsKey(ent))
                {
                    destino.Add(new ItemEscaneadoPublico
                    {
                        Secao = secao,
                        Entrada = ent,
                        EhPasta = ent.IndexOf('.') < 0,
                        QtdArquivos = 0,
                        Descricao = "não encontrado no disco",
                        MarcadoPublico = true
                    });
                }
            }
        }
    }

    internal sealed class FormGerenciarModoPublico : Form
    {
        private readonly string _pastaJogo;
        private List<ItemEscaneadoPublico> _todosItens;
        private ComboBox cmbSecao;
        private TextBox txtBusca;
        private CheckedListBox lstItens;
        private Label lblResumo;
        private bool _preenchendo;

        public bool SalvouAlteracoes { get; private set; }

        public FormGerenciarModoPublico(string pastaJogo)
        {
            _pastaJogo = pastaJogo;
            _todosItens = PublicoAdminService.EscanearItensParaUi(_pastaJogo);
            MontarUi();
            AplicarFiltro();
        }

        private void MontarUi()
        {
            Text = "Gerenciar Modo Público (Publico.txt — Plugins, Patchers e Recursos)";
            ClientSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(14, 17, 22);
            ForeColor = Color.FromArgb(242, 244, 248);
            Font = new Font("Segoe UI", 9F);

            var lblInfo = new Label
            {
                Location = new Point(14, 12),
                Size = new Size(692, 20),
                ForeColor = Color.FromArgb(147, 197, 253),
                Font = new Font("Segoe UI", 8.75F, FontStyle.Bold),
                Text = "Marque o que DEVE ficar ativo no Modo Público. Todo o resto vai automaticamente para _Mods_Privados."
            };

            cmbSecao = new ComboBox
            {
                Location = new Point(14, 40),
                Size = new Size(160, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(22, 26, 35),
                ForeColor = Color.White
            };
            cmbSecao.Items.AddRange(new object[] { "Plugins", "Patchers", "Recursos", "Todas as seções" });
            cmbSecao.SelectedIndex = 0;
            cmbSecao.SelectedIndexChanged += (s, e) => AplicarFiltro();

            txtBusca = new TextBox
            {
                Location = new Point(182, 41),
                Size = new Size(372, 23),
                BackColor = Color.FromArgb(18, 22, 29),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            txtBusca.TextChanged += (s, e) => AplicarFiltro();

            var btnAbrirTxt = CriarBtn("Abrir .txt (Bloco Notas)", new Point(562, 39), new Size(144, 26), Color.FromArgb(44, 50, 62));
            btnAbrirTxt.Click += (s, e) =>
            {
                string caminho = SyncConfigService.GarantirArquivoListaPublico(_pastaJogo);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            };

            lblResumo = new Label
            {
                Location = new Point(14, 72),
                Size = new Size(692, 18),
                ForeColor = Color.FromArgb(251, 191, 36),
                Font = new Font("Segoe UI", 8.25F, FontStyle.Bold)
            };

            lstItens = new CheckedListBox
            {
                Location = new Point(14, 94),
                Size = new Size(692, 368),
                CheckOnClick = true,
                IntegralHeight = false,
                BackColor = Color.FromArgb(18, 22, 29),
                ForeColor = Color.FromArgb(236, 240, 246),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.75F)
            };
            lstItens.ItemCheck += (s, e) =>
            {
                if (_preenchendo) return;
                if (lstItens.Items[e.Index] is ItemEscaneadoPublico it)
                {
                    it.MarcadoPublico = (e.NewValue == CheckState.Checked);
                    BeginInvoke(new Action(AtualizarResumo));
                }
            };

            var btnSalvar = CriarBtn("Salvar Publico.txt", new Point(14, 474), new Size(180, 34), Color.FromArgb(21, 128, 61));
            btnSalvar.Click += (s, e) => SalvarEFechar();

            var btnFechar = CriarBtn("Cancelar", new Point(606, 474), new Size(100, 34), Color.FromArgb(44, 50, 62));
            btnFechar.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { lblInfo, cmbSecao, txtBusca, btnAbrirTxt, lblResumo, lstItens, btnSalvar, btnFechar });
        }

        private void AplicarFiltro()
        {
            _preenchendo = true;
            try
            {
                lstItens.Items.Clear();
                string sec = cmbSecao.SelectedIndex == 0 ? "Plugins"
                    : (cmbSecao.SelectedIndex == 1 ? "Patchers"
                    : (cmbSecao.SelectedIndex == 2 ? "Recursos" : ""));
                string busca = (txtBusca.Text ?? "").Trim();

                foreach (var it in _todosItens)
                {
                    if (!string.IsNullOrEmpty(sec) && !string.Equals(it.Secao, sec, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (busca.Length > 0 && it.Entrada.IndexOf(busca, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    lstItens.Items.Add(it, it.MarcadoPublico);
                }
            }
            finally { _preenchendo = false; }

            AtualizarResumo();
        }

        private void AtualizarResumo()
        {
            int p = _todosItens.Count(i => i.Secao == "Plugins" && i.MarcadoPublico);
            int pa = _todosItens.Count(i => i.Secao == "Patchers" && i.MarcadoPublico);
            int r = _todosItens.Count(i => i.Secao == "Recursos" && i.MarcadoPublico);
            lblResumo.Text = $"Confirmados no Público -> Plugins: {p}  |  Patchers: {pa}  |  Recursos: {r}  (exibindo {lstItens.Items.Count} item(ns))";
        }

        private void SalvarEFechar()
        {
            var cfg = new ConfigPublicoSecoes();
            foreach (var it in _todosItens)
            {
                if (!it.MarcadoPublico) continue;
                if (it.Secao == "Patchers") cfg.Patchers.Add(it.Entrada);
                else if (it.Secao == "Recursos") cfg.Recursos.Add(it.Entrada);
                else cfg.Plugins.Add(it.Entrada);
            }

            PublicoAdminService.SalvarSecoes(_pastaJogo, cfg);
            SalvouAlteracoes = true;
            DialogResult = DialogResult.OK;
            Close();
        }

        private static Button CriarBtn(string txt, Point loc, Size sz, Color back)
        {
            var b = new Button
            {
                Text = txt,
                Location = loc,
                Size = sz,
                FlatStyle = FlatStyle.Flat,
                BackColor = back,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(70, 80, 98);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }
    }
}
