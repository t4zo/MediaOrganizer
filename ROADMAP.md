# Roadmap

Planejamento das próximas versões do MediaOrganizer. As prioridades podem mudar conforme o uso real; sugestões são bem-vindas via *issues*.

Legenda: ✅ concluído · 🚧 em andamento · 📋 planejado · 💡 ideia (a avaliar)

## v1.0 — Renomeação padronizada ✅

- ✅ Renomear episódios para `Série SXXEXX - Título.ext` com títulos oficiais do TMDb.
- ✅ Títulos no idioma original (alfabeto latino) ou inglês; nunca traduções.
- ✅ Prévia editável, conflitos bloqueados, desfazer por lote (Histórico).
- ✅ Renomear legendas junto (inclui `Subs/<release>/N_Language.srt`).
- ✅ Filmes: `Filme (Ano)/Filme (Ano).ext`.
- ✅ Fingerprint por pasta: "nada foi alterado desde o último processamento".
- ✅ Lixo de release e pastas vazias para a Lixeira.
- ✅ Executável único por sistema (Windows, macOS arm64/x64, Linux x64) e dados portáteis em `data/`.

## v1.1 — Distribuição automática, especiais e coleção ✅

Publicada em [v1.1.0](https://github.com/t4zo/MediaOrganizer/releases/tag/v1.1.0).

### Publicação de versões no GitHub (CI/CD)

- ✅ Workflow do GitHub Actions que, a cada push/PR, compila e roda os testes em Windows, macOS e Linux.
- ✅ Ao criar uma tag `vX.Y.Z`, gerar os executáveis e publicá-los automaticamente em **Releases** (com `.zip` do `.app` do macOS para preservar permissões).
- ✅ Notas da versão geradas a partir dos commits/PRs.

### Episódios especiais (temporada 0)

- ✅ Reconhecer especiais nos nomes (`S00E01`) e nas pastas `Specials`/`Season 00`.
- ✅ Buscar títulos na temporada 0 do TMDb e nomear como `Série S00E01 - Título.ext`.
- ✅ Identificar especiais sem número pelo título (ex.: "Pilot Extended"), sempre com confirmação na prévia.
- ✅ Configuração para incluir ou ignorar especiais.

### Detectar episódios faltando

- ✅ Comparar os episódios presentes em cada série com a lista oficial do TMDb (só episódios já exibidos).
- ✅ Nova tela **Coleção**: por série, temporadas completas/incompletas, episódios faltando e próximos lançamentos.
- ✅ Filtros e exportação da lista (texto/CSV).

**Critérios de pronto da v1.1**

- Criar a tag `v1.1.0` publica os 4 executáveis em Releases sem passos manuais.
- Uma pasta `Specials` com arquivos de download é renomeada com os títulos oficiais da temporada 0.
- A tela Coleção lista corretamente os episódios ausentes de uma série com temporadas parciais.

## v1.2 — Baixar legendas ✅

Publicada junto com a v1.3 em [v1.3.0](https://github.com/t4zo/MediaOrganizer/releases/tag/v1.3.0).

- Buscar legendas para episódios/filmes sem legenda no idioma desejado (ex.: `pt-BR`, `en`).
- Considerar as legendas já presentes: arquivos externos e faixas embutidas no MKV (sem baixar o que já existe).
- Provedores, nesta ordem:
  - [OpenSubtitles.com](https://opensubtitles.stoplight.io/): *hash* do arquivo + ID do título;
  - [SubDL](https://subdl.com/api-doc): ID do título; inclui pacotes de temporada;
  - [SubSource](https://subsource.net/): ID do título.
- Nova tela **Legendas**: busca na prévia (sem gastar cota) e download só do que for selecionado.
- Salvar ao lado do vídeo já no padrão (`Série S01E01 - Título.pt-BR.srt`), oculto por padrão, ou embutir no MKV (MKVToolNix), registrando no Histórico para poder desfazer.
- Configuração de idiomas preferidos, legendas forçadas/SDH e chaves de cada provedor.
- **Verificar sincronia** por episódio: compara os tempos das opções com uma legenda que o vídeo já tem (arquivo ou faixa de texto do MKV) ou, sem nenhuma, com as falas detectadas no áudio (ffmpeg), e mostra a precisão de cada uma (sincronizada, adiantada/atrasada, outra taxa de quadros, não confere). As opções baixadas para a verificação ficam em cache e não gastam cota de novo ao salvar. **Corrigir ao salvar**: aplica o deslocamento (e a taxa de quadros) medido ao gravar ou embutir a legenda, regravando os tempos de SRT, VTT e ASS/SSA.

Critério de pronto: selecionar uma série e baixar as legendas `pt-BR` e `en` faltantes em um clique, com prévia antes de salvar.

## v1.3 — Funcionar sem o TMDb ✅

Publicada em [v1.3.0](https://github.com/t4zo/MediaOrganizer/releases/tag/v1.3.0).

- Renomear sem chave da API, com os títulos que já estão nos nomes dos arquivos.
- Sem internet: avisar quais pastas ficaram sem títulos oficiais e oferecer os títulos dos arquivos, sem trocar sozinho.
- Reaproveitar as respostas do TMDb já guardadas, mesmo vencidas.
- Não piorar nomes que já estão no padrão e permitir aplicar os títulos oficiais depois.

Critério de pronto: numa instalação sem chave e sem internet, renomear uma série de download para `Série SXXEXX - Título.ext`, com prévia e desfazer.

## Ideias a avaliar 💡

- Assinatura de código (Authenticode no Windows; Developer ID + notarização no macOS) para eliminar os avisos de segurança na primeira execução.
- Modo linha de comando (CLI) reutilizando o Core, para agendar a organização.
- Monitorar pastas e organizar automaticamente arquivos novos (com notificação).
- Gerar arquivos `.nfo` e baixar pôsteres para Kodi/Jellyfin/Plex.
- Fonte alternativa de metadados (TVmaze) como fallback.
- Interface em inglês (internacionalização).
