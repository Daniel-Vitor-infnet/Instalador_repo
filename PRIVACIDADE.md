# Política de Privacidade — RepoModManager (NoobSupremo)

**Última atualização:** 11/12/2026

Esta Política de Privacidade descreve como o aplicativo **RepoModManager** (v20+, desenvolvido por NoobSupremo) lida com informações, permissões do sistema e conexões de rede.

O **RepoModManager** é um utilitário gratuito, independente e não oficial criado para instalar, atualizar e gerenciar o modpack da comunidade NoobSupremo para o jogo *R.E.P.O.* (adquirido separadamente na Steam). O aplicativo não possui afiliação com os desenvolvedores de *R.E.P.O.* nem com a Valve Corporation.

---

## 1. Coleta de Dados Pessoais e Telemetria
O **RepoModManager não coleta, armazena em servidores próprios, vende, aluga ou compartilha dados pessoais**.

O aplicativo:
- **Não** exige cadastro, login de conta pessoal ou envio de informações identificáveis;
- **Não** utiliza telemetria automática, rastreadores de uso, analytics de terceiros ou SDKs de publicidade;
- **Não** monitora sua navegação nem acessa arquivos pessoais fora do escopo descrito abaixo.

---

## 2. Dados Armazenados Apenas Localmente
Para funcionar corretamente e evitar downloads ou leituras repetitivas em disco, o aplicativo grava apenas preferências técnicas e caches **exclusivamente no seu dispositivo**, na pasta `%LOCALAPPDATA%\RepoModManager`:

- **`settings.json`:** armazena a pasta de instalação do *R.E.P.O.*, o perfil gráfico global escolhido, o modo de logs de diagnóstico, o controle de migrações estruturais, o cache local de hashes/versões de arquivos (para acelerar verificações de integridade) e o token criptográfico local (HMAC-SHA256) gerado apenas quando o usuário opta por ativar uma sessão opcional de *Beta Tester* (ou *Administrador* na versão `.exe` standalone). Esse token utiliza identificadores locais do sistema apenas para manter a sessão vinculada ao próprio computador e **nunca é transmitido pela internet**;
- **`cache_arvores/` e `cache_large_json/`:** cache temporário das listas de arquivos dos repositórios públicos do GitHub;
- **`mods_catalog_cache.json` e `mod_icons/`:** cache local de metadados públicos (nome, descrição, autor, versão, link e ícone) de mods obtidos do Thunderstore para exibição na aba *Todos os Mods*.

---

## 3. Permissões do Sistema e Acesso a Arquivos (`runFullTrust`)
A versão distribuída pela Microsoft Store utiliza a permissão `runFullTrust` exclusivamente para as seguintes funções essenciais:

- **Localização automática do jogo:** leitura somente-leitura das chaves do Registro do Windows da Steam (`Valve\Steam`) e dos arquivos de biblioteca da Steam (`libraryfolders.vdf` e `appmanifest_3241660.acf`) para encontrar a pasta do *R.E.P.O.* sem exigir configuração manual;
- **Gerenciamento de mods e configurações:** leitura, cópia, backup, reparo e remoção de arquivos estritamente dentro da pasta de instalação do *R.E.P.O.* (como `BepInEx`, `winhttp.dll` e pastas de backup/desativação do modpack) e arquivos temporários de extração em `%TEMP%` (limpos automaticamente pelo aplicativo);
- **Controle de execução do jogo:** verificação se o processo `REPO.exe` está em execução (para pausar verificações em segundo plano e evitar corrupção de arquivos durante atualizações), inicialização do jogo via protocolo oficial da Steam (`steam://rungameid/3241660`) e encerramento do processo do jogo somente quando o usuário clica no botão *Fechar R.E.P.O.*.

---

## 4. Área de Transferência (Clipboard) e Captura de Tela
O aplicativo **não lê nem monitora** o conteúdo da sua Área de Transferência. A gravação na Área de Transferência ocorre somente por ação direta do usuário:
- **Tirar Print (Ctrl+V):** captura exclusivamente a janela do próprio *RepoModManager* (não captura outras janelas nem a área de trabalho) e copia a imagem localmente para a Área de Transferência do Windows, sem enviá-la para a internet;
- **Envio de Logs:** copia automaticamente o link gerado quando o usuário solicita o envio manual de um log de diagnóstico ou de `estado.txt`.

---

## 5. Acesso à Internet e Serviços de Terceiros
A conexão com a internet é utilizada apenas para os fins abaixo:

### 5.1. Download do ModPack (GitHub)
O aplicativo consulta repositórios públicos no GitHub (`github.com`, `api.github.com`, `raw.githubusercontent.com` e `codeload.github.com`) pertencentes ao projeto (`Daniel-Vitor-infnet/repo_mods` e `Daniel-Vitor-infnet/repo_mods_git_beta`) para exibir versões atualizadas, baixar arquivos públicos de mods/configurações e validar integridade via SHA-1/SHA-256/HMAC. Arquivos grandes declarados no manifesto público (`large_files.json`) podem ser baixados diretamente de links públicos hospedados no GitHub Releases.

### 5.2. Catálogo Público de Mods (Thunderstore)
Na aba *Todos os Mods*, o aplicativo consulta a API pública do **Thunderstore** (`thunderstore.io`) e baixa os ícones públicos correspondentes apenas para exibir nome, descrição, versão, autor, dependências e link oficial dos mods instalados no jogo.
- A consulta é **somente leitura** e ocorre de forma híbrida (somente quando há mod novo ou mudança de versão, ou quando o usuário clica manualmente em *Atualizar*);
- **Nenhum dado pessoal, conta ou identificador do usuário é enviado ao Thunderstore.**

### 5.3. Envio Manual de Logs de Diagnóstico (Opcional)
**Nenhum log é enviado automaticamente.** Apenas quando o usuário clica manualmente nos botões *Enviar Log do Jogo*, *Enviar Log do App* ou *Enviar estado.txt* (na aba *Registros e Logs*), o texto técnico selecionado é enviado a um serviço público de colagem de logs (`mclo.gs` e, em caso de indisponibilidade, `paste.rs` ou `dpaste.com`) para gerar um link temporário de suporte.

> **Aviso de transparência:** arquivos de log e `estado.txt` contêm dados técnicos de diagnóstico (versão dos mods, erros de carregamento e caminho da pasta do jogo, que pode incluir o nome do usuário do Windows caso o jogo esteja instalado em uma pasta de perfil). Ao clicar voluntariamente para enviar um log, esse conteúdo fica sujeito à política de privacidade e retenção do respectivo serviço escolhido (`mclo.gs`, `paste.rs` ou `dpaste.com`).

### 5.4. Atualizações do Aplicativo (Microsoft Store)
Na versão instalada pela Microsoft Store, o aplicativo não executa auto-atualização do próprio executável; todas as atualizações do *RepoModManager* são distribuídas e gerenciadas exclusivamente pela Microsoft Store.

---

## 6. Segurança das Informações
Todas as comunicações de rede utilizam conexões criptografadas via **HTTPS (TLS 1.2)**, e os arquivos baixados passam por verificação de integridade (SHA-1 / SHA-256) antes de serem aplicados na pasta do jogo.

---

## 7. Controle do Usuário e Exclusão de Dados
Como nenhum dado pessoal é armazenado em servidores do desenvolvedor, você possui controle total sobre todos os arquivos gerados pelo aplicativo:
- Para remover os mods da pasta do jogo, utilize a opção **Jogo Original (Vanilla)** no próprio aplicativo;
- Para apagar todas as preferências e caches locais do gerenciador, exclua a pasta `%LOCALAPPDATA%\RepoModManager`;
- Para remover o aplicativo por completo, desinstale-o normalmente pelas Configurações do Windows ou pela Microsoft Store.

---

## 8. Privacidade de Crianças e Adolescentes
O aplicativo não é direcionado a crianças menores de 13 anos e não coleta intencionalmente dados pessoais de menores de idade.

---

## 9. Alterações nesta Política de Privacidade
Esta Política de Privacidade pode ser atualizada periodicamente para refletir melhorias no aplicativo ou requisitos da Microsoft Store. A versão mais recente estará sempre disponível neste endereço com a data de atualização revisada no topo.

---

## 10. Contato
Em caso de dúvidas, solicitações ou questões relacionadas à privacidade, entre em contato pelos canais oficiais do projeto:
- **Repositório / Suporte (GitHub):** https://github.com/Daniel-Vitor-infnet/repo_mods/issues
