using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed class UiWindowsXpForm : BaseModManagerForm
    {
        private Panel pnlTitleBar, barraTema;
        private TabControl tabs;
        private TabPage tabInicio, tabModos, tabLog, tabAdmin;
        private Label lblCaminho, lblStatusMod, lblStatusVer, lblStatusBak, lblStatusAdm, lblAviso;
        private Label lblGrafInfo, lblModoInfo;
        private Button btnAcesso, btnPasta, btnInst, btnHab, btnAtu, btnDesNoob, btnDesAll, btnPlay, btnKill;
        private Button btnGfDes, btnGfOri, btnGfQua, btnMdEst, btnMdBet, btnMdPub;
        private Button btnSync, btnWl, btnPubTxt, btnPromover;
        private CheckBox chkLau, chkMod;
        private XpSegmentedProgressBar xpProg;
        private RichTextBox txtLog;
        private bool _sync;

        public UiWindowsXpForm(ModManagerController controller) : base(controller)
        {
            Montar();
        }

        private void Montar()
        {
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(610, 505);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(236, 233, 216); // XP Luna clássico
            Font = new Font("Tahoma", 8.25F);
            Padding = new Padding(3);

            Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(0, 84, 227), 3))
                    e.Graphics.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
            };

            // Barra de título Luna azul com gradiente
            pnlTitleBar = new Panel { Dock = DockStyle.Top, Height = 30 };
            pnlTitleBar.Paint += (s, e) =>
            {
                using (var br = new LinearGradientBrush(pnlTitleBar.ClientRectangle, Color.FromArgb(0, 88, 238), Color.FromArgb(53, 147, 255), LinearGradientMode.Vertical))
                    e.Graphics.FillRectangle(br, pnlTitleBar.ClientRectangle);
            };
            HabilitarArrasteJanela(pnlTitleBar);

            var lblTitle = new Label { Text = "R.E.P.O. Mod Manager — Edição Windows XP v" + AppConfig.VersaoApp, ForeColor = Color.White, BackColor = Color.Transparent, Font = new Font("Trebuchet MS", 9.5F, FontStyle.Bold), AutoSize = true, Location = new Point(10, 6) };
            HabilitarArrasteJanela(lblTitle);

            var btnMin = CriarBotaoXp("_", new Point(548, 4), new Size(22, 22), Color.FromArgb(30, 108, 240), Color.White);
            btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
            var btnClose = CriarBotaoXp("X", new Point(574, 4), new Size(22, 22), Color.FromArgb(214, 65, 42), Color.White);
            btnClose.Click += (s, e) => Close();

            pnlTitleBar.Controls.AddRange(new Control[] { lblTitle, btnMin, btnClose });

            // Barra ADM de troca de estilo
            barraTema = CriarBarraSeletorTemaAdmin(out _, Color.FromArgb(218, 214, 196), Color.FromArgb(0, 51, 153));
            barraTema.Dock = DockStyle.Top;

            // Faixa de caminho e botão ADM
            var pnlSub = new Panel { Dock = DockStyle.Top, Height = 34, BackColor = Color.FromArgb(236, 233, 216) };
            lblCaminho = new Label { Location = new Point(10, 9), Size = new Size(375, 18), AutoEllipsis = true, ForeColor = Color.FromArgb(40, 40, 40) };
            btnPasta = new Button { Text = "Pasta...", Location = new Point(392, 5), Size = new Size(76, 23), UseVisualStyleBackColor = true };
            btnPasta.Click += async (s, e) => await Controller.SelecionarPastaManualAsync(this);
            btnAcesso = new Button { Text = "ADM / Beta", Location = new Point(474, 5), Size = new Size(118, 23), UseVisualStyleBackColor = true };
            btnAcesso.Click += async (s, e) => await Controller.AlternarAcessoAsync(this);
            pnlSub.Controls.AddRange(new Control[] { lblCaminho, btnPasta, btnAcesso });

            lblAviso = new Label { Dock = DockStyle.Top, Height = 22, BackColor = Color.FromArgb(255, 244, 190), ForeColor = Color.DarkRed, Font = new Font("Tahoma", 8.25F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Visible = false };

            // Abas clássicas estilo XP
            tabs = new TabControl { Location = new Point(10, 100), Size = new Size(584, 336), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
            tabInicio = new TabPage("Início") { BackColor = Color.FromArgb(245, 244, 238) };
            tabModos = new TabPage("Gráfico e Modo de Jogo") { BackColor = Color.FromArgb(245, 244, 238) };
            tabLog = new TabPage("Registro (Log)") { BackColor = Color.FromArgb(245, 244, 238) };
            tabAdmin = new TabPage("Administrador") { BackColor = Color.FromArgb(245, 244, 238) };

            // --- ABA INÍCIO ---
            var grpStatus = new GroupBox { Text = "Status do Sistema", Location = new Point(10, 10), Size = new Size(554, 108) };
            lblStatusMod = new Label { Location = new Point(12, 20), AutoSize = true, Font = new Font("Tahoma", 8.5F, FontStyle.Bold) };
            lblStatusVer = new Label { Location = new Point(12, 42), AutoSize = true };
            lblStatusBak = new Label { Location = new Point(12, 62), AutoSize = true, ForeColor = Color.DimGray };
            lblStatusAdm = new Label { Location = new Point(12, 82), AutoSize = true, Font = new Font("Tahoma", 8.25F, FontStyle.Bold) };
            grpStatus.Controls.AddRange(new Control[] { lblStatusMod, lblStatusVer, lblStatusBak, lblStatusAdm });

            var grpAcoes = new GroupBox { Text = "Gerenciar Pacote de Mods", Location = new Point(10, 126), Size = new Size(554, 122) };
            btnHab = new Button { Text = "Habilitar ModPack", Location = new Point(12, 22), Size = new Size(258, 40), UseVisualStyleBackColor = true, Font = new Font("Tahoma", 8.25F, FontStyle.Bold) };
            btnAtu = new Button { Text = "Baixar / Atualizar", Location = new Point(282, 22), Size = new Size(258, 40), UseVisualStyleBackColor = true, Font = new Font("Tahoma", 8.25F, FontStyle.Bold) };
            btnDesNoob = new Button { Text = "Desabilitar só ModPack", Location = new Point(12, 70), Size = new Size(258, 40), UseVisualStyleBackColor = true };
            btnDesAll = new Button { Text = "Desabilitar TODOS os Mods (Original)", Location = new Point(282, 70), Size = new Size(258, 40), UseVisualStyleBackColor = true };
            btnHab.Click += async (s, e) => await Controller.HabilitarModsAsync(this);
            btnAtu.Click += async (s, e) => await Controller.VerificarEAtualizarAsync(this);
            btnDesNoob.Click += async (s, e) => await Controller.DesabilitarApenasNoobSupremoAsync(this);
            btnDesAll.Click += async (s, e) => await Controller.DesabilitarTodosModsAsync(this);
            grpAcoes.Controls.AddRange(new Control[] { btnHab, btnAtu, btnDesNoob, btnDesAll });

            btnInst = new Button { Text = "Atualizar Instalador", Location = new Point(10, 258), Size = new Size(180, 34), UseVisualStyleBackColor = true };
            btnPlay = new Button { Text = "Abrir R.E.P.O. (Steam)", Location = new Point(200, 258), Size = new Size(230, 34), UseVisualStyleBackColor = true, Font = new Font("Tahoma", 8.5F, FontStyle.Bold) };
            btnKill = new Button { Text = "Fechar R.E.P.O.", Location = new Point(438, 258), Size = new Size(126, 34), UseVisualStyleBackColor = true };
            btnInst.Click += async (s, e) => await Controller.AtualizarInstaladorAsync(this);
            btnPlay.Click += async (s, e) => await Controller.AbrirJogoSteamAsync();
            btnKill.Click += (s, e) => Controller.FecharJogo();

            tabInicio.Controls.AddRange(new Control[] { grpStatus, grpAcoes, btnInst, btnPlay, btnKill });

            // --- ABA MODOS ---
            var grpGraf = new GroupBox { Text = "Modo Gráfico do Jogo", Location = new Point(10, 10), Size = new Size(554, 126) };
            lblGrafInfo = new Label { Location = new Point(12, 20), Size = new Size(528, 32), ForeColor = Color.FromArgb(0, 51, 153), Font = new Font("Tahoma", 8.25F, FontStyle.Bold) };
            btnGfDes = new Button { Text = "DESEMPENHO", Location = new Point(12, 62), Size = new Size(168, 46), UseVisualStyleBackColor = true };
            btnGfOri = new Button { Text = "ORIGINAL", Location = new Point(192, 62), Size = new Size(168, 46), UseVisualStyleBackColor = true };
            btnGfQua = new Button { Text = "QUALIDADE", Location = new Point(372, 62), Size = new Size(168, 46), UseVisualStyleBackColor = true };
            btnGfDes.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Desempenho);
            btnGfOri.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Original);
            btnGfQua.Click += async (s, e) => await Controller.AplicarModoGraficoAsync(this, ModoGrafico.Qualidade);
            grpGraf.Controls.AddRange(new Control[] { lblGrafInfo, btnGfDes, btnGfOri, btnGfQua });

            var grpModo = new GroupBox { Text = "Modo de Jogo (Estável / Beta / Público)", Location = new Point(10, 146), Size = new Size(554, 134) };
            lblModoInfo = new Label { Location = new Point(12, 22), Size = new Size(528, 36), ForeColor = Color.FromArgb(80, 30, 140), Font = new Font("Tahoma", 8.25F, FontStyle.Bold) };
            btnMdEst = new Button { Text = "ESTÁVEL\n(Oficial)", Location = new Point(12, 66), Size = new Size(168, 50), UseVisualStyleBackColor = true };
            btnMdBet = new Button { Text = "BETA\n(Testes)", Location = new Point(192, 66), Size = new Size(168, 50), UseVisualStyleBackColor = true };
            btnMdPub = new Button { Text = "PÚBLICO\n(Só Publico.txt)", Location = new Point(372, 66), Size = new Size(168, 50), UseVisualStyleBackColor = true };
            btnMdEst.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Estavel);
            btnMdBet.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Beta);
            btnMdPub.Click += async (s, e) => await Controller.SelecionarModoJogoAsync(this, ModoJogo.Publico);
            grpModo.Controls.AddRange(new Control[] { lblModoInfo, btnMdEst, btnMdBet, btnMdPub });

            tabModos.Controls.AddRange(new Control[] { grpGraf, grpModo });

            // --- ABA LOG ---
            txtLog = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.White, ForeColor = Color.Black, Font = new Font("Lucida Console", 8.5F), BorderStyle = BorderStyle.Fixed3D };
            tabLog.Controls.Add(txtLog);

            // --- ABA ADMIN ---
            var grpAdm = new GroupBox { Text = "Ferramentas de Host (ADM)", Location = new Point(10, 10), Size = new Size(554, 260) };
            chkLau = new CheckBox { Text = "Ignorar trava de atualização do launcher", Location = new Point(14, 26), AutoSize = true };
            chkMod = new CheckBox { Text = "Ignorar aviso/update dos mods", Location = new Point(280, 26), AutoSize = true };
            chkLau.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateLauncher(chkLau.Checked); };
            chkMod.CheckedChanged += (s, e) => { if (!_sync) Controller.DefinirIgnorarUpdateMods(chkMod.Checked); };

            btnSync = new Button { Text = "Carimbar net_sync.dat", Location = new Point(14, 62), Size = new Size(168, 46), UseVisualStyleBackColor = true };
            btnWl = new Button { Text = "Abrir ModsPermitidos.cfg", Location = new Point(192, 62), Size = new Size(168, 46), UseVisualStyleBackColor = true };
            btnPubTxt = new Button { Text = "Abrir Publico.txt", Location = new Point(370, 62), Size = new Size(168, 46), UseVisualStyleBackColor = true };
            btnPromover = new Button { Text = "Promover Beta -> Estável (Git Commit & Push)", Location = new Point(14, 122), Size = new Size(524, 44), UseVisualStyleBackColor = true, Font = new Font("Tahoma", 8.5F, FontStyle.Bold) };
            btnSync.Click += async (s, e) => await Controller.CarimbarNetSyncAdminAsync(this);
            btnWl.Click += (s, e) => Controller.AbrirEditarWhitelistHost();
            btnPubTxt.Click += (s, e) => Controller.AbrirEditarListaPublico();
            btnPromover.Click += async (s, e) => await Controller.PromoverBetaParaEstavelGitAsync(this);
            grpAdm.Controls.AddRange(new Control[] { chkLau, chkMod, btnSync, btnWl, btnPubTxt, btnPromover });
            tabAdmin.Controls.Add(grpAdm);

            tabs.TabPages.AddRange(new[] { tabInicio, tabModos, tabLog });

            // Rodapé XP com barra de progresso verde segmentada
            var pnlFoot = new Panel { Dock = DockStyle.Bottom, Height = 32, BackColor = Color.FromArgb(236, 233, 216) };
            xpProg = new XpSegmentedProgressBar { Location = new Point(10, 6), Size = new Size(584, 18) };
            pnlFoot.Controls.Add(xpProg);

            Controls.Add(tabs);
            Controls.Add(lblAviso);
            Controls.Add(pnlSub);
            Controls.Add(barraTema);
            Controls.Add(pnlTitleBar);
            Controls.Add(pnlFoot);
        }

        private Button CriarBotaoXp(string text, Point loc, Size sz, Color back, Color fore)
        {
            var b = new Button { Text = text, Location = loc, Size = sz, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, Font = new Font("Tahoma", 8F, FontStyle.Bold) };
            b.FlatAppearance.BorderColor = Color.White;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        protected override void AplicarEstado(EstadoSnapshot s)
        {
            _sync = true;
            try
            {
                SincronizarBarraTema(barraTema, s);
                tabs.Top = s.ModoAdmin ? (s.MostrarAvisoMods ? 124 : 102) : (s.MostrarAvisoMods ? 92 : 70);
                tabs.Height = ClientSize.Height - tabs.Top - 38;

                bool temAbaAdm = tabs.TabPages.Contains(tabAdmin);
                if (s.ModoAdmin && !temAbaAdm) tabs.TabPages.Add(tabAdmin);
                else if (!s.ModoAdmin && temAbaAdm) tabs.TabPages.Remove(tabAdmin);

                lblCaminho.Text = s.TextoCaminhoJogo;
                btnAcesso.Text = s.TextoBtnAcesso; btnAcesso.Enabled = !s.Ocupado;
                btnPasta.Enabled = s.LiberarModBotoes;

                lblAviso.Visible = s.MostrarAvisoMods; lblAviso.Text = s.TextoAvisoMods;
                lblStatusMod.Text = s.TextoStatusMod; lblStatusMod.ForeColor = s.CorStatusMod;
                lblStatusVer.Text = s.TextoStatusVersao; lblStatusVer.ForeColor = s.CorStatusVersao;
                lblStatusBak.Text = s.TextoStatusBackup;
                lblStatusAdm.Visible = s.ModoAdmin; lblStatusAdm.Text = s.TextoStatusServidor; lblStatusAdm.ForeColor = s.CorStatusServidor;

                btnHab.Text = s.TextoBtnHabilitar.Replace("\n", " - "); btnHab.Enabled = s.LiberarModBotoes;
                btnAtu.Text = s.TextoBtnAtualizar.Replace("\n", " - "); btnAtu.Enabled = s.LiberarModBotoes;
                btnDesNoob.Text = s.TextoBtnDesabilitarNoob.Replace("\n", " - "); btnDesNoob.Enabled = s.LiberarModBotoes;
                btnDesAll.Enabled = s.LiberarModBotoes;
                btnInst.Text = s.TextoBtnInstalador; btnInst.Enabled = !s.Ocupado;
                btnInst.ForeColor = s.InstaladorDesatualizado ? Color.Red : Color.Black;
                btnPlay.Text = s.TextoBtnAbrirJogo; btnPlay.Enabled = s.PodeAbrirJogo;
                btnKill.Text = s.TextoBtnFecharJogo; btnKill.Enabled = s.PodeFecharJogo;

                lblGrafInfo.Text = s.TextoGraficoAtual + "\n" + s.TextoGraficoDica;
                btnGfDes.Text = (s.ModoGraficoAtual == ModoGrafico.Desempenho ? "[ATIVO] " : "") + "DESEMPENHO";
                btnGfOri.Text = (s.ModoGraficoAtual == ModoGrafico.Original ? "[ATIVO] " : "") + "ORIGINAL";
                btnGfQua.Text = (s.ModoGraficoAtual == ModoGrafico.Qualidade ? "[ATIVO] " : "") + "QUALIDADE";
                btnGfDes.Enabled = s.PodeTrocarGrafico && s.DispDesempenho;
                btnGfOri.Enabled = s.PodeTrocarGrafico;
                btnGfQua.Enabled = s.PodeTrocarGrafico && s.DispQualidade;

                lblModoInfo.Text = s.ModoBetaOuAdmin ? (s.TextoModoJogoAtual + "\n" + s.TextoModoJogoDica) : "Faça login como Beta ou ADM para alterar o Modo de Jogo.";
                btnMdEst.Text = (s.ModoJogoAtual == ModoJogo.Estavel ? "[ATIVO]\n" : "") + "ESTÁVEL";
                btnMdBet.Text = (s.ModoJogoAtual == ModoJogo.Beta ? "[ATIVO]\n" : "") + "BETA";
                btnMdPub.Text = (s.ModoJogoAtual == ModoJogo.Publico ? "[ATIVO]\n" : "") + "PÚBLICO";
                btnMdEst.Enabled = s.ModoBetaOuAdmin && s.PodeTrocarModoJogo;
                btnMdBet.Enabled = s.ModoBetaOuAdmin && s.PodeTrocarModoJogo;
                btnMdPub.Visible = s.ModoAdmin;
                btnMdPub.Enabled = s.ModoAdmin && s.PodeTrocarModoJogo;

                chkLau.Checked = s.IgnorarUpdateLauncher; chkLau.Enabled = !s.Ocupado && s.ModoAdmin;
                chkMod.Checked = s.IgnorarUpdateMods; chkMod.Enabled = !s.Ocupado && s.ModoAdmin;
                btnSync.Enabled = s.LiberarModBotoes && s.ModoAdmin;
                btnWl.Enabled = !s.Ocupado && s.ModoAdmin;
                btnPubTxt.Enabled = !s.Ocupado && s.ModoAdmin;
                btnPromover.Enabled = !s.Ocupado && s.ModoAdmin;
            }
            finally { _sync = false; }
        }

        protected override void AnexarLog(EntradaLog e) => EscreverLogRichTextBox(txtLog, e, Color.Black);
        protected override void LimparLogUi() => txtLog.Clear();
        protected override void AtualizarProgresso(int valor, ProgressBarStyle estilo)
        {
            xpProg.Marquee = estilo == ProgressBarStyle.Marquee;
            xpProg.Value = valor;
        }
    }
}
