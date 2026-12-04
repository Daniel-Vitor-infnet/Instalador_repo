using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class MainForm : BaseModManagerForm
    {
        private const int LarguraClientePadrao = 584;
        private const int AlturaLogPadrao = 144;
        private const int AlturaLogMinima = 72;

        private static readonly Color CorBotaoDesabilitado = Color.FromArgb(168, 173, 182);
        private static readonly Color CorBotaoInstaladorNormal = Color.FromArgb(58, 74, 100);
        private static readonly Color CorBotaoInstaladorDesatualizado = Color.FromArgb(204, 48, 38);
        private static readonly Color CorBotaoAcessoFechado = Color.FromArgb(44, 50, 62);
        private static readonly Color CorBotaoAcessoAdmin = Color.FromArgb(178, 112, 24);
        private static readonly Color CorBotaoAcessoBeta = Color.FromArgb(118, 68, 178);
        private static readonly Color CorBotaoFecharJogo = Color.FromArgb(172, 46, 46);
        private static readonly Color CorGraficoFundo = Color.FromArgb(30, 34, 42);
        private static readonly Color CorGraficoDesempenho = Color.FromArgb(14, 148, 150);
        private static readonly Color CorGraficoOriginal = Color.FromArgb(84, 100, 124);
        private static readonly Color CorGraficoQualidade = Color.FromArgb(142, 68, 173);
        private static readonly Color CorGraficoErro = Color.FromArgb(196, 50, 44);
        private static readonly Color CorCanalFundo = Color.FromArgb(36, 32, 50);
        private static readonly Color CorCanalEstavel = Color.FromArgb(34, 126, 168);
        private static readonly Color CorCanalBeta = Color.FromArgb(124, 68, 186);
        private static readonly Color CorModoPublico = Color.FromArgb(20, 125, 118);

        private sealed class PainelRolavel : Panel
        {
            public PainelRolavel() { DoubleBuffered = true; }
            protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;
        }

        private Panel painelTopo, painelStatus, painelGrafico, painelBeta, painelAdmin, barraTemaAdmin;
        private PainelRolavel painelConteudo;
        private Label lblCaminhoJogo, lblStatusMod, lblStatusVersao, lblStatusBackup, lblStatusServidor;
        private Label lblAvisoMods, lblVersaoCentro, lblLogTitulo;
        private Label lblGraficoTitulo, lblGraficoAtual, lblGraficoDica;
        private Label lblBetaTitulo, lblBetaAtual, lblBetaDica;
        private Button btnAcesso, btnAtualizarInstalador, btnAlterarPasta;
        private Button btnHabilitar, btnAtualizar, btnDesabilitarNoob, btnDesabilitarTodos;
        private Button btnGraficoDesempenho, btnGraficoOriginal, btnGraficoQualidade;
        private Button btnCanalEstavel, btnCanalBeta, btnModoPublico;
        private Button btnAbrirJogo, btnFecharJogo;
        private Button btnAdminCarimbarSync, btnAdminWhitelist, btnAdminListaPublico, btnAdminPromover;
        private CheckBox chkIgnorarLauncher, chkIgnorarMods;
        private ProgressBar barraProgresso;
        private RichTextBox txtLog;
        private bool _sincronizando;

        public MainForm(ModManagerController controller) : base(controller)
        {
            MontarInterface();
        }

        private void MontarInterface()
        {
            Text = "Gerenciador de Mods - R.E.P.O. (NoobSupremo)";
            ClientSize = new Size(LarguraClientePadrao, 650);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Color.FromArgb(245, 246, 248);
            Font = new Font("Segoe UI", 9.5F);

            painelTopo = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Color.FromArgb(30, 34, 42) };
            var lblTitulo = new Label { Text = "Mods R.E.P.O. - NoobSupremo", ForeColor = Color.White, Font = new Font("Segoe UI", 13F, FontStyle.Bold), AutoSize = true, Location = new Point(16, 10) };

            btnAcesso = CriarBotao("ADM / Beta", new Point(474, 9), new Size(94, 22), CorBotaoAcessoFechado, new Font("Segoe UI", 7.5F, FontStyle.Bold));
            btnAcesso.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);

            lblCaminhoJogo = new Label { Text = "Procurando a pasta do jogo...", ForeColor = Color.FromArgb(190, 198, 210), Font = new Font("Segoe UI", 8.5F), AutoEllipsis = true, Size = new Size(440, 20), Location = new Point(17, 42) };
            btnAlterarPasta = CriarBotao("Alterar Pasta", new Point(468, 37), new Size(100, 26), Color.FromArgb(52, 58, 70), new Font("Segoe UI", 8.5F));
            btnAlterarPasta.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAlterarPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);

            painelTopo.Controls.AddRange(new Control[] { lblTitulo, btnAcesso, lblCaminhoJogo, btnAlterarPasta });

            painelConteudo = new PainelRolavel { Dock = DockStyle.Fill, BackColor = BackColor, AutoScroll = false };

            painelStatus = new Panel { Location = new Point(16, 10), Size = new Size(552, 86), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            lblStatusMod = new Label { Text = "Estado Atual: Verificando...", Font = new Font("Segoe UI", 10F, FontStyle.Bold), AutoSize = true, Location = new Point(12, 8) };
            lblStatusVersao = new Label { Text = "Modpack: Consultando...", Font = new Font("Segoe UI", 9F), AutoSize = true, Location = new Point(12, 34) };
            lblStatusBackup = new Label { Text = "Mods Pessoais: ...", Font = new Font("Segoe UI", 8.5F), ForeColor = Color.FromArgb(100, 105, 115), AutoSize = true, Location = new Point(12, 58) };
            lblStatusServidor = new Label { Text = "", Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), AutoSize = true, Location = new Point(12, 81), Visible = false };
            painelStatus.Controls.AddRange(new Control[] { lblStatusMod, lblStatusVersao, lblStatusBackup, lblStatusServidor });

            lblAvisoMods = new Label { Location = new Point(16, 102), Size = new Size(552, 26), TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(204, 48, 38), ForeColor = Color.White, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Visible = false };
            lblVersaoCentro = new Label { Text = "— Versão v" + AppConfig.VersaoApp + " —", Location = new Point(16, 134), Size = new Size(552, 20), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), ForeColor = Color.FromArgb(65, 75, 92) };

            btnAtualizarInstalador = CriarBotao("Atualizar Instalador", new Point((LarguraClientePadrao - 290) / 2, 160), new Size(290, 34), CorBotaoInstaladorNormal);
            btnAtualizarInstalador.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);

            btnHabilitar = CriarBotao("Habilitar ModPack", new Point(16, 204), new Size(270, 52), Color.FromArgb(34, 139, 76));
            btnHabilitar.Click += async (s, e) => await Controller.HabilitarModsAsync(this);

            btnAtualizar = CriarBotao("Baixar / Atualizar", new Point(298, 204), new Size(270, 52), Color.FromArgb(37, 110, 196));
            btnAtualizar.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);

            btnDesabilitarNoob = CriarBotao("Desabilitar só ModPack", new Point(16, 266), new Size(270, 52), Color.FromArgb(204, 122, 25));
            btnDesabilitarNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);

            btnDesabilitarTodos = CriarBotao("Desabilitar TODOS os Mods\nRemove tudo (jogo 100% original)", new Point(298, 266), new Size(270, 52), Color.FromArgb(196, 68, 58));
            btnDesabilitarTodos.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);

            // Painel Modo Gráfico
            painelGrafico = new Panel { Location = new Point(16, 330), Size = new Size(552, 116), BackColor = CorGraficoFundo, BorderStyle = BorderStyle.FixedSingle };
            lblGraficoTitulo = new Label { Text = "MODO GRÁFICO DO JOGO", ForeColor = Color.FromArgb(255, 206, 94), Font = new Font("Segoe UI", 9F, FontStyle.Bold), AutoSize = true, Location = new Point(10, 8) };
            lblGraficoAtual = new Label { ForeColor = Color.White, BackColor = CorGraficoOriginal, Font = new Font("Segoe UI", 9F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Size = new Size(250, 22), Location = new Point(290, 6) };
            btnGraficoDesempenho = CriarBotao("DESEMPENHO", new Point(10, 34), new Size(172, 52), CorGraficoDesempenho, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnGraficoOriginal = CriarBotao("ORIGINAL", new Point(190, 34), new Size(172, 52), CorGraficoOriginal, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnGraficoQualidade = CriarBotao("QUALIDADE", new Point(370, 34), new Size(172, 52), CorGraficoQualidade, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnGraficoDesempenho.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGraficoOriginal.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGraficoQualidade.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);
            lblGraficoDica = new Label { ForeColor = Color.FromArgb(190, 198, 210), Font = new Font("Segoe UI", 8F), AutoEllipsis = true, Size = new Size(532, 18), Location = new Point(10, 92) };
            painelGrafico.Controls.AddRange(new Control[] { lblGraficoTitulo, lblGraficoAtual, btnGraficoDesempenho, btnGraficoOriginal, btnGraficoQualidade, lblGraficoDica });

            // Painel MODO DE JOGO (Estável / Beta / Público)
            painelBeta = new Panel { Location = new Point(16, 456), Size = new Size(552, 116), BackColor = CorCanalFundo, BorderStyle = BorderStyle.FixedSingle, Visible = false };
            lblBetaTitulo = new Label { Text = "MODO DE JOGO", ForeColor = Color.FromArgb(212, 184, 255), Font = new Font("Segoe UI", 9F, FontStyle.Bold), AutoSize = true, Location = new Point(10, 8) };
            lblBetaAtual = new Label { ForeColor = Color.White, BackColor = CorCanalEstavel, Font = new Font("Segoe UI", 9F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Size = new Size(250, 22), Location = new Point(290, 6) };
            btnCanalEstavel = CriarBotao("ESTÁVEL", new Point(10, 34), new Size(262, 52), CorCanalEstavel, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnCanalBeta = CriarBotao("BETA", new Point(280, 34), new Size(262, 52), CorCanalBeta, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnModoPublico = CriarBotao("PÚBLICO", new Point(370, 34), new Size(172, 52), CorModoPublico, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnModoPublico.Visible = false;
            btnCanalEstavel.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnCanalBeta.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnModoPublico.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            lblBetaDica = new Label { ForeColor = Color.FromArgb(190, 198, 210), Font = new Font("Segoe UI", 8F), AutoEllipsis = true, Size = new Size(532, 18), Location = new Point(10, 92) };
            painelBeta.Controls.AddRange(new Control[] { lblBetaTitulo, lblBetaAtual, btnCanalEstavel, btnCanalBeta, btnModoPublico, lblBetaDica });

            barraProgresso = new ProgressBar { Location = new Point(16, 460), Size = new Size(552, 18) };
            lblLogTitulo = new Label { Text = "Registro de ações:", Font = new Font("Segoe UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(60, 65, 75), AutoSize = true, Location = new Point(16, 486) };
            txtLog = new RichTextBox { Location = new Point(16, 506), Size = new Size(552, AlturaLogPadrao), ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(24, 27, 32), ForeColor = Color.FromArgb(225, 230, 238), Font = new Font("Consolas", 9F), DetectUrls = false };

            btnAbrirJogo = CriarBotao("Abrir R.E.P.O. pela Steam", new Point(16, 660), new Size(364, 34), Color.FromArgb(46, 52, 64), new Font("Segoe UI", 9.5F, FontStyle.Bold));
            btnAbrirJogo.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnFecharJogo = CriarBotao("Fechar R.E.P.O.", new Point(390, 660), new Size(178, 34), CorBotaoFecharJogo);
            btnFecharJogo.Click += (s, e) => Controller.FecharJogo();

            // Painel ADM + Seletor de UI de teste
            painelAdmin = new Panel { Location = new Point(16, 704), Size = new Size(552, 192), BackColor = Color.FromArgb(34, 38, 48), BorderStyle = BorderStyle.FixedSingle, Visible = false };
            barraTemaAdmin = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(46, 52, 66), Color.Gold);
            barraTemaAdmin.Location = new Point(10, 8);
            barraTemaAdmin.Width = 532;

            var lblAdminTitulo = new Label { Text = "PAINEL ADMINISTRADOR (HOST)", ForeColor = Color.FromArgb(255, 206, 94), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), AutoSize = true, Location = new Point(12, 46) };
            chkIgnorarLauncher = new CheckBox { Text = "Ignorar update do launcher", ForeColor = Color.FromArgb(220, 226, 236), Font = new Font("Segoe UI", 8.5F), AutoSize = true, Location = new Point(12, 66) };
            chkIgnorarLauncher.CheckedChanged += (s, e) => { if (!_sincronizando) Controller.DefinirIgnorarUpdateLauncher(chkIgnorarLauncher.Checked); };
            chkIgnorarMods = new CheckBox { Text = "Ignorar update dos mods", ForeColor = Color.FromArgb(220, 226, 236), Font = new Font("Segoe UI", 8.5F), AutoSize = true, Location = new Point(230, 66) };
            chkIgnorarMods.CheckedChanged += (s, e) => { if (!_sincronizando) Controller.DefinirIgnorarUpdateMods(chkIgnorarMods.Checked); };

            btnAdminCarimbarSync = CriarBotao("Carimbar net_sync.dat\nAssina sem baixar", new Point(10, 92), new Size(172, 46), Color.FromArgb(108, 72, 168), new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnAdminCarimbarSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnAdminWhitelist = CriarBotao("Abrir ModsPermitidos.cfg\nWhitelist extras", new Point(190, 92), new Size(172, 46), Color.FromArgb(84, 96, 114), new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnAdminWhitelist.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnAdminListaPublico = CriarBotao("Abrir Publico.txt\nMods p/ Modo Público", new Point(370, 92), new Size(172, 46), CorModoPublico, new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnAdminListaPublico.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnAdminPromover = CriarBotao("Promover Beta -> Estável (Git)", new Point(10, 146), new Size(532, 36), Color.FromArgb(24, 134, 92), new Font("Segoe UI", 8.5F, FontStyle.Bold));
            btnAdminPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);

            painelAdmin.Controls.AddRange(new Control[] { barraTemaAdmin, lblAdminTitulo, chkIgnorarLauncher, chkIgnorarMods, btnAdminCarimbarSync, btnAdminWhitelist, btnAdminListaPublico, btnAdminPromover });
            painelConteudo.Controls.AddRange(new Control[]
            {
                painelStatus, lblAvisoMods, lblVersaoCentro, btnAtualizarInstalador,
                btnHabilitar, btnAtualizar, btnDesabilitarNoob, btnDesabilitarTodos,
                painelGrafico, painelBeta, barraProgresso, lblLogTitulo, txtLog,
                btnAbrirJogo, btnFecharJogo, painelAdmin
            });

            Controls.Add(painelConteudo);
            Controls.Add(painelTopo);
        }

        private Button CriarBotao(string texto, Point local, Size tam, Color cor, Font fonte = null)
        {
            var btn = new Button { Text = texto, Location = local, Size = tam, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, BackColor = cor, ForeColor = Color.White, Font = fonte ?? new Font("Segoe UI", 9F, FontStyle.Bold), Cursor = Cursors.Hand, Tag = cor };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void AplicarBotao(Button btn, bool ativo)
        {
            btn.Enabled = ativo;
            if (btn.Tag is Color c) btn.BackColor = ativo ? c : CorBotaoDesabilitado;
            btn.ForeColor = ativo ? Color.White : Color.FromArgb(235, 238, 242);
        }

        private void AplicarTile(Button btn, string nome, string desc, bool ativo, bool habilitado, bool disp, bool ocupado)
        {
            btn.Text = ativo ? "● " + nome + " (ATIVO)\n" + desc : nome + "\n" + (disp ? desc : "(Em trabalho)");
            btn.FlatAppearance.BorderSize = ativo ? 3 : 0;
            btn.FlatAppearance.BorderColor = Color.Gold;
            AplicarBotao(btn, habilitado || (ativo && !ocupado));
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sincronizando = true;
            try
            {
                btnAcesso.Text = s.TextoBtnAcesso;
                btnAcesso.Tag = s.AcessoAtual == TipoAcesso.Admin ? CorBotaoAcessoAdmin : (s.AcessoAtual == TipoAcesso.Beta ? CorBotaoAcessoBeta : CorBotaoAcessoFechado);
                AplicarBotao(btnAcesso, !s.Ocupado);

                lblCaminhoJogo.Text = s.TextoCaminhoJogo;
                lblStatusMod.Text = s.TextoStatusMod; lblStatusMod.ForeColor = s.CorStatusMod;
                lblStatusVersao.Text = s.TextoStatusVersao; lblStatusVersao.ForeColor = s.CorStatusVersao;
                lblStatusBackup.Text = s.TextoStatusBackup;
                lblStatusServidor.Visible = s.ModoAdmin;
                lblStatusServidor.Text = s.TextoStatusServidor; lblStatusServidor.ForeColor = s.CorStatusServidor;

                lblAvisoMods.Visible = s.MostrarAvisoMods;
                lblAvisoMods.Text = s.TextoAvisoMods;

                btnAtualizarInstalador.Text = s.TextoBtnInstalador;
                btnAtualizarInstalador.Tag = s.InstaladorDesatualizado ? CorBotaoInstaladorDesatualizado : CorBotaoInstaladorNormal;
                AplicarBotao(btnAtualizarInstalador, !s.Ocupado);

                btnHabilitar.Text = s.TextoBtnHabilitar;
                btnAtualizar.Text = s.TextoBtnAtualizar;
                btnDesabilitarNoob.Text = s.TextoBtnDesabilitarNoob;
                btnAbrirJogo.Text = s.TextoBtnAbrirJogo;
                btnFecharJogo.Text = s.TextoBtnFecharJogo;

                AplicarBotao(btnHabilitar, s.LiberarModBotoes);
                AplicarBotao(btnAtualizar, s.LiberarModBotoes);
                AplicarBotao(btnDesabilitarNoob, s.LiberarModBotoes);
                AplicarBotao(btnDesabilitarTodos, s.LiberarModBotoes);
                AplicarBotao(btnAlterarPasta, s.LiberarModBotoes);
                AplicarBotao(btnAbrirJogo, s.PodeAbrirJogo);
                AplicarBotao(btnFecharJogo, s.PodeFecharJogo);

                // Gráfico
                lblGraficoAtual.Text = s.TextoGraficoAtual;
                lblGraficoAtual.BackColor = s.ModoGraficoAtual == ModoGrafico.Desempenho ? CorGraficoDesempenho : (s.ModoGraficoAtual == ModoGrafico.Qualidade ? CorGraficoQualidade : (s.ModoGraficoAtual == ModoGrafico.Misto ? CorGraficoErro : CorGraficoOriginal));
                lblGraficoDica.Text = s.TextoGraficoDica;
                AplicarTile(btnGraficoDesempenho, "DESEMPENHO", "Mais FPS", s.ModoGraficoAtual == ModoGrafico.Desempenho || s.ModoGraficoAtual == ModoGrafico.Misto, s.PodeTrocarGrafico && s.DispDesempenho, s.DispDesempenho || !s.PluginsOk, s.Ocupado);
                AplicarTile(btnGraficoOriginal, "ORIGINAL", "Padrão", s.ModoGraficoAtual == ModoGrafico.Original, s.PodeTrocarGrafico, true, s.Ocupado);
                AplicarTile(btnGraficoQualidade, "QUALIDADE", "Mais bonito", s.ModoGraficoAtual == ModoGrafico.Qualidade || s.ModoGraficoAtual == ModoGrafico.Misto, s.PodeTrocarGrafico && s.DispQualidade, s.DispQualidade || !s.PluginsOk, s.Ocupado);

                // Modo de Jogo
                painelBeta.Visible = s.ModoBetaOuAdmin;
                if (s.ModoBetaOuAdmin)
                {
                    if (s.ModoAdmin)
                    {
                        btnCanalEstavel.Location = new Point(10, 34); btnCanalEstavel.Size = new Size(172, 52);
                        btnCanalBeta.Location = new Point(190, 34); btnCanalBeta.Size = new Size(172, 52);
                        btnModoPublico.Location = new Point(370, 34); btnModoPublico.Size = new Size(172, 52);
                        btnModoPublico.Visible = true;
                    }
                    else
                    {
                        btnCanalEstavel.Location = new Point(10, 34); btnCanalEstavel.Size = new Size(262, 52);
                        btnCanalBeta.Location = new Point(280, 34); btnCanalBeta.Size = new Size(262, 52);
                        btnModoPublico.Visible = false;
                    }

                    lblBetaTitulo.Text = s.TextoModoJogoTitulo;
                    lblBetaAtual.Text = s.TextoModoJogoAtual;
                    lblBetaAtual.BackColor = s.ModoJogoAtual == ModoJogo.Publico ? CorModoPublico : (s.ModoJogoAtual == ModoJogo.Beta ? CorCanalBeta : CorCanalEstavel);
                    lblBetaDica.Text = s.TextoModoJogoDica;

                    AplicarTile(btnCanalEstavel, "ESTÁVEL", "Versão oficial", s.PastaOk && s.ModoJogoAtual == ModoJogo.Estavel, s.PodeTrocarModoJogo, true, s.Ocupado);
                    AplicarTile(btnCanalBeta, "BETA", "Testes", s.PastaOk && s.ModoJogoAtual == ModoJogo.Beta, s.PodeTrocarModoJogo, true, s.Ocupado);
                    if (s.ModoAdmin) AplicarTile(btnModoPublico, "PÚBLICO", "Só Publico.txt", s.PastaOk && s.ModoJogoAtual == ModoJogo.Publico, s.PodeTrocarModoJogo, true, s.Ocupado);
                }

                // ADM
                painelAdmin.Visible = s.ModoAdmin;
                SincronizarBarraTema(barraTemaAdmin, s);
                chkIgnorarLauncher.Checked = s.IgnorarUpdateLauncher; chkIgnorarLauncher.Enabled = !s.Ocupado && s.ModoAdmin;
                chkIgnorarMods.Checked = s.IgnorarUpdateMods; chkIgnorarMods.Enabled = !s.Ocupado && s.ModoAdmin;
                AplicarBotao(btnAdminCarimbarSync, s.LiberarModBotoes && s.ModoAdmin);
                AplicarBotao(btnAdminWhitelist, !s.Ocupado && s.ModoAdmin);
                AplicarBotao(btnAdminListaPublico, !s.Ocupado && s.ModoAdmin);
                AplicarBotao(btnAdminPromover, !s.Ocupado && s.ModoAdmin);

                ReorganizarLayout(s);
            }
            finally { _sincronizando = false; }
        }

        private void ReorganizarLayout(EstadoSnapshot s)
        {
            painelStatus.Height = s.ModoAdmin ? 106 : 84;
            int offsetY = painelConteudo.AutoScroll ? painelConteudo.AutoScrollPosition.Y : 0;
            int y = 10;
            painelStatus.Top = y + offsetY; y += painelStatus.Height + 6;
            if (s.MostrarAvisoMods) { lblAvisoMods.Top = y + offsetY; y += lblAvisoMods.Height + 6; }
            lblVersaoCentro.Top = y + offsetY; y += 26;
            btnAtualizarInstalador.Top = y + offsetY; y += 44;
            btnHabilitar.Top = btnAtualizar.Top = y + offsetY; y += 62;
            btnDesabilitarNoob.Top = btnDesabilitarTodos.Top = y + offsetY; y += 64;
            painelGrafico.Top = y + offsetY; y += painelGrafico.Height + 10;
            if (s.ModoBetaOuAdmin) { painelBeta.Top = y + offsetY; y += painelBeta.Height + 10; }
            barraProgresso.Top = y + offsetY; y += 26;
            lblLogTitulo.Top = y + offsetY; y += 20;
            txtLog.Top = y + offsetY; y += txtLog.Height + 10;
            btnAbrirJogo.Top = btnFecharJogo.Top = y + offsetY; y += 44;
            if (s.ModoAdmin) { painelAdmin.Top = y + offsetY; y += painelAdmin.Height + 10; }

            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int maxClientH = Math.Max(480, wa.Height - 60);
            bool scroll = (painelTopo.Height + y) > maxClientH;
            int alvoW = scroll ? LarguraClientePadrao + SystemInformation.VerticalScrollBarWidth : LarguraClientePadrao;
            int alvoH = scroll ? maxClientH : painelTopo.Height + y;
            if (ClientSize.Width != alvoW || ClientSize.Height != alvoH) ClientSize = new Size(alvoW, alvoH);
            painelConteudo.AutoScroll = scroll;
            if (scroll) painelConteudo.AutoScrollMinSize = new Size(0, y);
        }

        protected override void AnexarLog(EntradaLog e) => EscreverLogRichTextBox(txtLog, e, Color.FromArgb(230, 235, 242));
        protected override void LimparLogUi() => txtLog.Clear();
        protected override void AtualizarProgresso(int valor, ProgressBarStyle estilo)
        {
            barraProgresso.Style = estilo;
            if (estilo == ProgressBarStyle.Continuous) barraProgresso.Value = valor;
        }
    }
}
