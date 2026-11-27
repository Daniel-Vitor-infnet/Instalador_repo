using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace RepoModManager
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(args));
        }
    }

    public class MainForm : Form
    {
        // ============================================================
        // CONFIGURACAO DO REPOSITORIO GITHUB
        // (A versao agora e lida automaticamente do <Version> no .csproj)
        // ============================================================
        private static readonly string VersaoApp = ObterVersaoDoProjeto();
        private const string GitHubUsuario = "Daniel-Vitor-infnet";
        private const string GitHubRepo = "repo_mods";
        private const string GitHubBranch = "main";
        private const string PastaInstaladorRepo = "Instalador";
        // ============================================================

        private const string SteamAppId = "3241660";
        private const string PastaBepInEx = "BepInEx";
        private const string ArquivoMarcadorNosso = ".modpack_grupo";
        private const string ArquivoMarcadorBase = ".modpack_base_vazia";
        private const string PastaNossoOff = "_Modpack_Grupo_OFF";
        private const string PastaBackupAmigo = "_Mods_Amigo_Backup";
        private const string PastaDadosInternos = "_Modpack_Dados";
        private const string ArquivoManifesto = "manifest.txt";
        private const string PastaConfigBase = "ConfigBase";
        private const string ArquivoLog = "_Modpack_Log.txt";

        private const int LimiteArquivosDownloadIndividual = 25;

        private static readonly UTF8Encoding Utf8SemBom = new UTF8Encoding(false);
        private static readonly Color CorBotaoDesabilitado = Color.FromArgb(168, 173, 182);
        private static readonly Color CorBotaoInstaladorNormal = Color.FromArgb(58, 74, 100);
        private static readonly Color CorBotaoInstaladorDesatualizado = Color.FromArgb(204, 48, 38);

        // Plugins mantidos quando "Desabilitar so NoobSupremo" deixa o BepInEx limpo
        private static readonly string[] PluginsMantidosNaBase =
        {
            "REPOConfig",
            "MenuLib"
        };

        // Unicos arquivos na raiz gerenciados pelo sistema de mods
        // (REPO.exe, REPO_Data, D3D12, UnityPlayer.dll etc. NUNCA sao tocados)
        private static readonly string[] ArquivosRaizMod =
        {
            "winhttp.dll",
            "doorstop_config.ini",
            ".doorstop_version"
        };

        private static readonly HashSet<string> ArquivosIgnoradosRepo = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".gitignore", ".gitattributes", "README.md", "LICENSE"
        };

        private static readonly string CaminhoConfigLocal = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RepoModManager",
            "caminho_jogo.txt"
        );

        // Controles da interface
        private Label lblCaminhoJogo;
        private Label lblStatusMod;
        private Label lblStatusVersao;
        private Label lblStatusBackup;
        private Label lblVersaoCentro;
        private Button btnAtualizarInstalador;
        private Button btnAlterarPasta;
        private Button btnHabilitar;
        private Button btnAtualizar;
        private Button btnDesabilitarNoob;
        private Button btnDesabilitarTodos;
        private Button btnAbrirJogo;
        private ProgressBar barraProgresso;
        private RichTextBox txtLog;

        // Estado atual
        private readonly string[] _argsInicio;
        private string _pastaJogo;
        private InfoCommitRemoto _ultimoCommitRemoto;
        private ResultadoArvore _ultimaArvoreRemota;
        private InfoInstaladorRemoto _instaladorRemoto;
        private string _shaExeLocal;
        private bool _instaladorDesatualizado;
        private bool _ocupado;

        public MainForm(string[] args)
        {
            _argsInicio = args ?? new string[0];
            MontarInterface();
            Shown += async (s, e) => await InicializarAsync();
        }

        private static string ObterVersaoDoProjeto()
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return "1.0.0";
            return v.Revision > 0
                ? $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}"
                : $"{v.Major}.{v.Minor}.{(v.Build >= 0 ? v.Build : 0)}";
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
            painelTopo.Controls.Add(lblCaminhoJogo);
            painelTopo.Controls.Add(btnAlterarPasta);

            // Cartao de Status dos Mods
            var painelStatus = new Panel
            {
                Location = new Point(16, 88),
                Size = new Size(552, 88),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            lblStatusMod = new Label
            {
                Text = "Estado Atual: Verificando...",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(12, 9)
            };

            lblStatusVersao = new Label
            {
                Text = "Modpack: Consultando GitHub...",
                Font = new Font("Segoe UI", 9F),
                ForeColor = Color.FromArgb(70, 75, 85),
                AutoSize = true,
                Location = new Point(12, 35)
            };

            lblStatusBackup = new Label
            {
                Text = "Mods Pessoais: Verificando...",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(100, 105, 115),
                AutoSize = true,
                Location = new Point(12, 60)
            };

            painelStatus.Controls.Add(lblStatusMod);
            painelStatus.Controls.Add(lblStatusVersao);
            painelStatus.Controls.Add(lblStatusBackup);

            // Versao centralizada bem no meio da janela
            lblVersaoCentro = new Label
            {
                Text = "— Versão v" + VersaoApp + " —",
                Location = new Point(16, 184),
                Size = new Size(552, 22),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(65, 75, 92)
            };

            // Botao centralizado para atualizar o instalador (sem faixa/mensagem de "atualizado")
            int larguraBtnInst = 290;
            btnAtualizarInstalador = CriarBotaoAcao(
                "Atualizar Instalador",
                new Point((ClientSize.Width - larguraBtnInst) / 2, 212),
                new Size(larguraBtnInst, 34),
                CorBotaoInstaladorNormal,
                new Font("Segoe UI", 9F, FontStyle.Bold)
            );
            btnAtualizarInstalador.Click += async (s, e) => await ExecutarComTravaAsync(AtualizarInstaladorAsync);

            // Linha 1 de Botoes
            btnHabilitar = CriarBotaoAcao(
                "Habilitar ModPack\nAtiva/Atualiza os mods",
                new Point(16, 258),
                new Size(270, 52),
                Color.FromArgb(34, 139, 76)
            );
            btnHabilitar.Click += async (s, e) => await ExecutarComTravaAsync(HabilitarModsAsync);

            btnAtualizar = CriarBotaoAcao(
                "Baixar / Atualizar (mods)\nVerifica mudancas",
                new Point(298, 258),
                new Size(270, 52),
                Color.FromArgb(37, 110, 196)
            );
            btnAtualizar.Click += async (s, e) => await ExecutarComTravaAsync(VerificarEAtualizarAsync);

            // Linha 2 de Botoes
            btnDesabilitarNoob = CriarBotaoAcao(
                "Desabilitar so ModPack\nDeixa seus mods pessoais ativos",
                new Point(16, 320),
                new Size(270, 52),
                Color.FromArgb(204, 122, 25)
            );
            btnDesabilitarNoob.Click += async (s, e) => await ExecutarComTravaAsync(DesabilitarApenasNoobSupremoAsync);

            btnDesabilitarTodos = CriarBotaoAcao(
                "Desabilitar TODOS os Mods\nTira tudo (jogo 100% original)",
                new Point(298, 320),
                new Size(270, 52),
                Color.FromArgb(196, 68, 58)
            );
            btnDesabilitarTodos.Click += async (s, e) => await ExecutarComTravaAsync(DesabilitarTodosModsAsync);

            // Barra de progresso
            barraProgresso = new ProgressBar
            {
                Location = new Point(16, 384),
                Size = new Size(552, 18),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            // Titulo do Log
            var lblLogTitulo = new Label
            {
                Text = "Registro de acoes:",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(60, 65, 75),
                AutoSize = true,
                Location = new Point(16, 410)
            };

            // Caixa de Log
            txtLog = new RichTextBox
            {
                Location = new Point(16, 432),
                Size = new Size(552, 168),
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(24, 27, 32),
                ForeColor = Color.FromArgb(225, 230, 238),
                Font = new Font("Consolas", 9F),
                DetectUrls = false
            };

            // Botao Abrir Jogo
            btnAbrirJogo = CriarBotaoAcao(
                "Abrir R.E.P.O. pela Steam",
                new Point(16, 610),
                new Size(552, 34),
                Color.FromArgb(46, 52, 64),
                new Font("Segoe UI", 9.5F, FontStyle.Bold)
            );
            btnAbrirJogo.Click += (s, e) => AbrirJogoSteam();

            Controls.Add(painelTopo);
            Controls.Add(painelStatus);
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
        // FLUXO INICIAL + LIMPEZA DE .EXE ANTIGO + CHECAGEM DO INSTALADOR
        // ============================================================
        private async Task InicializarAsync()
        {
            DefinirControlesAtivos(false);
            Log("INFO", "Iniciando Gerenciador v" + VersaoApp + "...", Color.LightSkyBlue);

            _ = Task.Run(() => LimparExecutaveisAntigos());
            _shaExeLocal = await Task.Run(() => CalcularGitBlobSha1(Application.ExecutablePath));

            // 1. Consulta GitHub ao abrir (verifica se existe nova versao do instalador)
            await SincronizarEstadoGitHubAsync();

            if (_instaladorDesatualizado)
            {
                Log("AVISO", "INSTALADOR DESATUALIZADO! Clique em 'Atualizar Instalador (Nova versao!)' para continuar.", Color.Salmon);
                _pastaJogo = await Task.Run(() => EncontrarPastaRepo());
                lblCaminhoJogo.Text = string.IsNullOrEmpty(_pastaJogo)
                    ? "Atualize o instalador antes de continuar."
                    : "Pasta: " + _pastaJogo;

                AtualizarPainelStatus();
                DefinirControlesAtivos(true);
                btnAtualizarInstalador.Focus();
                return;
            }

            // 2. Localiza a pasta do R.E.P.O.
            _pastaJogo = await Task.Run(() => EncontrarPastaRepo());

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
            }

            AtualizarPainelStatus();
            DefinirControlesAtivos(true);
        }

        private async Task SincronizarEstadoGitHubAsync()
        {
            Log("INFO", "Consultando GitHub...", Color.LightSkyBlue);

            var commit = await ConsultarUltimoCommitAsync();
            if (!commit.Sucesso)
            {
                Log("AVISO", "Nao foi possivel consultar o GitHub agora: " + commit.Erro, Color.Gold);
                AtualizarBotaoInstalador(false);
                return;
            }

            _ultimoCommitRemoto = commit;
            var arvore = await ConsultarArvoreGitHubAsync(commit.TreeSha);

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
                btnAtualizarInstalador.Enabled = true;
            }
            else
            {
                btnAtualizarInstalador.Text = "Atualizar Instalador";
                btnAtualizarInstalador.Tag = CorBotaoInstaladorNormal;
                btnAtualizarInstalador.BackColor = CorBotaoInstaladorNormal;
                btnAtualizarInstalador.ForeColor = Color.White;
            }
        }

        // ============================================================
        // AUTO-ATUALIZACAO DO INSTALADOR (RENAME-AND-SWAP SEM CMD/BAT)
        // ============================================================
        private async Task AtualizarInstaladorAsync()
        {
            Log("ACAO", "--- VERIFICAR / ATUALIZAR INSTALADOR ---", Color.Cyan);

            var commit = await ConsultarUltimoCommitAsync();
            if (!commit.Sucesso)
            {
                Log("ERRO", "Nao foi possivel conectar ao GitHub: " + commit.Erro, Color.Salmon);
                return;
            }

            var arvore = await ConsultarArvoreGitHubAsync(commit.TreeSha);
            if (!arvore.Sucesso || arvore.Instalador == null)
            {
                Log("AVISO", "Nenhum executavel (.exe) encontrado na pasta '" + PastaInstaladorRepo + "' (nem na raiz) do GitHub.", Color.Gold);
                return;
            }

            _ultimoCommitRemoto = commit;
            _ultimaArvoreRemota = arvore;
            _instaladorRemoto = arvore.Instalador;

            if (string.Equals(_shaExeLocal, _instaladorRemoto.Sha, StringComparison.OrdinalIgnoreCase))
            {
                _instaladorDesatualizado = false;
                AtualizarBotaoInstalador(false);
                Log("OK", "Este instalador ja esta na versao mais recente (v" + VersaoApp + ").", Color.LightGreen);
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
                string caminhoEscapado = string.Join("/", _instaladorRemoto.Path.Split('/').Select(Uri.EscapeDataString));
                string urlExe = $"https://raw.githubusercontent.com/{GitHubUsuario}/{GitHubRepo}/{commit.CommitSha}/{caminhoEscapado}";

                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("INFO", "Baixando nova versao do instalador (" + _instaladorRemoto.FileName + ")...", Color.LightSkyBlue);
                await BaixarArquivoAsync(urlExe, caminhoTemp);

                Log("INFO", "Validando integridade do novo executavel...", Color.LightSkyBlue);
                bool valido = await Task.Run(() =>
                {
                    if (!File.Exists(caminhoTemp)) return false;
                    var fi = new FileInfo(caminhoTemp);
                    if (fi.Length < 4096) return false;

                    byte[] cabecalho = new byte[2];
                    using (var fs = File.OpenRead(caminhoTemp))
                    {
                        if (fs.Read(cabecalho, 0, 2) != 2) return false;
                    }
                    if (cabecalho[0] != 0x4D || cabecalho[1] != 0x5A) return false;

                    string shaBaixado = CalcularGitBlobSha1(caminhoTemp);
                    return string.Equals(shaBaixado, _instaladorRemoto.Sha, StringComparison.OrdinalIgnoreCase);
                });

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

        private void LimparExecutaveisAntigos()
        {
            var candidatos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _argsInicio.Length - 1; i++)
            {
                if (_argsInicio[i].Equals("--limpar-antigo", StringComparison.OrdinalIgnoreCase))
                    candidatos.Add(_argsInicio[i + 1].Trim('"'));
            }

            try
            {
                string pastaExe = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrEmpty(pastaExe) && Directory.Exists(pastaExe))
                {
                    foreach (string arq in Directory.GetFiles(pastaExe, "*.old_update"))
                        candidatos.Add(arq);
                }
            }
            catch { }

            foreach (string arquivo in candidatos)
            {
                if (string.IsNullOrEmpty(arquivo) || !File.Exists(arquivo)) continue;

                for (int tentativa = 0; tentativa < 15; tentativa++)
                {
                    try
                    {
                        File.Delete(arquivo);
                        break;
                    }
                    catch
                    {
                        Thread.Sleep(250);
                    }
                }
            }
        }

        private string CalcularGitBlobSha1(string caminhoArquivo)
        {
            if (string.IsNullOrEmpty(caminhoArquivo) || !File.Exists(caminhoArquivo))
                return "";

            byte[] conteudo = File.ReadAllBytes(caminhoArquivo);
            byte[] cabecalho = Encoding.ASCII.GetBytes("blob " + conteudo.Length + "\0");

            using (var sha1 = SHA1.Create())
            {
                sha1.TransformBlock(cabecalho, 0, cabecalho.Length, null, 0);
                sha1.TransformFinalBlock(conteudo, 0, conteudo.Length);

                var sb = new StringBuilder(40);
                foreach (byte b in sha1.Hash)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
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
                    SalvarCaminhoLocal(_pastaJogo);
                    lblCaminhoJogo.Text = "Pasta: " + _pastaJogo;
                    Log("OK", "Pasta definida manualmente: " + _pastaJogo, Color.LightGreen);
                    AtualizarPainelStatus();
                }
            }

            await Task.CompletedTask;
        }

        // ============================================================
        // ACAO 1: HABILITAR MODS DO NOOBSUPREMO (COM AUTO-UPDATE INTELIGENTE)
        // ============================================================
        private async Task HabilitarModsAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- HABILITAR MODPACK ---", Color.Cyan);
            await SincronizarEstadoGitHubAsync();

            if (_instaladorDesatualizado)
            {
                Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versao!)' primeiro.", Color.Salmon);
                return;
            }

            bool ativoNaRaiz = RaizTemNossoModpackIntegro();
            bool guardadoNaGaveta = GavetaTemNossoModpack(Path.Combine(_pastaJogo, PastaNossoOff));
            var manifestoLocal = LerManifestoLocal();

            bool gitDisponivel = _ultimoCommitRemoto != null && _ultimoCommitRemoto.Sucesso &&
                                 _ultimaArvoreRemota != null && _ultimaArvoreRemota.Sucesso;

            bool precisaBaixar = !ativoNaRaiz && !guardadoNaGaveta;
            bool modsEmDia = gitDisponivel &&
                             !precisaBaixar &&
                             ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);

            if (precisaBaixar || (gitDisponivel && !modsEmDia))
            {
                if (!gitDisponivel)
                {
                    Log("ERRO", "O modpack ainda nao esta instalado e nao foi possivel conectar ao GitHub.", Color.Salmon);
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
                string gavetaOff = Path.Combine(_pastaJogo, PastaNossoOff);
                if (Directory.Exists(gavetaOff))
                    await Task.Run(() => Directory.Delete(gavetaOff, true));

                Log("OK", "Os mods do NoobSupremo ja estao HABILITADOS e na versao mais recente!", Color.LightGreen);
                AtualizarPainelStatus();
                return;
            }

            await Task.Run(() => TrazerNossoModpackDaGavetaParaRaiz());

            Log("OK", "Mods do NoobSupremo HABILITADOS com sucesso (ja estava atualizado)!", Color.LightGreen);
            AtualizarPainelStatus();
        }

        // ============================================================
        // ACAO 2: BAIXAR / ATUALIZAR (IGNORA COMMITS SO DO INSTALADOR)
        // ============================================================
        private async Task VerificarEAtualizarAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- VERIFICAR / ATUALIZAR MODPACK ---", Color.Cyan);
            await SincronizarEstadoGitHubAsync();

            if (_instaladorDesatualizado)
            {
                Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versao!)' primeiro.", Color.Salmon);
                return;
            }

            if (_ultimoCommitRemoto == null || !_ultimoCommitRemoto.Sucesso ||
                _ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso)
            {
                Log("ERRO", "Nao foi possivel consultar os arquivos no GitHub agora.", Color.Salmon);
                return;
            }

            bool ativoNaRaiz = RaizTemNossoModpackIntegro();
            bool guardadoNaGaveta = GavetaTemNossoModpack(Path.Combine(_pastaJogo, PastaNossoOff));
            bool modpackExiste = ativoNaRaiz || guardadoNaGaveta;
            var manifestoLocal = LerManifestoLocal();
            var logLocal = LerLogLocal();

            bool jaEstaNaUltimaVersao = modpackExiste &&
                                        ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);

            if (jaEstaNaUltimaVersao)
            {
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

                Log("INFO", "Reinstalacao limpa solicitada pelo usuario (configs voltarao ao padrao)...", Color.Gold);
                await ExecutarAtualizacaoInteligenteAsync(_ultimoCommitRemoto, _ultimaArvoreRemota, forcarReinstalacaoLimpa: true);
                return;
            }

            await ExecutarAtualizacaoInteligenteAsync(_ultimoCommitRemoto, _ultimaArvoreRemota, forcarReinstalacaoLimpa: false);
        }

        // ============================================================
        // MOTOR INTELIGENTE: DIFF DE ARQUIVOS + 3-WAY MERGE DE .CFG
        // ============================================================
        private async Task ExecutarAtualizacaoInteligenteAsync(
            InfoCommitRemoto git,
            ResultadoArvore arvoreRemota,
            bool forcarReinstalacaoLimpa)
        {
            var logLocal = LerLogLocal();
            bool ativoNaRaiz = RaizTemNossoModpackIntegro();
            bool guardadoNaGaveta = GavetaTemNossoModpack(Path.Combine(_pastaJogo, PastaNossoOff));
            var manifestoLocal = LerManifestoLocal();

            bool podeFazerIncremental = !forcarReinstalacaoLimpa &&
                                        (ativoNaRaiz || guardadoNaGaveta) &&
                                        manifestoLocal.Count > 0;

            try
            {
                if (podeFazerIncremental &&
                    !string.IsNullOrEmpty(logLocal.CommitSha) &&
                    !string.Equals(logLocal.CommitSha, git.CommitSha, StringComparison.OrdinalIgnoreCase))
                {
                    var resumo = await ConsultarHistoricoCommitsAsync(logLocal.CommitSha, git.CommitSha);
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
                        Log("AVISO", "Arvore muito grande para diff individual. Baixando pacote completo...", Color.Gold);

                    await BaixarEInstalarZipCompletoAsync(git, arvoreRemota.Sucesso ? arvoreRemota.ArquivosMod : null);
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
            if (!RaizTemNossoModpackIntegro() && GavetaTemNossoModpack(Path.Combine(_pastaJogo, PastaNossoOff)))
            {
                await Task.Run(() => TrazerNossoModpackDaGavetaParaRaiz());
                Log("INFO", "Modpack restaurado da gaveta para aplicar atualizacoes...", Color.Silver);
            }

            var paraBaixar = new List<string>();
            var paraRemover = new List<string>();
            int inalterados = 0;

            foreach (var par in arquivosRemotos)
            {
                string caminhoRel = par.Key;
                string shaRemoto = par.Value;
                string caminhoDisco = CombinarCaminhoRelativo(_pastaJogo, caminhoRel);

                if (manifestoLocal.TryGetValue(caminhoRel, out string shaLocal) &&
                    string.Equals(shaLocal, shaRemoto, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(caminhoDisco))
                {
                    inalterados++;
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

            Log("INFO", $"Diferencas encontradas: {paraBaixar.Count} arquivo(s) para baixar/atualizar, {paraRemover.Count} removido(s), {inalterados} inalterado(s).", Color.LightSkyBlue);

            if (paraBaixar.Count == 0 && paraRemover.Count == 0)
            {
                await Task.Run(() =>
                {
                    SalvarMarcadorELog(git);
                    SalvarManifestoLocal(arquivosRemotos);
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Todos os arquivos de mod ja estao identicos ao GitHub!", Color.LightGreen);
                return;
            }

            int configsMescladas = 0;
            int configsPreservadas = 0;

            if (paraBaixar.Count > 0 && paraBaixar.Count <= LimiteArquivosDownloadIndividual)
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                for (int i = 0; i < paraBaixar.Count; i++)
                {
                    string rel = paraBaixar[i];
                    byte[] bytes = await BaixarArquivoRawGitHubAsync(git.CommitSha, rel);

                    bool preservou = await Task.Run(() => AplicarArquivoBaixadoComMerge(rel, bytes));
                    if (EhArquivoConfigBepInEx(rel))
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
            else if (paraBaixar.Count > LimiteArquivosDownloadIndividual)
            {
                string urlZip = $"https://github.com/{GitHubUsuario}/{GitHubRepo}/archive/{git.CommitSha}.zip";
                string zipTemp = Path.Combine(Path.GetTempPath(), "repo_diff_" + Guid.NewGuid().ToString("N") + ".zip");

                try
                {
                    DefinirProgresso(0, ProgressBarStyle.Continuous);
                    Log("INFO", "Muitos arquivos mudaram (" + paraBaixar.Count + "). Baixando pacote compactado para aplicar so as diferencas...", Color.LightSkyBlue);
                    await BaixarArquivoAsync(urlZip, zipTemp);

                    DefinirProgresso(0, ProgressBarStyle.Marquee);
                    var conjuntoBaixar = new HashSet<string>(paraBaixar, StringComparer.OrdinalIgnoreCase);

                    await Task.Run(() =>
                    {
                        using (ZipArchive archive = ZipFile.OpenRead(zipTemp))
                        {
                            foreach (ZipArchiveEntry entry in archive.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;

                                string rel = ExtrairCaminhoRelativoDoZip(entry.FullName);
                                if (string.IsNullOrEmpty(rel) || !conjuntoBaixar.Contains(rel))
                                    continue;

                                using (var ms = new MemoryStream())
                                using (var stream = entry.Open())
                                {
                                    stream.CopyTo(ms);
                                    bool preservou = AplicarArquivoBaixadoComMerge(rel, ms.ToArray());
                                    if (EhArquivoConfigBepInEx(rel))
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
                    RemoverArquivoObsoleto(relRemovido);

                LimparPastasVazias(Path.Combine(_pastaJogo, PastaBepInEx, "plugins"));
                LimparPastasVazias(Path.Combine(_pastaJogo, PastaBepInEx, "config"));
                SalvarManifestoLocal(arquivosRemotos);
                SalvarMarcadorELog(git);
            });

            DefinirProgresso(100, ProgressBarStyle.Continuous);
            Log("OK", "Atualizacao inteligente concluida com sucesso!", Color.LightGreen);
            if (configsPreservadas > 0)
                Log("INFO", $"{configsPreservadas} arquivo(s) de configuracao mantiveram seus ajustes pessoais.", Color.LightGreen);
            else if (configsMescladas > 0)
                Log("INFO", $"{configsMescladas} arquivo(s) de configuracao atualizado(s) conforme o GitHub.", Color.Silver);
        }

        private async Task BaixarEInstalarZipCompletoAsync(InfoCommitRemoto git, Dictionary<string, string> arvoreRemota)
        {
            string urlZip = $"https://github.com/{GitHubUsuario}/{GitHubRepo}/archive/{git.CommitSha}.zip";
            string zipTemp = Path.Combine(Path.GetTempPath(), "repo_full_" + Guid.NewGuid().ToString("N") + ".zip");

            try
            {
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                Log("INFO", "Baixando pacote completo do GitHub...", Color.LightSkyBlue);
                await BaixarArquivoAsync(urlZip, zipTemp);

                Log("OK", "Download concluido. Validando integridade...", Color.LightGreen);
                DefinirProgresso(0, ProgressBarStyle.Marquee);

                await Task.Run(() =>
                {
                    ValidarZipDoModpack(zipTemp);
                    GuardarModsDoAmigoSeExistirem();
                    RemoverArquivosDeModDaRaiz();

                    string gavetaOff = Path.Combine(_pastaJogo, PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        Directory.Delete(gavetaOff, true);

                    string pastaBaseCfg = CaminhoPastaConfigBase();
                    if (Directory.Exists(pastaBaseCfg))
                        Directory.Delete(pastaBaseCfg, true);

                    ExtrairZipDoGitHubESalvarBase(zipTemp, _pastaJogo);

                    if (arvoreRemota != null && arvoreRemota.Count > 0)
                        SalvarManifestoLocal(arvoreRemota);

                    SalvarMarcadorELog(git);
                });

                DefinirProgresso(100, ProgressBarStyle.Continuous);
                Log("OK", "Modpack do NoobSupremo instalado e HABILITADO com sucesso!", Color.LightGreen);
                Log("INFO", "Versao aplicada: " + git.DataLocal.ToString("dd/MM/yyyy 'as' HH:mm:ss") + " (" + git.CommitCurto + ")", Color.Silver);
            }
            finally
            {
                if (File.Exists(zipTemp))
                {
                    try { File.Delete(zipTemp); } catch { }
                }
            }
        }

        // ============================================================
        // MERGE DE .CFG (PRIORIDADE DO GITHUB AO EDITAR/REMOVER; PRESERVA SO-AMIGO)
        // ============================================================
        private bool AplicarArquivoBaixadoComMerge(string caminhoRelativo, byte[] bytesRemotos)
        {
            string destinoFinal = CombinarCaminhoRelativo(_pastaJogo, caminhoRelativo);
            string dirDestino = Path.GetDirectoryName(destinoFinal);
            if (!string.IsNullOrEmpty(dirDestino))
                Directory.CreateDirectory(dirDestino);

            if (!EhArquivoConfigBepInEx(caminhoRelativo))
            {
                File.WriteAllBytes(destinoFinal, bytesRemotos);
                return false;
            }

            string textoRemoto = Encoding.UTF8.GetString(bytesRemotos);
            if (textoRemoto.Length > 0 && textoRemoto[0] == '\uFEFF')
                textoRemoto = textoRemoto.Substring(1);

            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(), caminhoRelativo);
            bool preservouAlgoDoAmigo = false;

            if (File.Exists(destinoFinal) && File.Exists(caminhoBase))
            {
                string textoBase = File.ReadAllText(caminhoBase, Encoding.UTF8);
                string textoLocal = File.ReadAllText(destinoFinal, Encoding.UTF8);

                string mesclado = MesclarCfgBepInEx(textoBase, textoLocal, textoRemoto, out int qtdPreservada);
                File.WriteAllText(destinoFinal, mesclado, Utf8SemBom);
                preservouAlgoDoAmigo = qtdPreservada > 0;
            }
            else
            {
                File.WriteAllText(destinoFinal, textoRemoto, Utf8SemBom);
            }

            string dirBase = Path.GetDirectoryName(caminhoBase);
            if (!string.IsNullOrEmpty(dirBase))
                Directory.CreateDirectory(dirBase);
            File.WriteAllText(caminhoBase, textoRemoto, Utf8SemBom);

            return preservouAlgoDoAmigo;
        }

        private string MesclarCfgBepInEx(string textoBase, string textoLocal, string textoRemoto, out int opcoesPreservadas)
        {
            opcoesPreservadas = 0;

            var mapaBase = LerChavesCfg(textoBase);
            var mapaLocal = LerChavesCfg(textoLocal);

            string[] linhasRemotas = textoRemoto.Replace("\r\n", "\n").Split('\n');
            var resultado = new List<string>(linhasRemotas.Length);
            string secaoAtual = "";

            foreach (string linhaOriginal in linhasRemotas)
            {
                string trim = linhaOriginal.Trim();

                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";"))
                {
                    resultado.Add(linhaOriginal);
                    continue;
                }

                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    resultado.Add(linhaOriginal);
                    continue;
                }

                int idxIgual = linhaOriginal.IndexOf('=');
                if (idxIgual <= 0)
                {
                    resultado.Add(linhaOriginal);
                    continue;
                }

                string chave = linhaOriginal.Substring(0, idxIgual).Trim();
                string valorRemoto = linhaOriginal.Substring(idxIgual + 1).Trim();
                string idCompleto = secaoAtual + "\n" + chave;

                bool temBase = mapaBase.TryGetValue(idCompleto, out string valorBase);
                bool temLocal = mapaLocal.TryGetValue(idCompleto, out string valorLocal);

                if (temBase && temLocal)
                {
                    bool amigoMudou = !string.Equals(valorLocal, valorBase, StringComparison.Ordinal);
                    bool githubMudou = !string.Equals(valorRemoto, valorBase, StringComparison.Ordinal);

                    if (amigoMudou && !githubMudou)
                    {
                        string prefixo = linhaOriginal.Substring(0, idxIgual + 1);
                        resultado.Add(prefixo + " " + valorLocal);
                        opcoesPreservadas++;
                        continue;
                    }
                }

                resultado.Add(linhaOriginal);
            }

            return string.Join(Environment.NewLine, resultado);
        }

        private Dictionary<string, string> LerChavesCfg(string conteudo)
        {
            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] linhas = conteudo.Replace("\r\n", "\n").Split('\n');
            string secaoAtual = "";

            foreach (string linha in linhas)
            {
                string trim = linha.Trim();
                if (trim.Length == 0 || trim.StartsWith("#") || trim.StartsWith(";"))
                    continue;

                if (trim.StartsWith("[") && trim.EndsWith("]"))
                {
                    secaoAtual = trim.Substring(1, trim.Length - 2).Trim();
                    continue;
                }

                int idxIgual = linha.IndexOf('=');
                if (idxIgual <= 0) continue;

                string chave = linha.Substring(0, idxIgual).Trim();
                string valor = linha.Substring(idxIgual + 1).Trim();
                mapa[secaoAtual + "\n" + chave] = valor;
            }

            return mapa;
        }

        private void RemoverArquivoObsoleto(string caminhoRelativo)
        {
            string caminhoDisco = CombinarCaminhoRelativo(_pastaJogo, caminhoRelativo);
            string caminhoBase = CombinarCaminhoRelativo(CaminhoPastaConfigBase(), caminhoRelativo);

            if (File.Exists(caminhoDisco))
            {
                File.Delete(caminhoDisco);
                string tag = EhArquivoConfigBepInEx(caminhoRelativo) ? "CFG-DEL" : "DEL";
                LogSeguro(tag, "Removido conforme GitHub: " + caminhoRelativo, Color.Silver);
            }

            if (File.Exists(caminhoBase))
                File.Delete(caminhoBase);
        }

        private bool ModpackEstaEmDiaComArvore(
            Dictionary<string, string> manifestoLocal,
            Dictionary<string, string> arquivosModRemotos)
        {
            if (manifestoLocal == null || arquivosModRemotos == null) return false;
            if (manifestoLocal.Count == 0 || arquivosModRemotos.Count == 0) return false;
            if (manifestoLocal.Count != arquivosModRemotos.Count) return false;

            foreach (var par in arquivosModRemotos)
            {
                if (!manifestoLocal.TryGetValue(par.Key, out string shaLocal))
                    return false;
                if (!string.Equals(shaLocal, par.Value, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        // ============================================================
        // ACAO 3: DESABILITAR APENAS OS MODS DO NOOBSUPREMO
        // ============================================================
        private async Task DesabilitarApenasNoobSupremoAsync()
        {
            if (!ValidarAmbienteAntesDeAlterar()) return;

            Log("ACAO", "--- DESABILITAR APENAS MODS DO NOOBSUPREMO ---", Color.Cyan);

            bool nossoAtivo = RaizTemMarcadorNosso();
            string gavetaOff = Path.Combine(_pastaJogo, PastaNossoOff);
            string pastaBackup = Path.Combine(_pastaJogo, PastaBackupAmigo);
            bool temBackupPessoal = Directory.Exists(pastaBackup) && PastaTemAlgumItemDeMod(pastaBackup);
            bool temGavetaOff = GavetaTemNossoModpack(gavetaOff);

            if (!nossoAtivo)
            {
                if (temBackupPessoal && (!PastaTemAlgumItemDeMod(_pastaJogo) || RaizEhApenasBaseVazia()))
                {
                    await Task.Run(() =>
                    {
                        if (RaizEhApenasBaseVazia())
                            RemoverArquivosDeModDaRaiz();

                        MoverItensDeMod(pastaBackup, _pastaJogo);
                        RemoverPastaSeVazia(pastaBackup);
                    });

                    Log("OK", "Mods pessoais restaurados! Os mods do NoobSupremo continuam desabilitados.", Color.LightGreen);
                }
                else if (RaizEhApenasBaseVazia())
                {
                    Log("INFO", "Os mods do NoobSupremo ja estao desabilitados (BepInEx ativo apenas com o menu de mods).", Color.Silver);
                }
                else if (PastaTemAlgumItemDeMod(_pastaJogo))
                {
                    Log("INFO", "Os mods do NoobSupremo ja estao desabilitados e seus mods pessoais ja estao ativos.", Color.Silver);
                }
                else if (temGavetaOff)
                {
                    List<string> mantidos = await Task.Run(() => MontarBaseBepInExSemMods(gavetaOff, _pastaJogo));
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

                MoverItensDeMod(_pastaJogo, gavetaOff);

                if (Directory.Exists(pastaBackup) && PastaTemAlgumItemDeMod(pastaBackup))
                {
                    MoverItensDeMod(pastaBackup, _pastaJogo);
                    RemoverPastaSeVazia(pastaBackup);
                    restaurouPessoais = true;
                }
                else
                {
                    pluginsBaseMantidos = MontarBaseBepInExSemMods(gavetaOff, _pastaJogo);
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

            if (!PastaTemAlgumItemDeMod(_pastaJogo))
            {
                Log("INFO", "Todos os mods ja estao desabilitados. O R.E.P.O. esta 100% original!", Color.Silver);
                AtualizarPainelStatus();
                return;
            }

            bool eraNosso = RaizTemMarcadorNosso();
            bool eraBaseVazia = RaizEhApenasBaseVazia();

            await Task.Run(() =>
            {
                if (eraNosso)
                {
                    string gavetaOff = Path.Combine(_pastaJogo, PastaNossoOff);
                    if (Directory.Exists(gavetaOff))
                        Directory.Delete(gavetaOff, true);

                    MoverItensDeMod(_pastaJogo, gavetaOff);
                }
                else if (eraBaseVazia)
                {
                    RemoverArquivosDeModDaRaiz();
                }
                else
                {
                    string marcadorBase = Path.Combine(_pastaJogo, PastaBepInEx, ArquivoMarcadorBase);
                    if (File.Exists(marcadorBase))
                        File.Delete(marcadorBase);

                    string pastaBackup = Path.Combine(_pastaJogo, PastaBackupAmigo);
                    if (Directory.Exists(pastaBackup))
                        Directory.Delete(pastaBackup, true);

                    MoverItensDeMod(_pastaJogo, pastaBackup);
                }
            });

            if (eraNosso || eraBaseVazia)
                Log("OK", "TODOS os mods e o BepInEx foram removidos da raiz! O R.E.P.O. esta 100% original (vanilla).", Color.LightGreen);
            else
                Log("OK", "TODOS os mods foram desabilitados (seus mods pessoais foram guardados no backup). Jogo 100% original!", Color.LightGreen);

            AtualizarPainelStatus();
        }

        // ============================================================
        // API DO GITHUB (COMMITS, HISTORICO E ARVORE DE HASHES)
        // ============================================================
        private class InfoCommitRemoto
        {
            public bool Sucesso { get; set; }
            public string CommitSha { get; set; }
            public string TreeSha { get; set; }
            public string CommitCurto { get; set; }
            public string Mensagem { get; set; }
            public DateTimeOffset DataLocal { get; set; }
            public string Erro { get; set; }
        }

        private class InfoInstaladorRemoto
        {
            public string Path { get; set; }
            public string FileName { get; set; }
            public string Sha { get; set; }
        }

        private class ResumoCommits
        {
            public bool Sucesso { get; set; }
            public int TotalCommits { get; set; }
            public List<string> Mensagens { get; set; } = new List<string>();
        }

        private class ResultadoArvore
        {
            public bool Sucesso { get; set; }
            public bool Truncada { get; set; }
            public InfoInstaladorRemoto Instalador { get; set; }
            public Dictionary<string, string> ArquivosMod { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        private WebClient CriarWebClient()
        {
            var client = new WebClient
            {
                CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore)
            };
            client.Headers.Add("User-Agent", "RepoModManager/" + VersaoApp);
            return client;
        }

        private async Task<InfoCommitRemoto> ConsultarUltimoCommitAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    string url = $"https://api.github.com/repos/{GitHubUsuario}/{GitHubRepo}/commits/{GitHubBranch}";
                    using (var client = CriarWebClient())
                    {
                        string json = client.DownloadString(url);
                        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var root = serializer.DeserializeObject(json) as Dictionary<string, object>;

                        string sha = ObterString(root, "sha");
                        var commitObj = ObterDict(root, "commit");
                        var treeObj = ObterDict(commitObj, "tree");
                        var committerObj = ObterDict(commitObj, "committer");

                        string treeSha = ObterString(treeObj, "sha");
                        string dataUtc = ObterString(committerObj, "date");
                        string msg = (ObterString(commitObj, "message") ?? "").Split('\n')[0].Trim();

                        if (string.IsNullOrEmpty(sha) || string.IsNullOrEmpty(treeSha))
                            return new InfoCommitRemoto { Sucesso = false, Erro = "Resposta incompleta do GitHub." };

                        DateTimeOffset dataLocal = DateTimeOffset.Parse(
                            dataUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToLocalTime();

                        return new InfoCommitRemoto
                        {
                            Sucesso = true,
                            CommitSha = sha,
                            TreeSha = treeSha,
                            CommitCurto = sha.Length >= 7 ? sha.Substring(0, 7) : sha,
                            Mensagem = msg,
                            DataLocal = dataLocal
                        };
                    }
                }
                catch (WebException ex)
                {
                    if (ex.Response is HttpWebResponse resp && (int)resp.StatusCode == 403)
                        return new InfoCommitRemoto { Sucesso = false, Erro = "Limite temporario de consultas do GitHub." };
                    if (ex.Response is HttpWebResponse resp404 && (int)resp404.StatusCode == 404)
                        return new InfoCommitRemoto { Sucesso = false, Erro = "Repositorio ou branch nao encontrados." };

                    return new InfoCommitRemoto { Sucesso = false, Erro = "Sem conexao com a internet." };
                }
                catch (Exception ex)
                {
                    return new InfoCommitRemoto { Sucesso = false, Erro = ex.Message };
                }
            });
        }

        private async Task<ResumoCommits> ConsultarHistoricoCommitsAsync(string shaAntigo, string shaNovo)
        {
            return await Task.Run(() =>
            {
                var resumo = new ResumoCommits();
                try
                {
                    string url = $"https://api.github.com/repos/{GitHubUsuario}/{GitHubRepo}/compare/{shaAntigo}...{shaNovo}";
                    using (var client = CriarWebClient())
                    {
                        string json = client.DownloadString(url);
                        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var root = serializer.DeserializeObject(json) as Dictionary<string, object>;
                        object[] commits = ObterArray(root, "commits");

                        if (commits != null)
                        {
                            resumo.TotalCommits = commits.Length;
                            for (int i = commits.Length - 1; i >= 0; i--)
                            {
                                var item = commits[i] as Dictionary<string, object>;
                                var commitObj = ObterDict(item, "commit");
                                string msg = (ObterString(commitObj, "message") ?? "").Split('\n')[0].Trim();
                                if (!string.IsNullOrEmpty(msg))
                                    resumo.Mensagens.Add(msg);
                            }
                            resumo.Sucesso = true;
                        }
                    }
                }
                catch { }
                return resumo;
            });
        }

        private async Task<ResultadoArvore> ConsultarArvoreGitHubAsync(string treeSha)
        {
            return await Task.Run(() =>
            {
                var resultado = new ResultadoArvore();
                InfoInstaladorRemoto exeNaPasta = null;
                InfoInstaladorRemoto exeNaRaiz = null;

                try
                {
                    string url = $"https://api.github.com/repos/{GitHubUsuario}/{GitHubRepo}/git/trees/{treeSha}?recursive=1";
                    using (var client = CriarWebClient())
                    {
                        string json = client.DownloadString(url);
                        var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        var root = serializer.DeserializeObject(json) as Dictionary<string, object>;

                        resultado.Truncada = ObterBool(root, "truncated");
                        object[] itens = ObterArray(root, "tree");
                        if (itens == null) return resultado;

                        foreach (object obj in itens)
                        {
                            var item = obj as Dictionary<string, object>;
                            if (!string.Equals(ObterString(item, "type"), "blob", StringComparison.OrdinalIgnoreCase))
                                continue;

                            string path = ObterString(item, "path");
                            string sha = ObterString(item, "sha");

                            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(sha)) continue;

                            if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                string prefixoInstalador = PastaInstaladorRepo + "/";
                                if (path.StartsWith(prefixoInstalador, StringComparison.OrdinalIgnoreCase) && exeNaPasta == null)
                                {
                                    exeNaPasta = new InfoInstaladorRemoto
                                    {
                                        Path = path,
                                        FileName = path.Split('/').Last(),
                                        Sha = sha
                                    };
                                    continue;
                                }

                                if (path.IndexOf('/') < 0 && exeNaRaiz == null)
                                {
                                    exeNaRaiz = new InfoInstaladorRemoto
                                    {
                                        Path = path,
                                        FileName = path,
                                        Sha = sha
                                    };
                                    continue;
                                }
                            }

                            if (DeveIgnorarNoModpack(path)) continue;

                            resultado.ArquivosMod[path] = sha;
                        }

                        resultado.Instalador = exeNaPasta ?? exeNaRaiz;
                        resultado.Sucesso = resultado.ArquivosMod.Count > 0 || resultado.Instalador != null;
                    }
                }
                catch { }
                return resultado;
            });
        }

        private async Task<byte[]> BaixarArquivoRawGitHubAsync(string commitSha, string caminhoRelativo)
        {
            string caminhoEscapado = string.Join("/", caminhoRelativo.Split('/').Select(Uri.EscapeDataString));
            string url = $"https://raw.githubusercontent.com/{GitHubUsuario}/{GitHubRepo}/{commitSha}/{caminhoEscapado}";

            using (var client = CriarWebClient())
            {
                return await client.DownloadDataTaskAsync(new Uri(url));
            }
        }

        private async Task BaixarArquivoAsync(string url, string destino)
        {
            var tcs = new TaskCompletionSource<bool>();

            using (var client = CriarWebClient())
            {
                var cronometro = Stopwatch.StartNew();

                client.DownloadProgressChanged += (s, e) =>
                {
                    if (cronometro.ElapsedMilliseconds < 150 && e.ProgressPercentage < 100)
                        return;
                    cronometro.Restart();

                    if (e.TotalBytesToReceive > 0)
                        DefinirProgresso(Math.Min(100, e.ProgressPercentage), ProgressBarStyle.Continuous);
                    else
                        DefinirProgresso(0, ProgressBarStyle.Marquee);
                };

                client.DownloadFileCompleted += (s, e) =>
                {
                    if (e.Error != null) tcs.TrySetException(e.Error);
                    else if (e.Cancelled) tcs.TrySetCanceled();
                    else tcs.TrySetResult(true);
                };

                client.DownloadFileAsync(new Uri(url), destino);
                await tcs.Task;
            }
        }

        // ============================================================
        // MANIFESTO, LOG LOCAL E ZIP
        // ============================================================
        private class DadosLogLocal
        {
            public string TextoDownload { get; set; } = "";
            public string CommitSha { get; set; } = "";
        }

        private DadosLogLocal LerLogLocal()
        {
            var dados = new DadosLogLocal();
            if (string.IsNullOrEmpty(_pastaJogo)) return dados;

            string caminho = Path.Combine(_pastaJogo, ArquivoLog);
            if (!File.Exists(caminho)) return dados;

            foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
            {
                string limpa = linha.Trim();
                if (limpa.StartsWith("Baixado em:", StringComparison.OrdinalIgnoreCase))
                    dados.TextoDownload = limpa.Substring("Baixado em:".Length).Trim();
                else if (limpa.StartsWith("CommitSHA=", StringComparison.OrdinalIgnoreCase))
                    dados.CommitSha = limpa.Substring("CommitSHA=".Length).Trim();
            }

            return dados;
        }

        private void SalvarMarcadorELog(InfoCommitRemoto git)
        {
            string pastaBep = Path.Combine(_pastaJogo, PastaBepInEx);
            Directory.CreateDirectory(pastaBep);
            File.WriteAllText(
                Path.Combine(pastaBep, ArquivoMarcadorNosso),
                "Gerenciado por RepoModManager v" + VersaoApp + "\r\n" + git.CommitSha,
                Utf8SemBom
            );

            string agora = DateTime.Now.ToString("dd/MM/yyyy 'as' HH:mm:ss");
            string dataGit = git.DataLocal.ToString("dd/MM/yyyy 'as' HH:mm:ss");
            File.WriteAllLines(Path.Combine(_pastaJogo, ArquivoLog), new[]
            {
                "Baixado em: " + agora,
                "Ultimo update do GitHub: " + dataGit,
                "CommitCurto: " + git.CommitCurto,
                "CommitSHA=" + git.CommitSha
            }, Utf8SemBom);
        }

        private string CaminhoManifestoLocal()
        {
            return Path.Combine(_pastaJogo, PastaDadosInternos, ArquivoManifesto);
        }

        private string CaminhoPastaConfigBase()
        {
            return Path.Combine(_pastaJogo, PastaDadosInternos, PastaConfigBase);
        }

        private Dictionary<string, string> LerManifestoLocal()
        {
            var mapa = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(_pastaJogo)) return mapa;

            string caminho = CaminhoManifestoLocal();
            if (!File.Exists(caminho)) return mapa;

            foreach (string linha in File.ReadAllLines(caminho, Encoding.UTF8))
            {
                int sep = linha.IndexOf('|');
                if (sep <= 0) continue;
                string sha = linha.Substring(0, sep).Trim();
                string path = linha.Substring(sep + 1).Trim();
                if (!string.IsNullOrEmpty(sha) && !string.IsNullOrEmpty(path))
                    mapa[path] = sha;
            }

            return mapa;
        }

        private void SalvarManifestoLocal(Dictionary<string, string> arquivos)
        {
            string caminho = CaminhoManifestoLocal();
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));

            var linhas = arquivos
                .OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
                .Select(k => k.Value + "|" + k.Key)
                .ToArray();

            File.WriteAllLines(caminho, linhas, Utf8SemBom);
        }

        private void ValidarZipDoModpack(string caminhoZip)
        {
            bool encontrouBepInEx = false;

            using (ZipArchive archive = ZipFile.OpenRead(caminhoZip))
            {
                if (archive.Entries.Count == 0)
                    throw new Exception("O arquivo baixado esta vazio.");

                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string rel = ExtrairCaminhoRelativoDoZip(entry.FullName);
                    if (!string.IsNullOrEmpty(rel) &&
                        rel.StartsWith(PastaBepInEx + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        encontrouBepInEx = true;
                        break;
                    }
                }
            }

            if (!encontrouBepInEx)
                throw new Exception("A pasta 'BepInEx' nao foi encontrada na raiz do repositorio no GitHub.");
        }

        private void ExtrairZipDoGitHubESalvarBase(string arquivoZip, string pastaDestino)
        {
            string raizNormalizada = Path.GetFullPath(pastaDestino);
            if (!raizNormalizada.EndsWith(Path.DirectorySeparatorChar.ToString()))
                raizNormalizada += Path.DirectorySeparatorChar;

            string pastaBaseCfg = CaminhoPastaConfigBase();

            using (ZipArchive archive = ZipFile.OpenRead(arquivoZip))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string rel = ExtrairCaminhoRelativoDoZip(entry.FullName);
                    if (string.IsNullOrEmpty(rel) || DeveIgnorarNoModpack(rel))
                        continue;

                    string destinoCompleto = Path.GetFullPath(Path.Combine(raizNormalizada, rel));
                    if (!destinoCompleto.StartsWith(raizNormalizada, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(destinoCompleto);
                    }
                    else
                    {
                        string dir = Path.GetDirectoryName(destinoCompleto);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                        entry.ExtractToFile(destinoCompleto, true);

                        if (EhArquivoConfigBepInEx(rel))
                        {
                            string destinoBase = CombinarCaminhoRelativo(pastaBaseCfg, rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(destinoBase));
                            File.Copy(destinoCompleto, destinoBase, true);
                        }
                    }
                }
            }
        }

        private string ExtrairCaminhoRelativoDoZip(string entryFullName)
        {
            int primeiraBarra = entryFullName.IndexOf('/');
            if (primeiraBarra < 0 || primeiraBarra == entryFullName.Length - 1)
                return null;
            return entryFullName.Substring(primeiraBarra + 1);
        }

        private bool DeveIgnorarNoModpack(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');

            if (norm.Equals(PastaInstaladorRepo, StringComparison.OrdinalIgnoreCase) ||
                norm.StartsWith(PastaInstaladorRepo + "/", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.IndexOf('/') < 0 && norm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                return true;

            if (norm.StartsWith(".git", StringComparison.OrdinalIgnoreCase)) return true;
            if (ArquivosIgnoradosRepo.Contains(norm)) return true;
            if (norm.EndsWith("/" + ArquivoMarcadorNosso, StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.Equals(ArquivoLog, StringComparison.OrdinalIgnoreCase)) return true;
            if (norm.StartsWith(PastaDadosInternos + "/", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private bool EhArquivoConfigBepInEx(string caminhoRelativo)
        {
            string norm = caminhoRelativo.Replace('\\', '/');
            return norm.StartsWith(PastaBepInEx + "/config/", StringComparison.OrdinalIgnoreCase) &&
                   norm.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);
        }

        private string CombinarCaminhoRelativo(string baseDir, string caminhoRelativoComBarras)
        {
            return Path.Combine(baseDir, caminhoRelativoComBarras.Replace('/', Path.DirectorySeparatorChar));
        }

        // ============================================================
        // GERENCIAMENTO DE GAVETAS E BASE LIMPA DO BEPINEX
        // ============================================================
        private void TrazerNossoModpackDaGavetaParaRaiz()
        {
            GuardarModsDoAmigoSeExistirem();
            RemoverArquivosDeModDaRaiz();

            string gavetaOff = Path.Combine(_pastaJogo, PastaNossoOff);
            MoverItensDeMod(gavetaOff, _pastaJogo);
            RemoverPastaSeVazia(gavetaOff);
        }

        private List<string> MontarBaseBepInExSemMods(string origemPack, string destinoRaiz)
        {
            var pluginsCopiados = new List<string>();
            var nomesUnicos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string arq in ArquivosRaizMod)
            {
                string src = Path.Combine(origemPack, arq);
                if (File.Exists(src))
                    File.Copy(src, Path.Combine(destinoRaiz, arq), true);
            }

            string bepOrigem = Path.Combine(origemPack, PastaBepInEx);
            string bepDestino = Path.Combine(destinoRaiz, PastaBepInEx);
            Directory.CreateDirectory(bepDestino);

            string coreOrigem = Path.Combine(bepOrigem, "core");
            if (Directory.Exists(coreOrigem))
                CopiarDiretorioRecursivo(coreOrigem, Path.Combine(bepDestino, "core"));

            string configOrigem = Path.Combine(bepOrigem, "config");
            string configDestino = Path.Combine(bepDestino, "config");
            Directory.CreateDirectory(configDestino);
            if (Directory.Exists(configOrigem))
            {
                foreach (string cfg in Directory.GetFiles(configOrigem))
                {
                    string nome = Path.GetFileName(cfg);
                    if (nome.Equals("BepInEx.cfg", StringComparison.OrdinalIgnoreCase) ||
                        NomePertenceAosMantidosNaBase(nome))
                    {
                        File.Copy(cfg, Path.Combine(configDestino, nome), true);
                    }
                }
            }

            string pluginsOrigem = Path.Combine(bepOrigem, "plugins");
            string pluginsDestino = Path.Combine(bepDestino, "plugins");
            Directory.CreateDirectory(pluginsDestino);

            if (Directory.Exists(pluginsOrigem))
            {
                foreach (string arquivo in Directory.GetFiles(pluginsOrigem))
                {
                    string nome = Path.GetFileName(arquivo);
                    if (NomePertenceAosMantidosNaBase(nome))
                    {
                        File.Copy(arquivo, Path.Combine(pluginsDestino, nome), true);
                        if (nome.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && nomesUnicos.Add(nome))
                            pluginsCopiados.Add(nome);
                    }
                }

                foreach (string subPasta in Directory.GetDirectories(pluginsOrigem))
                {
                    string nomePasta = Path.GetFileName(subPasta);
                    if (NomePertenceAosMantidosNaBase(nomePasta))
                    {
                        CopiarDiretorioRecursivo(subPasta, Path.Combine(pluginsDestino, nomePasta));
                        foreach (string dll in Directory.GetFiles(subPasta, "*.dll", SearchOption.AllDirectories))
                        {
                            string nomeDll = Path.GetFileName(dll);
                            if (nomesUnicos.Add(nomeDll))
                                pluginsCopiados.Add(nomeDll);
                        }
                    }
                    else
                    {
                        foreach (string arquivo in Directory.GetFiles(subPasta, "*.*", SearchOption.AllDirectories))
                        {
                            string nome = Path.GetFileName(arquivo);
                            if (NomePertenceAosMantidosNaBase(nome))
                            {
                                string relativo = ObterCaminhoRelativo(pluginsOrigem, arquivo);
                                string destinoArq = Path.Combine(pluginsDestino, relativo);
                                Directory.CreateDirectory(Path.GetDirectoryName(destinoArq));
                                File.Copy(arquivo, destinoArq, true);

                                if (nome.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && nomesUnicos.Add(nome))
                                    pluginsCopiados.Add(nome);
                            }
                        }
                    }
                }
            }

            File.WriteAllText(
                Path.Combine(bepDestino, ArquivoMarcadorBase),
                "BepInEx ativo em modo limpo (apenas menu de mods, sem mods do NoobSupremo)",
                Utf8SemBom
            );

            return pluginsCopiados;
        }

        private bool NomePertenceAosMantidosNaBase(string texto)
        {
            foreach (string termo in PluginsMantidosNaBase)
            {
                if (texto.IndexOf(termo, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private bool RaizTemMarcadorNosso()
        {
            if (string.IsNullOrEmpty(_pastaJogo)) return false;
            return File.Exists(Path.Combine(_pastaJogo, PastaBepInEx, ArquivoMarcadorNosso));
        }

        private bool RaizTemNossoModpackIntegro()
        {
            return RaizTemMarcadorNosso() && File.Exists(Path.Combine(_pastaJogo, "winhttp.dll"));
        }

        private bool RaizEhApenasBaseVazia()
        {
            if (string.IsNullOrEmpty(_pastaJogo)) return false;

            string marcadorBase = Path.Combine(_pastaJogo, PastaBepInEx, ArquivoMarcadorBase);
            if (!File.Exists(marcadorBase)) return false;

            string pastaPlugins = Path.Combine(_pastaJogo, PastaBepInEx, "plugins");
            if (!Directory.Exists(pastaPlugins)) return true;

            foreach (string dll in Directory.GetFiles(pastaPlugins, "*.dll", SearchOption.AllDirectories))
            {
                string relativo = ObterCaminhoRelativo(pastaPlugins, dll);
                if (!NomePertenceAosMantidosNaBase(relativo))
                    return false;
            }

            return true;
        }

        private bool GavetaTemNossoModpack(string pastaGaveta)
        {
            return File.Exists(Path.Combine(pastaGaveta, PastaBepInEx, ArquivoMarcadorNosso));
        }

        private bool PastaTemAlgumItemDeMod(string pastaBase)
        {
            if (Directory.Exists(Path.Combine(pastaBase, PastaBepInEx))) return true;
            foreach (string arq in ArquivosRaizMod)
            {
                if (File.Exists(Path.Combine(pastaBase, arq))) return true;
            }
            return false;
        }

        private void GuardarModsDoAmigoSeExistirem()
        {
            if (RaizTemMarcadorNosso()) return;
            if (!PastaTemAlgumItemDeMod(_pastaJogo)) return;
            if (RaizEhApenasBaseVazia()) return;

            string marcadorBase = Path.Combine(_pastaJogo, PastaBepInEx, ArquivoMarcadorBase);
            if (File.Exists(marcadorBase))
                File.Delete(marcadorBase);

            string pastaBackup = Path.Combine(_pastaJogo, PastaBackupAmigo);
            if (Directory.Exists(pastaBackup))
                Directory.Delete(pastaBackup, true);

            MoverItensDeMod(_pastaJogo, pastaBackup);
            LogSeguro("INFO", "Mods pessoais existentes foram guardados com seguranca em '" + PastaBackupAmigo + "'.", Color.Gold);
        }

        private void RemoverArquivosDeModDaRaiz()
        {
            string pastaBep = Path.Combine(_pastaJogo, PastaBepInEx);
            if (Directory.Exists(pastaBep))
                Directory.Delete(pastaBep, true);

            foreach (string arq in ArquivosRaizMod)
            {
                string caminho = Path.Combine(_pastaJogo, arq);
                if (File.Exists(caminho))
                    File.Delete(caminho);
            }
        }

        private void MoverItensDeMod(string origem, string destino)
        {
            Directory.CreateDirectory(destino);

            string bepOrigem = Path.Combine(origem, PastaBepInEx);
            string bepDestino = Path.Combine(destino, PastaBepInEx);
            if (Directory.Exists(bepOrigem))
            {
                if (Directory.Exists(bepDestino))
                    Directory.Delete(bepDestino, true);
                Directory.Move(bepOrigem, bepDestino);
            }

            foreach (string arq in ArquivosRaizMod)
            {
                string arqOrigem = Path.Combine(origem, arq);
                string arqDestino = Path.Combine(destino, arq);
                if (File.Exists(arqOrigem))
                {
                    if (File.Exists(arqDestino))
                        File.Delete(arqDestino);
                    File.Move(arqOrigem, arqDestino);
                }
            }
        }

        private void CopiarDiretorioRecursivo(string origem, string destino)
        {
            Directory.CreateDirectory(destino);

            foreach (string arquivo in Directory.GetFiles(origem))
                File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)), true);

            foreach (string subPasta in Directory.GetDirectories(origem))
                CopiarDiretorioRecursivo(subPasta, Path.Combine(destino, Path.GetFileName(subPasta)));
        }

        private void LimparPastasVazias(string pastaRaiz)
        {
            if (!Directory.Exists(pastaRaiz)) return;

            foreach (string sub in Directory.GetDirectories(pastaRaiz))
            {
                LimparPastasVazias(sub);
                if (Directory.GetFileSystemEntries(sub).Length == 0)
                    Directory.Delete(sub, false);
            }
        }

        private string ObterCaminhoRelativo(string pastaBase, string caminhoCompleto)
        {
            string baseNorm = Path.GetFullPath(pastaBase);
            if (!baseNorm.EndsWith(Path.DirectorySeparatorChar.ToString()))
                baseNorm += Path.DirectorySeparatorChar;

            string fullNorm = Path.GetFullPath(caminhoCompleto);
            if (fullNorm.StartsWith(baseNorm, StringComparison.OrdinalIgnoreCase))
                return fullNorm.Substring(baseNorm.Length);

            return Path.GetFileName(fullNorm);
        }

        private void RemoverPastaSeVazia(string pasta)
        {
            if (Directory.Exists(pasta) && Directory.GetFileSystemEntries(pasta).Length == 0)
                Directory.Delete(pasta, false);
        }

        // ============================================================
        // AUXILIARES JSON (SEM LIBS EXTERNAS)
        // ============================================================
        private static Dictionary<string, object> ObterDict(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v))
                return v as Dictionary<string, object>;
            return null;
        }

        private static string ObterString(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v) && v != null)
                return v.ToString();
            return null;
        }

        private static object[] ObterArray(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v))
                return v as object[];
            return null;
        }

        private static bool ObterBool(Dictionary<string, object> d, string chave)
        {
            if (d != null && d.TryGetValue(chave, out object v) && v is bool b)
                return b;
            return false;
        }

        // ============================================================
        // DETECCAO AUTOMATICA DA PASTA DO R.E.P.O. (C: ATE Z:)
        // ============================================================
        private string EncontrarPastaRepo()
        {
            if (File.Exists(CaminhoConfigLocal))
            {
                string salvo = File.ReadAllText(CaminhoConfigLocal, Encoding.UTF8).Trim();
                if (!string.IsNullOrEmpty(salvo) && File.Exists(Path.Combine(salvo, "REPO.exe")))
                    return salvo;
            }

            var bibliotecas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string steamPath = ObterCaminhoSteam();
            if (!string.IsNullOrEmpty(steamPath))
            {
                bibliotecas.Add(steamPath);

                string vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    string conteudo = File.ReadAllText(vdf);
                    foreach (Match m in Regex.Matches(conteudo, "\"path\"\\s+\"([^\"]+)\""))
                    {
                        string dir = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (Directory.Exists(dir)) bibliotecas.Add(dir);
                    }
                }
            }

            foreach (string lib in bibliotecas)
            {
                string manifest = Path.Combine(lib, "steamapps", "appmanifest_" + SteamAppId + ".acf");
                if (File.Exists(manifest))
                {
                    string acf = File.ReadAllText(manifest);
                    Match m = Regex.Match(acf, "\"installdir\"\\s+\"([^\"]+)\"");
                    string installDir = m.Success ? m.Groups[1].Value : "REPO";
                    string caminhoFinal = Path.Combine(lib, "steamapps", "common", installDir);

                    if (File.Exists(Path.Combine(caminhoFinal, "REPO.exe")))
                        return caminhoFinal;
                }

                string direto = Path.Combine(lib, "steamapps", "common", "REPO");
                if (File.Exists(Path.Combine(direto, "REPO.exe")))
                    return direto;
            }

            string[] subcaminhos =
            {
                @"SteamLibrary\steamapps\common\REPO",
                @"Steam\steamapps\common\REPO",
                @"Games\SteamLibrary\steamapps\common\REPO",
                @"Games\Steam\steamapps\common\REPO",
                @"Jogos\SteamLibrary\steamapps\common\REPO",
                @"Jogos\Steam\steamapps\common\REPO",
                @"Program Files (x86)\Steam\steamapps\common\REPO",
                @"Program Files\Steam\steamapps\common\REPO"
            };

            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;

                foreach (string sub in subcaminhos)
                {
                    string candidato = Path.Combine(drive.RootDirectory.FullName, sub);
                    if (File.Exists(Path.Combine(candidato, "REPO.exe")))
                        return candidato;
                }
            }

            return null;
        }

        private string ObterCaminhoSteam()
        {
            string[] chaves =
            {
                @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath",
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam|InstallPath"
            };

            foreach (string item in chaves)
            {
                string[] partes = item.Split('|');
                object valor = Registry.GetValue(partes[0], partes[1], null);
                if (valor is string caminho && !string.IsNullOrWhiteSpace(caminho))
                {
                    caminho = caminho.Replace('/', '\\');
                    if (Directory.Exists(caminho)) return caminho;
                }
            }

            return null;
        }

        private void SalvarCaminhoLocal(string pasta)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CaminhoConfigLocal));
                File.WriteAllText(CaminhoConfigLocal, pasta, Utf8SemBom);
            }
            catch { }
        }

        // ============================================================
        // AUXILIARES DE INTERFACE E VALIDACAO
        // ============================================================
        private bool ValidarAmbienteAntesDeAlterar()
        {
            if (_instaladorDesatualizado)
            {
                Log("ERRO", "Instalador desatualizado! Clique em 'Atualizar Instalador (Nova versao!)' primeiro.", Color.Salmon);
                return false;
            }

            if (string.IsNullOrEmpty(_pastaJogo) || !File.Exists(Path.Combine(_pastaJogo, "REPO.exe")))
            {
                Log("ERRO", "Selecione primeiro a pasta correta do R.E.P.O. (botao 'Alterar Pasta').", Color.Salmon);
                return false;
            }

            if (Process.GetProcessesByName("REPO").Length > 0)
            {
                Log("ERRO", "O R.E.P.O. esta aberto! Feche o jogo antes de mexer nos mods.", Color.Salmon);
                MessageBox.Show(
                    "O jogo R.E.P.O. esta aberto no momento.\nFeche o jogo completamente e tente novamente.",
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
                DefinirProgresso(0, ProgressBarStyle.Continuous);
                DefinirControlesAtivos(true);
                _ocupado = false;
            }
        }

        private void AtualizarPainelStatus()
        {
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
                return;
            }

            bool ativoNosso = RaizTemNossoModpackIntegro();
            bool baseVaziaAtiva = RaizEhApenasBaseVazia();
            bool guardadoNosso = GavetaTemNossoModpack(Path.Combine(_pastaJogo, PastaNossoOff));
            string pastaBackup = Path.Combine(_pastaJogo, PastaBackupAmigo);
            bool temBackupAmigo = Directory.Exists(pastaBackup) && PastaTemAlgumItemDeMod(pastaBackup);
            bool raizTemAmigo = !RaizTemMarcadorNosso() && !baseVaziaAtiva && PastaTemAlgumItemDeMod(_pastaJogo);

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

            var logLocal = LerLogLocal();
            var manifestoLocal = LerManifestoLocal();

            if (_ultimaArvoreRemota == null || !_ultimaArvoreRemota.Sucesso)
            {
                lblStatusVersao.Text = string.IsNullOrEmpty(logLocal.TextoDownload)
                    ? "Modpack: Sem conexao com GitHub (nunca baixado)"
                    : "Ultimo download: " + logLocal.TextoDownload + " (GitHub offline)";
                lblStatusVersao.ForeColor = Color.FromArgb(110, 110, 110);
            }
            else if ((ativoNosso || guardadoNosso) && ModpackEstaEmDiaComArvore(manifestoLocal, _ultimaArvoreRemota.ArquivosMod))
            {
                lblStatusVersao.Text = "Modpack NoobSupremo: EM DIA (baixado em " + logLocal.TextoDownload + ")";
                lblStatusVersao.ForeColor = Color.FromArgb(24, 128, 66);
            }
            else
            {
                int mudancas = ContarTotalMudancas(manifestoLocal, _ultimaArvoreRemota.ArquivosMod);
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
        }

        private int ContarTotalMudancas(Dictionary<string, string> local, Dictionary<string, string> remoto)
        {
            int total = 0;
            foreach (var par in remoto)
            {
                if (!local.TryGetValue(par.Key, out string sha) ||
                    !string.Equals(sha, par.Value, StringComparison.OrdinalIgnoreCase))
                    total++;
            }
            foreach (var par in local)
            {
                if (!remoto.ContainsKey(par.Key))
                    total++;
            }
            return total;
        }

        private void AbrirJogoSteam()
        {
            try
            {
                Log("INFO", "Abrindo R.E.P.O. pela Steam...", Color.LightSkyBlue);
                Process.Start(new ProcessStartInfo("steam://rungameid/" + SteamAppId) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log("ERRO", "Nao foi possivel abrir o jogo pela Steam: " + ex.Message, Color.Salmon);
            }
        }

        private void DefinirControlesAtivos(bool ativo)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => DefinirControlesAtivos(ativo)));
                return;
            }

            bool liberarModBotoes = ativo && !_instaladorDesatualizado;

            AplicarEstadoBotao(btnHabilitar, liberarModBotoes);
            AplicarEstadoBotao(btnAtualizar, liberarModBotoes);
            AplicarEstadoBotao(btnDesabilitarNoob, liberarModBotoes);
            AplicarEstadoBotao(btnDesabilitarTodos, liberarModBotoes);
            AplicarEstadoBotao(btnAlterarPasta, liberarModBotoes);
            AplicarEstadoBotao(btnAbrirJogo, liberarModBotoes);

            // O botao de atualizar instalador permanece ativo e destacado sempre que nao estiver ocupado
            AplicarEstadoBotao(btnAtualizarInstalador, ativo);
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
            if (InvokeRequired)
                Invoke(new Action(() => Log(tipo, mensagem, cor)));
            else
                Log(tipo, mensagem, cor);
        }

        private void Log(string tipo, string mensagem, Color cor)
        {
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