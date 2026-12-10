using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RepoModManager
{
    public abstract class BaseModManagerForm : Form
    {
        public readonly ModManagerController Controller;

        private const int WM_CLOSE = 0x0010;
        private const int WM_SYSCOMMAND = 0x0112;
        private const int SC_CLOSE = 0xF060;
        private const uint MF_BYCOMMAND = 0x00000000;
        private const uint MF_GRAYED = 0x00000001;
        private const uint MF_DISABLED = 0x00000002;
        private const uint MF_ENABLED = 0x00000000;
        private const uint PW_RENDERFULLCONTENT = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

        [DllImport("user32.dll")]
        private static extern bool EnableMenuItem(IntPtr hMenu, uint uIDEnableItem, uint uEnable);

        [DllImport("user32.dll")]
        private static extern bool DrawMenuBar(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 0x0002;
        private const int WS_MINIMIZEBOX = 0x00020000;
        private const int CS_DBLCLKS = 0x0008;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        protected float EscalaAtualUi { get; private set; } = 1f;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (FormBorderStyle == FormBorderStyle.None)
                {
                    cp.Style |= WS_MINIMIZEBOX;
                    cp.ClassStyle |= CS_DBLCLKS;
                }
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (FormBorderStyle == FormBorderStyle.None)
            {
                try
                {
                    int pref = DWMWCP_ROUND;
                    DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
                }
                catch { }
            }
        }

        protected void HabilitarArrasteJanela(Control ctrl)
        {
            if (ctrl == null) return;
            ctrl.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
                }
            };
        }

        protected virtual void AoFinalizarEscalaUi(float fator) { }

        private bool _fechamentoBloqueado;

        private bool DeveBloquearFechamento()
        {
            return Controller != null && Controller.EstaOcupado && !Controller.EncerrandoParaUpdate;
        }

        protected void AtualizarTravaFechamento(bool bloquear)
        {
            if (_fechamentoBloqueado == bloquear && IsHandleCreated) return;
            _fechamentoBloqueado = bloquear;

            if (!IsHandleCreated) return;
            IntPtr hMenu = GetSystemMenu(Handle, false);
            if (hMenu != IntPtr.Zero)
            {
                EnableMenuItem(hMenu, SC_CLOSE, MF_BYCOMMAND | (bloquear ? (MF_GRAYED | MF_DISABLED) : MF_ENABLED));
                DrawMenuBar(Handle);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (DeveBloquearFechamento())
            {
                if (m.Msg == WM_SYSCOMMAND && ((m.WParam.ToInt32() & 0xFFF0) == SC_CLOSE))
                {
                    SystemSounds.Exclamation.Play();
                    AoTentarFecharOcupado();
                    return;
                }
                if (m.Msg == WM_CLOSE)
                {
                    SystemSounds.Exclamation.Play();
                    AoTentarFecharOcupado();
                    return;
                }
            }
            base.WndProc(ref m);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Alt | Keys.F4) && DeveBloquearFechamento())
            {
                SystemSounds.Exclamation.Play();
                AoTentarFecharOcupado();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public bool CapturarPrintJanelaParaClipboard(out string erro)
        {
            erro = null;
            try
            {
                if (!IsHandleCreated || WindowState == FormWindowState.Minimized)
                {
                    erro = "A janela precisa estar visível para tirar o print.";
                    return false;
                }

                Update();
                if (!GetWindowRect(Handle, out RECT winRect))
                {
                    erro = "Não foi possível obter as dimensões da janela.";
                    return false;
                }

                int winW = Math.Max(1, winRect.Right - winRect.Left);
                int winH = Math.Max(1, winRect.Bottom - winRect.Top);

                using (var fullBmp = new Bitmap(winW, winH, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    bool capturou;
                    using (var g = Graphics.FromImage(fullBmp))
                    {
                        IntPtr hdc = g.GetHdc();
                        try { capturou = PrintWindow(Handle, hdc, PW_RENDERFULLCONTENT); }
                        finally { g.ReleaseHdc(hdc); }
                    }

                    if (!capturou)
                        DrawToBitmap(fullBmp, new Rectangle(0, 0, Math.Min(winW, Width), Math.Min(winH, Height)));

                    if (FormBorderStyle == FormBorderStyle.None)
                    {
                        Clipboard.SetImage(fullBmp);
                        return true;
                    }

                    // Recorta exatamente a moldura visível (barra de título + área do app), removendo a sombra invisível do Win10/11
                    Point clientOrigem = PointToScreen(Point.Empty);
                    int dxClient = clientOrigem.X - winRect.Left;
                    int dyClient = clientOrigem.Y - winRect.Top;

                    int cropX = Math.Max(0, dxClient - 1);
                    int cropY = 0;
                    int cropW = Math.Min(winW - cropX, ClientSize.Width + 2);
                    int cropH = Math.Min(winH - cropY, dyClient + ClientSize.Height + 1);

                    if (cropW > 0 && cropH > 0 && (cropX > 0 || cropW < winW || cropH < winH))
                    {
                        using (var recortado = fullBmp.Clone(new Rectangle(cropX, cropY, cropW, cropH), fullBmp.PixelFormat))
                            Clipboard.SetImage(recortado);
                    }
                    else
                    {
                        Clipboard.SetImage(fullBmp);
                    }

                    return true;
                }
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                return false;
            }
        }

        protected BaseModManagerForm(ModManagerController controller)
        {
            Controller = controller;
            DoubleBuffered = true;
            try
            {
                Icon ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ic != null) Icon = ic;
            }
            catch { }

            Controller.EstadoAtualizado += OnEstadoController;
            Controller.LogRecebido += OnLogController;
            Controller.ProgressoAlterado += OnProgressoController;
            Controller.StatusOperacaoAlterado += OnStatusOperacaoController;

            Shown += async (s, e) =>
            {
                RecarregarHistoricoLogs();
                AplicarEstado(Controller.ObterSnapshot());
                await Controller.InicializarSeNecessarioAsync(this);
            };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DeveBloquearFechamento() &&
                e.CloseReason != CloseReason.WindowsShutDown &&
                e.CloseReason != CloseReason.ApplicationExitCall)
            {
                e.Cancel = true;
                SystemSounds.Exclamation.Play();
                AoTentarFecharOcupado();
                return;
            }

            base.OnFormClosing(e);
        }

        protected virtual void AoTentarFecharOcupado()
        {
            SystemSounds.Exclamation.Play();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Controller.EstadoAtualizado -= OnEstadoController;
            Controller.LogRecebido -= OnLogController;
            Controller.ProgressoAlterado -= OnProgressoController;
            Controller.StatusOperacaoAlterado -= OnStatusOperacaoController;
            base.OnFormClosed(e);
        }

        private void OnEstadoController(EstadoSnapshot s)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => AplicarEstado(s))); } catch { } return; }
            AplicarEstado(s);
        }

        private void OnLogController(EntradaLog entrada)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => AnexarLog(entrada))); } catch { } return; }
            AnexarLog(entrada);
        }

        private void OnProgressoController(int valor, ProgressBarStyle estilo)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => AtualizarProgresso(valor, estilo))); } catch { } return; }
            AtualizarProgresso(valor, estilo);
        }

        private void OnStatusOperacaoController(string titulo, string detalhe)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(() => AtualizarStatusOperacao(titulo, detalhe))); } catch { } return; }
            AtualizarStatusOperacao(titulo, detalhe);
        }

        protected virtual void AtualizarStatusOperacao(string titulo, string detalhe) { }

        protected void RecarregarHistoricoLogs()
        {
            LimparLogUi();
            foreach (var item in Controller.ObterHistoricoLogs())
                AnexarLog(item);
        }

        protected abstract void AplicarEstado(EstadoSnapshot s);
        protected abstract void AnexarLog(EntradaLog entrada);
        protected abstract void LimparLogUi();
        protected abstract void AtualizarProgresso(int valor, ProgressBarStyle estilo);

        protected static void EscreverLogRichTextBox(RichTextBox rtb, EntradaLog e, Color corTextoBase)
        {
            if (rtb == null || rtb.IsDisposed) return;
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionColor = Color.FromArgb(100, 116, 139);
            rtb.AppendText($"[{e.Hora}] ");
            rtb.SelectionColor = e.Cor;
            rtb.AppendText($"[{e.Tipo}] ");
            rtb.SelectionColor = corTextoBase;
            rtb.AppendText(e.Mensagem + Environment.NewLine);
            rtb.ScrollToCaret();
        }

        protected void AplicarEscalaProporcionalTela(float baseW, float baseH)
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            if (area.Width <= 0 || area.Height <= 0)
                area = Screen.PrimaryScreen.WorkingArea;

            float maxFatorTela = Math.Min((area.Width * 0.94f) / baseW, (area.Height * 0.94f) / baseH);
            float fator;

            if (area.Height <= 768)
            {
                // Mantem 1.0x em 1360x720 / 1366x768 se couber; encolhe apenas se a tela for menor
                fator = (area.Width >= baseW && area.Height >= baseH) ? 1.0f : Math.Min(1.0f, maxFatorTela);
            }
            else
            {
                // Escala suavemente para 1080p (~1.19x), 2K (~1.55x) e 4K (teto 1.70x)
                float alvo = Math.Min((area.Width * 0.74f) / baseW, (area.Height * 0.78f) / baseH);
                fator = Math.Min(alvo, Math.Min(1.70f, maxFatorTela));
            }

            fator = Math.Max(0.85f, fator);
            EscalaAtualUi = fator;
            if (Math.Abs(fator - 1.0f) < 0.03f)
            {
                EscalaAtualUi = 1f;
                AoFinalizarEscalaUi(1f);
                return;
            }

            // Salva fontes proprias e anchors antes de alterar tamanhos (evita dupla escala)
            var fontesProprias = new System.Collections.Generic.List<Tuple<Control, Font>>();
            var anchorsSalvos = new System.Collections.Generic.List<Tuple<Control, AnchorStyles>>();
            ColetarFontesEAnchors(this, fontesProprias, anchorsSalvos);

            SuspenderLayoutRecursivo(this);
            try
            {
                // Zera anchors temporariamente para o WinForms nao esticar controles durante o resize do Form
                foreach (var par in anchorsSalvos)
                    par.Item1.Anchor = AnchorStyles.Top | AnchorStyles.Left;

                ClientSize = new Size(
                    Math.Max(1, (int)Math.Round(baseW * fator)),
                    Math.Max(1, (int)Math.Round(baseH * fator)));

                EscalarFilhosExplicitamente(this, fator);

                Font = new Font(Font.FontFamily, Font.Size * fator, Font.Style);
                foreach (var par in fontesProprias)
                {
                    var ctrl = par.Item1;
                    var f = par.Item2;
                    ctrl.Font = new Font(f.FontFamily, f.Size * fator, f.Style);
                }

                // Restaura anchors originais ja com todos os tamanhos escalados corretamente
                foreach (var par in anchorsSalvos)
                    par.Item1.Anchor = par.Item2;
            }
            finally
            {
                RetomarLayoutRecursivo(this);
            }
            AoFinalizarEscalaUi(fator);
        }

        private static void ColetarFontesEAnchors(
            Control pai,
            System.Collections.Generic.List<Tuple<Control, Font>> fontes,
            System.Collections.Generic.List<Tuple<Control, AnchorStyles>> anchors)
        {
            foreach (Control filho in pai.Controls)
            {
                if (!ReferenceEquals(filho.Font, pai.Font))
                    fontes.Add(Tuple.Create(filho, filho.Font));

                if (filho.Dock == DockStyle.None && filho.Anchor != (AnchorStyles.Top | AnchorStyles.Left))
                    anchors.Add(Tuple.Create(filho, filho.Anchor));

                ColetarFontesEAnchors(filho, fontes, anchors);
            }
        }

        private static void SuspenderLayoutRecursivo(Control ctrl)
        {
            ctrl.SuspendLayout();
            foreach (Control c in ctrl.Controls)
                SuspenderLayoutRecursivo(c);
        }

        private static void RetomarLayoutRecursivo(Control ctrl)
        {
            foreach (Control c in ctrl.Controls)
                RetomarLayoutRecursivo(c);
            ctrl.ResumeLayout(true);
        }

        private static void EscalarFilhosExplicitamente(Control pai, float fator)
        {
            int Esc(int v) => (int)Math.Round(v * fator);

            foreach (Control filho in pai.Controls)
            {
                if (filho.Dock == DockStyle.Top || filho.Dock == DockStyle.Bottom)
                {
                    // Mantem linhas finas (1-3px) nitidas e escala barras/paineis normalmente
                    filho.Height = filho.Height <= 3 ? filho.Height : Math.Max(1, Esc(filho.Height));
                }
                else if (filho.Dock == DockStyle.Left || filho.Dock == DockStyle.Right)
                {
                    filho.Width = filho.Width <= 3 ? filho.Width : Math.Max(1, Esc(filho.Width));
                }
                else if (filho.Dock == DockStyle.None)
                {
                    filho.Location = new Point(Esc(filho.Left), Esc(filho.Top));

                    bool manterAutoSize = (filho is Label || filho is CheckBox) && filho.AutoSize;
                    if (!manterAutoSize)
                    {
                        int nw = filho.Width <= 2 ? filho.Width : Math.Max(1, Esc(filho.Width));
                        int nh = filho.Height <= 2 ? filho.Height : Math.Max(1, Esc(filho.Height));
                        filho.Size = new Size(nw, nh);
                    }
                }

                if (filho.Padding != Padding.Empty)
                {
                    var p = filho.Padding;
                    filho.Padding = new Padding(Esc(p.Left), Esc(p.Top), Esc(p.Right), Esc(p.Bottom));
                }

                if (filho is RoundedPanel rp)
                    rp.CornerRadius = Math.Max(2, Esc(rp.CornerRadius));
                else if (filho is ModernButton mb)
                {
                    mb.CornerRadius = Math.Max(2, Esc(mb.CornerRadius));
                    mb.UiScale = fator;
                }
                else if (filho is SidebarNavItem sni)
                    sni.UiScale = fator;
                else if (filho is AnimatedSpinnerControl sp)
                    sp.RingThickness = sp.RingThickness * fator;
                else if (filho is ModernProgressBar mpb)
                    mpb.UiScale = fator;

                EscalarFilhosExplicitamente(filho, fator);
            }
        }

        internal static GraphicsPath CriarPathArredondado(Rectangle rect, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;

            p.AddArc(rect.X, rect.Y, d, d, 180, 90);
            p.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            p.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            p.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    public sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }
    }

    public sealed class RoundedPanel : Panel
    {
        private Color _fillColor = Color.FromArgb(24, 28, 36);

        public int CornerRadius { get; set; } = 10;
        public Color BorderColor { get; set; } = Color.FromArgb(38, 44, 59);
        public Color FillColor
        {
            get => _fillColor;
            set
            {
                _fillColor = value;
                base.BackColor = value;
                Invalidate();
            }
        }
        public int BorderThickness { get; set; } = 1;
        public bool ShowCornerBrackets { get; set; }
        public Color BracketColor { get; set; } = Color.FromArgb(239, 68, 68);
        public bool ShowScanlines { get; set; }

        public RoundedPanel()
        {
            DoubleBuffered = true;
            base.BackColor = _fillColor;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : Color.FromArgb(14, 17, 22);
            using (var clearBrush = new SolidBrush(parentBg))
                g.FillRectangle(clearBrush, ClientRectangle);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = BaseModManagerForm.CriarPathArredondado(rect, CornerRadius))
            using (var brush = new SolidBrush(FillColor))
            using (var pen = new Pen(BorderColor, BorderThickness))
            {
                g.FillPath(brush, p);

                if (ShowScanlines)
                {
                    Region oldClip = g.Clip;
                    g.SetClip(p);
                    using (var scanPen = new Pen(Color.FromArgb(18, 0, 0, 0), 1))
                    {
                        for (int y = 2; y < Height; y += 3)
                            g.DrawLine(scanPen, 0, y, Width, y);
                    }
                    g.Clip = oldClip;
                }

                if (BorderThickness > 0)
                    g.DrawPath(pen, p);
            }

            if (ShowCornerBrackets && Width > 28 && Height > 28)
            {
                int arm = 10;
                using (var bp = new Pen(BracketColor, 2f))
                {
                    g.DrawLines(bp, new[] { new Point(2, 2 + arm), new Point(2, 2), new Point(2 + arm, 2) });
                    g.DrawLines(bp, new[] { new Point(Width - 3 - arm, 2), new Point(Width - 3, 2), new Point(Width - 3, 2 + arm) });
                    g.DrawLines(bp, new[] { new Point(2, Height - 3 - arm), new Point(2, Height - 3), new Point(2 + arm, Height - 3) });
                    g.DrawLines(bp, new[] { new Point(Width - 3 - arm, Height - 3), new Point(Width - 3, Height - 3), new Point(Width - 3, Height - 3 - arm) });
                }
            }
        }
    }

    public sealed class RoundedBadge : Control
    {
        public int CornerRadius { get; set; } = 10;
        public Color FillColor { get; set; } = Color.FromArgb(24, 46, 78);
        public Color BorderColor { get; set; } = Color.FromArgb(59, 130, 246);

        public RoundedBadge()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Segoe UI", 7.75F, FontStyle.Bold);
            ForeColor = Color.FromArgb(147, 197, 253);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : Color.FromArgb(20, 24, 32);
            using (var clearBrush = new SolidBrush(parentBg))
                g.FillRectangle(clearBrush, ClientRectangle);

            var rect = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            int rad = Math.Min(CornerRadius, Math.Max(2, rect.Height / 2));
            using (var p = BaseModManagerForm.CriarPathArredondado(rect, rad))
            using (var fill = new SolidBrush(FillColor))
            using (var pen = new Pen(BorderColor, 1f))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }

            TextRenderer.DrawText(
                g,
                Text ?? "",
                Font,
                ClientRectangle,
                ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class ModernButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public int CornerRadius { get; set; } = 6;
        public Color FillColor { get; set; } = Color.FromArgb(37, 99, 235);
        public Color BorderColor { get; set; } = Color.Transparent;
        public int BorderThickness { get; set; } = 1;
        public Color SubtitleColor { get; set; } = Color.FromArgb(203, 213, 225);
        public bool IsSelected { get; set; }
        public Color SelectedAccentColor { get; set; } = Color.FromArgb(59, 130, 246);
        public bool ShowActiveBadge { get; set; }
        public float UiScale { get; set; } = 1f;

        protected override bool ShowFocusCues => false;

        public ModernButton()
        {
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = false;
            Cursor = Cursors.Hand;
            TextAlign = ContentAlignment.MiddleCenter;
            Padding = Padding.Empty;
            ForeColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { if (Enabled) { _hover = true; Invalidate(); } base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (Enabled && e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) { _hover = false; _pressed = false; } Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color parentBg = Parent != null ? Parent.BackColor : Color.FromArgb(17, 19, 24);
            using (var bgBrush = new SolidBrush(parentBg))
                g.FillRectangle(bgBrush, ClientRectangle);

            Color fill = FillColor;
            Color border = IsSelected ? SelectedAccentColor : BorderColor;
            float borderW = IsSelected ? 2.5f : BorderThickness;
            Color titleColor = ForeColor;
            Color subColor = SubtitleColor;

            if (!Enabled)
            {
                fill = AjustarBrilho(fill, -22);
                titleColor = Color.FromArgb(120, 132, 152);
                subColor = Color.FromArgb(95, 108, 128);
            }
            else if (_pressed)
                fill = AjustarBrilho(fill, -14);
            else if (_hover)
                fill = AjustarBrilho(fill, 14);

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = BaseModManagerForm.CriarPathArredondado(rect, CornerRadius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);

                if (IsSelected)
                {
                    Region clipAntes = g.Clip;
                    g.SetClip(path);
                    using (var stripBrush = new SolidBrush(SelectedAccentColor))
                        g.FillRectangle(stripBrush, 0, 0, Width, 5);
                    g.Clip = clipAntes;
                }

                if (border != Color.Transparent && borderW > 0)
                {
                    using (var pen = new Pen(border, borderW))
                        g.DrawPath(pen, path);
                }
            }

            float sc = UiScale > 0.1f ? UiScale : 1f;

            if (IsSelected && ShowActiveBadge)
            {
                int bw = (int)Math.Round(56 * sc);
                int bh = (int)Math.Round(17 * sc);
                int bx = Width - (int)Math.Round(64 * sc);
                int by = (int)Math.Round(7 * sc);
                var badgeRect = new Rectangle(bx, by, bw, bh);
                using (var bp = BaseModManagerForm.CriarPathArredondado(badgeRect, Math.Max(4, (int)Math.Round(9 * sc))))
                using (var bb = new SolidBrush(SelectedAccentColor))
                using (var bf = new Font("Segoe UI", 7F * sc, FontStyle.Bold))
                {
                    g.FillPath(bb, bp);
                    TextRenderer.DrawText(g, "● ATIVO", bf, badgeRect, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }

            string raw = Text ?? "";
            string[] parts = raw.Split(new[] { '\n' }, 2);
            string titulo = parts[0].Trim();
            string sub = parts.Length > 1 ? parts[1].Trim() : null;

            var flagsBase = TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            if (string.IsNullOrEmpty(sub))
            {
                int inset = Math.Max(2, (int)Math.Ceiling(borderW)) + 4;
                var bounds = new Rectangle(
                    inset,
                    inset,
                    Math.Max(1, Width - inset * 2),
                    Math.Max(1, Height - inset * 2));

                Size medido = TextRenderer.MeasureText(g, titulo, Font, new Size(bounds.Width, int.MaxValue), flagsBase | TextFormatFlags.WordBreak);
                if (medido.Height <= Font.Height + 4)
                {
                    TextRenderer.DrawText(g, titulo, Font, bounds, titleColor,
                        flagsBase | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                else
                {
                    int y = bounds.Top + Math.Max(0, (bounds.Height - medido.Height) / 2);
                    var rectCentro = new Rectangle(bounds.Left, y, bounds.Width, Math.Min(bounds.Height, medido.Height));
                    TextRenderer.DrawText(g, titulo, Font, rectCentro, titleColor, flagsBase | TextFormatFlags.WordBreak);
                }
            }
            else
            {
                int padX = (int)Math.Round(10 * sc);
                int topArea = (IsSelected && ShowActiveBadge) ? (int)Math.Round(24 * sc) : (int)Math.Round(6 * sc);
                int botArea = (int)Math.Round(6 * sc);
                int areaW = Math.Max(10, Width - padX * 2);
                int areaH = Math.Max(10, Height - topArea - botArea);
                int gap = (int)Math.Round(3 * sc);

                using (var subFont = new Font("Segoe UI", 7.5F * sc, FontStyle.Regular))
                {
                    Size szTit = TextRenderer.MeasureText(g, titulo, Font, new Size(areaW, int.MaxValue), flagsBase | TextFormatFlags.SingleLine);
                    Size szSub = TextRenderer.MeasureText(g, sub, subFont, new Size(areaW, int.MaxValue), flagsBase | TextFormatFlags.WordBreak);

                    int totalH = szTit.Height + gap + szSub.Height;
                    int startY = topArea + Math.Max(0, (areaH - totalH) / 2);

                    var titleRect = new Rectangle(padX, startY, areaW, szTit.Height);
                    var subRect = new Rectangle(padX, titleRect.Bottom + gap, areaW, Math.Max(10, Height - (titleRect.Bottom + gap) - botArea));

                    TextRenderer.DrawText(g, titulo, Font, titleRect, titleColor,
                        flagsBase | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    TextRenderer.DrawText(g, sub, subFont, subRect, subColor,
                        flagsBase | TextFormatFlags.Top | TextFormatFlags.WordBreak);
                }
            }
        }

        private static Color AjustarBrilho(Color c, int delta)
        {
            int r = Math.Max(0, Math.Min(255, c.R + delta));
            int g = Math.Max(0, Math.Min(255, c.G + delta));
            int b = Math.Max(0, Math.Min(255, c.B + delta));
            return Color.FromArgb(c.A, r, g, b);
        }
    }

    public sealed class SidebarNavItem : Control
    {
        private bool _hover;
        private bool _active;

        public bool Active
        {
            get => _active;
            set { if (_active != value) { _active = value; Invalidate(); } }
        }

        public Color AccentColor { get; set; } = Color.FromArgb(59, 130, 246);
        public string TagDotText { get; set; } = "";
        public float UiScale { get; set; } = 1f;

        public SidebarNavItem()
        {
            DoubleBuffered = true;
            Size = new Size(184, 38);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { if (Enabled) { _hover = true; Invalidate(); } base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { if (!Enabled) _hover = false; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color bg = Parent != null ? Parent.BackColor : Color.FromArgb(12, 14, 19);
            using (var b = new SolidBrush(bg))
                g.FillRectangle(b, ClientRectangle);

            float sc = UiScale > 0.1f ? UiScale : 1f;
            int padH = (int)Math.Round(10 * sc);
            int padV = Math.Max(2, (int)Math.Round(2 * sc));
            var pill = new Rectangle(padH, padV, Width - padH * 2, Height - padV * 2);

            if (_active)
            {
                using (var p = BaseModManagerForm.CriarPathArredondado(pill, Math.Max(4, (int)Math.Round(7 * sc))))
                using (var fill = new SolidBrush(Color.FromArgb(30, 18, 22)))
                using (var border = new Pen(Color.FromArgb(150, AccentColor), 1))
                {
                    g.FillPath(fill, p);
                    g.DrawPath(border, p);
                }

                int barHPad = (int)Math.Round(9 * sc);
                var bar = new Rectangle(padH, barHPad, Math.Max(3, (int)Math.Round(4 * sc)), Math.Max(8, Height - barHPad * 2));
                using (var bp = BaseModManagerForm.CriarPathArredondado(bar, 2))
                using (var bb = new SolidBrush(AccentColor))
                    g.FillPath(bb, bp);
            }
            else if (_hover && Enabled)
            {
                using (var p = BaseModManagerForm.CriarPathArredondado(pill, Math.Max(4, (int)Math.Round(7 * sc))))
                using (var fill = new SolidBrush(Color.FromArgb(20, 23, 29)))
                    g.FillPath(fill, p);
            }

            int dotX = (int)Math.Round(24 * sc);
            int dotSz = Math.Max(5, (int)Math.Round(7 * sc));
            Color dotColor = !Enabled
                ? Color.FromArgb(60, 72, 92)
                : (_active ? AccentColor : (_hover ? Color.FromArgb(148, 163, 184) : Color.FromArgb(71, 85, 105)));
            using (var dotBrush = new SolidBrush(dotColor))
                g.FillEllipse(dotBrush, dotX, (Height - dotSz) / 2, dotSz, dotSz);

            Color textColor = !Enabled
                ? Color.FromArgb(80, 94, 114)
                : (_active ? Color.FromArgb(248, 250, 252)
                  : (_hover ? Color.FromArgb(226, 232, 240) : Color.FromArgb(148, 163, 184)));

            int textX = (int)Math.Round(40 * sc);
            var textRect = new Rectangle(textX, 0, Width - textX - (int)Math.Round(12 * sc), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // Spinner circular animado GDI+ para deixar óbvio que o app está trabalhando
    public sealed class AnimatedSpinnerControl : Control
    {
        private readonly Timer _timer;
        private float _angle;
        private bool _active;

        public Color RingBackgroundColor { get; set; } = Color.FromArgb(36, 39, 54);
        public Color RingAccentColor { get; set; } = Color.FromArgb(139, 92, 246);
        public float RingThickness { get; set; } = 5.5f;

        public bool Active
        {
            get => _active;
            set
            {
                _active = value;
                if (_active) _timer.Start();
                else _timer.Stop();
                Invalidate();
            }
        }

        public AnimatedSpinnerControl()
        {
            Size = new Size(58, 58);
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            _timer = new Timer { Interval = 33 };
            _timer.Tick += (s, e) =>
            {
                _angle = (_angle + 11f) % 360f;
                Invalidate();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = Parent != null ? Parent.BackColor : Color.FromArgb(24, 28, 36);
            using (var brush = new SolidBrush(bg))
                g.FillRectangle(brush, ClientRectangle);

            float pad = RingThickness + 2f;
            var rect = new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f);

            using (var bgPen = new Pen(RingBackgroundColor, RingThickness))
                g.DrawEllipse(bgPen, rect);

            using (var accentPen = new Pen(RingAccentColor, RingThickness))
            {
                accentPen.StartCap = LineCap.Round;
                accentPen.EndCap = LineCap.Round;
                g.DrawArc(accentPen, rect, _angle, 110f);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // Barra de progresso larga e de alto contraste com % no centro e animação Marquee
    public sealed class ModernProgressBar : Control
    {
        private readonly Timer _marqueeTimer;
        private int _value;
        private bool _marquee;
        private int _marqueeOffset;

        public Color TrackColor { get; set; } = Color.FromArgb(12, 14, 18);
        public Color BorderColor { get; set; } = Color.FromArgb(52, 58, 70);
        public Color FillColor { get; set; } = Color.FromArgb(220, 38, 38);
        public Color FillAccentColor { get; set; } = Color.FromArgb(248, 113, 113);
        public float UiScale { get; set; } = 1f;

        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public bool Marquee
        {
            get => _marquee;
            set
            {
                if (_marquee == value) return;
                _marquee = value;
                if (_marquee) _marqueeTimer.Start();
                else _marqueeTimer.Stop();
                Invalidate();
            }
        }

        public ModernProgressBar()
        {
            Size = new Size(420, 26);
            DoubleBuffered = true;
            Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            _marqueeTimer = new Timer { Interval = 28 };
            _marqueeTimer.Tick += (s, e) =>
            {
                int span = Width + 140;
                _marqueeOffset = (_marqueeOffset + 9) % Math.Max(1, span);
                Invalidate();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color bg = Parent != null ? Parent.BackColor : Color.FromArgb(24, 28, 36);
            using (var clearBrush = new SolidBrush(bg))
                g.FillRectangle(clearBrush, ClientRectangle);

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = BaseModManagerForm.CriarPathArredondado(rect, Math.Max(4, (int)Math.Round(8 * UiScale))))
            {
                using (var trackBrush = new SolidBrush(TrackColor))
                    g.FillPath(trackBrush, path);

                Region oldClip = g.Clip;
                g.SetClip(path);

                if (_marquee)
                {
                    int barW = Math.Max(90, Width / 3);
                    int x = _marqueeOffset - barW;
                    var seg = new Rectangle(x, 0, barW, Height);
                    using (var br = new LinearGradientBrush(seg, FillColor, FillAccentColor, LinearGradientMode.Horizontal))
                        g.FillRectangle(br, seg);
                }
                else if (_value > 0)
                {
                    int fillW = Math.Max(6, (int)Math.Round(Width * (_value / 100.0)));
                    var seg = new Rectangle(0, 0, fillW, Height);
                    using (var br = new LinearGradientBrush(seg, FillColor, FillAccentColor, LinearGradientMode.Horizontal))
                        g.FillRectangle(br, seg);
                }

                g.Clip = oldClip;

                using (var pen = new Pen(BorderColor, 1.2f))
                    g.DrawPath(pen, path);
            }

            string label = _marquee ? "PROCESSANDO — AGUARDE..." : $"{_value}%";
            TextRenderer.DrawText(g, label, Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _marqueeTimer.Stop();
                _marqueeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public enum SemibotMood
    {
        Normal,
        Busy,
        Success,
        Alert
    }

    // Cabeça vetorial do personagem do R.E.P.O. (Semibot) em GDI+ leve (segue o cursor, respira e reage ao humor)
    public sealed class RepoSemibotControl : Control
    {
        private readonly Timer _animTimer;
        private bool _blinking;
        private bool _hover;
        private int _tickCount;
        private int _nextBlinkTick = 55;
        private int _blinkEndTick;
        private float _lookX;
        private float _lookY;
        private float _targetLookX;
        private float _targetLookY;

        public Color BodyTopColor { get; set; } = Color.FromArgb(248, 113, 113);
        public Color BodyBottomColor { get; set; } = Color.FromArgb(153, 27, 27);
        public Color RingAccentColor { get; set; } = Color.FromArgb(239, 68, 68);
        public bool ShowAdminCrown { get; set; }
        public bool IsBusy { get; set; }
        public SemibotMood Mood { get; set; } = SemibotMood.Normal;

        public RepoSemibotControl()
        {
            DoubleBuffered = true;
            Size = new Size(80, 72);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);

            _animTimer = new Timer { Interval = 55 };
            _animTimer.Tick += OnAnimTick;
            _animTimer.Start();
        }

        public void TriggerBlink()
        {
            _blinking = true;
            _blinkEndTick = _tickCount + 3;
            Invalidate();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (!Visible || IsDisposed) return;
            _tickCount++;

            if (_blinking && _tickCount >= _blinkEndTick)
            {
                _blinking = false;
                _nextBlinkTick = _tickCount + (IsBusy ? 28 : 65);
            }
            else if (!_blinking && _tickCount >= _nextBlinkTick)
            {
                _blinking = true;
                _blinkEndTick = _tickCount + 3;
            }

            // Rastreia suavemente a posição do mouse na janela
            try
            {
                if (IsHandleCreated)
                {
                    Point pt = PointToClient(Cursor.Position);
                    float dx = (pt.X - Width * 0.5f) / 140f;
                    float dy = (pt.Y - Height * 0.5f) / 140f;
                    _targetLookX = Math.Max(-1f, Math.Min(1f, dx));
                    _targetLookY = Math.Max(-1f, Math.Min(1f, dy));
                }
            }
            catch { }

            if (IsBusy || Mood == SemibotMood.Busy)
            {
                _targetLookX = (float)Math.Sin(_tickCount * 0.25) * 0.9f;
                _targetLookY = -0.15f;
            }

            _lookX += (_targetLookX - _lookX) * 0.28f;
            _lookY += (_targetLookY - _lookY) * 0.28f;

            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                TriggerBlink();
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = Parent != null ? Parent.BackColor : Color.FromArgb(14, 17, 22);
            using (var clearBrush = new SolidBrush(bg))
                g.FillRectangle(clearBrush, ClientRectangle);

            float w = Width;
            float h = Height;
            float bob = (float)Math.Sin(_tickCount * 0.12) * 1.4f;
            float cx = w * 0.5f;
            float cy = h * 0.54f + bob;
            float unit = Math.Min(w, h);

            Color ringCol = Mood == SemibotMood.Alert
                ? Color.FromArgb(244, 63, 94)
                : (Mood == SemibotMood.Success ? Color.FromArgb(16, 185, 129) : RingAccentColor);

            // 1. Halo circular discreto + arco tático segmentado
            float ringR = unit * 0.45f;
            var ringRect = new RectangleF(cx - ringR, h * 0.54f - ringR, ringR * 2f, ringR * 2f);
            using (var glowBrush = new SolidBrush(Color.FromArgb(_hover ? 40 : 24, ringCol)))
                g.FillEllipse(glowBrush, ringRect);

            float spin = (IsBusy || Mood == SemibotMood.Busy) ? (_tickCount * 9f) % 360f : 0f;
            using (var ringPen = new Pen(Color.FromArgb(_hover ? 190 : 120, ringCol), Math.Max(1.2f, unit * 0.022f)))
            {
                g.DrawArc(ringPen, ringRect, -145f + spin, 110f);
                g.DrawArc(ringPen, ringRect, 35f + spin, 110f);
            }

            // 2. Pescoço metálico pequeno na base
            float neckW = unit * 0.24f;
            float neckH = unit * 0.10f;
            var neckRect = new RectangleF(cx - neckW * 0.5f, cy + unit * 0.29f, neckW, neckH);
            using (var neckBrush = new SolidBrush(Color.FromArgb(46, 54, 68)))
                g.FillRectangle(neckBrush, neckRect);

            // 3. Parafusos laterais da articulação da mandíbula
            float boltR = unit * 0.055f;
            float jawY = cy + unit * 0.14f;
            float headW = unit * 0.62f;
            using (var boltBrush = new SolidBrush(Color.FromArgb(62, 72, 90)))
            {
                g.FillEllipse(boltBrush, cx - headW * 0.5f - boltR * 0.6f, jawY - boltR, boltR * 2f, boltR * 2f);
                g.FillEllipse(boltBrush, cx + headW * 0.5f - boltR * 1.4f, jawY - boltR, boltR * 2f, boltR * 2f);
            }

            // 4. Cabeça principal (cápsula superior + mandíbula inferior do Semibot)
            float headTop = cy - unit * 0.34f;
            float upperH = unit * 0.48f;
            float lowerH = unit * 0.17f;
            float jawOpen = Mood == SemibotMood.Alert ? unit * 0.03f : (Mood == SemibotMood.Success ? unit * 0.015f : 0f);

            var upperRect = new Rectangle((int)Math.Round(cx - headW * 0.5f), (int)Math.Round(headTop), (int)Math.Round(headW), (int)Math.Round(upperH));
            var lowerRect = new Rectangle((int)Math.Round(cx - headW * 0.44f), (int)Math.Round(jawY + unit * 0.035f + jawOpen), (int)Math.Round(headW * 0.88f), (int)Math.Round(lowerH));

            // Fenda escura da boca entre crânio e mandíbula
            using (var mouthBrush = new SolidBrush(Color.FromArgb(14, 17, 22)))
                g.FillRectangle(mouthBrush, cx - headW * 0.46f, jawY - unit * 0.01f, headW * 0.92f, unit * 0.07f + jawOpen);

            using (var upperPath = BaseModManagerForm.CriarPathArredondado(upperRect, Math.Max(6, (int)(unit * 0.18f))))
            using (var lowerPath = BaseModManagerForm.CriarPathArredondado(lowerRect, Math.Max(4, (int)(unit * 0.08f))))
            using (var bodyGrad = new LinearGradientBrush(
                new RectangleF(upperRect.X, upperRect.Y, upperRect.Width, upperH + lowerH + 6),
                BodyTopColor,
                BodyBottomColor,
                LinearGradientMode.ForwardDiagonal))
            using (var outlinePen = new Pen(Color.FromArgb(20, 24, 32), Math.Max(1.4f, unit * 0.025f)))
            {
                g.FillPath(bodyGrad, lowerPath);
                g.DrawPath(outlinePen, lowerPath);

                g.FillPath(bodyGrad, upperPath);
                g.DrawPath(outlinePen, upperPath);

                using (var sheenBrush = new SolidBrush(Color.FromArgb(48, 255, 255, 255)))
                    g.FillEllipse(sheenBrush, upperRect.X + headW * 0.14f, upperRect.Y + upperH * 0.10f, headW * 0.28f, upperH * 0.16f);
            }

            // 5. Indicador discreto de ADM no topo da cabeça (mini antena/LED dourado)
            if (ShowAdminCrown)
            {
                float ledR = unit * 0.055f;
                using (var stemPen = new Pen(Color.FromArgb(251, 191, 36), Math.Max(1.4f, unit * 0.025f)))
                    g.DrawLine(stemPen, cx, headTop, cx, headTop - unit * 0.08f);
                using (var ledBrush = new SolidBrush(Color.FromArgb(253, 224, 71)))
                    g.FillEllipse(ledBrush, cx - ledR, headTop - unit * 0.08f - ledR * 1.4f, ledR * 2f, ledR * 2f);
            }

            // 6. Olhos grandes característicos do R.E.P.O.
            float eyeY = headTop + upperH * 0.54f;
            float eyeSpacing = headW * 0.25f;
            float eyeRLeft = unit * (_hover ? 0.115f : 0.105f);
            float eyeRRight = unit * (_hover ? 0.122f : 0.112f);

            DrawEye(g, cx - eyeSpacing, eyeY, eyeRLeft, unit, isLeft: true);
            DrawEye(g, cx + eyeSpacing, eyeY, eyeRRight, unit, isLeft: false);
        }

        private void DrawEye(Graphics g, float ex, float ey, float radius, float unit, bool isLeft)
        {
            if (_blinking)
            {
                using (var lidPen = new Pen(Color.FromArgb(18, 22, 30), Math.Max(2f, unit * 0.036f)))
                {
                    lidPen.StartCap = LineCap.Round;
                    lidPen.EndCap = LineCap.Round;
                    g.DrawLine(lidPen, ex - radius * 0.85f, ey, ex + radius * 0.85f, ey);
                }
                return;
            }

            if (Mood == SemibotMood.Success)
            {
                // Olhos felizes em arco ^ ^
                using (var happyPen = new Pen(Color.FromArgb(18, 22, 30), Math.Max(2.2f, unit * 0.04f)))
                {
                    happyPen.StartCap = LineCap.Round;
                    happyPen.EndCap = LineCap.Round;
                    g.DrawArc(happyPen, ex - radius * 0.75f, ey - radius * 0.45f, radius * 1.5f, radius * 1.2f, 200f, 140f);
                }
                return;
            }

            var eyeRect = new RectangleF(ex - radius, ey - radius, radius * 2f, radius * 2f);
            using (var whiteBrush = new SolidBrush(Color.FromArgb(246, 248, 252)))
            using (var rimPen = new Pen(Color.FromArgb(24, 28, 36), Math.Max(1.2f, unit * 0.022f)))
            {
                g.FillEllipse(whiteBrush, eyeRect);
                g.DrawEllipse(rimPen, eyeRect);
            }

            float pupilR = radius * (Mood == SemibotMood.Alert ? 0.36f : 0.46f);
            float px = ex + (_lookX * radius * 0.36f);
            float py = ey + (_lookY * radius * 0.32f);
            using (var pupilBrush = new SolidBrush(Color.FromArgb(14, 16, 22)))
                g.FillEllipse(pupilBrush, px - pupilR, py - pupilR, pupilR * 2f, pupilR * 2f);

            float glintR = pupilR * 0.34f;
            using (var glintBrush = new SolidBrush(Color.White))
                g.FillEllipse(glintBrush, px - pupilR * 0.45f, py - pupilR * 0.55f, glintR * 2f, glintR * 2f);

            // Sobrancelha inclinada no modo Alert
            if (Mood == SemibotMood.Alert)
            {
                using (var browPen = new Pen(Color.FromArgb(24, 28, 36), Math.Max(1.8f, unit * 0.032f)))
                {
                    browPen.StartCap = LineCap.Round;
                    browPen.EndCap = LineCap.Round;
                    if (isLeft)
                        g.DrawLine(browPen, ex - radius * 0.8f, ey - radius * 0.85f, ex + radius * 0.75f, ey - radius * 0.45f);
                    else
                        g.DrawLine(browPen, ex - radius * 0.75f, ey - radius * 0.45f, ex + radius * 0.8f, ey - radius * 0.85f);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Stop();
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
