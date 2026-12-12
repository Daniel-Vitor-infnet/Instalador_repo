using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RepoModManager
{
    public sealed partial class UiModernoSidebarForm
    {
        // ============================================================
        // ABA "TODOS OS MODS" — ARQUIVOS CARREGÁVEIS + THUNDERSTORE HÍBRIDO
        // ============================================================
        private async Task ExecutarAtualizacaoCompletaModsAsync(bool forcar)
        {
            if (_atualizandoCatalogoUi) return;
            if (!forcar && _catalogoAutoJaRodouNaSessao) return;

            var snap = Controller.ObterSnapshotRapido();
            if (!snap.PastaOk)
            {
                RecarregarListaModsUi();
                return;
            }

            _atualizandoCatalogoUi = true;
            _catalogoAutoJaRodouNaSessao = true;

            if (forcar)
                RecarregarListaModsUi();

            if (btnModsAtualizar != null)
            {
                btnModsAtualizar.Enabled = false;
                btnModsAtualizar.Text = "↻ Atualizando...";
                btnModsAtualizar.Invalidate();
            }
            if (lblModsSyncStatus != null)
            {
                lblModsSyncStatus.ForeColor = AccentBlue;
                lblModsSyncStatus.Text = forcar ? "↻ Atualizando catálogo Thunderstore..." : "↻ Verificando novos mods...";
            }

            try
            {
                var res = await Controller.SincronizarCatalogoModsAsync(
                    aoStatus: msg =>
                    {
                        if (!IsDisposed && IsHandleCreated && lblModsSyncStatus != null)
                        {
                            try { BeginInvoke(new Action(() => { if (!IsDisposed && lblModsSyncStatus != null) lblModsSyncStatus.Text = "↻ " + msg; })); }
                            catch { }
                        }
                    },
                    silencioso: !forcar,
                    forcar: forcar);

                if (!IsDisposed)
                {
                    string selAntes = ObterModSelecionadoAtual()?.ChaveId;
                    RecarregarListaModsUi();
                    if (!string.IsNullOrEmpty(selAntes))
                        AplicarFiltroModsUi(selAntes);

                    if (lblModsSyncStatus != null)
                    {
                        if (res.Sucesso && res.UsouCacheSemRede)
                        {
                            lblModsSyncStatus.ForeColor = AccentEmerald;
                            lblModsSyncStatus.Text = "✓ Cache em dia (0 rede)";
                        }
                        else if (res.Sucesso)
                        {
                            lblModsSyncStatus.ForeColor = AccentEmerald;
                            lblModsSyncStatus.Text = $"✓ Thunderstore OK ({res.TotalEncontradosThunderstore} mods)";
                        }
                        else
                        {
                            lblModsSyncStatus.ForeColor = AccentAmber;
                            lblModsSyncStatus.Text = "⚠ Modo offline (cache local)";
                        }
                    }
                }
            }
            finally
            {
                _atualizandoCatalogoUi = false;
                if (!IsDisposed && btnModsAtualizar != null)
                {
                    btnModsAtualizar.Enabled = !Controller.EstaOcupado;
                    btnModsAtualizar.Text = "↻  Atualizar";
                    btnModsAtualizar.Invalidate();
                }
            }
        }

        private void AjustarLarguraBotoesDetalheMod()
        {
            if (cardModDetalhe == null || btnModToggleAtivo == null || btnModTogglePublico == null) return;
            int padX = btnModThunderstore != null ? btnModThunderstore.Left : Math.Max(10, (int)Math.Round(14 * EscalaAtualUi));
            int largTotal = Math.Max(120, cardModDetalhe.ClientSize.Width - padX * 2);
            if (btnModThunderstore != null)
                btnModThunderstore.Width = largTotal;

            if (Controller != null && Controller.ModoAdmin)
            {
                int gap = Math.Max(6, (int)Math.Round(8 * EscalaAtualUi));
                int w1 = (largTotal - gap) / 2;
                int w2 = largTotal - w1 - gap;
                btnModToggleAtivo.SetBounds(padX, btnModToggleAtivo.Top, w1, btnModToggleAtivo.Height);
                btnModTogglePublico.SetBounds(padX + w1 + gap, btnModTogglePublico.Top, w2, btnModTogglePublico.Height);
                btnModTogglePublico.Visible = true;
            }
            else
            {
                btnModTogglePublico.Visible = false;
                btnModToggleAtivo.SetBounds(padX, btnModToggleAtivo.Top, largTotal, btnModToggleAtivo.Height);
            }
        }

        private void RecarregarListaModsUi()
        {
            if (gridMods == null) return;
            _todosMods = Controller.ListarTodosMods(out bool pastaValida);
            var snap = Controller.ObterSnapshotRapido();

            gridMods.Columns["colPublico"].Visible = snap.ModoAdmin;
            AjustarLarguraBotoesDetalheMod();

            if (!pastaValida)
            {
                _modsPorLinhaGrid.Clear();
                gridMods.Rows.Clear();
                lblModsContagem.Text = "Selecione a pasta do jogo ou habilite o ModPack primeiro.";
                if (lblModsSyncStatus != null) lblModsSyncStatus.Text = "";
                LimparDetalhesMod();
                return;
            }

            AplicarFiltroModsUi();
        }

        private static string RotuloCurtoModoPublico(ModoPublicoMod m)
        {
            if (m == ModoPublicoMod.SomentePublico) return "SÓ PÚB";
            if (m == ModoPublicoMod.Publico) return "PÚB ✓";
            return "—";
        }

        private void AplicarFiltroModsUi(string preservarChaveId = null)
        {
            if (gridMods == null) return;
            string chaveAntes = preservarChaveId ?? ObterModSelecionadoAtual()?.ChaveId;
            string busca = (txtModsBusca.Text ?? "").Trim();
            int filtroIdx = cmbModsFiltro.SelectedIndex;

            bool PassaFiltro(ModItemInfo m)
            {
                if (filtroIdx == 1 && m.Origem != ModOrigem.Oficial) return false;
                if (filtroIdx == 2 && m.Origem != ModOrigem.Extra) return false;
                if (filtroIdx == 3 && !m.Ativo) return false;
                if (filtroIdx == 4 && m.Ativo) return false;
                if (filtroIdx == 5 && !m.EhProtegidoNoob) return false;
                if (filtroIdx == 6 && m.EhBundle) return false;
                if (filtroIdx == 7 && !m.EhBundle) return false;

                if (busca.Length == 0) return true;
                return m.NomeExibicao.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                       m.Autor.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                       m.EntradaDisco.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                       m.CaminhoRelativoSecao.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                       m.Guid.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0 ||
                       m.Descricao.IndexOf(busca, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            var oficiais = _todosMods.Where(m => m.Origem == ModOrigem.Oficial && PassaFiltro(m)).ToList();
            var extras = _todosMods.Where(m => m.Origem == ModOrigem.Extra && PassaFiltro(m)).ToList();

            int totalAtivos = _todosMods.Count(m => m.Ativo);
            int totalDesat = _todosMods.Count(m => !m.Ativo);
            int totalBundles = _todosMods.Count(m => m.EhBundle);
            lblModsContagem.Text = $"Total: {_todosMods.Count} ({_todosMods.Count - totalBundles} DLL • {totalBundles} bundle)  •  Ativos: {totalAtivos}  |  Inativos: {totalDesat}";

            _preenchendoMods = true;
            int idxSel = -1;
            try
            {
                gridMods.Rows.Clear();
                _modsPorLinhaGrid.Clear();

                Action<string, List<ModItemInfo>, Color> adicionarGrupo = (titulo, itens, corHeader) =>
                {
                    if (itens.Count == 0) return;
                    int hr = gridMods.Rows.Add(false, "", titulo, "");
                    _modsPorLinhaGrid.Add(null);
                    var hRow = gridMods.Rows[hr];
                    hRow.ReadOnly = true;
                    hRow.DefaultCellStyle.BackColor = Color.FromArgb(14, 19, 26);
                    hRow.DefaultCellStyle.ForeColor = corHeader;
                    hRow.DefaultCellStyle.SelectionBackColor = Color.FromArgb(14, 19, 26);
                    hRow.DefaultCellStyle.SelectionForeColor = corHeader;
                    hRow.DefaultCellStyle.Font = _fontGridGroup;
                    hRow.Cells[0] = new DataGridViewTextBoxCell { Value = "" };

                    foreach (var m in itens)
                    {
                        string prefixo = m.EhProtegidoNoob
                            ? "🔒 "
                            : (m.EhBundle ? "📦 " : (m.Ativo ? "" : (m.EmPrivados ? "◉ " : "⊘ ")));

                        int r = gridMods.Rows.Add(m.Ativo, RotuloCurtoModoPublico(m.ModoPublico), prefixo + m.EntradaDisco, m.Versao);
                        _modsPorLinhaGrid.Add(m);

                        var row = gridMods.Rows[r];
                        if (m.EhProtegidoNoob)
                        {
                            row.Cells[0].ReadOnly = true;
                            row.Cells[2].Style.ForeColor = AccentEmerald;
                        }
                        else if (!m.Ativo)
                        {
                            row.Cells[2].Style.ForeColor = m.EmPrivados ? Color.FromArgb(94, 234, 212) : TextMuted;
                            row.Cells[3].Style.ForeColor = TextMuted;
                        }
                        else if (m.EhBundle)
                        {
                            row.Cells[2].Style.ForeColor = AccentPurple;
                        }

                        if (m.ModoPublico == ModoPublicoMod.SomentePublico)
                            row.Cells[1].Style.ForeColor = AccentPurple;
                        else if (m.ModoPublico == ModoPublicoMod.Publico)
                            row.Cells[1].Style.ForeColor = AccentTeal;
                        else
                            row.Cells[1].Style.ForeColor = TextMuted;

                        if (!string.IsNullOrEmpty(chaveAntes) && string.Equals(m.ChaveId, chaveAntes, StringComparison.OrdinalIgnoreCase))
                            idxSel = r;
                        else if (idxSel < 0)
                            idxSel = r;
                    }
                };

                adicionarGrupo($"── MODPACK OFICIAL ({oficiais.Count}) ──", oficiais, AccentEmerald);
                adicionarGrupo($"── MODS EXTRAS / PESSOAIS ({extras.Count}) ──", extras, AccentBlue);

                if (idxSel >= 0 && idxSel < gridMods.Rows.Count)
                {
                    gridMods.Rows[idxSel].Selected = true;
                    gridMods.CurrentCell = gridMods.Rows[idxSel].Cells[2];
                }
            }
            finally { _preenchendoMods = false; }

            if (idxSel >= 0) ExibirDetalhesModSelecionado(idxSel);
            else LimparDetalhesMod();
        }

        private ModItemInfo ObterModSelecionadoAtual()
        {
            int idx = gridMods != null && gridMods.CurrentRow != null ? gridMods.CurrentRow.Index : -1;
            if (idx < 0 || idx >= _modsPorLinhaGrid.Count) return null;
            return _modsPorLinhaGrid[idx];
        }

        private async Task AoClicarCheckboxGridModsAsync(int rowIdx)
        {
            if (rowIdx < 0 || rowIdx >= _modsPorLinhaGrid.Count) return;
            var mod = _modsPorLinhaGrid[rowIdx];
            if (mod == null) return;

            bool querAtivar = Convert.ToBoolean(gridMods.Rows[rowIdx].Cells[0].Value ?? false);
            if (!querAtivar && mod.EhProtegidoNoob)
            {
                _preenchendoMods = true;
                try { gridMods.Rows[rowIdx].Cells[0].Value = true; }
                finally { _preenchendoMods = false; }
                MostrarAvisoSimplesInterno("Mod Protegido", $"'{mod.NomeExibicao}' é um mod essencial NoobSupremo e não pode ser desativado.", false);
                return;
            }

            bool ok = await Controller.AlternarModAtivoAsync(this, mod, querAtivar);
            RecarregarListaModsUi();
            if (ok) AplicarFiltroModsUi(mod.ChaveId);
        }

        private void AoCiclarModoPublicoLinha(int rowIdx)
        {
            if (!Controller.ModoAdmin || rowIdx < 0 || rowIdx >= _modsPorLinhaGrid.Count) return;
            var mod = _modsPorLinhaGrid[rowIdx];
            if (mod == null) return;

            ModoPublicoMod proximo = ProximoModoPublico(mod.ModoPublico);
            Controller.DefinirModoPublicoModAdmin(mod, proximo);
            RecarregarListaModsUi();
            AplicarFiltroModsUi(mod.ChaveId);
        }

        private static ModoPublicoMod ProximoModoPublico(ModoPublicoMod atual)
        {
            if (atual == ModoPublicoMod.Privado) return ModoPublicoMod.Publico;
            if (atual == ModoPublicoMod.Publico) return ModoPublicoMod.SomentePublico;
            return ModoPublicoMod.Privado;
        }

        // #30: Protegido com try/catch completo contra crash em async void
        private async void ExibirDetalhesModSelecionado(int rowIdx)
        {
            try
            {
                if (rowIdx < 0 || rowIdx >= _modsPorLinhaGrid.Count)
                {
                    LimparDetalhesMod();
                    return;
                }
                var m = _modsPorLinhaGrid[rowIdx];
                if (m == null) return;

                lblModDetNome.Text = m.NomeExibicao;
                lblModDetSub.Text = $"Por {m.Autor}  •  {m.RotuloTipoArquivo}  •  {m.Versao}";

                badgeModOrigem.Visible = true;
                if (m.Origem == ModOrigem.Oficial)
                {
                    badgeModOrigem.Text = "OFICIAL";
                    badgeModOrigem.FillColor = FillDarkEmerald;
                    badgeModOrigem.BorderColor = AccentEmerald;
                    badgeModOrigem.ForeColor = AccentAmberBright;
                }
                else
                {
                    badgeModOrigem.Text = "EXTRA";
                    badgeModOrigem.FillColor = FillDarkBlue;
                    badgeModOrigem.BorderColor = AccentBlue;
                    badgeModOrigem.ForeColor = Color.FromArgb(147, 197, 253);
                }
                badgeModOrigem.Invalidate();

                badgeModStatus.Visible = true;
                if (m.EhProtegidoNoob)
                {
                    badgeModStatus.Text = "🔒 ESSENCIAL";
                    badgeModStatus.FillColor = FillDarkEmerald;
                    badgeModStatus.BorderColor = AccentEmerald;
                    badgeModStatus.ForeColor = AccentAmberBright;
                }
                else if (m.EmPrivados)
                {
                    badgeModStatus.Text = "OCULTO (PÚB)";
                    badgeModStatus.FillColor = FillDarkTeal;
                    badgeModStatus.BorderColor = AccentTeal;
                    badgeModStatus.ForeColor = Color.FromArgb(94, 234, 212);
                }
                else if (m.Ativo)
                {
                    badgeModStatus.Text = "ATIVO";
                    badgeModStatus.FillColor = FillDarkBlue;
                    badgeModStatus.BorderColor = AccentBlue;
                    badgeModStatus.ForeColor = Color.FromArgb(147, 197, 253);
                }
                else
                {
                    badgeModStatus.Text = "DESATIVADO";
                    badgeModStatus.FillColor = FillDarkAmber;
                    badgeModStatus.BorderColor = AccentAmber;
                    badgeModStatus.ForeColor = Color.FromArgb(253, 224, 71);
                }
                badgeModStatus.Invalidate();

                badgeModPublico.Visible = Controller.ModoAdmin && m.ModoPublico != ModoPublicoMod.Privado;
                if (badgeModPublico.Visible)
                {
                    bool soPub = m.ModoPublico == ModoPublicoMod.SomentePublico;
                    badgeModPublico.Text = soPub ? "SÓ PÚB" : "PÚB.";
                    badgeModPublico.FillColor = soPub ? FillDarkPurple : FillDarkTeal;
                    badgeModPublico.BorderColor = soPub ? AccentPurple : AccentTeal;
                    badgeModPublico.ForeColor = soPub ? AccentPurple : Color.FromArgb(94, 234, 212);
                    badgeModPublico.Invalidate();
                }

                rtbModDetInfo.Clear();
                EscreverDetMod("DESCRIÇÃO\n", AccentEmerald, true);
                EscreverDetMod(m.Descricao + "\n\n", TextPrimary, false);

                EscreverDetMod("INFORMAÇÕES DO ARQUIVO\n", AccentBlue, true);
                EscreverDetMod("Arquivo: " + m.EntradaDisco + "\n", TextSecondary, false);
                if (!string.IsNullOrEmpty(m.Guid)) EscreverDetMod("GUID: " + m.Guid + "\n", TextSecondary, false);
                EscreverDetMod($"Seção: {m.SecaoTexto} ({m.RotuloTipoArquivo})\n", TextSecondary, false);
                EscreverDetMod($"Caminho: {m.CaminhoRelativoSecao}\n", TextSecondary, false);
                EscreverDetMod($"Tamanho: {ModCatalogService.FormatarTamanho(m.TamanhoBytes)}\n", TextSecondary, false);
                if (!string.IsNullOrEmpty(m.Categorias)) EscreverDetMod("Categorias: " + m.Categorias + "\n", TextSecondary, false);
                if (m.Downloads > 0 || !string.IsNullOrEmpty(m.DataAtualizacao))
                    EscreverDetMod($"Thunderstore: {m.Downloads:N0} downloads" + (string.IsNullOrEmpty(m.DataAtualizacao) ? "" : $" • Atualizado em {m.DataAtualizacao}") + "\n", TextSecondary, false);

                if (m.Dependencias != null && m.Dependencias.Count > 0)
                {
                    EscreverDetMod("\nDEPENDÊNCIAS\n", AccentBlue, true);
                    foreach (string dep in m.Dependencias.Take(10))
                        EscreverDetMod("• " + dep + "\n", TextSecondary, false);
                }

                bool temUrl = !string.IsNullOrEmpty(m.UrlThunderstore);
                btnModThunderstore.Enabled = temUrl;
                btnModThunderstore.Text = temUrl ? "Abrir no Thunderstore ↗" : (m.EhProtegidoNoob ? "Mod Exclusivo NoobSupremo" : "Sem link Thunderstore");
                btnModThunderstore.Invalidate();

                btnModToggleAtivo.Enabled = !m.EhProtegidoNoob;
                if (m.EhProtegidoNoob)
                {
                    btnModToggleAtivo.Text = "🔒 Essencial (Noob)";
                    btnModToggleAtivo.FillColor = FillDarkEmerald;
                    btnModToggleAtivo.BorderColor = AccentEmerald;
                }
                else if (m.Ativo)
                {
                    btnModToggleAtivo.Text = "Desativar Arquivo";
                    btnModToggleAtivo.FillColor = FillDarkAmber;
                    btnModToggleAtivo.BorderColor = AccentAmber;
                }
                else
                {
                    btnModToggleAtivo.Text = "✓ Reativar Arquivo";
                    btnModToggleAtivo.FillColor = FillDarkEmerald;
                    btnModToggleAtivo.BorderColor = AccentEmerald;
                }
                btnModToggleAtivo.Invalidate();

                AjustarLarguraBotoesDetalheMod();
                if (Controller.ModoAdmin)
                {
                    if (m.ModoPublico == ModoPublicoMod.SomentePublico)
                    {
                        btnModTogglePublico.Text = "Só Público ★";
                        btnModTogglePublico.FillColor = FillDarkPurple;
                        btnModTogglePublico.BorderColor = AccentPurple;
                    }
                    else if (m.ModoPublico == ModoPublicoMod.Publico)
                    {
                        btnModTogglePublico.Text = "Público: SIM ✓";
                        btnModTogglePublico.FillColor = FillDarkTeal;
                        btnModTogglePublico.BorderColor = AccentTeal;
                    }
                    else
                    {
                        btnModTogglePublico.Text = "Privado (Padrão)";
                        btnModTogglePublico.FillColor = BgCardSubtle;
                        btnModTogglePublico.BorderColor = BorderCard;
                    }
                    btnModTogglePublico.Invalidate();
                }

                int reqId = ++_iconeReqId;
                var img = await ModCatalogService.CarregarIconeAsync(m);
                if (!IsDisposed && reqId == _iconeReqId && picModIcone != null)
                {
                    var antiga = picModIcone.Image;
                    picModIcone.Image = img;
                    try { antiga?.Dispose(); } catch { }
                }
                else
                {
                    try { img?.Dispose(); } catch { }
                }
            }
            catch { }
        }

        private void EscreverDetMod(string txt, Color cor, bool negrito)
        {
            rtbModDetInfo.SelectionStart = rtbModDetInfo.TextLength;
            rtbModDetInfo.SelectionLength = 0;
            rtbModDetInfo.SelectionColor = cor;
            rtbModDetInfo.SelectionFont = negrito ? _fontDetBold : _fontDetRegular;
            rtbModDetInfo.AppendText(txt);
        }

        private void LimparDetalhesMod()
        {
            lblModDetNome.Text = "Nenhum mod selecionado";
            lblModDetSub.Text = "";
            if (badgeModOrigem != null) badgeModOrigem.Visible = false;
            if (badgeModStatus != null) badgeModStatus.Visible = false;
            if (badgeModPublico != null) badgeModPublico.Visible = false;
            rtbModDetInfo.Clear();
            btnModThunderstore.Enabled = false;
            btnModToggleAtivo.Enabled = false;
            var antiga = picModIcone.Image;
            picModIcone.Image = null;
            try { antiga?.Dispose(); } catch { }
        }

        private void AbrirThunderstoreModAtual()
        {
            var m = ObterModSelecionadoAtual();
            if (m == null || string.IsNullOrEmpty(m.UrlThunderstore)) return;
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(m.UrlThunderstore) { UseShellExecute = true }); }
            catch { }
        }

        private async Task AlternarAtivoModSelecionadoAsync()
        {
            var m = ObterModSelecionadoAtual();
            if (m == null) return;
            bool ok = await Controller.AlternarModAtivoAsync(this, m, !m.Ativo);
            RecarregarListaModsUi();
            if (ok) AplicarFiltroModsUi(m.ChaveId);
        }

        private void CiclarPublicoModSelecionado()
        {
            var m = ObterModSelecionadoAtual();
            if (m == null || !Controller.ModoAdmin) return;
            Controller.DefinirModoPublicoModAdmin(m, ProximoModoPublico(m.ModoPublico));
            RecarregarListaModsUi();
            AplicarFiltroModsUi(m.ChaveId);
        }

    }
}
