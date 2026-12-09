using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace RepoModManager
{
    internal sealed class ResultadoUploadLog
    {
        public bool Sucesso { get; set; }
        public string Url { get; set; }
        public string Erro { get; set; }
        public int LinhasOriginais { get; set; }
        public int LinhasFinais { get; set; }
        public int LinhasSpamCompactadas { get; set; }
    }

    public sealed class ResultadoDownloadLog
    {
        public bool Sucesso { get; set; }
        public string Conteudo { get; set; }
        public string Origem { get; set; }
        public string Erro { get; set; }
    }

    internal static class LogUploadService
    {
        private const int JanelaSpamMinutos = 10;
        private const int LimiteLinhasSite = 22000;

        private static readonly Regex RegexTimestampSmart = new Regex(
            @"^\[(\d{2}/\d{2}/\d{4}\s+\d{2}:\d{2}:\d{2})\]\s+(.*)$",
            RegexOptions.Compiled);

        private static readonly Regex RegexResumoSmart = new Regex(
            @"\s+\(repetiu\s+(\d+)x\s+em\s+[^)]+\)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex RegexMclogsUrl = new Regex(
            @"mclo\.gs/(?:1/raw/)?([A-Za-z0-9]+)",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private sealed class EntradaJanela
        {
            public int IndiceSaida;
            public DateTime? InicioJanela;
            public int Contagem;
            public bool TeveTimestamp;
        }

        public static string ResolverCaminhoNoobLog(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return null;

            string pastaNoobSupremo = SyncConfigService.CaminhoPastaNoobSupremo(pastaJogo);
            string alvoNoobLog = Path.Combine(pastaNoobSupremo, AppConfig.PastaNoobLog);

            if (Directory.Exists(alvoNoobLog))
            {
                string direto = Path.Combine(alvoNoobLog, AppConfig.ArquivoNoobLog);
                if (File.Exists(direto))
                    return direto;

                string maisRecente = ObterArquivoMaisRecente(alvoNoobLog, "*.log")
                                     ?? ObterArquivoMaisRecente(alvoNoobLog, "*.txt");
                if (!string.IsNullOrEmpty(maisRecente))
                    return maisRecente;
            }

            string arquivoDiretoLog = Path.Combine(pastaNoobSupremo, AppConfig.ArquivoNoobLog);
            if (File.Exists(arquivoDiretoLog))
                return arquivoDiretoLog;

            if (File.Exists(alvoNoobLog))
                return alvoNoobLog;

            return null;
        }

        private static string ResolverCaminhoLogDoJogo(string pastaJogo)
        {
            string noobLog = ResolverCaminhoNoobLog(pastaJogo);
            if (!string.IsNullOrEmpty(noobLog))
                return noobLog;

            string caminhoOriginal = Path.Combine(pastaJogo, AppConfig.PastaBepInEx, "LogOutput.log");
            return File.Exists(caminhoOriginal) ? caminhoOriginal : null;
        }

        private static string ObterArquivoMaisRecente(string pasta, string padrao)
        {
            try
            {
                string melhor = null;
                DateTime melhorData = DateTime.MinValue;
                foreach (string arq in Directory.GetFiles(pasta, padrao, SearchOption.AllDirectories))
                {
                    DateTime dt = File.GetLastWriteTimeUtc(arq);
                    if (melhor == null || dt > melhorData)
                    {
                        melhor = arq;
                        melhorData = dt;
                    }
                }
                return melhor;
            }
            catch
            {
                return null;
            }
        }

        public static async Task<ResultadoUploadLog> EnviarLogDoJogoAsync(string pastaJogo, Action<string> aoStatus)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return new ResultadoUploadLog { Sucesso = false, Erro = "Pasta do R.E.P.O. não selecionada." };

            string caminhoLog = ResolverCaminhoLogDoJogo(pastaJogo);
            if (string.IsNullOrEmpty(caminhoLog) || !File.Exists(caminhoLog))
                return new ResultadoUploadLog { Sucesso = false, Erro = "Nenhum arquivo de log encontrado em BepInEx\\NoobSupremo\\NoobLog nem BepInEx\\LogOutput.log." };

            string nomeArquivo = Path.GetFileName(caminhoLog);
            aoStatus?.Invoke($"Lendo {nomeArquivo} (seguro com o jogo aberto)...");
            string textoBruto = await Task.Run(() => LerArquivoCompartilhado(caminhoLog));
            if (string.IsNullOrWhiteSpace(textoBruto))
                return new ResultadoUploadLog { Sucesso = false, Erro = $"O arquivo {nomeArquivo} está vazio." };

            return await EnviarTextoLogAsync(textoBruto, aoStatus, compactarSpam: true);
        }

        public static async Task<ResultadoUploadLog> EnviarEstadoAsync(string pastaJogo, Action<string> aoStatus)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return new ResultadoUploadLog { Sucesso = false, Erro = "Pasta do R.E.P.O. não selecionada." };

            aoStatus?.Invoke("Coletando estado.txt e diagnóstico local...");
            string conteudo = await Task.Run(() =>
            {
                var sb = new StringBuilder();
                sb.AppendLine("=== DIAGNOSTICO REPO MOD MANAGER ===");
                sb.AppendLine("DataLocal=" + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"));
                sb.AppendLine("VersaoInstalador=v" + AppConfig.VersaoApp);
#if STORE_BUILD
                sb.AppendLine("OrigemBuild=MicrosoftStore");
#else
                sb.AppendLine("OrigemBuild=StandaloneExe");
#endif
                sb.AppendLine("PastaJogo=" + pastaJogo);
                sb.AppendLine("WinhttpExiste=" + File.Exists(Path.Combine(pastaJogo, "winhttp.dll")));
                sb.AppendLine("PluginsGraficoExiste=" + Directory.Exists(GraficoService.CaminhoPastaGraficoAtivo(pastaJogo)));
                string caminhoNoobLog = ResolverCaminhoNoobLog(pastaJogo);
                sb.AppendLine("NoobLogExiste=" + !string.IsNullOrEmpty(caminhoNoobLog));
                if (!string.IsNullOrEmpty(caminhoNoobLog))
                    sb.AppendLine("NoobLogArquivo=" + GameStorageService.ObterCaminhoRelativo(pastaJogo, caminhoNoobLog));
                sb.AppendLine("NetSyncExiste=" + File.Exists(SyncConfigService.CaminhoSyncAssinado(pastaJogo)));

                var logLocal = SyncConfigService.LerLogLocal(pastaJogo);
                if (!string.IsNullOrEmpty(logLocal.TextoDownload))
                    sb.AppendLine("UltimoDownload=" + logLocal.TextoDownload);
                if (!string.IsNullOrEmpty(logLocal.CommitSha))
                    sb.AppendLine("CommitLocal=" + logLocal.CommitSha);

                sb.AppendLine();
                sb.AppendLine("=== CONTEUDO DE BepInEx\\NoobSupremo\\estado.txt ===");

                string caminhoEstado = EstadoLocalService.CaminhoEstado(pastaJogo);
                if (File.Exists(caminhoEstado))
                {
                    sb.AppendLine(LerArquivoCompartilhado(caminhoEstado).Trim());
                }
                else
                {
                    EstadoLocal inferido = EstadoLocalService.Ler(pastaJogo);
                    sb.AppendLine("(arquivo estado.txt ainda nao existe — valores detectados:)");
                    sb.AppendLine("VersaoModpack=" + inferido.VersaoModpack);
                    sb.AppendLine("PerfilGrafico=" + inferido.PerfilGrafico);
                    sb.AppendLine("EstadoInstalacao=" + inferido.EstadoInstalacao);
                    sb.AppendLine("LogsDiagnostico=" + inferido.LogsDiagnostico);
                }

                return sb.ToString();
            });

            return await EnviarTextoLogAsync(conteudo, aoStatus, compactarSpam: false);
        }

        public static async Task<ResultadoUploadLog> EnviarTextoLogAsync(
            string textoBruto,
            Action<string> aoStatus,
            bool compactarSpam = true)
        {
            var res = new ResultadoUploadLog();
            try
            {
                string textoFinal = textoBruto;
                if (compactarSpam)
                {
                    aoStatus?.Invoke("Transcrevendo log e unificando duplicados (10 min)...");
                    textoFinal = await Task.Run(() =>
                    {
                        string[] linhas = textoBruto.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
                        res.LinhasOriginais = linhas.Length;
                        string compactado = CompactarDuplicados10Min(linhas, out int finais, out int removidas);
                        res.LinhasFinais = finais;
                        res.LinhasSpamCompactadas = removidas;
                        return compactado;
                    });
                }
                else
                {
                    string[] linhas = textoBruto.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
                    res.LinhasOriginais = linhas.Length;
                    res.LinhasFinais = linhas.Length;
                }

                aoStatus?.Invoke("Enviando para o servidor...");
                string erroDetalhado = null;
                string url = await Task.Run(() => EnviarComFallback(textoFinal, out erroDetalhado));

                if (string.IsNullOrWhiteSpace(url))
                {
                    res.Sucesso = false;
                    res.Erro = string.IsNullOrWhiteSpace(erroDetalhado)
                        ? "Não foi possível enviar para nenhum servidor."
                        : erroDetalhado;
                    return res;
                }

                res.Sucesso = true;
                res.Url = url.Trim();
                return res;
            }
            catch (Exception ex)
            {
                res.Sucesso = false;
                res.Erro = ex.Message;
                return res;
            }
        }

        // ============================================================
        // LEITURA REMOTA / LOCAL PARA O ANALISADOR DE LOGS (ADM)
        // ============================================================
        public static async Task<ResultadoDownloadLog> BaixarLogDeUrlAsync(string urlDigitada)
        {
            if (string.IsNullOrWhiteSpace(urlDigitada))
                return new ResultadoDownloadLog { Sucesso = false, Erro = "Cole um link válido (mclo.gs, paste.rs ou dpaste.com)." };

            string url = urlDigitada.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            string urlRaw = ConverterParaUrlRaw(url);

            return await Task.Run(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    var req = (HttpWebRequest)WebRequest.Create(urlRaw);
                    req.Method = "GET";
                    req.UserAgent = "RepoModManager/" + AppConfig.VersaoApp;
                    req.Timeout = 25000;
                    req.ReadWriteTimeout = 25000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (Stream stream = resp.GetResponseStream())
                    using (var sr = new StreamReader(stream, Encoding.UTF8))
                    {
                        string texto = sr.ReadToEnd();
                        if (string.IsNullOrWhiteSpace(texto))
                            return new ResultadoDownloadLog { Sucesso = false, Erro = "O link retornou conteúdo vazio." };

                        return new ResultadoDownloadLog
                        {
                            Sucesso = true,
                            Conteudo = texto,
                            Origem = url
                        };
                    }
                }
                catch (WebException ex)
                {
                    string det = ex.Response is HttpWebResponse r ? $"HTTP {(int)r.StatusCode}" : ex.Message;
                    return new ResultadoDownloadLog { Sucesso = false, Erro = $"Falha ao baixar ({det}). Verifique se o link está correto ou expirou." };
                }
                catch (Exception ex)
                {
                    return new ResultadoDownloadLog { Sucesso = false, Erro = ex.Message };
                }
            });
        }

        public static async Task<ResultadoDownloadLog> LerLogLocalParaAnaliseAsync(string pastaJogo)
        {
            if (string.IsNullOrEmpty(pastaJogo))
                return new ResultadoDownloadLog { Sucesso = false, Erro = "Pasta do R.E.P.O. não selecionada." };

            string alvo = ResolverCaminhoLogDoJogo(pastaJogo);
            if (string.IsNullOrEmpty(alvo) || !File.Exists(alvo))
                return new ResultadoDownloadLog { Sucesso = false, Erro = "Nenhum arquivo de log encontrado em BepInEx\\NoobSupremo\\NoobLog nem BepInEx\\LogOutput.log." };

            return await Task.Run(() =>
            {
                try
                {
                    return new ResultadoDownloadLog
                    {
                        Sucesso = true,
                        Conteudo = LerArquivoCompartilhado(alvo),
                        Origem = Path.GetFileName(alvo) + " (local)"
                    };
                }
                catch (Exception ex)
                {
                    return new ResultadoDownloadLog { Sucesso = false, Erro = ex.Message };
                }
            });
        }

        private static string ConverterParaUrlRaw(string url)
        {
            // mclo.gs/<id> -> api.mclo.gs/1/raw/<id>
            Match mMc = RegexMclogsUrl.Match(url);
            if (mMc.Success)
                return "https://api.mclo.gs/1/raw/" + mMc.Groups[1].Value;

            // dpaste.com/<id> -> dpaste.com/<id>.txt
            if (url.IndexOf("dpaste.com/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                !url.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                return url.TrimEnd('/') + ".txt";
            }

            // paste.rs e outros links raw diretos já devolvem texto puro
            return url;
        }

        private static string LerArquivoCompartilhado(string caminho)
        {
            using (var fs = new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8, true))
                return sr.ReadToEnd();
        }

        private static string CompactarDuplicados10Min(string[] linhas, out int linhasFinais, out int linhasRemovidas)
        {
            var saida = new List<string>(Math.Min(linhas.Length, LimiteLinhasSite));
            var ativos = new Dictionary<string, EntradaJanela>(StringComparer.Ordinal);
            var todasEntradas = new List<EntradaJanela>();
            TimeSpan janela = TimeSpan.FromMinutes(JanelaSpamMinutos);
            DateTime? ultimoTimestamp = null;
            linhasRemovidas = 0;

            for (int i = 0; i < linhas.Length; i++)
            {
                string linha = linhas[i];
                if (string.IsNullOrWhiteSpace(linha))
                    continue;

                DateTime? tsLinha = null;
                string corpo = linha;

                Match mTs = RegexTimestampSmart.Match(linha);
                if (mTs.Success && DateTime.TryParseExact(
                    mTs.Groups[1].Value,
                    "dd/MM/yyyy HH:mm:ss",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsedTs))
                {
                    tsLinha = parsedTs;
                    ultimoTimestamp = parsedTs;
                    corpo = mTs.Groups[2].Value;
                }
                else if (ultimoTimestamp.HasValue)
                {
                    tsLinha = ultimoTimestamp;
                }

                int peso = 1;
                bool eraResumoSmart = false;
                Match mRes = RegexResumoSmart.Match(corpo);
                if (mRes.Success && int.TryParse(mRes.Groups[1].Value, out int qtdSmart) && qtdSmart >= 2)
                {
                    corpo = corpo.Substring(0, mRes.Index);
                    peso = qtdSmart;
                    eraResumoSmart = true;
                }

                string chave = corpo.Trim();
                if (chave.Length == 0)
                    continue;

                if (ativos.TryGetValue(chave, out EntradaJanela existente))
                {
                    bool dentroDaJanela = !tsLinha.HasValue ||
                                          !existente.InicioJanela.HasValue ||
                                          (tsLinha.Value - existente.InicioJanela.Value) < janela;

                    if (dentroDaJanela)
                    {
                        int incremento = eraResumoSmart ? Math.Max(1, peso - 1) : 1;
                        existente.Contagem += incremento;
                        linhasRemovidas++;
                        continue;
                    }
                }

                string linhaLimpa = tsLinha.HasValue && mTs.Success
                    ? $"[{tsLinha.Value:dd/MM/yyyy HH:mm:ss}] {corpo}"
                    : corpo;

                var nova = new EntradaJanela
                {
                    IndiceSaida = saida.Count,
                    InicioJanela = tsLinha,
                    Contagem = peso,
                    TeveTimestamp = tsLinha.HasValue
                };

                saida.Add(linhaLimpa);
                ativos[chave] = nova;
                todasEntradas.Add(nova);
            }

            foreach (EntradaJanela ent in todasEntradas)
            {
                if (ent.Contagem >= 2 && ent.IndiceSaida >= 0 && ent.IndiceSaida < saida.Count)
                {
                    string sufixo = ent.TeveTimestamp
                        ? $" ({ent.Contagem} avisos em {JanelaSpamMinutos}min)"
                        : $" ({ent.Contagem} avisos)";
                    saida[ent.IndiceSaida] = saida[ent.IndiceSaida] + sufixo;
                }
            }

            if (saida.Count > LimiteLinhasSite)
            {
                int manterInicio = 6000;
                int manterFim = LimiteLinhasSite - manterInicio - 1;
                int cortadas = saida.Count - manterInicio - manterFim;
                var cortado = new List<string>(LimiteLinhasSite);
                cortado.AddRange(saida.GetRange(0, manterInicio));
                cortado.Add($"========== [ {cortadas} LINHAS DO MEIO OMITIDAS POR LIMITE DE TAMANHO ] ==========");
                cortado.AddRange(saida.GetRange(saida.Count - manterFim, manterFim));
                saida = cortado;
            }

            linhasFinais = saida.Count;
            return string.Join("\n", saida);
        }

        private static string EnviarComFallback(string conteudo, out string erroResumo)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.Expect100Continue = false;

            var erros = new List<string>();

            string url = TentarEnviarMclogs(conteudo, out string err1);
            if (!string.IsNullOrEmpty(url)) { erroResumo = null; return url; }
            if (!string.IsNullOrEmpty(err1)) erros.Add("mclo.gs: " + err1);

            url = TentarEnviarPasteRs(conteudo, out string err2);
            if (!string.IsNullOrEmpty(url)) { erroResumo = null; return url; }
            if (!string.IsNullOrEmpty(err2)) erros.Add("paste.rs: " + err2);

            url = TentarEnviarDpaste(conteudo, out string err3);
            if (!string.IsNullOrEmpty(url)) { erroResumo = null; return url; }
            if (!string.IsNullOrEmpty(err3)) erros.Add("dpaste: " + err3);

            erroResumo = string.Join(" | ", erros);
            return null;
        }

        private static string EscapeUrlGrande(string texto)
        {
            const int chunk = 16000;
            var sb = new StringBuilder(texto.Length + (texto.Length / 4));
            for (int i = 0; i < texto.Length; )
            {
                int len = Math.Min(chunk, texto.Length - i);
                if (i + len < texto.Length && char.IsHighSurrogate(texto[i + len - 1]))
                    len--;

                sb.Append(Uri.EscapeDataString(texto.Substring(i, len)));
                i += len;
            }
            return sb.ToString();
        }

        private static string PostTexto(string url, string contentType, string body, out string erro)
        {
            erro = null;
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(body);
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.ContentType = contentType;
                req.UserAgent = "RepoModManager/" + AppConfig.VersaoApp;
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                req.ServicePoint.Expect100Continue = false;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (Stream respStream = resp.GetResponseStream())
                using (var sr = new StreamReader(respStream, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
            catch (WebException ex)
            {
                erro = ex.Response is HttpWebResponse errResp ? $"HTTP {(int)errResp.StatusCode}" : ex.Message;
                return null;
            }
            catch (Exception ex)
            {
                erro = ex.Message;
                return null;
            }
        }

        private static string TentarEnviarMclogs(string conteudo, out string erro)
        {
            string payload = "content=" + EscapeUrlGrande(conteudo);
            string json = PostTexto("https://api.mclo.gs/1/log", "application/x-www-form-urlencoded", payload, out erro);
            if (string.IsNullOrWhiteSpace(json)) return null;

            try
            {
                var ser = new JavaScriptSerializer();
                var dict = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (dict != null && dict.TryGetValue("success", out object ok) && ok is bool b && b &&
                    dict.TryGetValue("url", out object urlObj) && urlObj != null)
                    return urlObj.ToString();

                if (dict != null && dict.TryGetValue("error", out object errObj) && errObj != null)
                    erro = errObj.ToString();
            }
            catch (Exception ex) { erro = ex.Message; }
            return null;
        }

        private static string TentarEnviarPasteRs(string conteudo, out string erro)
        {
            string resp = PostTexto("https://paste.rs/", "text/plain; charset=utf-8", conteudo, out erro);
            if (!string.IsNullOrWhiteSpace(resp) && resp.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return resp.Trim();
            return null;
        }

        private static string TentarEnviarDpaste(string conteudo, out string erro)
        {
            string payload = "syntax=text&expiry_days=7&content=" + EscapeUrlGrande(conteudo);
            string resp = PostTexto("https://dpaste.com/api/v2/", "application/x-www-form-urlencoded", payload, out erro);
            if (!string.IsNullOrWhiteSpace(resp) && resp.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return resp.Trim();
            return null;
        }
    }
}
