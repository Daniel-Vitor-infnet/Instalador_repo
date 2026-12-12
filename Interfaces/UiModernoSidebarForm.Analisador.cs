using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed partial class UiModernoSidebarForm
    {

#if !STORE_BUILD
        private async Task CarregarLogPorUrlAsync()
        {
            string url = (txtLogUrl.Text ?? "").Trim();
            if (string.IsNullOrEmpty(url))
            {
                MostrarAvisoSimplesInterno("Link vazio", "Cole o link do log (mclo.gs, paste.rs ou dpaste.com) no campo ao lado.", false);
                return;
            }

            lblLogResumo.Text = "Baixando e analisando log remoto...";
            var res = await LogUploadService.BaixarLogDeUrlAsync(url);
            if (!res.Sucesso)
            {
                lblLogResumo.Text = "Erro: " + res.Erro;
                MostrarAvisoSimplesInterno("Não foi possível abrir o log", res.Erro, false);
                return;
            }

            await ProcessarTextoAnalisadorAsync(res.Conteudo, res.Origem);
        }

        private async Task CarregarLogLocalAnalisadorAsync()
        {
            lblLogResumo.Text = "Lendo log local do R.E.P.O....";
            var res = await LogUploadService.LerLogLocalParaAnaliseAsync(Controller.ObterSnapshotRapido().PastaJogo);
            if (!res.Sucesso)
            {
                lblLogResumo.Text = "Erro: " + res.Erro;
                MostrarAvisoSimplesInterno("Log local não encontrado", res.Erro, false);
                return;
            }

            await ProcessarTextoAnalisadorAsync(res.Conteudo, res.Origem);
        }

        private async Task ProcessarTextoAnalisadorAsync(string conteudo, string origem)
        {
            _origemAnalise = origem;

            var parsed = await Task.Run(() =>
            {
                var lista = new List<LinhaAnalisada>();
                var contagemMods = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                string[] linhas = conteudo.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

                foreach (string raw in linhas)
                {
                    if (raw.Length == 0) continue;

                    string nivel = "Outro";
                    string mod = "";
                    Match m = RegexLinhaBep.Match(raw);
                    if (m.Success)
                    {
                        string lv = m.Groups[1].Value;
                        if (lv.Equals("Fatal", StringComparison.OrdinalIgnoreCase) || lv.Equals("Error", StringComparison.OrdinalIgnoreCase))
                            nivel = "Error";
                        else if (lv.Equals("Warning", StringComparison.OrdinalIgnoreCase))
                            nivel = "Warning";
                        else if (lv.Equals("Debug", StringComparison.OrdinalIgnoreCase))
                            nivel = "Debug";
                        else if (lv.Equals("Message", StringComparison.OrdinalIgnoreCase))
                            nivel = "Message";
                        else
                            nivel = "Info";

                        mod = m.Groups[2].Value.Trim();
                        if (!string.IsNullOrEmpty(mod))
                            contagemMods[mod] = contagemMods.TryGetValue(mod, out int c) ? c + 1 : 1;
                    }
                    else if (raw.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        nivel = "Error";
                    }

                    bool ehBoot = raw.IndexOf("Loading [", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  raw.IndexOf("Preloader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  raw.IndexOf("Chainloader", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool ehRede = mod.Equals("CheckLib", StringComparison.OrdinalIgnoreCase) ||
                                  mod.Equals("NoobCheck", StringComparison.OrdinalIgnoreCase) ||
                                  mod.Equals("NetworkSync", StringComparison.OrdinalIgnoreCase) ||
                                  mod.Equals("Lobby Guard", StringComparison.OrdinalIgnoreCase) ||
                                  raw.IndexOf("Photon", StringComparison.OrdinalIgnoreCase) >= 0;

                    lista.Add(new LinhaAnalisada
                    {
                        Texto = raw,
                        Nivel = nivel,
                        Mod = mod,
                        EhBootMod = ehBoot,
                        EhRede = ehRede
                    });
                }

                return Tuple.Create(lista, contagemMods);
            });

            _linhasAnalisadas = parsed.Item1;

            _preenchendoFiltros = true;
            try
            {
                cmbLogMod.Items.Clear();
                cmbLogMod.Items.Add("Todos os mods");
                foreach (var kv in parsed.Item2.OrderByDescending(k => k.Value))
                    cmbLogMod.Items.Add($"{kv.Key} ({kv.Value})");
                cmbLogMod.SelectedIndex = 0;
                cmbLogNivel.SelectedIndex = 0;
                txtLogBusca.Text = "";
            }
            finally { _preenchendoFiltros = false; }

            AplicarFiltrosAnalisador();
        }

        private void AplicarFiltrosAnalisador()
        {
            if (_linhasAnalisadas.Count == 0)
            {
                rtbAnalisador.Clear();
                return;
            }

            int idxNivel = cmbLogNivel.SelectedIndex;
            string modSel = cmbLogMod.SelectedIndex > 0 ? cmbLogMod.SelectedItem.ToString() : null;
            if (!string.IsNullOrEmpty(modSel))
            {
                int p = modSel.LastIndexOf(" (", StringComparison.Ordinal);
                if (p > 0) modSel = modSel.Substring(0, p);
            }
            string busca = (txtLogBusca.Text ?? "").Trim();

            var filtradas = new List<LinhaAnalisada>();
            int erros = 0, avisos = 0, plugins = 0;

            foreach (var l in _linhasAnalisadas)
            {
                if (l.Nivel == "Error") erros++;
                else if (l.Nivel == "Warning") avisos++;
                if (l.Texto.IndexOf("] Loading [", StringComparison.OrdinalIgnoreCase) >= 0) plugins++;

                if (idxNivel == 1 && l.Nivel != "Error") continue;
                if (idxNivel == 2 && l.Nivel != "Warning") continue;
                if (idxNivel == 3 && l.Nivel != "Error" && l.Nivel != "Warning") continue;
                if (idxNivel == 4 && !l.EhBootMod) continue;
                if (idxNivel == 5 && !l.EhRede) continue;

                if (!string.IsNullOrEmpty(modSel) && !string.Equals(l.Mod, modSel, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (busca.Length > 0 && l.Texto.IndexOf(busca, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                filtradas.Add(l);
            }

            _linhasFiltradas = filtradas;
            lblLogResumo.Text = $"{_origemAnalise}  •  Exibindo {filtradas.Count}/{_linhasAnalisadas.Count} linhas  |  Erros: {erros}  |  Avisos: {avisos}  |  Plugins: {plugins}";

            rtbAnalisador.Rtf = MontarRtfColorido(filtradas);
        }

        private void CopiarLogFiltrado()
        {
            if (_linhasFiltradas.Count == 0)
            {
                MostrarAvisoSimplesInterno("Nada para copiar", "Nenhuma linha carregada no filtro atual para copiar.", false);
                return;
            }

            try
            {
                var sb = new StringBuilder();
                foreach (var l in _linhasFiltradas)
                    sb.AppendLine(l.Texto);
                Clipboard.SetText(sb.ToString());
                MostrarAvisoSimplesInterno("Copiado", $"{_linhasFiltradas.Count} linha(s) filtrada(s) copiada(s) para o Ctrl+V!", true);
            }
            catch (Exception ex)
            {
                MostrarAvisoSimplesInterno("Erro", "Falha ao copiar: " + ex.Message, false);
            }
        }

        private static string MontarRtfColorido(List<LinhaAnalisada> linhas)
        {
            var sb = new StringBuilder(linhas.Count * 96 + 256);
            sb.Append(@"{\rtf1\ansi\deff0{\fonttbl{\f0 Consolas;}}");
            sb.Append(@"{\colortbl;\red226\green232\blue240;\red248\green113\blue113;\red251\green191\blue36;\red56\green189\blue248;\red148\green163\blue184;}");
            sb.Append(@"\f0\fs17 ");

            int max = Math.Min(linhas.Count, 8000);
            for (int i = 0; i < max; i++)
            {
                var l = linhas[i];
                int cor = l.Nivel == "Error" ? 2
                    : (l.Nivel == "Warning" ? 3
                    : (l.Nivel == "Message" ? 4
                    : (l.Nivel == "Debug" ? 5 : 1)));

                sb.Append(@"\cf").Append(cor).Append(' ');
                AppendRtfEscaped(sb, l.Texto);
                sb.Append(@"\par ");
            }

            if (linhas.Count > max)
            {
                sb.Append(@"\cf3 ... exibindo primeiras ").Append(max).Append(" de ").Append(linhas.Count)
                  .Append(@" linhas. Use os filtros ou a busca acima para refinar.\par ");
            }

            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendRtfEscaped(StringBuilder sb, string text)
        {
            foreach (char ch in text)
            {
                if (ch == '\\') sb.Append(@"\\");
                else if (ch == '{') sb.Append(@"\{");
                else if (ch == '}') sb.Append(@"\}");
                else if (ch == '\r') continue;
                else if (ch == '\n') sb.Append(@"\par ");
                else if (ch > 127) sb.Append(@"\u").Append((short)ch).Append('?');
                else sb.Append(ch);
            }
        }
#endif

    }
}
