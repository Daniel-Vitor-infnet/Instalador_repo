using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public class MainForm : Form
    {
        private const int IntervaloVerificacaoMs = 5 * 60 * 1000; // 5 minutos
        private const int IntervaloMonitorJogoMs = 2000;          // 2 segundos

        private static readonly Color CorBotaoDesabilitado = Color.FromArgb(168, 173, 182);
        private static readonly Color CorBotaoInstaladorNormal = Color.FromArgb(58, 74, 100);
        private static readonly Color CorBotaoInstaladorDesatualizado = Color.FromArgb(204, 48, 38);
        private static readonly Color CorBotaoAdminFechado = Color.FromArgb(44, 50, 62);
        private static readonly Color CorBotaoAdminAberto = Color.FromArgb(178, 112, 24);
        private static readonly Color CorBotaoFecharJogo = Color.FromArgb(172, 46, 46);

        // Controles da interface principal
        private Panel painelStatus;
        private Label lblCaminhoJogo;
        private Label lblStatusMod;
        private Label lblStatusVersao;
        private Label lblStatusBackup;
        private Label lblStatusServidor;
        private Label lblAvisoMods;
        private Label lblVersaoCentro;
        private Label lblLogTitulo;
        private Button btnAdmin;
        private Button btnAtualizarInstalador;
        private Button btnAlterarPasta;
        private Button btnHabilitar;
        private Button btnAtualizar;
        private Button btnDesabilitarNoob;
        private Button btnDesabilitarTodos;
        private Button btnAbrirJogo;
        private Button btnFecharJogo;
        private ProgressBar barraProgresso;
        private RichTextBox txtLog;

        // Controles exclusivos do painel ADM
        private Panel painelAdmin;
        private CheckBox chkIgnorarUpdateLauncher;
        private CheckBox chkIgnorarUpdateMods;
        private Button btnAdminServidorPublico;
        private Button btnAdminServidorPrivado;
        private Button btnAdminCarimbarSync;
        private Button btnAdminWhitelist;
        private Button btnAdminListaPrivado;

        // Timers
        private Timer _timerVerificacaoPeriodica;
        private Timer _timerMonitorJogo;

        // Estado atual
        private readonly string[] _argsInicio;
        private string _pastaJogo;
        private InfoCommitRemoto _ultimoCommitRemoto;
        private ResultadoArvore _ultimaArvoreRemota;
        private InfoInstaladorRemoto _instaladorRemoto;
        private string _shaExeLocal;
        private bool _instaladorDesatualizado;
        private bool _modoAdmin;
        private bool _ignorarUpdateLauncher;
        private bool _ignorarUpdateMods;
        private bool _ocupado;
        private bool _verificandoPeriodicamente;
        private bool _jogoAberto;

        public MainForm(string[] args)
        {
            _argsInicio = args ?? new string[0];
            MontarInterface();
            ConfigurarTimers();
            Shown += async (s, e) => await InicializarAsync();
        }

        private void ConfigurarTimers()
        {
            _timerVerificacaoPeriodica = new Timer { Interval = IntervaloVerificacaoMs };
            _timerVerificacaoPeriodica.Tick += async (s, e) => await VerificacaoPeriodicaAsync();

            _timerMonitorJogo = new Timer { Interval = IntervaloMonitorJogoMs };
            _timerMonitorJogo.Tick += (s, e) => AtualizarEstadoJogoAberto();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_timerVerificacaoPeriodica != null)
            {
                _timerVerificacaoPeriodica.Stop();
                _timerVerificacaoPeriodica.Dispose();
            }
            if (_timerMonitorJogo != null)
            {
                _timerMonitorJogo.Stop();
                _timerMonitorJogo.Dispose();
            }
            base.OnFormClosed(e);
        }

        private void MontarInterface()
        {
            Text = "Gerenciador de Mods - R.E.P.O. (NoobSupremo)";
            ClientSize = new Size(584, 660);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Color.FromArgb(245, 246, 248);
            Font = new Font("Segoe UI", 9.5F);

            try
            {
                Icon iconeExe = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (iconeExe != null) Icon = iconeExe;
            }
            catch { }

            // Cabecalho
            var painelTopo = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(30, 34, 42)
            };

            var lblTitulo = new Label
            {
                Text = "Mods R.E.P.O. - NoobSupremo",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(16, 10)
            };

            // Botao discreto de ADM / Sair ADM no canto superior direito
            btnAdmin = CriarBotaoAcao(
                "ADM",
                new Point(494, 9),
                new Size(74, 22),
                CorBotaoAdminFechado,
                new Font("Segoe UI", 7.5F, FontStyle.Bold)
            );
            btnAdmin.Click += (s, e) => AlternarModoAdmin();

            lblCaminhoJogo = new Label
            {
                Text = "Procurando pasta do jogo...",
                ForeColor = Color.FromArgb(190, 198, 210),
                Font = new Font("Segoe UI", 8.5F),
                AutoEllipsis = true,
                Size = new Size(440, 20),
                Location = new Point(17, 42)
            };

            btnAlterarPasta = CriarBotaoAcao(
                "Alterar Pasta",
                new Point(468, 37),
                new Size(100, 26),
                Color.FromArgb(52, 58, 70),
                new Font("Segoe UI", 8.5F)
            );
            btnAlterarPasta.Click += async (s, e) => await SelecionarPastaManualAsync();

            painelTopo.Controls.Add(lblTitulo);
            painelTopo.Controls.Add(btnAdmin);
            painelTopo.Controls.Add(lblCaminhoJogo);
            painelTopo.Controls.Add(btnAlterarPasta);

            // Cartao de Status dos Mods
            painelStatus = new Panel
            {
                Location = new Point(16, 86),
                Size = new Size(552, 86),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            lblStatusMod = new Label
            {
                Text = "Estado Atual: Verificando...",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 8)
            };

            lblStatusVersao = new Label
            {
                Text = "Modpack: Consultando GitHub...",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(70, 75, 85),
                AutoSize = true,
                Location = new Point(12, 34)
            };

            lblStatusBackup = new Label
            {
                Text = "Mods Pessoais: Verificando...",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(100, 105, 115),
                AutoSize = true,
                Location = new Point(12, 58)
            };

            // Linha de status Publico / Privado (exibida apenas no Modo ADM)
            lblStatusServidor = new Label
            {
                Text = "Servidor (ADM): Verificando...",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 125, 118),
                AutoSize = true,
                Location = new Point(12, 81),
                Visible = false
            };

            painelStatus.Controls.Add(lblStatusMod);
            painelStatus.Controls.Add(lblStatusVersao);
            painelStatus.Controls.Add(lblStatusBackup);
            painelStatus.Controls.Add(lblStatusServidor);

            // Faixa vermelha central de aviso quando mods estao desatualizados (nao bloqueia nada)
            lblAvisoMods = new Label
            {
                Text = "MODS DESATUALIZADOS! Clique em \"Baixar / Atualizar\" para atualizar.",
                Location = new Point(16, 178),
                Size = new Size(552, 26),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.FromArgb(204, 48, 38),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Visible = false
            };

            // Versao centralizada
            lblVersaoCentro = new Label
            {
                Text = "— Versão v" + AppConfig.VersaoApp + " —",
                Location = new Point(16, 182),
                Size = new Size(552, 20),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(65, 75, 92)
            };

            // Botao centralizado para atualizar o instalador
            int larguraBtnInst = 290;
            btnAtualizarInstalador = CriarBotaoAcao(
                "Atualizar Instalador",
                new Point((ClientSize.Width - larguraBtnInst) / 2, 208),
                new Size(larguraBtnInst, 34),
                CorBotaoInstaladorNormal,
                new Font("Segoe UI", 9F, FontStyle.Bold)
            );
            btnAtualizarInstalador.Click += async (s, e) => await ExecutarComTravaAsync(AtualizarInstaladorAsync);

            // Linha 1 de Botoes
            btnHabilitar = CriarBotaoAcao(
                "Habilitar ModPack\nAtiva/Atualiza os mods",
                new Point(16, 252),
                new Size(270, 52),
                Color.FromArgb(34, 139, 76)
            );
            btnHabilitar.Click += async (s, e) => await ExecutarComTravaAsync(HabilitarModsAsync);

            btnAtualizar = CriarBotaoAcao(
                "Baixar / Atualizar (mods)\nVerifica mudancas",
                new Point(298, 252),
                new Size(270, 52),
                Color.FromArgb(37, 110, 196)
            );
            btnAtualizar.Click += async (s, e) => await ExecutarComTravaAsync(VerificarEAtualizarAsync);

            // Linha 2 de Botoes
            btnDesabilitarNoob = CriarBotaoAcao(
                "Desabilitar so ModPack\nDeixa seus mods pessoais ativos",
                new Point(16, 314),
                new Size(270, 52),
                Color.FromArgb(204, 122, 25)
            );
            btnDesabilitarNoob.Click += async (s, e) => await ExecutarComTravaAsync(DesabilitarApenasNoobSupremoAsync);

            btnDesabilitarTodos = CriarBotaoAcao(
                "Desabilitar TODOS os Mods\nTira tudo (jogo 100% original)",
                new Point(298, 314),
                new Size(270, 52),
                Color.FromArgb(196, 68, 58)
            );
            btnDesabilitarTodos.Click += async (s, e) => await ExecutarComTravaAsync(DesabilitarTodosModsAsync);

            // Barra de progresso
            barraProgresso = new ProgressBar
            {
                Location = new Point(16, 378),
                Size = new Size(552, 18),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            // Titulo do Log
            lblLogTitulo = new Label
            {
                Text = "Registro de acoes:",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 65, 75),
                AutoSize = true,
                Location = new Point(16, 404)
            };

            // Caixa de Log
            txtLog = new RichTextBox
            {
                Location = new Point(16, 424),
                Size = new Size(552, 158),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(24, 27, 32),
                ForeColor = Color.FromArgb(225, 230, 238),
                Font = new Font("Consolas", 9F),
                DetectUrls = false
            };

            // Botoes Abrir / Fechar Jogo
            btnAbrirJogo = CriarBotaoAcao(
                "Abrir R.E.P.O. pela Steam",
                new Point(16, 592),
                new Size(364, 34),
                Color.FromArgb(46, 52, 64),
                new Font("Segoe UI", 9.5F, FontStyle.Bold)
            );
            btnAbrirJogo.Click += async (s, e) => await AbrirJogoSteamAsync();

            btnFecharJogo = CriarBotaoAcao(
                "Fechar R.E.P.O.",
                new Point(390, 592),
                new Size(178, 34),
                CorBotaoFecharJogo,
                new Font("Segoe UI", 9F, FontStyle.Bold)
            );
            btnFecharJogo.Click += (s, e) => FecharJogo();

            // Painel Exclusivo ADM (oculto por padrao)
            painelAdmin = new Panel
            {
                Location = new Point(16, 636),
                Size = new Size(552, 172),
                BackColor = Color.FromArgb(34, 38, 48),
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };

            var lblAdminTitulo = new Label
            {
                Text = "PAINEL ADMINISTRADOR (HOST)",
                ForeColor = Color.FromArgb(255, 206, 94),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 8)
            };

            // Ambas as caixinhas iniciam DESMARCADAS por padrao
            chkIgnorarUpdateLauncher = new CheckBox
            {
                Text = "Ignorar update launcher",
                ForeColor = Color.FromArgb(220, 226, 236),
                Font = new Font("Segoe UI", 8.5F),
                AutoSize = true,
                Location = new Point(12, 30),
                Checked = false
            };
            chkIgnorarUpdateLauncher.CheckedChanged += (s, e) =>
            {
                _ignorarUpdateLauncher = chkIgnorarUpdateLauncher.Checked;
                if (_modoAdmin)
                {
                    Log("ADM", _ignorarUpdateLauncher
                        ? "Trava de update do launcher ignorada (somente aviso)."
                        : "Trava de update do launcher reativada.", Color.Gold);
                    DefinirControlesAtivos(!_ocupado);
                }
            };

            chkIgnorarUpdateMods = new CheckBox
            {
                Text = "Ignorar update mods",
                ForeColor = Color.FromArgb(220, 226, 236),
                Font = new Font("Segoe UI", 8.5F),
                AutoSize = true,
                Location = new Point(230, 30),
                Checked = false
            };
            chkIgnorarUpdateMods.CheckedChanged += (s, e) =>
            {
                _ignorarUpdateMods = chkIgnorarUpdateMods.Checked;
                if (_modoAdmin)
                {
                    Log("ADM", _ignorarUpdateMods
                        ? "Aviso de update de mods ocultado no Modo ADM."
                        : "Aviso de update de mods reativado.", Color.Gold);
                    AtualizarPainelStatus();
                }
            };

            btnAdminServidorPublico = CriarBotaoAcao(
                "Servidor Publico\nMove itens de Privado.txt p/ Check Public",
                new Point(10, 56),
                new Size(262, 48),
                Color.FromArgb(20, 125, 118),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminServidorPublico.Click += async (s, e) => await ExecutarComTravaAsync(AtivarServidorPublicoAdminAsync);

            btnAdminServidorPrivado = CriarBotaoAcao(
                "Servidor Privado\nDevolve itens de Check Public p/ plugins",
                new Point(280, 56),
                new Size(262, 48),
                Color.FromArgb(42, 102, 178),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminServidorPrivado.Click += async (s, e) => await ExecutarComTravaAsync(AtivarServidorPrivadoAdminAsync);

            btnAdminCarimbarSync = CriarBotaoAcao(
                "Carimbar net_sync.dat\nAssina sem baixar nada",
                new Point(10, 112),
                new Size(172, 48),
                Color.FromArgb(108, 72, 168),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminCarimbarSync.Click += async (s, e) => await ExecutarComTravaAsync(CarimbarNetSyncAdminAsync);

            btnAdminWhitelist = CriarBotaoAcao(
                "Abrir host_allow.cfg\nWhitelist de mods extras",
                new Point(190, 112),
                new Size(172, 48),
                Color.FromArgb(84, 96, 114),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminWhitelist.Click += (s, e) => AbrirEditarWhitelistHost();

            btnAdminListaPrivado = CriarBotaoAcao(
                "Abrir Privado.txt\nLista do Servidor Publico",
                new Point(370, 112),
                new Size(172, 48),
                Color.FromArgb(98, 86, 68),
                new Font("Segoe UI", 8.5F, FontStyle.Bold)
            );
            btnAdminListaPrivado.Click += (s, e) => AbrirEditarListaPrivado();

            painelAdmin.Controls.Add(lblAdminTitulo);
            painelAdmin.Controls.Add(chkIgnorarUpdateLauncher);
            painelAdmin.Controls.Add(chkIgnorarUpdateMods);
            painelAdmin.Controls.Add(btnAdminServidorPublico);
            painelAdmin.Controls.Add(btnAdminServidorPrivado);
            painelAdmin.Controls.Add(btnAdminCarimbarSync);
            painelAdmin.Controls.Add(btnAdminWhitelist);
            painelAdmin.Controls.Add(btnAdminListaPrivado);

            Controls.Add(painelTopo);
            Controls.Add(painelStatus);
            Controls.Add(lblAvisoMods);
            Controls.Add(lblVersaoCentro);
            Controls.Add(btnAtualizarInstalador);
            Controls.Add(btnHabilitar);
            Controls.Add(btnAtualizar);
            Controls.Add(btnDesabilitarNoob);
            Controls.Add(btnDesabilitarTodos);
            Controls.Add(barraProgresso);
            Controls.Add(lblLogTitulo);
            Controls.Add(txtLog);
            Controls.Add(btnAbrirJogo);
            Controls.Add(btnFecharJogo);
            Controls.Add(painelAdmin);

            AtualizarLayoutJanela();
        }

        private void AtualizarLayoutJanela()
        {
            if (IsDisposed || Disposing) return;

            lblStatusServidor.Visible = _modoAdmin;
            painelStatus.Height = _modoAdmin ? 106 : 84;

            int y = painelStatus.Bottom + 6;

            bool mostrarAvisoMods = ModsEstaoDesatualizados() && !(_modoAdmin && _ignorarUpdateMods);
            lblAvisoMods.Visible = mostrarAvisoMods;
            if (mostrarAvisoMods)
            {
                lblAvisoMods.Top = y;
                y = lblAvisoMods.Bottom + 6;
            }

            lblVersaoCentro.Top = y;
            y = lblVersaoCentro.Bottom + 6;

            btnAtualizarInstalador.Top = y;
            y = btnAtualizarInstalador.Bottom + 10;

            btnHabilitar.Top = y;
            btnAtualizar.Top = y;
            y += btnHabilitar.Height + 10;

            btnDesabilitarNoob.Top = y;
            btnDesabilitarTodos.Top = y;
            y += btnDesabilitarNoob.Height + 12;

            barraProgresso.Top = y;
            y += barraProgresso.Height + 8;

            lblLogTitulo.Top = y;
            y += 20;

            txtLog.Top = y;
            y += txtLog.Height + 10;

            btnAbrirJogo.Top = y;
            btnFecharJogo.Top = y;
            y += btnAbrirJogo.Height + 10;

            painelAdmin.Visible = _modoAdmin;
            if (_modoAdmin)
            {
                painelAdmin.Top = y;
                y = painelAdmin.Bottom + 12;
            }

            if (ClientSize.Height != y)
                ClientSize = new Size(584, y);
        }

        private Button CriarBotaoAcao(string texto, Point local, Size tamanho, Color corFundo, Font fonte = null)
        {
            var btn = new Button
            {
                Text = texto,
                Location = local,
                Size = tamanho,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = corFundo,
                ForeColor = Color.White,
                Font = fonte ?? new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Tag = corFundo
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        // ============================================================
        // MODO ADMINISTRADOR (LOGIN PERSISTENTE, LOGOUT E ACOES HOST)
        // ============================================================
        private void AplicarVisualModoAdmin(bool ativo)
        {
            _modoAdmin = ativo;

            if (ativo)
            {
                btnAdmin.Text = "Sair ADM";
                btnAdmin.Tag = CorBotaoAdminAberto;
                btnAdmin.BackColor = CorBotaoAdminAberto;
                btnAtualizar.Text = "Baixar / Atualizar (ADM)\nPreserva configs e mods extras";
            }
            else
            {
                _ignorarUpdateLauncher = false;
                _ignorarUpdateMods = false;
                chkIgnorarUpdateLauncher.Checked = false;
                chkIgnorarUpdateMods.Checked = false;

                btnAdmin.Text = "ADM";
                btnAdmin.Tag = CorBotaoAdminFechado;
                btnAdmin.BackColor = CorBotaoAdminFechado;
                btnAtualizar.Text = "Baixar / Atualizar (mods)\nVerifica mudancas";
            }

            AtualizarPainelStatus();
            AtualizarLayoutJanela();
            DefinirControlesAtivos(!_ocupado);
        }

        private void AlternarModoAdmin()
        {
            if (_ocupado) return;

            if (_modoAdmin)
            {
                var resp = MessageBox.Show(
                    "Deseja deslogar do Modo Administrador?",
                    "Sair do Modo ADM",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );
                if (resp != DialogResult.Yes)
                    return;

                AppConfig.RemoverSessaoAdmin();
                AplicarVisualModoAdmin(false);
                Log("ADM", "Sessao de Administrador encerrada (deslogado).", Color.Silver);
                return;
            }

            string digitada = SolicitarSenhaAdmin();
            if (digitada == null) return;

            if (!AppConfig.ValidarSenhaAdmin(digitada))
            {
                Log("ADM", "Senha incorreta.", Color.Salmon);
                MessageBox.Show("Senha de administrador incorreta.", "Acesso negado", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            AppConfig.SalvarSessaoAdmin();
            AplicarVisualModoAdmin(true);
            Log("ADM", "Modo Administrador DESBLOQUEADO e salvo neste PC.", Color.Gold);
        }

        private string SolicitarSenhaAdmin()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Acesso Administrador";
                dlg.ClientSize = new Size(300, 126);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Color.FromArgb(245, 246, 248);
                dlg.Font = new Font("Segoe UI", 9.5F);

                var lbl = new Label
                {
                    Text = "Digite a senha de administrador:",
                    AutoSize = true,
                    Location = new Point(14, 14)
                };

                var txt = new TextBox
                {
                    Location = new Point(14, 38),
                    Size = new Size(272, 24),
                    UseSystemPasswordChar = true
                };

                var btnOk = new Button
                {
                    Text = "Entrar",
                    DialogResult = DialogResult.OK,
                    Location = new Point(126, 78),
                    Size = new Size(76, 28)
                };

                var btnCancelar = new Button
                {
                    Text = "Cancelar",
                    DialogResult = DialogResult.Cancel,
                    Location = new Point(210, 78),
                    Size = new Size(76, 28)
                };

                dlg.Controls.Add(lbl);
                dlg.Controls.Add(txt);
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(btnCancelar);
                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancelar;
                dlg.Shown += (s, e) => txt.Focus();

                return dlg.ShowDialog(this) == DialogResult.OK ? txt.Text : null;
            }
        }

        // Atualizacao exclusiva do Modo ADM (chamada por Baixar/Atualizar ou Habilitar quando logado)
        private async Task AtualizarModoAdminAsync()
        {
            if (!_modoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            Log("ADM", "--- ATUALIZAR MODPACK (MODO ADMIN - PRIORIDADE DE CONFIGS) ---", Color.Gold);

            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Gold)));
            await SincronizarEstadoGitHubAsync();

            if (BloquearSeInstaladorDesatualizado()) return;

            if (_ultimoCommitRemoto == null || !_ultimoCommitRemoto.Sucesso ||
                _ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso ||
                _ultimaArvoreRemota.ArquivosMod.Count == 0)
            {
                Log("ERRO", "Nao foi possivel consultar a lista de arquivos no GitHub agora.", Color.Salmon);
                return;
            }

            // Se o modpack estiver guardado na gaveta OFF, traz de volta antes de atualizar
            if (!GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo) &&
                GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff)))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold)));
                await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Gold)));
            }

            var git = _ultimoCommitRemoto;
            var arquivosRemotos = _ultimaArvoreRemota.ArquivosMod;
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            var paraBaixar = new List<string>();
            var paraRemover = new List<string>();
            int configsExistentesIntactas = 0;
            int inalterados = 0;

            DefinirProgresso(0, ProgressBarStyle.Marquee);
            Log("INFO", "Verificando diferencas (configs existentes e mods extras serao 100% preservados)...", Color.LightSkyBlue);

            await Task.Run(() =>
            {
                foreach (var par in arquivosRemotos)
                {
                    string rel = par.Key;
                    string shaRemoto = par.Value;

                    // Regra Admin para BepInEx\config:
                    // Se ja existe no PC do admin, NUNCA altera nem sobrescreve. Se for nova, adiciona.
                    if (SyncConfigService.EhItemPastaConfig(rel))
                    {
                        string caminhoCfg = SyncConfigService.CombinarCaminhoRelativo(_pastaJogo, rel);
                        if (File.Exists(caminhoCfg))
                        {
                            configsExistentesIntactas++;
                            continue;
                        }

                        paraBaixar.Add(rel);
                        continue;
                    }

                    // Para plugins, assets, patchers e arquivos raiz:
                    // Se o plugin estiver temporariamente em Check Public\Privado, compara/atualiza la mesmo
                    string caminhoDisco = SyncConfigService.ResolverCaminhoAdminNoDisco(_pastaJogo, rel, out _);

                    if (!File.Exists(caminhoDisco))
                    {
                        paraBaixar.Add(rel);
                        continue;
                    }

                    string shaDisco = GameStorageService.CalcularGitBlobSha1(caminhoDisco);
                    if (string.Equals(shaDisco, shaRemoto, StringComparison.OrdinalIgnoreCase))
                    {
                        inalterados++;
                    }
                    else
                    {
                        paraBaixar.Add(rel);
                    }
                }

                // Remove apenas itens NAO-config que faziam parte do update anterior e sairam do GitHub
                foreach (var par in manifestoLocal)
                {
                    if (!arquivosRemotos.ContainsKey(par.Key) && !SyncConfigService.EhItemPastaConfig(par.Key))
                        paraRemover.Add(par.Key);
                }
            });

            Log("INFO", $"Resultado ADM: {paraBaixar.Count} para baixar/atualizar, {paraRemover.Count} removido(s), {inalterados} inalterado(s), {configsExistentesIntactas} config(s) local(is) protegida(s).", Color.LightSkyBlue);

            int configsNovas = 0;

            if (paraBaixar.Count > 0 && paraBaixar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                for (int i = 0; i < paraBaixar.Count; i++)
                {
                    string rel = paraBaixar[i];
                    byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel);
                    bool novaCfg = false;
                    await Task.Run(() => SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, bytes, out novaCfg));

                    if (novaCfg)
                    {
                        configsNovas++;
                        Log("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                    }

                    int pct = (int)Math.Round(((i + 1) * 100.0) / paraBaixar.Count);
                    DefinirProgresso(pct, ProgressBarStyle.Continuous);
                }
            }
            else if (paraBaixar.Count > AppConfig.LimiteArquivosDownloadIndividual)
            {
                string urlZip = GitHubService.ObterUrlZipCommit(git.CommitSha);
                string zipTemp = Path.Combine(Path.GetTempPath(), "repo_adm_sync_" + Guid.NewGuid().ToString("N") + ".zip");

                try
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    Log("INFO", "Baixando pacote compactado para aplicar diferencas no Modo ADM...", Color.LightSkyBlue);
                    await GitHubService.BaixarArquivoAsync(urlZip, zipTemp, (pct, ind) =>
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                    DefinirProgresso(0, ProgressBarStyle.Marquee);
                    var conjuntoBaixar = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);

                    await Task.Run(() =>
                    {
                        using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;

                                string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                if (string.IsNullOrEmpty(rel) || !conjuntoBaixar.Contains(rel))
                                    continue;

                                using (var ms = new MemoryStream())
                                using (var stream = entry.Open())
                                {
                                    stream.CopyTo(ms);
                                    SyncConfigService.AplicarArquivoNoModoAdmin(_pastaJogo, rel, ms.ToArray(), out bool novaCfg);
                                    if (novaCfg)
                                    {
                                        configsNovas++;
                                        LogSeguro("CFG", "Config nova adicionada: " + Path.GetFileName(rel), Color.Cyan);
                                    }
                                }
                            }
                        }
                    });
                }
                finally
                {
                    if (File.Exists(zipTemp))
                    {
                        try { File.Delete(zipTemp); } catch { }
                    }
                }
            }

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                foreach (string relRemovido in paraRemover)
                    SyncConfigService.RemoverArquivoObsoletoAdmin(_pastaJogo, relRemovido, (tag, msg) => LogSeguro(tag, msg, Color.Silver));

                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                GameStorageService.LimparPastasVazias(SyncConfigService.CaminhoPastaCheckPublicPrivado(_pastaJogo));
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    git.CommitSha,
                    git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    arquivosRemotos);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", "Atualizacao ADM concluida! Pasta config existente e mods extras mantidos intactos.", Color.LightGreen);
            if (configsNovas > 0)
                Log("INFO", $"{configsNovas} config(s) nova(s) adicionada(s).", Color.LightGreen);
            if (resumo != null && resumo.Gerado)
                Log("OK", $"net_sync.dat assinado | Hash={resumo.PackHash} | DLLs oficiais={resumo.QuantidadeDlls}", Color.LightGreen);

            AtualizarPainelStatus();
        }

        private async Task AtivarServidorPublicoAdminAsync()
        {
            if (!_modoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            Log("ADM", "--- ATIVAR SERVIDOR PUBLICO ---", Color.Gold);

            ResultadoAlternanciaServidor res = await Task.Run(() =>
                SyncConfigService.AplicarServidorPublico(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Cyan)));

            if (res.TotalEntradasLista == 0)
            {
                Log("AVISO", "Privado.txt esta vazio. Clique em 'Abrir Privado.txt' para listar as DLLs/pastas privadas.", Color.Gold);
            }
            else if (res.ArquivosMovidos == 0 && res.PastasMovidas == 0)
            {
                Log("INFO", "Nenhum item da lista foi encontrado em BepInEx\\plugins (o servidor ja pode estar em modo Publico).", Color.Silver);
            }
            else
            {
                Log("OK", $"Servidor PUBLICO ativado! {res.ArquivosMovidos} arquivo(s) movido(s) ({res.PastasMovidas} pasta(s), {res.ItensIgnorados} ausente(s) ignorado(s)).", Color.LightGreen);
            }

            AtualizarPainelStatus();
        }

        private async Task AtivarServidorPrivadoAdminAsync()
        {
            if (!_modoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: true)) return;

            Log("ADM", "--- ATIVAR SERVIDOR PRIVADO ---", Color.Gold);

            ResultadoAlternanciaServidor res = await Task.Run(() =>
                SyncConfigService.AplicarServidorPrivado(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.LightSkyBlue)));

            if (res.ArquivosMovidos == 0)
            {
                Log("INFO", "A pasta Check Public\\Privado ja esta vazia. Servidor ja esta em modo PRIVADO.", Color.Silver);
            }
            else
            {
                Log("OK", $"Servidor PRIVADO ativado! {res.ArquivosMovidos} arquivo(s) devolvido(s) para BepInEx\\plugins.", Color.LightGreen);
            }

            AtualizarPainelStatus();
        }

        private async Task CarimbarNetSyncAdminAsync()
        {
            if (!_modoAdmin) return;
            if (!ValidarAmbienteAntesDeAlterar(exigirJogoFechado: false)) return;

            Log("ADM", "--- CARIMBAR net_sync.dat (SEM BAIXAR OU ALTERAR MODS) ---", Color.Gold);
            await Task.Run(() => SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => LogSeguro(tag, msg, Color.Gold)));
            await SincronizarEstadoGitHubAsync();

            if (BloquearSeInstaladorDesatualizado()) return;

            if (_ultimoCommitRemoto == null || !_ultimoCommitRemoto.Sucesso ||
                _ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso ||
                _ultimaArvoreRemota.ArquivosMod.Count == 0)
            {
                Log("ERRO", "Nao foi possivel consultar o GitHub para gerar o net_sync.dat.", Color.Salmon);
                return;
            }

            var git = _ultimoCommitRemoto;
            var arquivosRemotos = _ultimaArvoreRemota.ArquivosMod;
            ResumoSyncAssinado resumo = null;

            await Task.Run(() =>
            {
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    git.CommitSha,
                    git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    arquivosRemotos);
            });

            if (resumo != null && resumo.Gerado)
            {
                Log("OK", "net_sync.dat carimbado com sucesso! Nenhum mod ou .cfg foi alterado.", Color.LightGreen);
                Log("INFO", $"Hash={resumo.PackHash} | Ts={resumo.PackTimestampUtc} | DLLs oficiais={resumo.QuantidadeDlls}", Color.Silver);
                Log("INFO", "Arquivo: " + resumo.CaminhoArquivo, Color.Silver);
            }
            else
            {
                Log("ERRO", "Nao foi possivel gerar o net_sync.dat.", Color.Salmon);
            }

            AtualizarPainelStatus();
        }

        private async Task<bool> TentarAutoCarimbarAdminAsync(bool consultarGitHubAntes = false)
        {
            if (!_modoAdmin || string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
                return false;

            if (consultarGitHubAntes)
            {
                var commit = await GitHubService.ConsultarUltimoCommitAsync();
                if (commit.Sucesso)
                {
                    bool precisaArvore = _ultimoCommitRemoto == null ||
                                        !string.Equals(_ultimoCommitRemoto.CommitSha, commit.CommitSha, StringComparison.OrdinalIgnoreCase) ||
                                        _ultimaArvoreRemota == null ||
                                        !_ultimaArvoreRemota.Sucesso;

                    if (precisaArvore)
                    {
                        var arvore = await GitHubService.ConsultarArvoreGitHubAsync(commit.TreeSha);
                        if (arvore.Sucesso)
                        {
                            _ultimoCommitRemoto = commit;
                            _ultimaArvoreRemota = arvore;
                            _instaladorRemoto = arvore.Instalador;
                        }
                    }
                }
            }

            if (_ultimoCommitRemoto == null || !_ultimoCommitRemoto.Sucesso ||
                _ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso ||
                _ultimaArvoreRemota.ArquivosMod.Count == 0)
                return false;

            var git = _ultimoCommitRemoto;
            var arquivosRemotos = _ultimaArvoreRemota.ArquivosMod;

            if (SyncConfigService.NetSyncJaEstaNoCommit(_pastaJogo, git.CommitSha) &&
                SyncConfigService.ModpackEstaEmDiaComArvore(SyncConfigService.LerManifestoLocal(_pastaJogo), arquivosRemotos))
                return false;

            ResumoSyncAssinado resumo = null;
            await Task.Run(() =>
            {
                if (!SyncConfigService.ArquivosOficiaisBatemComDiscoAdmin(_pastaJogo, arquivosRemotos))
                    return;

                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                resumo = SyncConfigService.GerarArquivoSyncAssinado(
                    _pastaJogo,
                    git.CommitSha,
                    git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                    arquivosRemotos);
            });

            if (resumo != null && resumo.Gerado)
            {
                Log("ADM", $"net_sync.dat atualizado automaticamente ({git.CommitCurto} | Hash={resumo.PackHash}).", Color.LightGreen);
                return true;
            }

            return false;
        }

        private void AbrirEditarWhitelistHost()
        {
            if (!_modoAdmin) return;

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botao 'Alterar Pasta').", Color.Salmon);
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
                Log("ERRO", "Nao foi possivel abrir o host_allow.cfg: " + ex.Message, Color.Salmon);
            }
        }

        private void AbrirEditarListaPrivado()
        {
            if (!_modoAdmin) return;

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botao 'Alterar Pasta').", Color.Salmon);
                return;
            }

            try
            {
                SyncConfigService.GarantirEstruturaAdmin(_pastaJogo, (tag, msg) => Log(tag, msg, Color.Gold));
                string caminho = SyncConfigService.CaminhoArquivoListaPrivado(_pastaJogo);
                Log("ADM", "Abrindo lista do Servidor Publico: " + caminho, Color.Gold);
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + caminho + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Nao foi possivel abrir o Privado.txt: " + ex.Message, Color.Salmon);
            }
        }

        // ============================================================
        // FLUXO INICIAL + CHECAGEM DO INSTALADOR + TIMER DE 5 MINUTOS
        // ============================================================
        private async Task InicializarAsync()
        {
            DefinirControlesAtivos(false);
            Log("INFO", "Iniciando Gerenciador v" + AppConfig.VersaoApp + "...", Color.LightSkyBlue);

            // Restaura login persistente do ADM (caixinhas de ignorar sempre iniciam desmarcadas)
            if (AppConfig.VerificarSessaoAdminSalva())
            {
                AplicarVisualModoAdmin(true);
                Log("ADM", "Sessao de Administrador restaurada automaticamente.", Color.Gold);
            }

            string exePath = Application.ExecutablePath;
            _ = Task.Run(() => GameStorageService.LimparExecutaveisAntigos(_argsInicio, exePath));
            _shaExeLocal = await Task.Run(() => GameStorageService.CalcularGitBlobSha1(exePath));

            await SincronizarEstadoGitHubAsync();

            _pastaJogo = await Task.Run(() => GameStorageService.EncontrarPastaRepo());

            if (_instaladorDesatualizado)
            {
                Log("AVISO", "INSTALADOR DESATUALIZADO! Clique em 'Atualizar Instalador (Nova versao!)' para continuar.", Color.Salmon);
                lblCaminhoJogo.Text = string.IsNullOrEmpty(_pastaJogo)
                    ? "Atualize o instalador antes de continuar."
                    : "Pasta: " + _pastaJogo;

                AtualizarPainelStatus();
                DefinirControlesAtivos(true);
                AtualizarEstadoJogoAberto();
                btnAtualizarInstalador.Focus();

                _timerVerificacaoPeriodica.Start();
                _timerMonitorJogo.Start();
                return;
            }

            if (string.IsNullOrEmpty(_pastaJogo))
            {
                lblCaminhoJogo.Text = "Pasta do R.E.P.O. nao encontrada automaticamente.";
                Log("AVISO", "Nao foi possivel achar o R.E.P.O. sozinho. Selecione a pasta do jogo.", Color.Gold);
                await SelecionarPastaManualAsync();
            }
            else
            {
                lblCaminhoJogo.Text = "Pasta: " + _pastaJogo;
                Log("OK", "R.E.P.O. localizado em: " + _pastaJogo, Color.LightGreen);
                await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _ultimoCommitRemoto));
                await TentarAutoCarimbarAdminAsync();
            }

            AtualizarPainelStatus();
            if (ModsEstaoDesatualizados() && !(_modoAdmin && _ignorarUpdateMods))
                Log("AVISO", "Mods desatualizados em relacao ao GitHub! Clique em 'Baixar / Atualizar' quando quiser.", Color.Salmon);

            DefinirControlesAtivos(true);
            AtualizarEstadoJogoAberto();

            _timerVerificacaoPeriodica.Start();
            _timerMonitorJogo.Start();
        }

        private async Task VerificacaoPeriodicaAsync()
        {
            if (_ocupado || _verificandoPeriodicamente || IsDisposed || Disposing)
                return;

            _verificandoPeriodicamente = true;
            try
            {
                bool instaladorEstavaDesatualizado = _instaladorDesatualizado;
                bool modsEstavamDesatualizados = ModsEstaoDesatualizados();

                var commit = await GitHubService.ConsultarUltimoCommitAsync();
                if (!commit.Sucesso)
                    return;

                // Se o commit nao mudou desde a ultima checagem, evita requisicao extra da arvore
                bool precisaLerArvore = _ultimoCommitRemoto == null ||
                                        !string.Equals(_ultimoCommitRemoto.CommitSha, commit.CommitSha, StringComparison.OrdinalIgnoreCase) ||
                                        _ultimaArvoreRemota == null ||
                                        !_ultimaArvoreRemota.Sucesso;

                if (precisaLerArvore)
                {
                    var arvore = await GitHubService.ConsultarArvoreGitHubAsync(commit.TreeSha);
                    if (!arvore.Sucesso)
                        return;

                    _ultimoCommitRemoto = commit;
                    _ultimaArvoreRemota = arvore;
                    _instaladorRemoto = arvore.Instalador;

                    if (_instaladorRemoto != null && !string.IsNullOrEmpty(_shaExeLocal))
                        _instaladorDesatualizado = !string.Equals(_shaExeLocal, _instaladorRemoto.Sha, StringComparison.OrdinalIgnoreCase);
                    else
                        _instaladorDesatualizado = false;
                }

                await TentarAutoCarimbarAdminAsync();
                AtualizarBotaoInstalador(_instaladorDesatualizado);
                AtualizarPainelStatus();
                DefinirControlesAtivos(!_ocupado);

                if (_instaladorDesatualizado && !instaladorEstavaDesatualizado)
                {
                    Log("AVISO", "Nova versao do instalador detectada! Botoes bloqueados ate atualizar o instalador.", Color.Salmon);
                }

                if (ModsEstaoDesatualizados() && !modsEstavamDesatualizados && !(_modoAdmin && _ignorarUpdateMods))
                {
                    Log("AVISO", "Nova atualizacao de mods disponivel no GitHub!", Color.Salmon);
                }
            }
            catch { }
            finally
            {
                _verificandoPeriodicamente = false;
            }
        }

        private async Task SincronizarEstadoGitHubAsync()
        {
            Log("INFO", "Consultando GitHub...", Color.LightSkyBlue);

            var commit = await GitHubService.ConsultarUltimoCommitAsync();
            if (!commit.Sucesso)
            {
                Log("AVISO", "Nao foi possivel consultar o GitHub agora: " + commit.Erro, Color.Gold);
                AtualizarBotaoInstalador(false);
                return;
            }

            _ultimoCommitRemoto = commit;
            var arvore = await GitHubService.ConsultarArvoreGitHubAsync(commit.TreeSha);

            if (!arvore.Sucesso)
            {
                Log("AVISO", "Nao foi possivel ler a lista de arquivos do GitHub agora.", Color.Gold);
                AtualizarBotaoInstalador(false);
                return;
            }

            _ultimaArvoreRemota = arvore;
            _instaladorRemoto = arvore.Instalador;

            if (_instaladorRemoto != null && !string.IsNullOrEmpty(_shaExeLocal))
            {
                bool diferente = !string.Equals(_shaExeLocal, _instaladorRemoto.Sha, StringComparison.OrdinalIgnoreCase);
                _instaladorDesatualizado = diferente;
                AtualizarBotaoInstalador(diferente);
            }
            else
            {
                _instaladorDesatualizado = false;
                AtualizarBotaoInstalador(false);
            }
        }

        private void AtualizarBotaoInstalador(bool desatualizado)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => AtualizarBotaoInstalador(desatualizado)));
                return;
            }

            if (desatualizado)
            {
                btnAtualizarInstalador.Text = "Atualizar Instalador (Nova versão!)";
                btnAtualizarInstalador.Tag = CorBotaoInstaladorDesatualizado;
                btnAtualizarInstalador.BackColor = CorBotaoInstaladorDesatualizado;
                btnAtualizarInstalador.ForeColor = Color.White;
                btnAtualizarInstalador.Enabled = !_ocupado;
            }
            else
            {
                btnAtualizarInstalador.Text = "Atualizar Instalador";
                btnAtualizarInstalador.Tag = CorBotaoInstaladorNormal;
                btnAtualizarInstalador.BackColor = CorBotaoInstaladorNormal;
                btnAtualizarInstalador.ForeColor = Color.White;
            }
        }

        private async Task SelecionarPastaManualAsync()
        {
            using (var dialogo = new FolderBrowserDialog())
            {
                dialogo.Description = "Selecione a pasta onde esta o arquivo REPO.exe";
                if (!string.IsNullOrEmpty(_pastaJogo) && Directory.Exists(_pastaJogo))
                    dialogo.SelectedPath = _pastaJogo;

                if (dialogo.ShowDialog(this) == DialogResult.OK)
                {
                    string escolhida = dialogo.SelectedPath;
                    if (!File.Exists(Path.Combine(escolhida, "REPO.exe")))
                    {
                        Log("ERRO", "O arquivo REPO.exe nao foi encontrado nessa pasta.", Color.Salmon);
                        MessageBox.Show(
                            "O arquivo REPO.exe nao esta na pasta escolhida.\nSelecione a pasta principal do jogo.",
                            "Pasta invalida", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    _pastaJogo = escolhida;
                    GameStorageService.SalvarCaminhoLocal(_pastaJogo);
                    lblCaminhoJogo.Text = "Pasta: " + _pastaJogo;
                    Log("OK", "Pasta definida manualmente: " + _pastaJogo, Color.LightGreen);
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _ultimoCommitRemoto));
                    AtualizarPainelStatus();
                }
            }
        }

        // ============================================================
        // AUTO-ATUALIZACAO DO INSTALADOR (RENAME-AND-SWAP SEM CMD/BAT)
        // ============================================================
        private async Task AtualizarInstaladorAsync()
        {
            Log("ACAO", "--- VERIFICAR / ATUALIZAR INSTALADOR ---", Color.Cyan);

            var commit = await GitHubService.ConsultarUltimoCommitAsync();
            if (!commit.Sucesso)
            {
                Log("ERRO", "Nao foi possivel conectar ao GitHub: " + commit.Erro, Color.Salmon);
                return;
            }

            var arvore = await GitHubService.ConsultarArvoreGitHubAsync(commit.TreeSha);
            if (!arvore.Sucesso || arvore.Instalador == null)
            {
                Log("AVISO", "Nenhum executavel (.exe) encontrado na pasta '" + AppConfig.PastaInstaladorRepo + "' (nem na raiz) do GitHub.", Color.Gold);
                return;
            }

            _ultimoCommitRemoto = commit;
            _ultimaArvoreRemota = arvore;
            _instaladorRemoto = arvore.Instalador;

            if (string.Equals(_shaExeLocal, _instaladorRemoto.Sha, StringComparison.OrdinalIgnoreCase))
            {
                _instaladorDesatualizado = false;
                AtualizarBotaoInstalador(false);
                Log("OK", "Este instalador ja esta na versao mais recente (v" + AppConfig.VersaoApp + ").", Color.LightGreen);
                AtualizarPainelStatus();
                return;
            }

            string exeAtual = Application.ExecutablePath;
            string pastaExe = Path.GetDirectoryName(exeAtual);
            string destinoFinal = Path.Combine(pastaExe, _instaladorRemoto.FileName);
            string caminhoTemp = Path.Combine(pastaExe, "_update_tmp_" + Guid.NewGuid().ToString("N") + ".exe");
            string caminhoOld = exeAtual + ".old_update";

            bool renomeouAtual = false;

            try
            {
                string urlExe = GitHubService.ObterUrlArquivoRaw(commit.CommitSha, _instaladorRemoto.Path);

                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("INFO", "Baixando nova versao do instalador (" + _instaladorRemoto.FileName + ")...", Color.LightSkyBlue);
                await GitHubService.BaixarArquivoAsync(urlExe, caminhoTemp, (pct, ind) =>
                    DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                Log("INFO", "Validando integridade do novo executavel...", Color.LightSkyBlue);
                bool valido = await Task.Run(() => GameStorageService.ValidarExecutavelBaixado(caminhoTemp, _instaladorRemoto.Sha));

                if (!valido)
                    throw new Exception("O arquivo baixado nao passou na verificacao de integridade.");

                if (File.Exists(caminhoOld))
                    File.Delete(caminhoOld);

                File.Move(exeAtual, caminhoOld);
                renomeouAtual = true;

                if (File.Exists(destinoFinal))
                    File.Delete(destinoFinal);

                File.Move(caminhoTemp, destinoFinal);

                Log("OK", "Instalador atualizado para '" + _instaladorRemoto.FileName + "'! Reiniciando...", Color.LightGreen);
                DefinirProgresso(100, ProgressBarStyle.Continuous);

                Process.Start(new ProcessStartInfo
                {
                    FileName = destinoFinal,
                    Arguments = "--limpar-antigo \"" + caminhoOld + "\"",
                    WorkingDirectory = pastaExe,
                    UseShellExecute = true
                });

                Application.Exit();
            }
            catch (UnauthorizedAccessException)
            {
                if (renomeouAtual && File.Exists(caminhoOld) && !File.Exists(exeAtual))
                {
                    try { File.Move(caminhoOld, exeAtual); } catch { }
                }

                Log("ERRO", "Sem permissao para gravar nesta pasta. Mova o instalador para a Area de Trabalho ou Documentos.", Color.Salmon);
            }
            catch (Exception ex)
            {
                if (renomeouAtual && File.Exists(caminhoOld) && !File.Exists(exeAtual))
                {
                    try { File.Move(caminhoOld, exeAtual); } catch { }
                }

                Log("ERRO", "Falha ao atualizar o instalador: " + ex.Message, Color.Salmon);
            }
            finally
            {
                if (File.Exists(caminhoTemp))
                {
                    try { File.Delete(caminhoTemp); } catch { }
                }
            }
        }

        // ============================================================
        // ACAO 1: HABILITAR MODPACK (COM AUTO-UPDATE INTELIGENTE)
        // ============================================================
        private async Task HabilitarModsAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- HABILITAR MODPACK ---", Color.Cyan);
            await SincronizarEstadoGitHubAsync();

            if (BloquearSeInstaladorDesatualizado()) return;

            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            bool gitDisponivel = _ultimoCommitRemoto != null && _ultimoCommitRemoto.Sucesso &&
                                 _ultimaArvoreRemota != null && _ultimaArvoreRemota.Sucesso;

            bool precisaBaixar = !ativoNaRaiz && !guardadoNaGaveta;
            bool modsEmDia = gitDisponivel &&
                             !precisaBaixar &&
                             SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);

            if (precisaBaixar || (gitDisponivel && !modsEmDia))
            {
                if (!gitDisponivel)
                {
                    Log("ERRO", "O modpack ainda nao esta instalado e nao foi possivel conectar ao GitHub.", Color.Salmon);
                    return;
                }

                if (_modoAdmin)
                {
                    await AtualizarModoAdminAsync();
                    return;
                }

                if (precisaBaixar)
                    Log("INFO", "Modpack ainda nao instalado neste PC. Fazendo instalacao inicial...", Color.LightSkyBlue);
                else if (manifestoLocal.Count == 0)
                    Log("INFO", "Inicializando controle inteligente de atualizacoes e configs...", Color.LightSkyBlue);
                else
                    Log("INFO", "Mudancas detectadas nos mods do GitHub! Aplicando de forma inteligente...", Color.Gold);

                await ExecutarAtualizacaoInteligenteAsync(_ultimoCommitRemoto, _ultimaArvoreRemota, forcarReinstalacaoLimpa: false);
                return;
            }

            if (ativoNaRaiz)
            {
                await Task.Run(() =>
                {
                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        Directory.Delete(gavetaOff, true);

                    if (_modoAdmin)
                        SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);

                    SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _ultimoCommitRemoto);
                });

                Log("OK", "Os mods do NoobSupremo ja estao HABILITADOS e na versao mais recente!", Color.LightGreen);
                AtualizarPainelStatus();
                return;
            }

            await Task.Run(() =>
            {
                GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold));
                if (_modoAdmin)
                    SyncConfigService.GarantirEstruturaAdmin(_pastaJogo);
                SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _ultimoCommitRemoto);
            });

            Log("OK", "Mods do NoobSupremo HABILITADOS com sucesso (ja estava atualizado)!", Color.LightGreen);
            AtualizarPainelStatus();
        }

        // ============================================================
        // ACAO 2: BAIXAR / ATUALIZAR (COM PRIORIDADE NO MODO ADM)
        // ============================================================
        private async Task VerificarEAtualizarAsync()
        {
            if (_modoAdmin)
            {
                await AtualizarModoAdminAsync();
                return;
            }

            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- VERIFICAR / ATUALIZAR MODPACK ---", Color.Cyan);
            await SincronizarEstadoGitHubAsync();

            if (BloquearSeInstaladorDesatualizado()) return;

            if (_ultimoCommitRemoto == null || !_ultimoCommitRemoto.Sucesso ||
                _ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso)
            {
                Log("ERRO", "Nao foi possivel consultar os arquivos no GitHub agora.", Color.Salmon);
                return;
            }

            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool modpackExiste = ativoNaRaiz || guardadoNaGaveta;
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);

            bool jaEstaNaUltimaVersao = modpackExiste &&
                                        SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);

            if (jaEstaNaUltimaVersao)
            {
                if (ativoNaRaiz)
                    await Task.Run(() => SyncConfigService.GarantirArquivoSyncAtualizado(_pastaJogo, _ultimoCommitRemoto));

                string estado = ativoNaRaiz ? "habilitados" : "desabilitados (guardados)";
                Log("OK", "Os mods ja estao na versao mais recente! Nenhuma mudanca nos arquivos de mod.", Color.LightGreen);
                Log("INFO", "Ultimo download registrado: " + logLocal.TextoDownload + " | Estado atual: " + estado + ".", Color.Silver);

                var resposta = MessageBox.Show(
                    "Os mods do NoobSupremo ja estao atualizados!\n\n" +
                    "Baixado no seu PC em: " + logLocal.TextoDownload + "\n" +
                    "Estado atual: " + estado + "\n\n" +
                    "Deseja baixar tudo do zero e RESETAR as configuracoes para o padrao do grupo?",
                    "Mods ja atualizados",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information
                );

                if (resposta != DialogResult.Yes)
                {
                    Log("INFO", "Nenhum download necessario. Tudo mantido como esta.", Color.Silver);
                    AtualizarPainelStatus();
                    return;
                }

                Log("INFO", "Reinstalacao limpa solicitada pelo usuario (configs voltarao ao padrao; backup salvo)...", Color.Gold);
                await ExecutarAtualizacaoInteligenteAsync(_ultimoCommitRemoto, _ultimaArvoreRemota, forcarReinstalacaoLimpa: true);
                return;
            }

            await ExecutarAtualizacaoInteligenteAsync(_ultimoCommitRemoto, _ultimaArvoreRemota, forcarReinstalacaoLimpa: false);
        }

        // ============================================================
        // MOTOR DE ATUALIZACAO (USUARIO COMUM - BACKUP LIMITE 3 + MERGE)
        // ============================================================
        private async Task ExecutarAtualizacaoInteligenteAsync(
            InfoCommitRemoto git,
            ResultadoArvore arvoreRemota,
            bool forcarReinstalacaoLimpa)
        {
            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);
            bool ativoNaRaiz = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNaGaveta = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            bool podeFazerIncremental = !forcarReinstalacaoLimpa &&
                                        (ativoNaRaiz || guardadoNaGaveta) &&
                                        manifestoLocal.Count > 0;

            try
            {
                if (podeFazerIncremental &&
                    !string.IsNullOrEmpty(logLocal.CommitSha) &&
                    !string.Equals(logLocal.CommitSha, git.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    var resumo = await GitHubService.ConsultarHistoricoCommitsAsync(logLocal.CommitSha, git.CommitSha);
                    if (resumo.Sucesso && resumo.TotalCommits > 0)
                    {
                        Log("INFO", $"Commits no repositorio desde o ultimo update ({resumo.TotalCommits}):", Color.Gold);
                        int exibir = Math.Min(6, resumo.Mensagens.Count);
                        for (int i = 0; i < exibir; i++)
                            Log("GIT", "  • " + resumo.Mensagens[i], Color.Silver);
                        if (resumo.Mensagens.Count > exibir)
                            Log("GIT", $"  ... e mais {resumo.Mensagens.Count - exibir} commit(s).", Color.Silver);
                    }
                }

                if (podeFazerIncremental && arvoreRemota.Sucesso && !arvoreRemota.Truncada)
                {
                    await AplicarAtualizacaoIncrementalAsync(git, manifestoLocal, arvoreRemota.ArquivosMod);
                }
                else
                {
                    if (podeFazerIncremental && (!arvoreRemota.Sucesso || arvoreRemota.Truncada))
                        Log("AVISO", "Arvore muito grande para diff individual. Baixando pacote completo preservando configs...", Color.Gold);

                    await BaixarEInstalarZipCompletoAsync(
                        git,
                        arvoreRemota.Sucesso ? arvoreRemota.ArquivosMod : null,
                        forcarReinstalacaoLimpa);
                }
            }
            catch (Exception ex)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("ERRO", "Falha durante a atualizacao: " + ex.Message, Color.Salmon);
                Log("INFO", "Seus arquivos anteriores foram preservados.", Color.Silver);
            }
            finally
            {
                AtualizarPainelStatus();
            }
        }

        private async Task AplicarAtualizacaoIncrementalAsync(
            InfoCommitRemoto git,
            Dictionary<string, string> manifestoLocal,
            Dictionary<string, string> arquivosRemotos)
        {
            if (!GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo) &&
                GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff)))
            {
                await Task.Run(() => GameStorageService.TrazerNossoModpackDaGavetaParaRaiz(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold)));
                Log("INFO", "Modpack restaurado da gaveta para aplicar atualizacoes...", Color.Silver);
            }

            var paraBaixar = new List<string>();
            var paraRemover = new List<string>();
            int inalterados = 0;

            await Task.Run(() =>
            {
                foreach (var par in arquivosRemotos)
                {
                    string caminhoRel = par.Key;
                    string shaRemoto = par.Value;
                    string caminhoDisco = SyncConfigService.CombinarCaminhoRelativo(_pastaJogo, caminhoRel);

                    if (manifestoLocal.TryGetValue(caminhoRel, out string shaLocal) &&
                        string.Equals(shaLocal, shaRemoto, StringComparison.OrdinalIgnoreCase) &&
                        File.Exists(caminhoDisco))
                    {
                        inalterados++;
                        SyncConfigService.GarantirConfigBaseSeAusenteEIgual(_pastaJogo, caminhoRel, shaRemoto);
                    }
                    else
                    {
                        paraBaixar.Add(caminhoRel);
                    }
                }

                foreach (var par in manifestoLocal)
                {
                    if (!arquivosRemotos.ContainsKey(par.Key))
                        paraRemover.Add(par.Key);
                }
            });

            Log("INFO", $"Diferencas encontradas: {paraBaixar.Count} arquivo(s) para baixar/atualizar, {paraRemover.Count} removido(s), {inalterados} inalterado(s).", Color.LightSkyBlue);

            if (paraBaixar.Count == 0 && paraRemover.Count == 0)
            {
                await Task.Run(() =>
                {
                    SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                    SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                    SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosRemotos);
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Todos os arquivos de mod ja estao identicos ao GitHub!", Color.LightGreen);
                return;
            }

            string pastaBackupCfg = await Task.Run(() => SyncConfigService.CriarBackupConfigsLocais(_pastaJogo, permitirFallbackGavetaOff: false));
            if (!string.IsNullOrEmpty(pastaBackupCfg))
                Log("BACKUP", "Backup das configs salvo em: " + Path.GetFileName(pastaBackupCfg), Color.Silver);

            int configsMescladas = 0;
            int configsPreservadas = 0;

            if (paraBaixar.Count > 0 && paraBaixar.Count <= AppConfig.LimiteArquivosDownloadIndividual)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                for (int i = 0; i < paraBaixar.Count; i++)
                {
                    string rel = paraBaixar[i];
                    byte[] bytes = await GitHubService.BaixarArquivoRawAsync(git.CommitSha, rel);

                    bool preservou = await Task.Run(() => SyncConfigService.AplicarArquivoBaixadoComMerge(_pastaJogo, rel, bytes));
                    if (SyncConfigService.EhArquivoConfigBepInEx(rel))
                    {
                        configsMescladas++;
                        if (preservou)
                        {
                            configsPreservadas++;
                            Log("CFG", "Config mesclada (mantidos seus ajustes onde nao houve conflito): " + Path.GetFileName(rel), Color.Cyan);
                        }
                        else
                        {
                            Log("CFG", "Config atualizada: " + Path.GetFileName(rel), Color.Silver);
                        }
                    }

                    int pct = (int)Math.Round(((i + 1) * 100.0) / paraBaixar.Count);
                    DefinirProgresso(pct, ProgressBarStyle.Continuous);
                }
            }
            else if (paraBaixar.Count > AppConfig.LimiteArquivosDownloadIndividual)
            {
                string urlZip = GitHubService.ObterUrlZipCommit(git.CommitSha);
                string zipTemp = Path.Combine(Path.GetTempPath(), "repo_diff_" + Guid.NewGuid().ToString("N") + ".zip");

                try
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    Log("INFO", "Muitos arquivos mudaram (" + paraBaixar.Count + "). Baixando pacote compactado para aplicar so as diferencas...", Color.LightSkyBlue);
                    await GitHubService.BaixarArquivoAsync(urlZip, zipTemp, (pct, ind) =>
                        DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                    DefinirProgresso(0, ProgressBarStyle.Marquee);
                    var conjuntoBaixar = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);

                    await Task.Run(() =>
                    {
                        using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;

                                string rel = SyncConfigService.ExtrairCaminhoRelativoDoZip(entry.FullName);
                                if (string.IsNullOrEmpty(rel) || !conjuntoBaixar.Contains(rel))
                                    continue;

                                using (var ms = new MemoryStream())
                                using (var stream = entry.Open())
                                {
                                    stream.CopyTo(ms);
                                    bool preservou = SyncConfigService.AplicarArquivoBaixadoComMerge(_pastaJogo, rel, ms.ToArray());
                                    if (SyncConfigService.EhArquivoConfigBepInEx(rel))
                                    {
                                        configsMescladas++;
                                        if (preservou)
                                        {
                                            configsPreservadas++;
                                            LogSeguro("CFG", "Config mesclada (mantidos seus ajustes): " + Path.GetFileName(rel), Color.Cyan);
                                        }
                                    }
                                }
                            }
                        }
                    });
                }
                finally
                {
                    if (File.Exists(zipTemp))
                    {
                        try { File.Delete(zipTemp); } catch { }
                    }
                }
            }

            await Task.Run(() =>
            {
                foreach (string relRemovido in paraRemover)
                    SyncConfigService.RemoverArquivoObsoleto(_pastaJogo, relRemovido, (tag, msg) => LogSeguro(tag, msg, Color.Silver));

                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "plugins"));
                GameStorageService.LimparPastasVazias(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, "config"));
                SyncConfigService.SalvarManifestoLocal(_pastaJogo, arquivosRemotos);
                SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                SyncConfigService.GerarArquivoSyncAssinado(_pastaJogo, git.CommitSha, git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(), arquivosRemotos);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", "Atualizacao inteligente concluida com sucesso!", Color.LightGreen);
            if (configsPreservadas > 0)
                Log("INFO", $"{configsPreservadas} arquivo(s) de configuracao mantiveram seus ajustes pessoais.", Color.LightGreen);
            else if (configsMescladas > 0)
                Log("INFO", $"{configsMescladas} arquivo(s) de configuracao atualizado(s) conforme o GitHub.", Color.Silver);
        }

        private async Task BaixarEInstalarZipCompletoAsync(
            InfoCommitRemoto git,
            Dictionary<string, string> arvoreRemota,
            bool forcarReinstalacaoLimpa)
        {
            string urlZip = GitHubService.ObterUrlZipCommit(git.CommitSha);
            string zipTemp = Path.Combine(Path.GetTempPath(), "repo_full_" + Guid.NewGuid().ToString("N") + ".zip");
            string pastaBaseTemp = null;
            int configsPreservadas = 0;

            try
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("INFO", "Baixando pacote completo do GitHub...", Color.LightSkyBlue);
                await GitHubService.BaixarArquivoAsync(urlZip, zipTemp, (pct, ind) =>
                    DefinirProgresso(pct, ind ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous));

                Log("OK", "Download concluido. Validando integridade...", Color.LightGreen);
                DefinirProgresso(0, ProgressBarStyle.Marquee);

                await Task.Run(() =>
                {
                    GameStorageService.ValidarZipDoModpack(zipTemp);

                    string pastaBackupConfigs = SyncConfigService.CriarBackupConfigsLocais(_pastaJogo, permitirFallbackGavetaOff: true);
                    if (!string.IsNullOrEmpty(pastaBackupConfigs))
                        LogSeguro("BACKUP", "Backup das configs salvo em: " + Path.GetFileName(pastaBackupConfigs), Color.Silver);

                    string pastaBaseCfg = SyncConfigService.CaminhoPastaConfigBase(_pastaJogo);
                    if (!forcarReinstalacaoLimpa && Directory.Exists(pastaBaseCfg))
                    {
                        pastaBaseTemp = Path.Combine(Path.GetTempPath(), "repo_cfgbase_" + Guid.NewGuid().ToString("N"));
                        GameStorageService.CopiarDiretorioRecursivo(pastaBaseCfg, pastaBaseTemp);
                    }

                    GameStorageService.GuardarModsDoAmigoSeExistirem(_pastaJogo, msg => LogSeguro("INFO", msg, Color.Gold));
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);

                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        Directory.Delete(gavetaOff, true);

                    if (Directory.Exists(pastaBaseCfg))
                        Directory.Delete(pastaBaseCfg, true);

                    GameStorageService.ExtrairZipDoGitHubESalvarBase(zipTemp, _pastaJogo);

                    if (!forcarReinstalacaoLimpa && !string.IsNullOrEmpty(pastaBackupConfigs))
                    {
                        configsPreservadas = SyncConfigService.AplicarMergePosExtracaoZip(
                            _pastaJogo,
                            pastaBackupConfigs,
                            pastaBaseTemp,
                            (tag, msg) => LogSeguro(tag, msg, Color.Cyan));
                    }

                    if (arvoreRemota != null && arvoreRemota.Count > 0)
                        SyncConfigService.SalvarManifestoLocal(_pastaJogo, arvoreRemota);

                    SyncConfigService.SalvarMarcadorELog(_pastaJogo, git);
                    SyncConfigService.GerarArquivoSyncAssinado(
                        _pastaJogo,
                        git.CommitSha,
                        git.DataLocal.ToUniversalTime().ToUnixTimeSeconds(),
                        arvoreRemota ?? SyncConfigService.LerManifestoLocal(_pastaJogo));
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Modpack do NoobSupremo instalado e HABILITADO com sucesso!", Color.LightGreen);
                if (configsPreservadas > 0)
                    Log("INFO", $"{configsPreservadas} arquivo(s) de configuracao mantiveram seus ajustes pessoais.", Color.LightGreen);
                Log("INFO", "Versao aplicada: " + git.DataLocal.ToString("dd/MM/yyyy 'as' HH:mm:ss") + " (" + git.CommitCurto + ")", Color.Silver);
            }
            finally
            {
                if (File.Exists(zipTemp))
                {
                    try { File.Delete(zipTemp); } catch { }
                }
                if (!string.IsNullOrEmpty(pastaBaseTemp) && Directory.Exists(pastaBaseTemp))
                {
                    try { Directory.Delete(pastaBaseTemp, true); } catch { }
                }
            }
        }

        // ============================================================
        // ACAO 3: DESABILITAR APENAS OS MODS DO NOOBSUPREMO
        // ============================================================
        private async Task DesabilitarApenasNoobSupremoAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- DESABILITAR APENAS MODS DO NOOBSUPREMO ---", Color.Cyan);

            bool nossoAtivo = GameStorageService.RaizTemMarcadorNosso(_pastaJogo);
            string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
            string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
            bool temBackupPessoal = Directory.Exists(pastaBackup) && GameStorageService.PastaTemAlgumItemDeMod(pastaBackup);
            bool temGavetaOff = GameStorageService.GavetaTemNossoModpack(gavetaOff);

            if (!nossoAtivo)
            {
                if (temBackupPessoal &&
                    (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo) || GameStorageService.RaizEhApenasBaseVazia(_pastaJogo)))
                {
                    await Task.Run(() =>
                    {
                        if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                            GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);

                        GameStorageService.MoverItensDeMod(pastaBackup, _pastaJogo);
                        GameStorageService.RemoverPastaSeVazia(pastaBackup);
                    });

                    Log("OK", "Mods pessoais restaurados! Os mods do NoobSupremo continuam desabilitados.", Color.LightGreen);
                }
                else if (GameStorageService.RaizEhApenasBaseVazia(_pastaJogo))
                {
                    Log("INFO", "Os mods do NoobSupremo ja estao desabilitados (BepInEx ativo apenas com o menu de mods).", Color.Silver);
                }
                else if (GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo))
                {
                    Log("INFO", "Os mods do NoobSupremo ja estao desabilitados e seus mods pessoais ja estao ativos.", Color.Silver);
                }
                else if (temGavetaOff)
                {
                    List<string> mantidos = await Task.Run(() => GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo));
                    RegistrarLogBaseBepInEx(mantidos, true);
                }
                else
                {
                    Log("AVISO", "Nenhum mod instalado neste PC. Use 'Baixar / Atualizar' primeiro.", Color.Gold);
                }

                AtualizarPainelStatus();
                return;
            }

            bool restaurouPessoais = false;
            List<string> pluginsBaseMantidos = new List<string>();

            await Task.Run(() =>
            {
                if (Directory.Exists(gavetaOff))
                    Directory.Delete(gavetaOff, true);

                GameStorageService.MoverItensDeMod(_pastaJogo, gavetaOff);

                if (Directory.Exists(pastaBackup) && GameStorageService.PastaTemAlgumItemDeMod(pastaBackup))
                {
                    GameStorageService.MoverItensDeMod(pastaBackup, _pastaJogo);
                    GameStorageService.RemoverPastaSeVazia(pastaBackup);
                    restaurouPessoais = true;
                }
                else
                {
                    pluginsBaseMantidos = GameStorageService.MontarBaseBepInExSemMods(gavetaOff, _pastaJogo);
                }
            });

            if (restaurouPessoais)
                Log("OK", "Mods do NoobSupremo DESABILITADOS! Seus mods pessoais foram restaurados e estao ativos.", Color.LightGreen);
            else
                RegistrarLogBaseBepInEx(pluginsBaseMantidos, false);

            AtualizarPainelStatus();
        }

        private void RegistrarLogBaseBepInEx(List<string> pluginsMantidos, bool veioDeVanilla)
        {
            string prefixo = veioDeVanilla
                ? "BepInEx ativado em modo limpo (sem os mods do NoobSupremo)."
                : "Mods do NoobSupremo DESABILITADOS! BepInEx mantido rodando sem mods do pacote.";

            if (pluginsMantidos.Count > 0)
            {
                Log("OK", prefixo, Color.LightGreen);
                Log("INFO", "Mantido apenas para exibir o menu 'Mods': " + string.Join(", ", pluginsMantidos), Color.Silver);
            }
            else
            {
                Log("OK", prefixo, Color.LightGreen);
                Log("AVISO", "Nenhum plugin de menu (REPOConfig/MenuLib) encontrado; BepInEx rodando vazio.", Color.Gold);
            }
        }

        // ============================================================
        // ACAO 4: DESABILITAR TODOS OS MODS (JOGO 100% ORIGINAL/VANILLA)
        // ============================================================
        private async Task DesabilitarTodosModsAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- DESABILITAR TODOS OS MODS (JOGO ORIGINAL) ---", Color.Cyan);

            if (!GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo))
            {
                Log("INFO", "Todos os mods ja estao desabilitados. O R.E.P.O. esta 100% original!", Color.Silver);
                AtualizarPainelStatus();
                return;
            }

            bool eraNosso = GameStorageService.RaizTemMarcadorNosso(_pastaJogo);
            bool eraBaseVazia = GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);

            await Task.Run(() =>
            {
                if (eraNosso)
                {
                    string gavetaOff = Path.Combine(_pastaJogo, AppConfig.PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        Directory.Delete(gavetaOff, true);

                    GameStorageService.MoverItensDeMod(_pastaJogo, gavetaOff);
                }
                else if (eraBaseVazia)
                {
                    GameStorageService.RemoverArquivosDeModDaRaiz(_pastaJogo);
                }
                else
                {
                    string marcadorBase = Path.Combine(_pastaJogo, AppConfig.PastaBepInEx, AppConfig.ArquivoMarcadorBase);
                    if (File.Exists(marcadorBase))
                        File.Delete(marcadorBase);

                    string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
                    if (Directory.Exists(pastaBackup))
                        Directory.Delete(pastaBackup, true);

                    GameStorageService.MoverItensDeMod(_pastaJogo, pastaBackup);
                }
            });

            if (eraNosso || eraBaseVazia)
                Log("OK", "TODOS os mods e o BepInEx foram removidos da raiz! O R.E.P.O. esta 100% original (vanilla).", Color.LightGreen);
            else
                Log("OK", "TODOS os mods foram desabilitados (seus mods pessoais foram guardados no backup). Jogo 100% original!", Color.LightGreen);

            AtualizarPainelStatus();
        }

        // ============================================================
        // AUXILIARES DE INTERFACE, STATUS E CONTROLE DO JOGO
        // ============================================================
        private bool PodeIgnorarTravaInstalador()
        {
            return _modoAdmin && _ignorarUpdateLauncher;
        }

        private bool ModsEstaoDesatualizados()
        {
            if (string.IsNullOrEmpty(_pastaJogo)) return false;
            if (_ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso) return false;

            bool ativoNosso = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool guardadoNosso = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            bool temBepInExAdmin = _modoAdmin && Directory.Exists(Path.Combine(_pastaJogo, AppConfig.PastaBepInEx));

            if (!ativoNosso && !guardadoNosso && !temBepInExAdmin)
                return false;

            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);
            return !SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);
        }

        private bool BloquearSeInstaladorDesatualizado()
        {
            if (!_instaladorDesatualizado)
                return false;

            if (PodeIgnorarTravaInstalador())
            {
                Log("AVISO", "Executavel desatualizado em relacao ao GitHub (prosseguindo em Modo ADM).", Color.Gold);
                return false;
            }

            Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versao!)' primeiro.", Color.Salmon);
            return true;
        }

        private bool ValidarAmbienteAntesDeAlterar(bool exigirJogoFechado = true)
        {
            if (BloquearSeInstaladorDesatualizado())
                return false;

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botao 'Alterar Pasta').", Color.Salmon);
                return false;
            }

            if (exigirJogoFechado && Process.GetProcessesByName("REPO").Length > 0)
            {
                Log("ERRO", "O R.E.P.O. esta aberto! Feche o jogo antes de mexer nos mods.", Color.Salmon);
                MessageBox.Show(
                    "O jogo R.E.P.O. esta aberto no momento.\nFeche o jogo completamente (ou clique em 'Fechar R.E.P.O.') e tente novamente.",
                    "Jogo em execucao", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private async Task ExecutarComTravaAsync(Func<Task> acao)
        {
            if (_ocupado) return;
            _ocupado = true;
            DefinirControlesAtivos(false);

            try
            {
                await acao();
            }
            catch (Exception ex)
            {
                Log("ERRO", "Erro inesperado: " + ex.Message, Color.Salmon);
            }
            finally
            {
                _ocupado = false;
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                DefinirControlesAtivos(true);
                AtualizarEstadoJogoAberto();
            }
        }

        private void AtualizarPainelStatus()
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(AtualizarPainelStatus));
                return;
            }

            if (string.IsNullOrEmpty(_pastaJogo))
            {
                lblStatusMod.Text = "Estado Atual: Pasta do jogo nao selecionada";
                lblStatusMod.ForeColor = Color.DarkRed;
                lblStatusVersao.Text = "Modpack: Aguardando pasta do jogo";
                lblStatusBackup.Text = "Mods Pessoais: -";
                lblStatusServidor.Text = "Servidor (ADM): -";
                AtualizarLayoutJanela();
                return;
            }

            bool ativoNosso = GameStorageService.RaizTemNossoModpackIntegro(_pastaJogo);
            bool baseVaziaAtiva = GameStorageService.RaizEhApenasBaseVazia(_pastaJogo);
            bool guardadoNosso = GameStorageService.GavetaTemNossoModpack(Path.Combine(_pastaJogo, AppConfig.PastaNossoOff));
            string pastaBackup = Path.Combine(_pastaJogo, AppConfig.PastaBackupAmigo);
            bool temBackupAmigo = Directory.Exists(pastaBackup) && GameStorageService.PastaTemAlgumItemDeMod(pastaBackup);
            bool raizTemAmigo = !GameStorageService.RaizTemMarcadorNosso(_pastaJogo) &&
                                !baseVaziaAtiva &&
                                GameStorageService.PastaTemAlgumItemDeMod(_pastaJogo);

            if (ativoNosso)
            {
                lblStatusMod.Text = "Estado Atual: Mods do NoobSupremo HABILITADOS";
                lblStatusMod.ForeColor = Color.FromArgb(24, 128, 66);
            }
            else if (baseVaziaAtiva)
            {
                lblStatusMod.Text = "Estado Atual: BepInEx Ativo SEM Mods (so menu 'Mods')";
                lblStatusMod.ForeColor = Color.FromArgb(196, 110, 15);
            }
            else if (raizTemAmigo)
            {
                lblStatusMod.Text = "Estado Atual: Apenas Mods Pessoais ATIVOS";
                lblStatusMod.ForeColor = Color.FromArgb(37, 110, 196);
            }
            else
            {
                lblStatusMod.Text = "Estado Atual: TODOS OS MODS DESABILITADOS (Jogo Original)";
                lblStatusMod.ForeColor = Color.FromArgb(176, 56, 48);
            }

            var logLocal = SyncConfigService.LerLogLocal(_pastaJogo);
            var manifestoLocal = SyncConfigService.LerManifestoLocal(_pastaJogo);

            if (_ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso)
            {
                lblStatusVersao.Text = string.IsNullOrEmpty(logLocal.TextoDownload)
                    ? "Modpack: Sem conexao com GitHub (nunca baixado)"
                    : "Ultimo download: " + logLocal.TextoDownload + " (GitHub offline)";
                lblStatusVersao.ForeColor = Color.FromArgb(110, 110, 110);
            }
            else if ((ativoNosso || guardadoNosso) &&
                     SyncConfigService.ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod))
            {
                lblStatusVersao.Text = "Modpack NoobSupremo: EM DIA (baixado em " + logLocal.TextoDownload + ")";
                lblStatusVersao.ForeColor = Color.FromArgb(24, 128, 66);
            }
            else
            {
                int mudancas = SyncConfigService.ContarTotalMudancas(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);
                lblStatusVersao.Text = (ativoNosso || guardadoNosso) && manifestoLocal.Count > 0
                    ? $"Modpack NoobSupremo: ATUALIZACAO DISPONIVEL ({mudancas} arquivo(s) diferente(s))"
                    : "Modpack NoobSupremo: PRONTO PARA BAIXAR";
                lblStatusVersao.ForeColor = Color.FromArgb(196, 80, 20);
            }

            if (temBackupAmigo)
                lblStatusBackup.Text = "Mods Pessoais: Guardados no backup (voltam ao clicar 'Desabilitar ModPack')";
            else if (raizTemAmigo)
                lblStatusBackup.Text = "Mods Pessoais: Ativos no jogo agora (ficam salvos em backup ao habilitar NoobSupremo)";
            else
                lblStatusBackup.Text = "Mods Pessoais: Nenhum detectado";

            if (_modoAdmin)
            {
                var statusSv = SyncConfigService.ObterStatusServidorAdmin(_pastaJogo);
                if (statusSv.EhPublico)
                {
                    lblStatusServidor.Text = $"Servidor (ADM): PUBLICO ({statusSv.QuantidadeArquivosOcultos} arquivo(s) privado(s) oculto(s))";
                    lblStatusServidor.ForeColor = Color.FromArgb(20, 125, 118);
                }
                else
                {
                    lblStatusServidor.Text = "Servidor (ADM): PRIVADO (todos os mods ativos em plugins)";
                    lblStatusServidor.ForeColor = Color.FromArgb(42, 102, 178);
                }
            }

            AtualizarLayoutJanela();
        }

        private async Task AbrirJogoSteamAsync()
        {
            try
            {
                if (_modoAdmin && !_ocupado)
                {
                    await TentarAutoCarimbarAdminAsync(consultarGitHubAntes: true);
                    AtualizarPainelStatus();
                }

                Log("INFO", "Abrindo R.E.P.O. pela Steam...", Color.LightSkyBlue);
                Process.Start(new ProcessStartInfo("steam://rungameid/" + AppConfig.SteamAppId) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Nao foi possivel abrir o jogo pela Steam: " + ex.Message, Color.Salmon);
            }
        }

        private void FecharJogo()
        {
            try
            {
                Process[] processos = Process.GetProcessesByName("REPO");
                if (processos.Length == 0)
                {
                    Log("INFO", "O R.E.P.O. nao esta aberto no momento.", Color.Silver);
                    AtualizarEstadoJogoAberto();
                    return;
                }

                int fechados = 0;
                foreach (Process p in processos)
                {
                    try
                    {
                        if (!p.HasExited)
                        {
                            p.CloseMainWindow();
                            if (!p.WaitForExit(2000) && !p.HasExited)
                            {
                                p.Kill();
                                p.WaitForExit(2000);
                            }
                            fechados++;
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }

                Log("OK", $"R.E.P.O. fechado com sucesso ({fechados} processo(s) encerrado(s)).", Color.LightGreen);
            }
            catch (Exception ex)
            {
                Log("ERRO", "Nao foi possivel fechar o R.E.P.O.: " + ex.Message, Color.Salmon);
            }
            finally
            {
                AtualizarEstadoJogoAberto();
            }
        }

        private void AtualizarEstadoJogoAberto()
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(AtualizarEstadoJogoAberto));
                return;
            }

            bool abertoAgora = Process.GetProcessesByName("REPO").Length > 0;
            _jogoAberto = abertoAgora;

            btnFecharJogo.Text = abertoAgora ? "Fechar R.E.P.O. (Aberto)" : "Fechar R.E.P.O.";
            bool liberarFechar = !_ocupado && abertoAgora && (!_instaladorDesatualizado || PodeIgnorarTravaInstalador());
            AplicarEstadoBotao(btnFecharJogo, liberarFechar);
        }

        private void DefinirControlesAtivos(bool ativo)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => DefinirControlesAtivos(ativo)));
                return;
            }

            bool liberarModBotoes = ativo && (!_instaladorDesatualizado || PodeIgnorarTravaInstalador());

            AplicarEstadoBotao(btnHabilitar, liberarModBotoes);
            AplicarEstadoBotao(btnAtualizar, liberarModBotoes);
            AplicarEstadoBotao(btnDesabilitarNoob, liberarModBotoes);
            AplicarEstadoBotao(btnDesabilitarTodos, liberarModBotoes);
            AplicarEstadoBotao(btnAlterarPasta, liberarModBotoes);
            AplicarEstadoBotao(btnAbrirJogo, liberarModBotoes);
            AplicarEstadoBotao(btnFecharJogo, liberarModBotoes && _jogoAberto);

            AplicarEstadoBotao(btnAtualizarInstalador, ativo);
            AplicarEstadoBotao(btnAdmin, ativo);

            // Controles do painel ADM (caixinhas ficam sempre clicaveis quando ocioso para permitir liberar a trava)
            AplicarEstadoBotao(btnAdminServidorPublico, liberarModBotoes && _modoAdmin);
            AplicarEstadoBotao(btnAdminServidorPrivado, liberarModBotoes && _modoAdmin);
            AplicarEstadoBotao(btnAdminCarimbarSync, liberarModBotoes && _modoAdmin);
            AplicarEstadoBotao(btnAdminWhitelist, ativo && _modoAdmin);
            AplicarEstadoBotao(btnAdminListaPrivado, ativo && _modoAdmin);
            chkIgnorarUpdateLauncher.Enabled = ativo && _modoAdmin;
            chkIgnorarUpdateMods.Enabled = ativo && _modoAdmin;
        }

        private void AplicarEstadoBotao(Button btn, bool habilitado)
        {
            btn.Enabled = habilitado;
            if (btn.Tag is Color corOriginal)
                btn.BackColor = habilitado ? corOriginal : CorBotaoDesabilitado;
            btn.ForeColor = habilitado ? Color.White : Color.FromArgb(235, 238, 242);
        }

        private void DefinirProgresso(int valor, ProgressBarStyle estilo)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                Invoke(new Action(() => DefinirProgresso(valor, estilo)));
                return;
            }

            barraProgresso.Style = estilo;
            if (estilo == ProgressBarStyle.Continuous)
                barraProgresso.Value = Math.Max(barraProgresso.Minimum, Math.Min(barraProgresso.Maximum, valor));
        }

        private void LogSeguro(string tipo, string mensagem, Color cor)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
                Invoke(new Action(() => Log(tipo, mensagem, cor)));
            else
                Log(tipo, mensagem, cor);
        }

        private void Log(string tipo, string mensagem, Color cor)
        {
            if (IsDisposed || Disposing) return;
            string hora = DateTime.Now.ToString("HH:mm:ss");

            txtLog.SelectionStart = txtLog.TextLength;
            txtLog.SelectionLength = 0;

            txtLog.SelectionColor = Color.Gray;
            txtLog.AppendText($"[{hora}] ");

            txtLog.SelectionColor = cor;
            txtLog.AppendText($"[{tipo}] ");

            txtLog.SelectionColor = Color.FromArgb(230, 235, 242);
            txtLog.AppendText(mensagem + Environment.NewLine);

            txtLog.ScrollToCaret();
        }
    }
}