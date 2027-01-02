# Especificação funcional (independente de linguagem)

Este documento descreve **o que** o MediaOrganizer faz, com precisão suficiente para reimplementá-lo em outra linguagem (veja também [PORTING.md](PORTING.md)). A implementação de referência está em `src/MediaOrganizer.Core`. Os casos de conformidade ficam em [`test-cases.json`](test-cases.json) e devem passar em qualquer port.

Convenções: "nome" sempre significa **nome do arquivo sem extensão**, salvo indicação. Comparações de nomes de arquivo ignoram maiúsculas/minúsculas (Windows e macOS não diferenciam), mas uma troca só de maiúsculas é considerada uma mudança.

---

## 1. Biblioteca e varredura

Uma **raiz** é uma pasta escolhida pelo usuário, do tipo `Series` ou `Movie`.

### 1.1 Séries
- Cada **subpasta direta** da raiz é uma série. Arquivos soltos na raiz são ignorados.
- Dentro da série, a varredura é recursiva. Os arquivos **ficam onde estão** (inclusive em subpastas de release); nada é movido e nenhuma pasta é renomeada.

### 1.2 Filmes
- Cada subpasta direta é um filme; se tiver mais de um vídeo, o filme é o **maior** (os demais ficam intactos).
- Cada vídeo solto na raiz também é um filme ("arquivo solto"); suas legendas são os arquivos de legenda na raiz cujo nome começa com o nome do vídeo.

### 1.3 Regras de varredura
- Ignorar entradas ocultas/de sistema e links simbólicos; ignorar pastas cujo nome começa com `.` ou `$` (inclui `.mediaorganizer`, a pasta de trabalho do app).
- **Exceção:** arquivos de **legenda** ocultos entram (o app oculta as legendas que baixa, seção 8B). Arquivos `._*` (AppleDouble do macOS em HDs exFAT/FAT) ficam sempre de fora.
- Ignorar (em qualquer nível) pastas cujo nome esteja na lista configurável, sem diferenciar maiúsculas: `Extras, Featurettes, Behind The Scenes, Deleted Scenes, Interviews, Trailers, Bonus, AudioBooks, Sample, Samples`.
- **Pastas de especiais** — nome casa `^(specials?|season\s*0+|s0+)$` (sem diferenciar maiúsculas): são varridas se a opção `includeSpecials` estiver ligada (padrão) e ignoradas se estiver desligada, **independentemente** da lista acima (configurações da v1.0 ainda trazem `Specials` nela). Vídeos dentro delas, em qualquer nível, são marcados como *vídeos de especiais* (seção 2.6).
- Classificação de cada arquivo, nesta ordem:
  1. **Lixo** se o nome (com extensão) casar com algum padrão curinga (`*`, `?`, sem diferenciar maiúsculas) da lista: `*.nfo, *.url, *.website, *.exe, *rarbg*.txt, *psarips*.txt, www.*.txt, *torrent*.txt, *.torrent, sample*.mkv, sample*.mp4, *-sample.*, Thumbs.db`.
  2. **Vídeo**: `.mkv .mp4 .m4v .avi .mov .wmv .ts .m2ts .webm .mpg .mpeg .flv`.
  3. **Legenda**: `.srt .ass .ssa .sub .idx .vtt .sup`.
  4. Outros: ignorados.
- **Pasta vazia**: subpasta (não a da série) sem nenhum arquivo em toda a sua árvore. Pastas ignoradas nunca contam como vazias.
- Uma série/filme só é listada se tiver ao menos um vídeo ou um lixo.

---

## 2. Interpretação de nomes de download

### 2.1 Normalização de separadores
1. Trocar todo `.` por espaço, **exceto** pontos entre dois dígitos (`1.23.45` é preservado). Regex: `(?<!\d)\.|\.(?!\d)` → `" "`.
2. Trocar `_` por espaço.
3. Colapsar espaços repetidos e aparar.

### 2.2 Marcador de episódio (primeiro que casar, sem diferenciar maiúsculas)
| Ordem | Regex | Exemplo | Temporada |
| --- | --- | --- | --- |
| 1 | `\bS(?<s>\d{1,2})\s?E(?<e>\d{1,3})(?:\s?-?\s?E(?<e2>\d{1,3}))?\b` | `S01E01`, `S04E01-E02`, `S01E01E02` | `s` |
| 2 | `\b(?<s>\d{1,2})x(?<e>\d{2,3})\b` | `2x05` | `s` |
| 3 | `\b(?:E|Ep)\s?(?<e>\d{1,3})\b` | `E01`, `Ep 3` | **1** |

- `e2` só vale se `e2 > e` (senão é ignorado).
- Sem marcador → o arquivo não é um episódio (fica com status *Ignorado*).

### 2.3 Nome da série e ano
- Texto **antes** do marcador, aparado de ` - – _ . [ ( ,`.
- Se terminar com um ano `(19|20)\d\d` (opcionalmente entre parênteses/colchetes) e o ano **não** for o texto inteiro, o ano é separado: `Dark Matter 2024` → (`Dark Matter`, 2024). O ano é só uma dica de busca.

### 2.4 Título do episódio no arquivo
- Texto **depois** do marcador, cortado na primeira **tag técnica** e aparado de ` - – _ . [ ( ,`. Vazio → sem título.
- Tags técnicas (regex, sem diferenciar maiúsculas, com `\b` dos dois lados e `(` ou `[` opcional antes):

```
2160p|1440p|1080p|1080i|720p|576p|480p|4k|uhd|10bit|8bit|hdr10\+?|hdr|dv|dovi|sdr|
web-?rip|web-?dl|blu-?ray|bdrip|brrip|bdremux|remux|hdtv|dvdrip|dvd|hdrip|
x264|x265|h[ .]?264|h[ .]?265|hevc|avc|xvid|av1|
aac\d?|ac3|eac3|ddp?\d?|dd\+|dts(?:-hd)?|truehd|atmos|flac|opus|mp3|\dch|
repack\d?|proper|internal|dublado|legendado|
amzn|nf|dsnp|hmax|atvp|pcok|pmtp|
extended|unrated|remastered|imax          ← palavras de edição
```

### 2.5 Filmes
1. Normalizar (2.1) e cortar na primeira tag (2.4).
2. Procurar anos `[\(\[]?\b(19|20)\d\d\b[\)\]]?` que **não** estejam na posição 0; o **último** é o ano do filme e o título é o texto antes dele (aparado). Sem ano → título = texto inteiro.
   - `2001 A Space Odyssey 1968` → (`2001 A Space Odyssey`, 1968); `Blade Runner 2049 (2017)` → (`Blade Runner 2049`, 2017).

### 2.6 Episódios especiais (temporada 0)
- **Com número** (`S00E01`, em qualquer pasta): seguem as regras normais com temporada 0; os títulos vêm de `tv/{id}/season/0`.
- **Sem número**, apenas para *vídeos de especiais* (1.3):
  1. Texto útil: normalizar (2.1), cortar na primeira tag técnica **sem** as palavras de edição (`Pilot Extended` mantém `Extended`) e remover do início o nome da série — o primeiro, do mais longo para o mais curto, entre: nome da pasta, título preferido, título em inglês e título original. Vazio → sem sugestão.
  2. Normalizar o texto e os títulos da temporada 0 (no idioma da obra e em inglês; títulos genéricos são descartados) com a função de 3.2. Texto normalizado com menos de 4 caracteres → sem sugestão.
  3. Igualdade vence; senão, o título mais longo (≥ 4 caracteres) contido no texto ou que contenha o texto.
  4. Encontrado: destino `Série S00Exx - <título oficial>` com status *Aviso* ("Especial identificado pelo título; confira antes de aplicar.") e `needsConfirmation = true` — o item começa **desmarcado**. Editar o nome remove a marca. Não encontrado: *Ignorado*.
- Casos de conformidade: seção `specialTitles` de `test-cases.json`.

---

## 3. Identificação no TMDb

API v3 `https://api.themoviedb.org/3/`. Autenticação: se a chave começa com `eyJ` (token v4/JWT) → cabeçalho `Authorization: Bearer <chave>`; senão → parâmetro `api_key=<chave>`.

| Uso | Endpoint |
| --- | --- |
| Buscar série | `GET search/tv?query=&first_air_date_year=&language=` |
| Buscar filme | `GET search/movie?query=&year=&language=` |
| Detalhes da série | `GET tv/{id}?language=en-US` |
| Temporada | `GET tv/{id}/season/{n}?language=` |
| Detalhes do filme | `GET movie/{id}?language=en-US` |
| Validar chave | `GET configuration` |

Respostas `404` = não encontrado; `401` = chave inválida (erro global). As respostas são cacheadas por 7 dias (chave = caminho + query **sem** a chave). No máximo 8 requisições simultâneas; `429`/falhas transitórias usam retentativa com backoff.

### 3.1 Consultas
- **Séries**: `[nome da pasta limpo (2.5), nome de série mais comum nos arquivos (2.3)]`, ano = ano da pasta ou o mais comum nos arquivos.
- **Filmes**: `[título do nome da pasta, título do nome do arquivo]`, ano = da pasta ou do arquivo.
- Para cada idioma em `[en-US, pt-BR]` (para no primeiro que tiver correspondência exata) e cada consulta: buscar com o ano; se vazio e havia ano, buscar sem ano. Avaliar os 10 primeiros resultados.

### 3.2 Pontuação
`normalizar(x)` = trocar `&` por ` and `, decompor Unicode (NFD) e remover marcas de acento, manter letras/dígitos em minúsculas e trocar o resto por espaço, colapsar espaços.

```
pontos = 100 se normalizar(consulta) == normalizar(título) ou normalizar(título original)
       |  40 se um começa com o outro
       |   0 caso contrário
se há ano e o candidato tem ano: +50 se igual, +20 se diferença ≤ 1, −30 caso contrário
+ min(10, log10(1 + popularidade) × 4)   (inteiro, desempate)
```

O maior vence. **Baixa confiança** se `pontos < 100` ou se o ano do candidato difere do esperado em mais de 1. Depois, os detalhes são lidos em `en-US` (para ter o nome canônico mesmo quando a busca veio em pt-BR).

### 3.3 Correspondência memorizada
Escolhas são salvas por chave `"<Kind>/<nome da pasta>"` (ex.: `Series/Dark`). Uma correspondência é salva automaticamente quando a confiança é alta, quando o usuário escolhe/confirma, ou ao aplicar.

### 3.4 Sem o TMDb (sem chave ou sem conexão)
- **Sem resposta** (sem internet, tempo esgotado, erro 5xx): a pasta fica com status `TmdbUnavailable`, sem plano. O app **não** troca sozinho para os títulos dos arquivos: o usuário escolhe "Usar títulos dos arquivos" ou tenta de novo. Depois da primeira pasta sem resposta, as seguintes da mesma análise usam só o cache, sem esperar novas retentativas.
- **Modo offline** — sem chave (todas as pastas), ou nas pastas `TmdbUnavailable` quando o usuário faz essa escolha (vale até a próxima vez que ele mandar analisar; as outras pastas não mudam). Nenhuma requisição é feita. Para cada pasta:
  1. fingerprint igual → `AlreadyProcessed` (seção 8);
  2. tudo o que a pasta precisa está no cache, **mesmo vencido**, e a correspondência é confiável → plano normal, com títulos oficiais. Um arquivo de cache ilegível vale como ausente;
  3. senão, a pasta inteira usa os títulos dos arquivos (abaixo). A correspondência fica vazia; se já havia uma memorizada (3.3), ela acompanha o novo nome da pasta.
- Planos feitos só com o cache ou com os títulos dos arquivos **não** gravam `processed.json`, para que uma análise com o TMDb ainda aplique os títulos oficiais atuais.

**Leitura dos nomes** (seção 2, com estas diferenças):
- Pontuação preservada: com o código do episódio entre espaços (`\sS01E01(\s|$)`), nenhum `.` ou `_` é separador. Senão, só vira espaço o `.` no meio de uma palavra; ficam os do fim (`Mr.`), as reticências e as siglas (`^\W*(\p{L}\.){2,}\p{L}?\W*$`).
- `[Grupo]` no início é removido (`[SubsPlease] Frieren`). Em séries, se só houver o grupo, o arquivo não traz o nome da série. Em filmes, só se depois dele vier uma letra (`[REC] 2` é o título). Um par de colchetes ou parênteses do título não é separado.
- Também são tags: qualquer `\d{3,4}[pi]` e `8bits`/`10bits`/`12bits`.
- **Tags que também são palavras** (`proper`, `internal`, `dvd`, `opus`, `atmos` e as de edição): se houver mais palavras entre ela e a próxima tag de outro tipo (ou o fim do nome), ela faz parte do título. O item recebe *Aviso* e `needsConfirmation`, assim como quando o nome não tem nenhuma tag de outro tipo. Em filmes, uma tag depois do ano sempre corta.
- No fim do título são removidos, repetidamente: `WEB`, `WEB DL` e `WEB Rip`; `DUAL`, `MULTi`, `HULU`, idiomas e afins escritos como nos releases (`GERMAN`, `iTALiAN`); e, em qualquer grafia, `Dual Audio`, `German DL` etc. Um título que seja só `Dual`, `Multi` ou um idioma é removido com *Aviso* e `needsConfirmation`. Em filmes com ano nada disso se aplica: o título termina no ano.
- Um "ano" maior que o ano atual + 1 faz parte do título (`Blade Runner 2099`).

**Episódios**
- Nome que já está no padrão, `^(?<show>.*[^\s-]) S\d{2}E\d{2,3}(-E\d{2,3})?( - (?<title>\S.*))?$` sem `[Grupo]` nem tags de release na série (as que também são palavras são aceitas: `Extended Family`): sem tag no título → **não muda**. Com uma única tag que não seja resolução (`Proper`, `The DVD`) → a sugestão sem ela aparece como *Aviso* com `needsConfirmation`, assim como as legendas do vídeo. Com resolução (`\d{3,4}[pi]`) ou mais de uma tag → regra normal.
- Nome da série da pasta: o mais comum nos arquivos, comparando `normalizar` (3.2) sem os espaços e sem o ano do fim. No empate, vence o que é igual ao da pasta e, depois, o que tem arquivo no padrão. Grafia: a dos arquivos já no padrão; senão, a da pasta, se `normalizar` der o mesmo resultado e ela não usar `.`/`_` como espaço; senão, a mais comum.
- Se nenhum arquivo traz o nome da série, vale o da pasta limpo (2.5), sem a temporada no fim (`S01`, `Season 1`, `1ª Temporada`) e com o ano, se for futuro.
- Arquivo com o nome de **outra** série → mantém o próprio nome, com *Aviso* e `needsConfirmation`.
- Sem título no arquivo → `Série SXXEXX`, com *Aviso*. Especiais sem número → *Ignorado*.

**Filmes**: entre nome da pasta e nome do arquivo, vale o primeiro no formato `Título (Ano)`; senão, o primeiro com ano (2.5); senão, o primeiro com título. Se os dois têm ano, mas títulos (comparados como acima) ou anos diferentes, vale o do arquivo — a menos que só a pasta esteja no formato `Título (Ano)`. Sem ano, ou com nomes diferentes → itens com *Aviso* e `needsConfirmation`.

Casos de conformidade: seções `fileTitles` e `fileMovies` de `test-cases.json`.

---

## 4. Idioma dos títulos

- **Idiomas de alfabeto latino** (ISO 639-1): `af bs ca cs cy da de en eo es et eu fi fo fr ga gl hr hu id is it la lb lt lv ms mt nb nl nn no pl pt ro sk sl sq sv sw tl tr vi`.
- Nome da série: `original_name` se o idioma original for latino; senão `name` em inglês.
- Episódios: idioma = idioma original se latino e diferente de `en`; senão `en-US`.
- **Título genérico** (vazio ou casa `^(episode|episódio|episodio|épisode|folge|aflevering|afl\.?|odcinek|avsnitt|jakso|bölüm|puntata|capítulo|capitulo|epizoda|epizód|afsnit|episodi)\s*\d+$`, sem diferenciar maiúsculas): buscar o mesmo episódio em `en-US`; se também for genérico, manter o original.
- Episódio inexistente no TMDb → usar o título do arquivo (2.4), se houver, com aviso.

---

## 5. Formato dos nomes

### 5.1 Sanitização (aplicada a títulos de série, episódio e filme)
Em ordem:
1. `:` entre dígitos → `.` (`1:23:45` → `1.23.45`).
2. `\s*:\s+` → ` - ` (`Monster: The Ed Gein Story` → `Monster - The Ed Gein Story`).
3. `:` restante → `-`; `/` e `\` → `-`; `"` → `'`.
4. Remover `< > | ? *` e caracteres de controle `\x00-\x1F`.
5. Colapsar espaços, aparar, remover `.` e espaços do **final**.
6. Nomes reservados do Windows (`CON PRN AUX NUL COM1-9 LPT1-9`) recebem `_` no fim.

### 5.2 Episódio
```
<Série> S<tt>E<ee>[-E<ff>][ - <Título>].<extensão original>
```
`tt/ee/ff` com 2 dígitos. Em arquivos com vários episódios, os títulos distintos são unidos por ` & `. Sem título → sem o ` - `.

### 5.3 Filme
```
<Título> (<Ano>)/<Título> (<Ano>).<extensão original>
```
Sem ano → só `<Título>`. Arquivo solto: o destino é uma nova pasta na raiz. Filme em pasta: o vídeo é renomeado dentro da pasta e, **por último**, a pasta é renomeada.

### 5.4 Legendas
Novo nome: `<novo nome base do vídeo>[.<idioma>][.<flag>].<extensão original>`, **na mesma pasta onde a legenda já está**. Se o nome repetir, acrescentar `.2`, `.3`… antes da extensão.

Encontrar o vídeo dono (primeira regra que funcionar):
1. Mesma pasta e o nome da legenda começa com o nome do vídeo (o mais longo vence). Trecho analisado = o que sobra depois do nome do vídeo.
2. Padrão RARBG: legenda em `<pasta do vídeo>/Subs/<nome do vídeo>/…`. Trecho = nome da legenda (ex.: `3_English`).
3. Legenda em pasta `Sub`, `Subs`, `Subtitle(s)` ou `Legenda(s)` e **um único** vídeo na pasta acima. Trecho = nome da legenda.
4. Mesmo `SxxExx` (2.2) que um vídeo da mesma pasta ou da pasta acima. Trecho = os 3 últimos tokens do nome.
5. Nenhum → legenda ignorada.

Idioma/flag do trecho: se casar `pt[\s._-]?br|\bpob\b|brazil` → `pt-BR`. Quebrar em tokens por `[\s._\-()\[\]]+`; `forced` → flag `forced`; `sdh|cc|hi` → flag `sdh`; o primeiro token da tabela de idiomas (nomes e códigos ISO 639-1/639-2, ex.: `English/eng/en → en`, `Portuguese/por/pt → pt`, `Spanish/spa/es → es`) define o idioma. Tabela completa em `SubtitleMatcher.cs`.

---

## 6. Plano, status e conflitos

Cada item: `{tipo: Video|Subtitle|Folder, origem, destino, status, mensagem, needsConfirmation}`. Itens com `needsConfirmation` começam desmarcados na prévia.

| Status | Significado | Aplicável |
| --- | --- | --- |
| `Ok` | será renomeado | sim |
| `Warning` | será renomeado com ressalva (título não encontrado) | sim |
| `Unchanged` | origem == destino (comparação exata) | — |
| `Skipped` | não foi possível determinar o destino | — |
| `Conflict` | bloqueado | não |

**Conflitos** (considerando só itens aplicáveis):
- dois itens com o mesmo destino (sem diferenciar maiúsculas) → todos em conflito;
- o destino já existe em disco e **não** é o próprio arquivo com outra caixa → conflito;
- nome de destino vazio → conflito.

Edições do usuário recalculam o status do item e os conflitos da pasta.

**Status da pasta**: `NeedsReview` se baixa confiança ou algum conflito; senão `Changes` se há algo aplicável; senão `NoChanges`. Também: `AlreadyProcessed` (seção 8), `NotFound`, `TmdbUnavailable` (3.4), `Error`. Pastas com baixa confiança não são aplicadas até o usuário confirmar.

---

## 7. Aplicação e desfazer (journal)

1. Ordenar: arquivos primeiro, pastas por último.
2. **Antes** de mover qualquer coisa, gravar o journal em `data/history/<id>.json` com todas as operações `Pending`. `id = yyyyMMdd-HHmmss-<6 hex>`.
3. Para cada operação: criar a pasta de destino se preciso; mover **sem sobrescrever**. Troca só de maiúsculas: mover para `<destino>.mo-tmp` e depois para o destino. Marcar `Done` ou `Failed` (+ mensagem). Regravar o journal a cada 25 operações e no fim.
4. **Desfazer**: percorrer as operações `Done` em ordem inversa movendo `to → from`; marcar `Undone`; se a pasta de onde o arquivo saiu ficou vazia e não é a pasta de destino original, removê-la (pasta criada para filme solto). Gravar `undoneAt`.

Cada operação tem um `kind` (ausente = `Move`, compatível com journals da v1.1):

| `kind` | Aplicação | Desfazer |
| --- | --- | --- |
| `Move` | mover `from → to` (acima) | mover `to → from` |
| `Create` | arquivo criado em `to` (legenda baixada); `from` = `"<site>:<id>"` | mandar `to` para a Lixeira |
| `Embed` | faixas embutidas no vídeo `to`; `from` = backup do original (vazio se não guardado); `addedTrackIds` = IDs do mkvmerge das faixas novas; `note` = idiomas | com backup: `to` para a Lixeira e backup de volta para `to`; sem backup: remux sem as faixas `addedTrackIds` |

Operações `Create` e `Embed` também são gravadas `Pending` **antes** de baixar/embutir (seção 8B).

Formato (camelCase, enums como texto):
```json
{
  "id": "20261019-235101-a1b2c3",
  "createdAt": "2026-10-19T23:51:01-03:00",
  "libraryPath": "E:\\Series",
  "kind": "Series",
  "description": "Dark: 4 arquivo(s)",
  "folderKeys": ["Series/Series/Dark"],
  "operations": [
    { "from": "E:\\Series\\Dark\\Dark.S01E01.mkv", "to": "E:\\Series\\Dark\\Dark S01E01 - Geheimnisse.mkv",
      "isDirectory": false, "state": "Done", "error": null }
  ],
  "undoneAt": null
}
```

Lixo é enviado à Lixeira do sistema (Windows: Shell `SHFileOperation` com `FOF_ALLOWUNDO`; macOS: mover para `~/.Trash`; Linux: especificação freedesktop.org — `~/.local/share/Trash/files` + `info/*.trashinfo`). Nunca é apagado definitivamente.

---

## 8. Fingerprint ("nada foi alterado")

**Chave da pasta**: `"<Kind>/<nome da pasta raiz>/<nome da pasta>"` (ex.: `Series/Series/Dark`) — não usa caminho absoluto, para o mesmo HD funcionar em `E:\Series`, `/Volumes/HD/Series` ou `/mnt/hd/Series`.

**Hash**: XxHash128 (saída em hex minúsculo) sobre os bytes UTF-8 de:
```
"v<RulesVersion>|tmdb:<id>\n"
+ para cada arquivo (vídeos + legendas), ordenado por comparação ordinal:
  "<caminho relativo à pasta, com '/'>|<tamanho em bytes>\n"
```
`RulesVersion` = 3 (v1.0 = 1; v1.1 = 2 por causa dos especiais; v1.2 = 3 porque legendas ocultas passaram a entrar na varredura — incrementar sempre que as regras de nomeação ou de varredura mudarem). A data de modificação **não** entra (precisão diferente entre NTFS/exFAT/APFS/ext4). Para filmes soltos o caminho é relativo à raiz.

**Quando gravar**: (a) ao analisar uma pasta que já está toda no padrão (`NoChanges`) com correspondência confiável; (b) após aplicar um plano com títulos do TMDb (não só do cache, 3.4), se **todas** as mudanças da pasta foram aplicadas com sucesso — recalculado a partir da pasta reescaneada (no caso de filme, já com o novo nome).

**Na análise**: se não for "forçar", existe correspondência memorizada, o registro tem o mesmo id do TMDb e o hash atual é igual → status `AlreadyProcessed` com a mensagem *"Nada foi alterado desde o último processamento."*, **sem** consultar o TMDb. Se todas as pastas estiverem assim, a interface mostra um aviso geral. Desfazer remove os registros das pastas afetadas.

`data/processed.json`:
```json
{
  "version": 1,
  "folders": {
    "Series/Series/Dark": {
      "hash": "9f1c…",
      "tmdbId": 70523,
      "processedAt": "2026-10-19T23:51:02-03:00",
      "posterPath": "/capa.jpg",
      "backdropPath": "/fundo.jpg"
    }
  }
}
```
`posterPath` e `backdropPath` são os caminhos de imagem devolvidos pelo TMDb (`null` se a obra não tiver), para mostrar a capa e o fundo de uma pasta `AlreadyProcessed` sem consultar o TMDb. São gravados junto com o fingerprint. Um registro novo da mesma obra (mesmo `tmdbId`) feito sem conhecer as imagens mantém as que já estavam guardadas; se a obra mudou, elas são descartadas. Registros antigos não têm os campos: nesse caso, usa a resposta do TMDb que estiver no cache, se houver.

---

## 8A. Coleção (episódios faltando)

Somente para séries. Usa a mesma varredura (1.1–1.3) e as **correspondências memorizadas** (3.3).

1. Pasta sem correspondência memorizada → identificação automática com as mesmas consultas e pontuação da tela Organizar (3.1–3.2). Confiável → memorizada (3.3) e usada. Incerta ou não encontrada → status `NoMatch` com a mensagem para "Identificar" (a incerta não é memorizada). Erro de rede → `Error`.
2. Detalhes: `tv/{id}?language=en-US`. Temporadas = `seasons[].season_number` (ou `1..number_of_seasons` se ausente) ∪ temporadas presentes nos arquivos. A temporada 0 só entra com `includeSpecials` ligado.
3. Episódios de cada temporada: `tv/{id}/season/{n}` no idioma da seção 4; títulos com o mesmo fallback para inglês.
4. **Presentes**: `SxxExx` dos vídeos (2.2); `S04E01-E02` conta os dois.
5. **Todos** os episódios oficiais da temporada são listados, na ordem do TMDb, cada um com uma situação. **Exibido** = `air_date` (formato `yyyy-MM-dd`) ≤ hoje (data local):

   | Exibido | Na pasta | Situação | Conta no progresso |
   | --- | --- | --- | --- |
   | sim | sim | `Present` — "Na pasta" | presente e esperado |
   | sim | não | `Missing` — "Faltando" | esperado |
   | não (futuro ou sem data) | não | `Upcoming` — "Não exibido" | não |
   | não (futuro ou sem data) | sim | `PresentNotAired` — "Na pasta (ainda não exibido)" | não |

   Arquivos de episódios que o TMDb não lista são desconsiderados.
6. Temporadas sem nenhum episódio oficial são omitidas.
7. Status da série: `Incomplete` se alguma temporada **regular** (≠ 0) tiver faltando; senão `Complete`. Os especiais aparecem à parte e não entram no progresso (`presentes / exibidos` das temporadas regulares).
8. "Atualizar" refaz as chamadas ignorando o cache (a resposta nova substitui a cacheada).

**Próxima estreia** de uma série: entre os episódios das temporadas regulares que não estão na pasta, a menor `air_date` de hoje a hoje + 30 dias (os dois dias contam), com todos os episódios daquele dia. O que sai hoje entra mesmo já contando como exibido (`Missing`). Sem nenhum, a série não tem próxima estreia.

**Na interface**: as séries aparecem como capas em até três prateleiras. "Próximos episódios" traz as que têm próxima estreia, por data e depois por nome, e some quando não há nenhuma; a mesma série também aparece na prateleira dela. "Para completar" (`Incomplete`, `NoMatch` e `Error`) e "Completas" vão em ordem alfabética. Em "Próximos episódios", o dia é "Hoje", "Amanhã", o dia da semana (de 2 a 6 dias) ou a data ("11 de jan", "1º de fev"), e os episódios são `S01E02 Título`, `S01E02–E04` quando são seguidos ou `S01E02 e mais 2`. O dia é refeito ao voltar para a tela, porque o app pode ficar aberto de um dia para o outro. Com um filtro ou uma busca, vira uma grade só. Clicar numa capa abre a série, com as temporadas lado a lado (ou numa lista, quando não cabem) e a tabela de episódios da temporada escolhida; a primeira temporada regular começa escolhida e os especiais ficam por último. `Esc` volta para as capas. `F5` verifica a coleção; com uma série aberta, atualiza só ela, ignorando o cache.

**Exportação** (somente faltando das temporadas regulares, séries em ordem alfabética):
- CSV com `;`, UTF-8 com BOM, cabeçalho `Série;Temporada;Episódio;Título;Exibido em`; data `yyyy-MM-dd`; campos com `;`, `"` ou quebra de linha entre aspas (aspas duplicadas).
- Texto: por série, `"<Série> — faltam N episódio(s)"` seguido de linhas `"  SxxEyy  Título  (dd/MM/yyyy)"`.

---

## 8B. Legendas faltantes (buscar e baixar)

Séries e filmes. Usa a mesma varredura (1.1–1.3) e as **correspondências memorizadas** (3.3); sem uma, identifica automaticamente como a Coleção (8A, passo 1).

### 8B.1 Idiomas desejados
Lista `subtitleLanguages` em ordem de prioridade (padrão `pt-BR`, `en`), normalizada: `pt-br`, `PT_BR`, `pob` → `pt-BR`; `EN`, `eng`, `English`, `en-US`, `en-GB` → `en` (inglês não diferencia região); `por` → `pt`. Com `downloadForcedSubtitles`, cada idioma também pede a versão **forçada**. Forçada e normal são tipos diferentes; SDH conta como normal.

### 8B.2 O que o vídeo já tem
- **Externas**: legendas associadas ao vídeo pelas regras da seção 5.4, com idioma e flag do nome. Sem idioma no nome → "legenda sem idioma" (gera dúvida, abaixo).
- **Embutidas** (só MKV/MKA/WebM, se `checkEmbeddedSubtitles`): faixas `TrackType = 17` lidas do elemento `Tracks` (pelo `SeekHead`; arquivo corrompido = nenhuma faixa). Idioma: `LanguageBCP47` (se diferente de `und`) vale mais que `Language` (ISO 639-2; ausente = `eng`, padrão do Matroska); `und` sem BCP47 → idioma pelo nome da faixa. `por`/`pt` vira `pt-BR` só se o nome da faixa citar Brasil (`pt-br`, `pob`, `brazil`, `brasil`). Flags `FlagForced` e `FlagHearingImpaired` (ou "forced"/"SDH" no nome).

**Faltando**:
- modo `All`: cada idioma desejado sem legenda do mesmo tipo;
- modo `FirstAvailable` (por tipo, normal e forçada separados): os idiomas da lista **antes** do primeiro já presente (com `pt-BR` presente nada falta; com só `en` presente ainda falta `pt-BR`; sem nenhum, todos — e na busca fica só o primeiro que algum site tiver).

**Dúvida** (item começa desmarcado, com mensagem): existe legenda externa sem idioma; ou falta `pt-BR` e existe `pt` sem região.

### 8B.3 Busca nos sites
Por vídeo com falta: consulta com hash do OpenSubtitles do arquivo (tamanho + soma dos `ulong` little-endian dos 64 KB iniciais e finais, 16 dígitos hex), IMDb ID (`movie/{id}` para filmes, `tv/{id}/external_ids` para séries; sem IMDb usa o TMDb ID), temporada/episódio (séries; sem `SxxExx` no nome → "não identificado", sem busca) e os idiomas faltantes.

Sites, nesta ordem, só os ativados e com chave: **OpenSubtitles** → **SubDL** → **SubSource**. Um idioma deixa de ser pedido aos sites seguintes quando já tem candidato **confiável** (hash confirmado ou encontrado por ID + temporada/episódio). Legendas de tradução automática/IA ficam de fora salvo `includeMachineTranslated`. Buscas ficam em cache por 1 dia (`refresh` ignora).

**Pontuação** (maior primeiro; empate: mais downloads): hash +100; ID +40; mesmo grupo de release (`-NTb`) +20; mesma fonte (WEB-DL, WEBRip, BluRay, HDTV, DVD) +10; mesma resolução +5; SDH conforme `subtitleHearingImpaired` (`Avoid`: normal +5, SDH −30; `Prefer`: SDH +5); pacote de temporada −10. Grupo, fonte e resolução vêm do nome **atual** do vídeo.

**Erros dos sites**: cota diária esgotada (OpenSubtitles HTTP 406; SubDL 429 com `daily_limit`/`api_download_limit_exceeded`; SubSource 429 com liberação a mais de 30 min) e chave recusada tiram o site de uso na sessão (até a renovação, se informada, ou até salvar as Configurações). Limite de requisições curto e falhas de rede são passageiros. Repetições automáticas: só falhas de rede/5xx (2 vezes) e 429 com `Retry-After` ≤ 10 s (1 vez); nunca 429/406 de cota.

### 8B.4 Itens e seleção inicial
Um item por vídeo e idioma faltante: `Found` (candidatos ordenados), `NotFound`, `Conflict` (já existe arquivo com o nome de destino) ou `Error`. Começam **marcados** os `Found` com candidato confiável e sem dúvida.

### 8B.5 Salvar
- **Arquivo** (padrão): `<nome base do vídeo>.<idioma>[.forced|.sdh].<formato>` na pasta do vídeo (`.sdh` quando o candidato é SDH), sem sobrescrever (grava `<destino>.mo-tmp` e move). Texto (`srt`, `ass`, `ssa`, `vtt`) é convertido para **UTF-8 com BOM** (UTF-8 válido, UTF-16 com BOM ou, senão, Windows-1252). Com `hideSubtitleFiles`, recebe o atributo oculto (Windows: `Hidden`; macOS: `UF_HIDDEN`; Linux: não suportado). O nome nunca começa com ponto.
- **Embutir** (`subtitleOutput = Embed`, só MKV; demais formatos caem para arquivo): todas as legendas do vídeo numa só passada do `mkvmerge`:
  ```
  mkvmerge --gui-mode -o <pasta>/.mediaorganizer/tmp/<nome>.<aleatório>.mkv <vídeo>
    [para cada legenda] --language 0:<código> --track-name 0:<nome> --default-track-flag 0:no
                        [--forced-display-flag 0:yes] [--hearing-impaired-flag 0:yes] --sub-charset 0:UTF-8 <legenda>
  ```
  Nome da faixa: `Português (Brasil)`, `English`… + ` (Forçada)` ou ` (SDH)`. Antes: espaço livre ≥ 105% do vídeo. Depois: código de saída 0/1, a saída tem **todas as faixas originais na mesma posição** (mesmo tipo e codec) mais as novas no fim e não é menor que o original — senão o temporário é apagado e o original fica intacto. Troca: original → `.mediaorganizer/originals/<nome>` (com `keepOriginalAfterEmbed`) ou Lixeira; temporário → nome do original. `addedTrackIds` = posições das faixas novas.
- **Embutir existentes**: o mesmo, com as legendas externas de texto de um MKV; cada legenda usada vai para `.mediaorganizer/originals/` como operação `Move` do mesmo lote.
- Uma cota esgotada no meio do lote marca como `Failed` os itens restantes daquele site, sem nova chamada; os de outros sites seguem.
- Se a pasta estava registrada como "nada foi alterado" (seção 8), o fingerprint é regravado depois, e ela continua assim.

`mkvmerge` procurado em: caminho configurado (arquivo ou pasta) → `PATH` → `Program Files\MKVToolNix` (Windows) / Homebrew e `/Applications/MKVToolNix-*.app` (macOS) / `/usr/bin`, `/usr/local/bin`, `/snap/bin` (Linux).

---

## 9. Dados do aplicativo

Pasta `data/`, resolvida nesta ordem:
1. variável de ambiente `MEDIAORGANIZER_DATA`;
2. em desenvolvimento, a pasta que contém `MediaOrganizer.slnx` (procurando a partir do executável para cima);
3. no macOS, se o executável está em `X.app/Contents/MacOS`, a pasta que contém o `.app`;
4. a pasta do executável;
5. se a escolhida não for gravável: pasta de dados do usuário (`%AppData%`, `~/Library/Application Support`, `~/.config`) + `/MediaOrganizer`.

`settings.json`:
```json
{
  "tmdbApiKey": "…",
  "skipTmdbKey": false,
  "lastLibraryPath": "E:\\Series",
  "lastKind": "Series",
  "theme": "System",
  "checkForUpdates": true,
  "renameSubtitles": true,
  "includeSpecials": true,
  "ignoredFolders": ["Extras", "Featurettes", "…"],
  "junkPatterns": ["*.nfo", "…"],
  "subtitleLanguages": ["pt-BR", "en"],
  "subtitleLanguageMode": "All",
  "downloadForcedSubtitles": false,
  "subtitleHearingImpaired": "Avoid",
  "checkEmbeddedSubtitles": true,
  "includeMachineTranslated": false,
  "hideSubtitleFiles": true,
  "subtitleOutput": "File",
  "mkvMergePath": null,
  "keepOriginalAfterEmbed": true,
  "openSubtitles": { "enabled": true, "apiKey": "…", "username": "…", "password": "…" },
  "subDl": { "enabled": true, "apiKey": "…" },
  "subSource": { "enabled": true, "apiKey": "…" },
  "matches": { "Series/Dark": 70523, "Series/Round 6": 93405 }
}
```
`skipTmdbKey` = o usuário escolheu "Continuar sem chave"; as boas-vindas não aparecem de novo. `theme` = `System` (acompanha o computador; padrão, também quando o campo não existe), `Light` ou `Dark`. A tela Configurações não tem botão Salvar: escolhas são gravadas na hora e textos, ao sair do campo, da tela ou do app. O tema muda na hora; o resto vale a partir da próxima análise. Se não der para gravar (disco cheio, pasta só de leitura), o app avisa, a mudança vale enquanto ele estiver aberto e a gravação é tentada de novo na próxima mudança e ao fechar. `checkForUpdates` liga a consulta automática e o aviso da seção 10. Toda gravação é atômica (escreve `arquivo.tmp` e substitui). Configurações sem os campos de legenda (v1.1) recebem os padrões acima. Chaves e a senha do OpenSubtitles ficam em texto puro, como a chave do TMDb.

`cache/` guarda as respostas do TMDb (7 dias; vencidas, só servem ao modo offline) e, em `cache/subtitles/`, as buscas nos sites de legenda (1 dia; a chave do site nunca entra na chave do cache). Em `cache/images/` ficam as capas e os fundos baixados de `https://image.tmdb.org/t/p/<tamanho><caminho>` (`w154` nas listas, `w342` na Coleção, `w1280` nos fundos), até 200 MB; passando disso, saem as imagens usadas há mais tempo. Cada arquivo começa com 16 bytes, o XxHash128 da imagem que vem em seguida: se não conferir (queda de energia no meio da gravação), o arquivo é descartado e a imagem é baixada de novo. Imagem é decoração: qualquer falha ao baixar deixa um desenho neutro no lugar, sem erro para o usuário, e a mesma imagem só é pedida de novo depois de 10 s.

---

## 10. Atualização do app

**Consulta.** `GET https://api.github.com/repos/t4zo/MediaOrganizer/releases/latest`, que ignora pré-lançamentos. Da resposta valem `tag_name` (com ou sem `v`; outra coisa é ignorada) e, de cada item de `assets`, `name`, `size`, `browser_download_url` e `digest` (`sha256:…`). Automática ao abrir, com `checkForUpdates` ligado, e só se a última que deu certo tem 24 horas ou mais (ou uma data no futuro). "Buscar atualização" consulta sempre. Uma consulta automática que falha não diz nada.

`update.json`:
```json
{ "checkedAt": "2027-01-01T12:00:00+00:00", "latest": "1.6.0" }
```

**Comparação.** Número a número, com três partes (`1.10.0` > `1.9.0`; `1.5.0.0` = `1.5.0`). Só há aviso se a publicada for maior que a do app ou se o app for um pré-lançamento de mesmo número (`1.6.0-rc.1` é mais antigo que `1.6.0`). O aviso aparece no menu, menos nas boas-vindas, e em Configurações → Sobre.

**Atualizar.** Só com o clique do usuário. O app consulta de novo, porque os endereços dos arquivos não ficam guardados, e:

1. Escolhe o arquivo: `MediaOrganizer-windows-x64.exe`, `MediaOrganizer-linux-x64.tar.gz`, `MediaOrganizer-macos-arm64.zip` ou `MediaOrganizer-macos-x64.zip`. Ele precisa ter `digest` e vir de `https://github.com/t4zo/MediaOrganizer/releases/download/`.
2. Baixa para `update/`, com o progresso na tela e "Cancelar". 30 s sem receber nada é uma queda.
3. Confere o tamanho e o SHA-256. Só depois abre o pacote; no macOS, com o `ditto`, que preserva a assinatura. No Windows, se o antivírus segurar o arquivo, tenta de novo por 5 s.
4. Espera terminar o que mexe em arquivos: renomear, desfazer, mandar lixo para a Lixeira, baixar ou embutir legendas e remover vídeos originais. Se fechar jogaria algo fora, não reinicia sozinho: avisa que a versão está pronta, e quem decide a hora é a pessoa, em "Reiniciar agora" (na notificação e em Sobre, aonde o aviso do menu leva). Conta como algo a perder um diálogo aberto; em Organizar, arquivos por renomear, conflitos ou lixo desmarcado; em Legendas, legendas selecionadas.
5. Abre o programa novo com `--finish-update <app> <processo antigo> <arquivo de aviso>`. Ele cria o arquivo de aviso e espera o processo antigo fechar. O antigo só fecha depois de ver o aviso, por até 30 s.
6. O novo copia a si mesmo para `<app>.new`, guarda o antigo em `<app>.old`, troca e abre o app no lugar de sempre, com `--updated`.
7. Ao abrir a janela, o app aberto assim apaga `<app>.new`, `<app>.old` e `update/` e conta o que aconteceu. Se um deles estiver em uso, tenta de novo por 5 s. O sumiço de `<app>.old` é o sinal de que a troca terminou, e quem trocou fecha. Toda versão futura precisa manter esse passo.
8. Se a troca falhar, o sistema recusar o programa no lugar definitivo ou ele fechar com erro antes de abrir a janela (até 30 s), quem trocou põe `<app>.old` de volta e abre a versão antiga com `--update-failed`.

O app não se troca quando roda do código-fonte, num processador sem arquivo publicado, no macOS fora de um `.app`, ou sem permissão para gravar na pasta onde está. Nesses casos "Atualizar" abre a página da versão.

**Falhas.** Em todas, a versão atual continua no lugar:

| O que houve | O que o app diz | Abre a página |
| --- | --- | --- |
| Queda, tempo esgotado ou disco cheio | "O download foi interrompido. Tente de novo." | não |
| Tamanho, SHA-256 ou pacote errado | "O arquivo baixado não confere com o publicado. Baixe pela página." | sim |
| A versão não traz um arquivo que sirva | continua oferecendo a versão | sim |
| O sistema não abriu o programa novo | "O sistema não deixou abrir a versão nova. Baixe pela página." | sim |
| Outra janela do mesmo app está aberta | "Feche a outra janela do MediaOrganizer e tente de novo." | não |
| A troca falhou, ou a versão nova não abriu no lugar | "Não foi possível trocar o programa. Baixe a versão nova pela página." | sim |

O app nunca remove a marca de quarentena nem contorna um bloqueio do sistema.
