using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiMinimalistaFluentForm : BaseModManagerForm
    {
        private Panel barraTema, pnlDetalhes, pnlAdmCard;
        private RoundedPanel cardModoJogo;
        private Label lblStatus, lblVersao, lblCaminho, lblAviso;
        private Button btnPlay, btnKill, btnHab, btnAtu, btnDesNoob, btnDesAll, btnPasta, btnAcesso, btnInst, btnDetalhes;
        private Button btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub;
        private Button btnSync, btnWl, btnPubTxt, btnPromover;
        private CheckBox chkLau, chkMod;
        private ProgressBar prog;
        private RichTextBox txtLog;
        private bool _detalhesAbertos, _sync;

        public UiMinimalistaFluentForm(ModManagerController controller) : base(controller)
        {
            Montar();
        }

        private void Montar()
        {
            Text = "R.E.P.O. — Clean Fluent";
            ClientSize = new Size(540, 515);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Color.FromArgb(243, 245, 249);
            Font = new Font("Segoe UI", 9.25F);

            barraTema = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(230, 236, 245), Color.FromArgb(24, 62, 128));
            barraTema.Dock = DockStyle.Top;

            lblAviso = new Label { Dock = DockStyle.Top, Height = 24, BackColor = Color.FromArgb(196, 43, 28), ForeColor = Color.White, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Visible = false };

            var pnlMain = new Panel { Dock = DockStyle.Fill, BackColor = BackColor };

            // Cabeçalho super limpo
            var lblHead = new Label { Text = "R.E.P.O. Mod Manager", Font = new Font("Segoe UI", 14F, FontStyle.Bold), ForeColor = Color.FromArgb(28, 32, 40), Location = new Point(20, 14), AutoSize = true };
            btnAcesso = PillBtn("ADM / Beta", new Point(424, 16), new Size(96, 28), Color.FromArgb(228, 232, 240), Color.FromArgb(40, 46, 58));
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);

            // Barra única de status em card arredondado
            var cardTop = new RoundedPanel { Location = new Point(20, 52), Size = new Size(500, 74), FillColor = Color.White, BorderColor = Color.FromArgb(220, 226, 236), CornerRadius = 12 };
            lblStatus = new Label { Location = new Point(14, 10), Size = new Size(370, 22), Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), AutoEllipsis = true };
            lblVersao = new Label { Location = new Point(14, 34), Size = new Size(370, 18), ForeColor = Color.FromArgb(90, 98, 112), Font = new Font("Segoe UI", 8.5F), AutoEllipsis = true };
            lblCaminho = new Label { Location = new Point(14, 52), Size = new Size(370, 16), ForeColor = Color.FromArgb(135, 142, 155), Font = new Font("Segoe UI", 7.75F), AutoEllipsis = true };
            btnPasta = PillBtn("Pasta", new Point(404, 12), new Size(82, 24), Color.FromArgb(236, 240, 248), Color.FromArgb(30, 50, 90));
            btnInst = PillBtn("v" + AppConfig.VersaoApp, new Point(404, 42), new Size(82, 22), Color.FromArgb(236, 240, 248), Color.FromArgb(60, 70, 90));
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            cardTop.Controls.AddRange(new Control[] { lblStatus, lblVersao, lblCaminho, btnPasta, btnInst });

            // Ações principais
            btnHab = PillBtn("Habilitar ModPack", new Point(20, 138), new Size(244, 44), Color.FromArgb(16, 124, 65), Color.White);
            btnAtu = PillBtn("Baixar / Atualizar", new Point(276, 138), new Size(244, 44), Color.FromArgb(0, 103, 192), Color.White);
            btnDesNoob = PillBtn("Desabilitar só ModPack", new Point(20, 190), new Size(244, 36), Color.White, Color.FromArgb(170, 90, 10));
            btnDesAll = PillBtn("Jogo Original (Sem Mods)", new Point(276, 190), new Size(244, 36), Color.White, Color.FromArgb(178, 42, 42));
            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);

            // Card Gráfico
            var cardGraf = new RoundedPanel { Location = new Point(20, 238), Size = new Size(500, 68), FillColor = Color.White, BorderColor = Color.FromArgb(220, 226, 236), CornerRadius = 12 };
            var lG = new Label { Text = "Modo Gráfico", Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = Color.FromArgb(80, 88, 102), Location = new Point(14, 8), AutoSize = true };
            btnGfDes = PillBtn("Desempenho", new Point(14, 30), new Size(150, 28), Color.FromArgb(236, 240, 246), Color.FromArgb(30, 40, 56));
            btnGfOri = PillBtn("Original", new Point(174, 30), new Size(150, 28), Color.FromArgb(236, 240, 246), Color.FromArgb(30, 40, 56));
            btnGfQua = PillBtn("Qualidade", new Point(334, 30), new Size(150, 28), Color.FromArgb(236, 240, 246), Color.FromArgb(30, 40, 56));
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);
            cardGraf.Controls.AddRange(new Control[] { lG, btnGfDes, btnGfOri, btnGfQua });

            // Card Modo de Jogo (Beta / ADM)
            cardModoJogo = new RoundedPanel { Location = new Point(20, 316), Size = new Size(500, 68), FillColor = Color.White, BorderColor = Color.FromArgb(204, 194, 232), CornerRadius = 12, Visible = false };
            var lM = new Label { Text = "Modo de Jogo", Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), ForeColor = Color.FromArgb(92, 54, 152), Location = new Point(14, 8), AutoSize = true };
            btnMdEst = PillBtn("Estável", new Point(14, 30), new Size(150, 28), Color.FromArgb(236, 240, 246), Color.FromArgb(30, 40, 56));
            btnMdBet = PillBtn("Beta", new Point(174, 30), new Size(150, 28), Color.FromArgb(236, 240, 246), Color.FromArgb(30, 40, 56));
            btnMdPub = PillBtn("Público", new Point(334, 30), new Size(150, 28), Color.FromArgb(236, 240, 246), Color.FromArgb(30, 40, 56));
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnMdPub.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            cardModoJogo.Controls.AddRange(new Control[] { lM, btnMdEst, btnMdBet, btnMdPub });

            // Botão Jogar + Fechar + Detalhes
            btnPlay = PillBtn("Abrir R.E.P.O.", new Point(20, 396), new Size(260, 40), Color.FromArgb(24, 28, 36), Color.White);
            btnKill = PillBtn("Fechar", new Point(288, 396), new Size(102, 40), Color.FromArgb(246, 224, 224), Color.FromArgb(168, 36, 36));
            btnDetalhes = PillBtn("Detalhes ▾", new Point(398, 396), new Size(122, 40), Color.FromArgb(228, 232, 240), Color.FromArgb(40, 46, 58));
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnKill.Click += (s, e) => Controller.FecharJogo();
            btnDetalhes.Click += (s, e) => { _detalhesAbertos = !_detalhesAbertos; AtualizarAltura(Controller.ObterSnapshot()); };

            prog = new ProgressBar { Location = new Point(20, 444), Size = new Size(500, 10) };

            // Gaveta expansível (Log + ADM)
            pnlDetalhes = new Panel { Location = new Point(20, 462), Size = new Size(500, 240), Visible = false };
            txtLog = new RichTextBox { Location = new Point(0, 0), Size = new Size(500, 126), ReadOnly = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, ForeColor = Color.FromArgb(40, 46, 56), Font = new Font("Consolas", 8.5F) };

            pnlAdmCard = new RoundedPanel { Location = new Point(0, 134), Size = new Size(500, 98), FillColor = Color.White, BorderColor = Color.FromArgb(215, 220, 232), Visible = false };
            chkLau = new CheckBox { Text = "Ignorar launcher", Location = new Point(12, 8), AutoSize = true, Font = new Font("Segoe UI", 8.25F) };
            chkMod = new CheckBox { Text = "Ignorar mods", Location = new Point(150, 8), AutoSize = true, Font = new Font("Segoe UI", 8.25F) };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };
            btnSync = PillBtn("Carimbar Sync", new Point(12, 34), new Size(112, 26), Color.FromArgb(236, 232, 248), Color.FromArgb(84, 48, 146));
            btnWl = PillBtn("ModsPermitidos", new Point(130, 34), new Size(116, 26), Color.FromArgb(236, 240, 246), Color.FromArgb(40, 50, 68));
            btnPubTxt = PillBtn("Publico.txt", new Point(252, 34), new Size(92, 26), Color.FromArgb(224, 244, 242), Color.FromArgb(16, 108, 102));
            btnPromover = PillBtn("Promover Beta -> Estável", new Point(350, 34), new Size(138, 26), Color.FromArgb(224, 244, 232), Color.FromArgb(20, 112, 68));
            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            pnlAdmCard.Controls.AddRange(new Control[] { chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });
            pnlDetalhes.Controls.AddRange(new Control[] { txtLog, pnlAdmCard });

            pnlMain.Controls.AddRange(new Control[] { lblHead, btnAcesso, cardTop, btnHab, btnAtu, btnDesNoob, btnDesAll, cardGraf, cardModoJogo, btnPlay, btnKill, btnDetalhes, prog, pnlDetalhes });
            Controls.AddRange(new Control[] { pnlMain, lblAviso, barraTema });
        }

        private Button PillBtn(string txt, Point p, Size sz, Color back, Color fore)
        {
            var b = new Button { Text = txt, Location = p, Size = sz, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Color.FromArgb(215, 222, 234);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void MarcarSelecao(Button b, bool ativo, bool enabled, Color corAtivo)
        {
            b.Enabled = enabled;
            b.BackColor = ativo ? corAtivo : Color.FromArgb(236, 240, 246);
            b.ForeColor = ativo ? Color.White : Color.FromArgb(40, 48, 62);
        }

        private void AtualizarAltura(EstadoSnapshot s)
        {
            int y = cardModoJogo.Visible ? 394 : 316;
            btnPlay.Top = btnKill.Top = btnDetalhes.Top = y;
            prog.Top = y + 48;
            pnlDetalhes.Top = y + 66;
            pnlDetalhes.Visible = _detalhesAbertos;
            pnlAdmCard.Visible = s.ModoAdmin;
            btnDetalhes.Text = _detalhesAbertos ? "Detalhes ▴" : "Detalhes ▾";

            int extraTopo = (s.ModoAdmin ? 32 : 0) + (s.MostrarAvisoMods ? 24 : 0);
            int hDetalhes = _detalhesAbertos ? (s.ModoAdmin ? 242 : 140) : 0;
            ClientSize = new Size(540, extraTopo + y + 72 + hDetalhes);
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                SincronizarBarraTema(barraTema, s);
                lblAviso.Visible = s.MostrarAvisoMods; lblAviso.Text = s.TextoAvisoMods;
                lblStatus.Text = s.TextoStatusMod; lblStatus.ForeColor = s.CorStatusMod;
                lblVersao.Text = s.TextoStatusVersao;
                lblCaminho.Text = s.TextoCaminhoJogo;

                btnAcesso.Text = s.TextoBtnAcesso; btnAcesso.Enabled = !s.Ocupado;
                btnPasta.Enabled = s.LiberarModBotoes;
                btnInst.Text = s.InstaladorDesatualizado ? "Atualizar!" : "v" + s.VersaoApp;
                btnInst.BackColor = s.InstaladorDesatualizado ? Color.FromArgb(204, 48, 38) : Color.FromArgb(236, 240, 248);
                btnInst.ForeColor = s.InstaladorDesatualizado ? Color.White : Color.FromArgb(60, 70, 90);
                btnInst.Enabled = !s.Ocupado;

                btnHab.Enabled = s.LiberarModBotoes;
                btnAtu.Enabled = s.LiberarModBotoes;
                btnDesNoob.Text = s.ModoAdmin ? "Ativar Modo Público" : "Desabilitar só ModPack";
                btnDesNoob.Enabled = s.LiberarModBotoes;
                btnDesAll.Enabled = s.LiberarModBotoes;

                btnPlay.Text = s.TextoBtnAbrirJogo; btnPlay.Enabled = s.PodeAbrirJogo;
                btnKill.Enabled = s.PodeFecharJogo;

                MarcarSelecao(btnGfDes, s.ModoGraficoAtual == ModoGrafico.Desempenho, (s.PodeTrocarGrafico && s.DispDesempenho) || (s.ModoGraficoAtual == ModoGrafico.Desempenho && !s.Ocupado), Color.FromArgb(14, 148, 150));
                MarcarSelecao(btnGfOri, s.ModoGraficoAtual == ModoGrafico.Original, s.PodeTrocarGrafico || (s.ModoGraficoAtual == ModoGrafico.Original && !s.Ocupado), Color.FromArgb(64, 78, 98));
                MarcarSelecao(btnGfQua, s.ModoGraficoAtual == ModoGrafico.Qualidade, (s.PodeTrocarGrafico && s.DispQualidade) || (s.ModoGraficoAtual == ModoGrafico.Qualidade && !s.Ocupado), Color.FromArgb(132, 58, 168));

                cardModoJogo.Visible = s.ModoBetaOuAdmin;
                btnMdPub.Visible = s.ModoAdmin;
                MarcarSelecao(btnMdEst, s.ModoJogoAtual == ModoJogo.Estavel, s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Estavel && !s.Ocupado), Color.FromArgb(28, 118, 168));
                MarcarSelecao(btnMdBet, s.ModoJogoAtual == ModoJogo.Beta, s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Beta && !s.Ocupado), Color.FromArgb(118, 62, 182));
                MarcarSelecao(btnMdPub, s.ModoJogoAtual == ModoJogo.Publico, s.ModoAdmin && (s.PodeTrocarModoJogo || (s.ModoJogoAtual == ModoJogo.Publico && !s.Ocupado)), Color.FromArgb(20, 125, 118));

                chkLau.Checked = s.IgnorarUpdateLauncher; chkLau.Enabled = !s.Ocupado && s.ModoAdmin;
                chkMod.Checked = s.IgnorarUpdateMods; chkMod.Enabled = !s.Ocupado && s.ModoAdmin;
                btnSync.Enabled = s.LiberarModBotoes && s.ModoAdmin;
                btnWl.Enabled = !s.Ocupado && s.ModoAdmin;
                btnPubTxt.Enabled = !s.Ocupado && s.ModoAdmin;
                btnPromover.Enabled = !s.Ocupado && s.ModoAdmin;

                AtualizarAltura(s);
            }
            finally { _sync = false; }
        }

        protected override void AnexarLog(EntradaLog e) => EscreverLogRichTextBox(txtLog, e, Color.FromArgb(30, 36, 48));
        protected override void LimparLogUi() => txtLog.Clear();
        protected override void AtualizarProgresso(int v, ProgressBarStyle st) { prog.Style = st; if (st == ProgressBarStyle.Continuous) prog.Value = v; }
    }
}
