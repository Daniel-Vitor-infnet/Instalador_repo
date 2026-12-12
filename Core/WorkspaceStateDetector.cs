using System;
using System.IO;

namespace RepoModManager
{
    internal enum TipoEstadoRaiz
    {
        PastaInvalida,
        ModpackAtivo,
        BaseLimpa,
        ModsPessoais,
        Vanilla
    }

    internal sealed class WorkspaceStateInfo
    {
        public TipoEstadoRaiz EstadoRaiz { get; set; } = TipoEstadoRaiz.PastaInvalida;
        public bool PastaValida { get; set; }
        public bool CanalAtualEhBeta { get; set; }
        public bool ModpackAtivoNaRaiz { get; set; }
        public bool ModpackEmGaveta { get; set; }
        public string PastaBaseModpackAtual { get; set; }
        public string PastaCanalEstavel { get; set; }
        public string PastaCanalBeta { get; set; }
        public bool TemBackupPessoal { get; set; }

        public bool EstavelBaixado => !string.IsNullOrEmpty(PastaCanalEstavel);
        public bool BetaBaixado => !string.IsNullOrEmpty(PastaCanalBeta);
        public bool ModpackInstaladoEmAlgumLugar => !string.IsNullOrEmpty(PastaBaseModpackAtual);
    }

    /// <summary>
    /// Fonte unica da verdade para detectar o estado fisico da pasta do R.E.P.O.
    /// Elimina a duplicacao de condicoes entre GameStorageService, SyncConfigService, LargeFilesService e Controller.
    /// </summary>
    internal static class WorkspaceStateDetector
    {
        public static bool RaizTemModpackAtivo(string pastaJogo, bool modoAdmin)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return false;

            if (GameStorageService.RaizTemNossoModpackIntegro(pastaJogo))
                return true;

            if (modoAdmin)
            {
                var p = RepoPaths.De(pastaJogo);
                if (Directory.Exists(p.BepInEx) &&
                    !GameStorageService.RaizEhApenasBaseVazia(pastaJogo) &&
                    !GameStorageService.RaizTemApenasPastaAdmin(pastaJogo))
                {
                    return true;
                }
            }

            return false;
        }

        public static string ResolverPastaBaseDoCanalAtivo(string pastaJogo, bool modoAdmin)
        {
            if (string.IsNullOrEmpty(pastaJogo) || !Directory.Exists(pastaJogo))
                return null;

            if (RaizTemModpackAtivo(pastaJogo, modoAdmin))
                return pastaJogo;

            bool canalBeta = GameStorageService.CanalAtualEhBeta(pastaJogo);
            return GameStorageService.ObterPastaBackupDoCanal(pastaJogo, canalBeta);
        }

        public static WorkspaceStateInfo Detectar(string pastaJogo, bool modoAdmin)
        {
            var info = new WorkspaceStateInfo();
            if (string.IsNullOrEmpty(pastaJogo) || !File.Exists(Path.Combine(pastaJogo, "REPO.exe")))
                return info;

            var p = RepoPaths.De(pastaJogo);
            info.PastaValida = true;
            info.CanalAtualEhBeta = GameStorageService.CanalAtualEhBeta(pastaJogo);
            info.ModpackAtivoNaRaiz = RaizTemModpackAtivo(pastaJogo, modoAdmin);
            info.PastaCanalEstavel = GameStorageService.ResolverPastaRealDoCanal(pastaJogo, canalBeta: false, modoAdmin: modoAdmin);
            info.PastaCanalBeta = GameStorageService.ResolverPastaRealDoCanal(pastaJogo, canalBeta: true, modoAdmin: modoAdmin);
            info.TemBackupPessoal = GameStorageService.PastaTemModsPessoaisReais(p.BackupAmigo);

            string pastaGavetaAtual = GameStorageService.ObterPastaBackupDoCanal(pastaJogo, info.CanalAtualEhBeta);
            info.ModpackEmGaveta = !info.ModpackAtivoNaRaiz && !string.IsNullOrEmpty(pastaGavetaAtual);
            info.PastaBaseModpackAtual = info.ModpackAtivoNaRaiz ? pastaJogo : pastaGavetaAtual;

            if (info.ModpackAtivoNaRaiz)
                info.EstadoRaiz = TipoEstadoRaiz.ModpackAtivo;
            else if (GameStorageService.RaizEhApenasBaseVazia(pastaJogo))
                info.EstadoRaiz = TipoEstadoRaiz.BaseLimpa;
            else if (!GameStorageService.RaizTemMarcadorNosso(pastaJogo) &&
                     !GameStorageService.RaizTemApenasPastaAdmin(pastaJogo) &&
                     GameStorageService.PastaTemAlgumItemDeMod(pastaJogo))
                info.EstadoRaiz = TipoEstadoRaiz.ModsPessoais;
            else
                info.EstadoRaiz = TipoEstadoRaiz.Vanilla;

            return info;
        }
    }
}
