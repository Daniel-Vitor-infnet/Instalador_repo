using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepoModManager
{
    internal static class DialogThemeHelper
    {
        public static readonly Color BgWindow = Color.FromArgb(11, 14, 19);
        public static readonly Color BgHeader = Color.FromArgb(18, 22, 30);
        public static readonly Color BgCard = Color.FromArgb(19, 24, 33);
        public static readonly Color BgInput = Color.FromArgb(13, 16, 22);
        public static readonly Color BorderCard = Color.FromArgb(44, 53, 70);
        public static readonly Color TextPrimary = Color.FromArgb(242, 244, 248);
        public static readonly Color TextSecondary = Color.FromArgb(158, 168, 184);

        public static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
        public static readonly Color AccentBlue = Color.FromArgb(56, 189, 248);
        public static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);
        public static readonly Color AccentRed = Color.FromArgb(239, 68, 68);
        public static readonly Color AccentCrimson = Color.FromArgb(225, 29, 72);

        public static readonly Color FillDarkGreen = Color.FromArgb(15, 42, 28);
        public static readonly Color FillDarkBlue = Color.FromArgb(16, 33, 50);
        public static readonly Color FillDarkAmber = Color.FromArgb(36, 28, 16);
        public static readonly Color FillDarkCrimson = Color.FromArgb(42, 18, 24);
        public static readonly Color FillNeutral = Color.FromArgb(24, 29, 38);

        public static void AplicarTemaForm(Form form, string titulo, Size clientSize)
        {
            form.Text = titulo;
            form.ClientSize = clientSize;
            form.StartPosition = FormStartPosition.CenterParent;
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.MaximizeBox = false;
            form.MinimizeBox = false;
            form.BackColor = BgWindow;
            form.ForeColor = TextPrimary;
            form.Font = new Font("Segoe UI", 9F);
        }

        public static Panel CriarCabecalho(int width, int height, string titulo, string subtitulo, Color corFaixa)
        {
            var topo = new Panel { Location = new Point(0, 0), Size = new Size(width, height), BackColor = BgHeader };
            topo.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 2, BackColor = corFaixa });
            topo.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = BorderCard });

            topo.Controls.Add(new Label
            {
                Location = new Point(16, 10),
                Size = new Size(width - 32, 22),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                BackColor = Color.Transparent,
                AutoEllipsis = true,
                Text = titulo
            });

            if (!string.IsNullOrEmpty(subtitulo))
            {
                topo.Controls.Add(new Label
                {
                    Location = new Point(16, 35),
                    Size = new Size(width - 32, 18),
                    ForeColor = TextSecondary,
                    Font = new Font("Segoe UI", 8.25F),
                    BackColor = Color.Transparent,
                    AutoEllipsis = true,
                    Text = subtitulo
                });
            }

            return topo;
        }

        public static DataGridView CriarGrid(Point loc, Size sz, bool readOnly)
        {
            var g = new DataGridView
            {
                Location = loc,
                Size = sz,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = readOnly,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                BackgroundColor = BgCard,
                GridColor = Color.FromArgb(36, 43, 56),
                BorderStyle = BorderStyle.FixedSingle,
                EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(24, 30, 40);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(226, 232, 240);
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.25F, FontStyle.Bold);
            g.DefaultCellStyle.BackColor = BgCard;
            g.DefaultCellStyle.ForeColor = Color.FromArgb(236, 240, 246);
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 46, 70);
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.RowTemplate.Height = 26;
            return g;
        }

        public static ModernButton CriarBotao(string texto, Point loc, Size sz, Color fill, Color border, float fontSize = 8.25F)
        {
            return new ModernButton
            {
                Text = texto,
                Location = loc,
                Size = sz,
                FillColor = fill,
                BorderColor = border,
                Font = new Font("Segoe UI", fontSize, FontStyle.Bold)
            };
        }
    }
}
