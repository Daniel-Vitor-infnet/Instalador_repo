using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Windows.Forms;

namespace RepoModManager
{
    public abstract class BaseModManagerForm : Form
    {
        public readonly ModManagerController Controller;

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

            Shown += async (s, e) =>
            {
                RecarregarHistoricoLogs();
                AplicarEstado(Controller.ObterSnapshot());
                await Controller.InicializarSeNecessarioAsync(this);
            };
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (Controller != null &&
                Controller.EstaOcupado &&
                !Controller.EncerrandoParaUpdate &&
                e.CloseReason == CloseReason.UserClosing)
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
            string op = Controller?.ObterSnapshot()?.TituloOperacao;
            if (string.IsNullOrWhiteSpace(op)) op = "uma operação nos mods";

            MessageBox.Show(
                this,
                $"AGUARDE! O instalador está executando:\n\"{op}\"\n\nNão feche o programa agora para evitar corromper os arquivos de mod.",
                "Operação em andamento — Não feche!",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Controller.EstadoAtualizado -= OnEstadoController;
            Controller.LogRecebido -= OnLogController;
            Controller.ProgressoAlterado -= OnProgressoController;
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

    public sealed class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; } = 10;
        public Color BorderColor { get; set; } = Color.FromArgb(38, 44, 59);
        public Color FillColor { get; set; } = Color.FromArgb(24, 28, 36);
        public int BorderThickness { get; set; } = 1;

        public RoundedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = BaseModManagerForm.CriarPathArredondado(rect, CornerRadius))
            using (var brush = new SolidBrush(FillColor))
            using (var pen = new Pen(BorderColor, BorderThickness))
            {
                e.Graphics.FillPath(brush, p);
                if (BorderThickness > 0) e.Graphics.DrawPath(pen, p);
            }
        }
    }

    public sealed class ModernButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public int CornerRadius { get; set; } = 8;
        public Color FillColor { get; set; } = Color.FromArgb(37, 99, 235);
        public Color BorderColor { get; set; } = Color.Transparent;
        public int BorderThickness { get; set; } = 1;
        public Color SubtitleColor { get; set; } = Color.FromArgb(203, 213, 225);
        public bool IsSelected { get; set; }
        public Color SelectedAccentColor { get; set; } = Color.FromArgb(59, 130, 246);
        public bool ShowActiveBadge { get; set; }

        protected override bool ShowFocusCues => false;

        public ModernButton()
        {
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = false;
            Cursor = Cursors.Hand;
            ForeColor = Color.FromArgb(241, 245, 249);
            Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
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

            if (IsSelected && ShowActiveBadge)
            {
                var badgeRect = new Rectangle(Width - 68, 9, 58, 18);
                using (var bp = BaseModManagerForm.CriarPathArredondado(badgeRect, 9))
                using (var bb = new SolidBrush(SelectedAccentColor))
                using (var bf = new Font("Segoe UI", 7F, FontStyle.Bold))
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

            if (string.IsNullOrEmpty(sub))
            {
                var textRect = new Rectangle(10, 2, Width - 20, Height - 4);
                TextRenderer.DrawText(g, titulo, Font, textRect, titleColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                int topPad = (IsSelected && ShowActiveBadge) ? 20 : 8;
                var titleRect = new Rectangle(10, topPad, Width - 20, (Height - topPad) / 2);
                var subRect = new Rectangle(10, titleRect.Bottom - 2, Width - 20, Height - titleRect.Bottom - 4);

                TextRenderer.DrawText(g, titulo, Font, titleRect, titleColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis);

                using (var subFont = new Font("Segoe UI", 7.75F, FontStyle.Regular))
                {
                    TextRenderer.DrawText(g, sub, subFont, subRect, subColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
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

        public SidebarNavItem()
        {
            DoubleBuffered = true;
            Size = new Size(184, 38);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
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

            var pill = new Rectangle(10, 2, Width - 20, Height - 4);

            if (_active)
            {
                using (var p = BaseModManagerForm.CriarPathArredondado(pill, 7))
                using (var fill = new SolidBrush(Color.FromArgb(26, 33, 48)))
                using (var border = new Pen(Color.FromArgb(44, 58, 86), 1))
                {
                    g.FillPath(fill, p);
                    g.DrawPath(border, p);
                }

                var bar = new Rectangle(10, 9, 4, Height - 18);
                using (var bp = BaseModManagerForm.CriarPathArredondado(bar, 2))
                using (var bb = new SolidBrush(AccentColor))
                    g.FillPath(bb, bp);
            }
            else if (_hover && Enabled)
            {
                using (var p = BaseModManagerForm.CriarPathArredondado(pill, 7))
                using (var fill = new SolidBrush(Color.FromArgb(20, 24, 34)))
                    g.FillPath(fill, p);
            }

            Color dotColor = !Enabled
                ? Color.FromArgb(60, 72, 92)
                : (_active ? AccentColor : (_hover ? Color.FromArgb(148, 163, 184) : Color.FromArgb(71, 85, 105)));
            using (var dotBrush = new SolidBrush(dotColor))
                g.FillEllipse(dotBrush, 24, (Height - 7) / 2, 7, 7);

            Color textColor = !Enabled
                ? Color.FromArgb(80, 94, 114)
                : (_active ? Color.FromArgb(248, 250, 252)
                  : (_hover ? Color.FromArgb(226, 232, 240) : Color.FromArgb(148, 163, 184)));

            var textRect = new Rectangle(40, 0, Width - 52, Height);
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

        public Color RingBackgroundColor { get; set; } = Color.FromArgb(38, 46, 64);
        public Color RingAccentColor { get; set; } = Color.FromArgb(59, 130, 246);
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

        public Color TrackColor { get; set; } = Color.FromArgb(15, 19, 28);
        public Color BorderColor { get; set; } = Color.FromArgb(52, 64, 88);
        public Color FillColor { get; set; } = Color.FromArgb(37, 99, 235);
        public Color FillAccentColor { get; set; } = Color.FromArgb(14, 165, 233);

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
            using (var path = BaseModManagerForm.CriarPathArredondado(rect, 8))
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
}
