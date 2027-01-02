<p align="center">
  <img src="docs/images/icon.png" width="96" alt="Ícone do MediaOrganizer" />
</p>

<h1 align="center">MediaOrganizer</h1>

<p align="center">
  Organizador desktop de séries e filmes: padroniza os nomes dos arquivos com os títulos oficiais do TMDb.<br/>
  Windows · macOS · Linux — um único executável, sem instalar nada.
</p>

<p align="center">
  <a href="https://github.com/t4zo/MediaOrganizer/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/t4zo/MediaOrganizer/actions/workflows/ci.yml/badge.svg" /></a>
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4" />
  <img alt="Avalonia UI 12" src="https://img.shields.io/badge/Avalonia_UI-12-8B44AC" />
  <img alt="Plataformas" src="https://img.shields.io/badge/plataformas-Windows%20%7C%20macOS%20%7C%20Linux-informational" />
  <img alt="Licença MIT" src="https://img.shields.io/badge/licen%C3%A7a-MIT-green" />
</p>

<p align="center">
  <img src="docs/images/preview-light.png" alt="Prévia das renomeações" width="860" />
</p>

---

## O que ele faz

Transforma nomes de download como

```
Better.Call.Saul.S01E01.1080p.BluRay.x265-RARBG.mp4
Band of Brothers E01.mkv
Dark.S01E01.1080p.WEB.x265-GRP.en.srt
```

em

```
Better Call Saul S01E01 - Uno.mp4
Band of Brothers S01E01 - Currahee.mkv
Dark S01E01 - Geheimnisse.en.srt
```

seguindo o padrão **`[Nome da Série] SXXEXX - [Nome do Episódio].[extensão original]`**.

| Funcionalidade | Detalhes |
| --- | --- |
| **Nomes oficiais** | Série e episódios vêm do [TMDb](https://www.themoviedb.org/). Se o arquivo não tiver o nome do episódio, ele é buscado na internet. |
| **Sem chave ou sem internet** | Também renomeia só com os títulos que já estão nos nomes dos arquivos, e com o que já foi consultado antes no TMDb. Os títulos oficiais podem ser aplicados depois. |
| **Idioma original** | Títulos no idioma original da obra (ex.: *Dark* em alemão). Para idiomas que não usam alfabeto latino (coreano, japonês...), usa o inglês (ex.: *Squid Game*). Nunca usa traduções. |
| **Prévia editável** | Nada é renomeado antes de você revisar. Cada novo nome pode ser editado e cada arquivo pode ser desmarcado. |
| **Desfazer** | Todo lote aplicado fica no **Histórico** e pode ser desfeito com um clique. |
| **Legendas** | `.srt`, `.ass`, `.vtt`... são renomeadas junto com o vídeo, com o código do idioma (`.en`, `.pt-BR`, `.forced`). Inclui o padrão `Subs/<release>/3_English.srt`. |
| **Subpastas preservadas** | Arquivos em subpastas (ex.: `Better.Call.Saul.S01.1080p.BluRay.x265-RARBG/`) são renomeados onde estão; nada é movido. |
| **"Nada foi alterado"** | O app guarda uma impressão digital (hash) de cada pasta processada. Se nenhum arquivo entrou ou saiu, a pasta não é reprocessada e você é avisado. |
| **Lixo de release** | Lista `RARBG.txt`, `PSArips.com.txt`, `.nfo`, pastas vazias... para enviar à **Lixeira** (nunca apaga definitivamente). |
| **Filmes** | Renomeia para `Filme (Ano)/Filme (Ano).ext`, criando a pasta quando o arquivo está solto. |
| **Especiais** | Episódios `S00E01` e pastas `Specials`/`Season 00` usam os títulos da temporada 0; especiais sem número são sugeridos pelo título e só são aplicados se você marcar. |
| **Baixar legendas** | Encontra as legendas que faltam em `pt-BR` e `en` (configurável), contando as embutidas no MKV como “já tem”, busca no OpenSubtitles, SubDL e SubSource e baixa só as que você selecionar — ao lado do vídeo, ocultas, ou embutidas no MKV. |
| **Coleção** | Mostra o que estreia nos próximos 30 dias e as capas das suas séries, primeiro as incompletas. Dentro de cada uma, todos os episódios por temporada com a situação de cada um (na pasta, faltando, não exibido). Exporta os faltantes em CSV ou texto. |
| **Atualização com um clique** | Avisa quando sai uma versão nova. Você clica em **Atualizar** e o app baixa, confere, se troca e abre de novo. |
| **Tema claro e escuro** | Acompanha o computador, ou fica sempre no que você escolher em **Configurações → Aparência**. |
| **Conflitos** | Se dois arquivos ficariam com o mesmo nome, ou o nome já existe, a linha é bloqueada — nada é sobrescrito. |
| **Portátil** | Configurações e histórico ficam numa pasta `data/` ao lado do executável. |

## Download e uso

Baixe o arquivo do seu sistema na página de [Releases](../../releases/latest) (ou gere você mesmo — veja [docs/BUILDING.md](docs/BUILDING.md)). Não é necessário instalar o .NET.

| Sistema | Arquivo |
| --- | --- |
| Windows 10/11 | `MediaOrganizer-windows-x64.exe` |
| macOS (Apple Silicon: M1/M2/M3/M4) | `MediaOrganizer-macos-arm64.zip` |
| macOS (Intel) | `MediaOrganizer-macos-x64.zip` |
| Linux x64 | `MediaOrganizer-linux-x64.tar.gz` |

O arquivo `SHA256SUMS.txt` traz os checksums para conferir o download.

### Windows

1. Baixe `MediaOrganizer-windows-x64.exe` e coloque-o numa pasta de sua escolha (ex.: `C:\Apps\MediaOrganizer\`). Pode renomeá-lo para `MediaOrganizer.exe`.
2. Dê dois cliques. Se aparecer o aviso do SmartScreen ("O Windows protegeu o computador"), clique em **Mais informações → Executar assim mesmo** (o executável não é assinado digitalmente).

### macOS

1. Baixe o `.zip` do seu processador e dê dois cliques para descompactar: aparece `MediaOrganizer-arm64.app` (ou `-x64.app`).
2. Mova para a pasta **Aplicativos**.
3. Dê dois cliques no app. Na primeira vez, o macOS avisa que não foi possível verificar se ele está livre de malware, porque o app não é assinado com uma conta de desenvolvedor da Apple. Feche o aviso **sem** mover o app para o Lixo e libere a abertura:
   - **macOS 15 ou mais novo:** em **Ajustes do Sistema → Privacidade e Segurança**, desça até **Segurança** e clique em **Abrir Mesmo Assim** (em inglês, *System Settings → Privacy & Security → Open Anyway*). O botão só aparece por cerca de uma hora depois da tentativa de abrir o app.
   - **macOS 14 ou mais antigo:** clique com o botão direito no app → **Abrir** → **Abrir**.

   Se preferir o Terminal, ou se o macOS disser que o app "está danificado", rode (no Intel, troque `arm64` por `x64`):
   ```bash
   xattr -dr com.apple.quarantine /Applications/MediaOrganizer-arm64.app
   ```
4. Se o app não abrir após copiar de outro computador, restaure a permissão de execução:
   ```bash
   chmod +x /Applications/MediaOrganizer-arm64.app/Contents/MacOS/MediaOrganizer
   ```

### Linux

1. Instale as dependências gráficas (se ainda não tiver):
   - Debian/Ubuntu: `sudo apt install libx11-6 libice6 libsm6 libfontconfig1 libicu-dev`
   - Fedora: `sudo dnf install libX11 libICE libSM fontconfig libicu`
   - Arch: `sudo pacman -S libx11 libice libsm fontconfig icu`
2. Baixe `MediaOrganizer-linux-x64.tar.gz`, descompacte e rode:
   ```bash
   tar -xzf MediaOrganizer-linux-x64.tar.gz
   ./MediaOrganizer
   ```
   Se a permissão de execução se perder (ex.: ao copiar por um pendrive), rode `chmod +x MediaOrganizer`.

## Atualizar o app

A partir da versão 1.5, quando sai uma versão nova aparece um aviso no fim do menu. Clique nele, ou abra **Configurações → Sobre**, e escolha **Atualizar**. O app baixa a versão do seu sistema, confere o arquivo, fecha e abre de novo já atualizado. Suas configurações e o histórico continuam como estavam.

- Nada é baixado nem instalado sem o seu clique. Se o app estiver renomeando ou baixando legendas, ele termina antes de reiniciar. Se houver algo que você ainda não aplicou, ele avisa que a versão está pronta e só reinicia quando você clicar em **Reiniciar agora**.
- **Se não der certo**, a versão que você tem continua funcionando, e o app abre a página de [Releases](../../releases/latest) para você baixar e substituir o arquivo à mão. Isso também acontece quando ele não pode gravar na pasta onde está.
- **No macOS**, mova o app para a pasta **Aplicativos** antes da primeira atualização: aberto direto da pasta de downloads, o sistema não deixa que ele se troque.
- **Quem tem a 1.4 ou mais antiga** precisa baixar a 1.5 pela página uma vez.

## Primeiros passos

<img src="docs/images/onboarding.png" alt="Tela de boas-vindas" width="640" />

1. **Crie uma API key gratuita do TMDb** (opcional, mas recomendado — veja [Usar sem o TMDb](#usar-sem-o-tmdb))
   1. Crie uma conta em [themoviedb.org](https://www.themoviedb.org/signup).
   2. Acesse **Configurações → API** ([link direto](https://www.themoviedb.org/settings/api)) e solicite uma chave (uso pessoal).
   3. Copie a **Chave da API** (v3) — ou o **Token de leitura da API** (v4); os dois funcionam.
2. Abra o MediaOrganizer, cole a chave, clique em **Testar** e escolha a pasta da biblioteca (ex.: `E:\Series`, onde cada série está em uma subpasta).
3. Na tela **Organizar**, clique em **Analisar** (ou `F5`).
4. Revise cada pasta da lista à esquerda:
   - <kbd>4 de 4 para renomear</kbd> — pronta para aplicar.
   - <kbd>Confirme a correspondência</kbd> — o app não tem certeza da série; confira o título e clique em **Sim, está certo** ou **Escolher outra**.
   - <kbd>Há conflitos para revisar</kbd> — dois arquivos ficariam com o mesmo nome; edite um deles ou desmarque.
5. Clique em **Aplicar renomeações** (`Ctrl+Enter`). Para voltar atrás, use **Desfazer** na notificação ou na tela **Histórico**.

<img src="docs/images/review.png" alt="Correspondência incerta" width="640" />

Na próxima vez que você analisar a mesma pasta, as séries que não mudaram aparecem como **"Nada alterado desde o último processamento"** e nem consultam a internet:

<img src="docs/images/nothing-changed.png" alt="Nada foi alterado" width="640" />

### Usar sem o TMDb

Na tela de boas-vindas, clique em **Continuar sem chave**. O app monta os nomes com o que já está nos arquivos:

```
Breaking Bad (2008) - S01E01 - Pilot (1080p BluRay x265 Silence).mkv  →  Breaking Bad S01E01 - Pilot.mkv
Better.Call.Saul.S01E01.1080p.BluRay.x265-RARBG.mp4                   →  Better Call Saul S01E01.mp4
```

Com chave, mas sem internet, a tela **Organizar** avisa quais pastas ficaram sem os títulos oficiais e oferece **Usar títulos dos arquivos**. O app nunca faz essa troca sozinho.

- O título fica como está no arquivo (idioma e grafia); se o arquivo não tiver título, o nome sai só com `SXXEXX` e um aviso.
- Arquivos que já estão no padrão não mudam.
- Séries consultadas antes no TMDb continuam com os títulos oficiais, guardados no cache.
- Nomes duvidosos começam desmarcados, para você conferir: filmes sem o ano no nome, um arquivo de outra série no meio da pasta ou um título com palavras que também aparecem em nomes de release ("Internal", "Proper").
- Especiais sem número ficam como estão.
- **Coleção** e **Legendas** precisam do TMDb.

Quando houver chave e conexão, clique em **Analisar** de novo para receber os títulos oficiais.

### Coleção: episódios faltando

Na tela **Coleção**, clique em **Verificar** (`F5`). Para cada série identificada, o app compara os episódios da pasta com a lista oficial do TMDb e mostra as séries em três prateleiras:

- **Próximos episódios**: o que estreia de hoje até daqui a 30 dias e ainda não está na pasta, do mais próximo ao mais distante. As datas são as do TMDb, que costuma usar o dia de estreia no país de origem. Sem nenhuma estreia, a prateleira não aparece.
- **Para completar**: séries com episódios faltando.
- **Completas**.

Os filtros no alto trocam as prateleiras por uma grade só.

<img src="docs/images/collection.png" alt="Tela Coleção" width="640" />

Clique numa capa para abrir a série: **todos** os episódios aparecem por temporada, com a situação de cada um — na pasta, faltando ou ainda não exibido. `Esc` volta para as capas, e `F5` busca novidades só dessa série.

<img src="docs/images/series.png" alt="Série aberta na Coleção" width="640" />

Se uma série não for reconhecida, abra-a e use **Identificar**. No alto da Coleção, **↻** busca novidades de todas as séries no TMDb, e o botão ao lado salva a lista de episódios faltando em CSV (abre no Excel) ou texto.

### Legendas: baixar as que faltam

1. **Configure ao menos um site** em **Configurações → Sites de legendas** (as chaves são gratuitas):
   - **OpenSubtitles.com** — crie a chave em [opensubtitles.com/consumers](https://www.opensubtitles.com/consumers). Usuário e senha são opcionais, mas sem login a cota diária de downloads é bem pequena. É o único que confere o *hash* do arquivo (sincronia garantida).
   - **SubDL** — chave na área de API da sua conta em [subdl.com](https://subdl.com). Consultado quando o OpenSubtitles não tem a legenda ou a cota acabou; também traz pacotes de temporada.
   - **SubSource** — chave no seu perfil em [subsource.net](https://subsource.net). Terceira opção.
   - Use **Testar** em cada um. As mudanças são guardadas sozinhas: a tela **Configurações** não tem botão de salvar.
2. Na tela **Legendas**, escolha Séries ou Filmes e clique em **Procurar** (`F5`). Buscar não gasta a cota: só o que você baixar conta.
3. Revise: cada vídeo mostra o que já tem (inclusive as faixas embutidas no MKV) e, para cada idioma que falta, a legenda escolhida — dá para trocar por outra no menu. O selo **hash** indica que o site confirmou a legenda para aquele arquivo. Itens duvidosos (encontrados só pelo nome, ou quando já existe uma legenda `pt` sem região) começam desmarcados.
4. Clique em **Baixar faltantes** (da série) ou **Baixar selecionadas** (`Ctrl+Enter`). Para voltar atrás, use **Desfazer** na notificação ou no **Histórico**.

**Verificar sincronia.** Quando o vídeo já tem alguma legenda de texto (em qualquer idioma, como arquivo ou embutida no MKV), o botão **Verificar sincronia** do episódio procura opções também nos sites que a busca normal pulou (ela para no primeiro site com casamento confiável), baixa as opções de cada legenda que falta (do OpenSubtitles, até 5 por clique, ajustável em **Configurações → Sites de legendas**; do SubDL e do SubSource, todas) e compara os tempos das falas com essa referência. Cada opção ganha um selo: **96%** (sincronizada), **12% · atrasada 2,0 s**, **outra taxa de quadros** ou **não confere** (outro corte ou episódio), e o menu passa a listar as mais precisas primeiro. O botão vira **Verificar mais (N)** enquanto houver opções sem verificar. A verificação gasta downloads da cota (a dica do botão mostra quantos), mas o arquivo fica em cache: baixar a opção depois não gasta de novo. Opções com **hash** não precisam ser baixadas. Quando a opção escolhida está deslocada (ou feita para outra taxa de quadros), aparece a caixa **Corrigir ao salvar (atrasada 0,4 s)**, já marcada: ao salvar ou embutir, os tempos de todas as falas (SRT, VTT ou ASS/SSA) são regravados com o ajuste medido, sem mexer no texto nem nos estilos; o cache guarda o original e o Histórico registra a correção. Nas sincronizadas com diferença de 0,2 s ou mais a caixa também aparece, mas desmarcada (a diferença pode ser da própria referência); as que não conferem nunca são corrigidas. Para usar uma faixa embutida como referência é preciso o MKVToolNix (`mkvextract`); faixas de imagem (PGS/VobSub) não servem. Sem nenhuma legenda de texto, a referência passa a ser o **áudio do vídeo**: com o [ffmpeg](https://ffmpeg.org/download.html) (no PATH ou em **Configurações → Embutir e sincronizar**), o app decodifica a faixa de áudio original (pulando a dublagem no idioma da legenda; em 5.1, só o canal central, onde fica o diálogo) e detecta os trechos com voz. A análise lê o vídeo inteiro (de 10 s a 1 min por episódio, só na primeira vez; o resultado fica em cache) e é menos precisa que comparar com uma legenda, mas separa bem sincronizada, deslocada e outro episódio.

**Arquivos ocultos.** Por padrão, as legendas baixadas recebem o atributo de oculto (Windows e macOS), sem mudar o nome — os players continuam encontrando. Para vê-las: **Exibir → Itens ocultos** no Explorer ou `Cmd+Shift+.` no Finder. No Linux não há como ocultar sem renomear, então elas ficam visíveis. Desligue em **Configurações → Legendas**.

**Embutir no vídeo (opcional).** Com o [MKVToolNix](https://mkvtoolnix.download/downloads.html) instalado, escolha **Embutir no vídeo (MKV)** ao baixar, ou use **Embutir existentes** para incorporar as legendas que já estão na pasta. O app gera um MKV novo (precisa de espaço livre igual ao tamanho do vídeo), confere se nenhuma faixa se perdeu e só então troca; o original fica em `.mediaorganizer/originals` na pasta da série até você clicar em **Remover backups** no Histórico. MP4 e AVI continuam com o arquivo ao lado.

## Regras de nomeação (resumo)

- Formato: `Série SXXEXX - Título.ext`; vários episódios num arquivo: `Série S04E01-E02 - Título A & Título B.ext`.
- Minisséries sem temporada (`Band of Brothers E01`) viram `S01E01`.
- `.` e `_` dos nomes de download viram espaço; tags técnicas (`1080p`, `x265`, `WEBRip`, `-PSA`, `REPACK`...) são removidas.
- Título oficial sempre que existir no TMDb (corrige `REPACK`, `(1)`, `-The Red Woman`); se o TMDb não tiver o episódio, mantém o título do arquivo.
- Caracteres inválidos em Windows/macOS/Linux são tratados: `1:23:45` → `1.23.45`, `Monster: The Ed Gein Story` → `Monster - The Ed Gein Story`.
- Pastas `Extras`, `Featurettes`, `AudioBooks`... são ignoradas (configurável).
- Especiais (`S00E01`, pastas `Specials`/`Season 00`) usam os títulos da temporada 0; especiais sem número são sugeridos pelo título e começam desmarcados.

Especificação completa: [docs/SPEC.md](docs/SPEC.md).

## Onde ficam os dados

Tudo fica em `data/` **ao lado do executável** (no macOS, ao lado do `.app`), igual nos três sistemas:

| Arquivo | Conteúdo |
| --- | --- |
| `settings.json` | API key do TMDb, chaves dos sites de legenda, tema, pastas ignoradas, padrões de lixo, correspondências escolhidas |
| `processed.json` | Hash de cada pasta já processada ("nada foi alterado") e os caminhos da capa e do fundo no TMDb |
| `history/*.json` | Lotes aplicados (usados para desfazer) |
| `update.json` | Quando o GitHub foi consultado pela última vez e qual é a versão mais nova |
| `update/` | A versão nova enquanto é baixada e trocada; some depois |
| `cache/` | Respostas do TMDb (7 dias), buscas de legendas (`cache/subtitles`, 1 dia) e capas e fundos (`cache/images`, até 200 MB) |

As chaves (e a senha do OpenSubtitles, se informada) ficam em texto puro em `settings.json`. Ao embutir legendas, o app também usa uma pasta oculta `.mediaorganizer` dentro de cada série para temporários e para os vídeos originais guardados.

Para usar outro local, defina a variável de ambiente `MEDIAORGANIZER_DATA`. Se a pasta do executável não puder ser gravada, o app usa a pasta de dados do usuário (`%AppData%\MediaOrganizer`, `~/Library/Application Support/MediaOrganizer` ou `~/.config/MediaOrganizer`).

## Perguntas frequentes

**A série foi identificada errada.** Selecione a pasta e clique em **Alterar**; busque pelo título (de preferência o original ou em inglês). A escolha fica salva.

**Um episódio ficou sem título.** O TMDb não tem esse episódio (ou a numeração difere). O arquivo é renomeado só com `SXXEXX` e aparece com um aviso; você pode digitar o título na prévia.

**Apareceu "Já existe um arquivo com este nome".** Há outro arquivo com o nome de destino (ex.: duas versões do mesmo episódio). Renomeie ou remova uma das cópias.

**Erro de permissão ao renomear.** Verifique se o arquivo não está aberto num player e se você tem permissão de escrita na pasta. Itens que falham ficam registrados no Histórico; o resto do lote é aplicado.

**Baixei as legendas mas não vejo os arquivos.** Elas estão ocultas (veja **Arquivos ocultos** acima). O player encontra normalmente.

**"Cota diária esgotada".** Os sites limitam downloads por dia; o app passa a usar o próximo site configurado. No OpenSubtitles, informar usuário e senha aumenta a cota.

**O app acessa a internet para quê?** Para três coisas:

- **TMDb**: títulos, datas e capas.
- **Sites de legendas**: só os que você configurar.
- **GitHub**: no máximo uma vez por dia, ao abrir, para saber se há versão nova. Vai só a versão do app, nenhum dado seu. Desligue em **Configurações → Sobre → Avisar quando sair uma versão nova**; o botão **Buscar atualização** continua funcionando.

**Quero reprocessar tudo.** Use o botão ↻ ao lado de **Analisar** (reanalisa inclusive pastas sem alterações) ou **Configurações → Esquecer pastas processadas**.

## Documentação

- [docs/BUILDING.md](docs/BUILDING.md) — compilar, testar, rodar e gerar os executáveis em Windows, macOS e Linux.
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — camadas e fluxo interno.
- [docs/SPEC.md](docs/SPEC.md) — especificação independente de linguagem (regras, formatos de arquivo, algoritmos).
- [docs/PORTING.md](docs/PORTING.md) — guia para reimplementar em Go ou Rust.
- [CONTRIBUTING.md](CONTRIBUTING.md) — como contribuir.

## Créditos

- Dados de séries e filmes: [TMDb](https://www.themoviedb.org/). *Este produto usa a API do TMDB, mas não é endossado nem certificado pelo TMDB.*
- Interface: [Avalonia UI](https://avaloniaui.net/) · ícones: [Material Design Icons](https://pictogrammers.com/library/mdi/) (Apache 2.0).

## Licença

[MIT](LICENSE)
