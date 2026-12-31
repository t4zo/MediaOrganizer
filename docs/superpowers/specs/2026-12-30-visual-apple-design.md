# Novo visual do MediaOrganizer (estilo Apple, com vidro)

Estado: **aprovado em 30/12/2026 e implementado em 31/12/2026**. O uso está no [README](../../../README.md); as regras e os arquivos gravados, em [SPEC.md](../../SPEC.md).

Mockups: [quadro "Mockups do MediaOrganizer"](https://claude.ai/artifact/MzWZTcbh9RUNxNqe7in9NV), página "Versão 4, final". O quadro é privado; as imagens abaixo são cópias dele. Pôsteres e fundos são desenhos provisórios: no app, eles vêm do TMDb.

| | |
| --- | --- |
| ![Organizar, claro](2026-12-30-visual-apple-design/organizar-claro.webp) | ![Organizar, escuro](2026-12-30-visual-apple-design/organizar-escuro.webp) |
| ![Coleção](2026-12-30-visual-apple-design/colecao.webp) | ![Série aberta](2026-12-30-visual-apple-design/serie.webp) |
| ![Configurações](2026-12-30-visual-apple-design/configuracoes.webp) | |

Itens marcados com **(P)** são propostas de quem escreveu o documento, não pedidos do usuário.

## 1. Intenção

O app funciona, mas parece um formulário. O objetivo é que ele pareça um app de mídia: a arte da série em destaque, menu e controles flutuando sobre ela como vidro, tipografia grande e listas calmas. A referência é o visual atual da Apple.

### Objetivos

- As telas Organizar, Coleção, série aberta e Configurações ficam como nos mockups, em tema claro e escuro.
- Legendas, Histórico, boas-vindas e diálogos usam o mesmo estilo.
- Tudo o que o app faz hoje continua possível, com os mesmos textos, avisos e atalhos.

### Fora do escopo

- Borda de lente, fusão de botões vizinhos e lente ao pressionar. São da biblioteca LiquidGlassAvaloniaUI, que fica para depois.
- Regras de nomes, busca no TMDb, renomeação, desfazer e legendas.
- Barra de título própria. A do sistema continua acima do conteúdo **(P)**: desenhar uma própria se comporta de forma diferente em cada sistema.

### O que seria um fracasso

- Texto difícil de ler porque a imagem de fundo é clara ou agitada.
- Rolagem travando.
- Uma função que sumiu porque não aparecia no mockup.
- Vidro espalhado pelo código, impossível de trocar depois.
- Pôsteres, listas ou textos passando por baixo do menu lateral.

## 2. Restrições

- Avalonia 12, .NET 10, um executável por sistema, publicação com *trimming*, compilação sem avisos.
- O Core continua sem dependência de interface. Regras de negócio não vão para ViewModels.
- `settings.json` e `processed.json` antigos continuam sendo lidos.
- Fonte Inter, já embutida. A fonte da Apple não pode ser distribuída com o app.
- Contraste mínimo de 4,5:1 em textos, mesmo com imagem de fundo toda branca.

## 3. Abordagens consideradas

| Abordagem | A favor | Contra |
| --- | --- | --- |
| **1. Tema próprio com o desfoque do Avalonia** (escolhida) | Nenhuma dependência nova; controle total do visual | Vidro mais simples, sem lente; exige Avalonia 12.2 |
| 2. Tema macOS da Devolutions | Controles prontos | Visual de macOS clássico, sem vidro; depende do ritmo de terceiros |
| 3. LiquidGlassAvaloniaUI | O vidro mais próximo do da Apple | Só duas versões publicadas (dezembro de 2026); risco para um app em três sistemas |

O usuário escolheu a 1, com o layout da versão 3 e **o vidro isolado num único componente**, para poder trocar pela biblioteca quando ela amadurecer.

### O que foi testado

- **Atualização para o Avalonia 12.2.2** (o efeito de desfoque de fundo não existe na 12.1.4 atual): compila sem avisos, os testes dão o mesmo resultado (372 aprovados, 1 ignorado) e a publicação com *trimming* para Linux funciona, 0,1 MB maior.
- **Vidro sobre lista rolando**, 5 peças: redesenha certo. Cada quadro custa cerca de 16% a mais em CPU, sem placa de vídeo.
- **Controles escuros dentro de uma janela clara**: funciona com `ThemeVariantScope`.
- **Contraste** nos mockups finais, com imagem de fundo normal, toda branca e toda preta: o pior caso é 4,51:1.

**Não testado:** Windows, macOS e fluidez com placa de vídeo. Por isso a primeira etapa (seção 10) termina com uma conferência no computador do usuário.

## 4. Fundamentos

Cores na notação do Avalonia (`#AARRGGBB`). Elas substituem os tokens de `App.axaml`; nenhuma tela usa cor fora dos tokens.

| Uso | Claro | Escuro |
| --- | --- | --- |
| Fundo | `#F5F5F7` | `#1A1A1C` |
| Cartão | `#FFFFFF` | `#28282B` |
| Texto | `#1D1D1F` | `#F5F5F7` |
| Texto secundário | `#5E5E64` | `#ABABB2` |
| Separador | `#243C3C43` | `#1FFFFFFF` |
| Preenchimento | `#1F787880` | `#47787880` |
| Seleção em lista | `#2E787880` | `#5C787880` |
| Seleção no menu e nos seletores | `#2E787880` | `#2EFFFFFF` |
| Destaque (botão, chave ligada) | `#5856D6` | `#5E5CE6` |
| Texto de destaque | `#4B49C8` | `#ACAAFF` |
| Atenção | `#A64B00` | `#FFB454` |
| Sucesso | `#1B7A34` | `#3DD868` |
| Erro | `#C4001A` | `#FF7A72` |

- **Medidas:** controles de 40 px em formato de pílula; botão principal de 44 px; cartões com raio 22; título de página 28 px em negrito; título sobre a arte 56 px (Organizar) e 84 px (série aberta).
- **Movimento (P):** a arte troca com um esmaecer de 200 ms e botões encolhem para 97% ao pressionar. Nada além disso.
- **Teclado e leitores de tela:** foco sempre visível; botões só com ícone têm dica e nome acessível.

## 5. O vidro

Um componente só, por exemplo `GlassPanel`, com três usos. As telas dizem qual uso querem; desfoque, cor, contorno e sombra ficam dentro dele. Nenhuma tela usa `BackdropEffect` diretamente.

| Uso | Cor no claro | Cor no escuro |
| --- | --- | --- |
| Menu lateral | `#BFFFFFFF` | `#9415181C` |
| Controles (pílulas e botões redondos) | `#A8FFFFFF` | `#9E15181C` |
| Barra inferior | `#C2FFFFFF` | `#B81C1E22` |

- Desfoque com raio 40 em todos.
- Contorno de 1 px: `#CCFFFFFF` no claro, `#33FFFFFF` no escuro. Sombra `0 6 20`, preta a 12% no claro e 20% no escuro.
- Sobre o vidro, texto só na cor principal, nunca na secundária nem na de destaque. Exceção: "Faltam N", na série aberta, usa a cor de atenção do escuro.
- **Alto contraste do sistema (P):** o vidro vira cor sólida, sem desfoque.
- **Etiquetas sobre os pôsteres (P):** cor translúcida `#C715181C`, sem desfoque. Podem ser dezenas na tela, e a cor já esconde quase todo o fundo.

## 6. A arte de fundo

### Aparência

- Ocupa o topo da janela inteira, por trás do menu, e some gradualmente no fundo da página: 424 px de altura no Organizar, 560 px na série aberta.
- Um véu escuro garante a leitura. No Organizar, `#99081416` uniforme abaixo dos primeiros 5%. Na série aberta, dois véus somados: de baixo para cima, `#80081416` até 45% da altura, sumindo aos 64%; da esquerda para a direita, `#99081416` até 45% da largura, caindo para `#33081416` aos 82%.
- Texto e controles sobre a arte são sempre claros sobre escuro, nos dois temas.
- **Sem imagem (P)** (sem chave, sem internet, sem correspondência, nada selecionado ou título sem fundo no TMDb): um degradê escuro neutro no mesmo lugar. Assim os controles não mudam de cor entre um estado e outro.

### Reflexo no menu da Coleção

A Coleção não tem arte de fundo, mas o menu continua translúcido e com cor, sem ficar opaco (pedido do usuário).

- Atrás do vidro fica um reflexo da primeira capa de cada prateleira, na altura dela, tão desfocado que só restam as cores.
- Ele fica preso ao contorno do menu, sem vazar para a página, e não se move quando as prateleiras rolam.
- No tema escuro, leva o mesmo véu de 60% da arte de fundo, para o texto do menu continuar legível sobre capas claras **(P)**.
- Com filtro ou busca, usa a primeira capa da grade. Sem nenhuma capa, o menu fica só com o vidro, como em Configurações e Histórico **(P)**.

### De onde vem

- O TMDb já devolve o caminho do fundo (`backdrop_path`) nas respostas que o app consulta. Basta lê-lo, inclusive das respostas já guardadas em cache. Nenhuma consulta nova.
- Tamanhos: fundo `w1280`; pôster `w342` nos cartões da Coleção; `w154` nas listas, como hoje.
- O fundo só é baixado para o título selecionado. Ao trocar rápido de seleção, vale a última.

### Pastas já processadas (P)

Hoje, uma pasta sem mudanças não consulta o TMDb e por isso **aparece sem pôster**. No novo visual, ela apareceria também sem fundo, justamente no uso do dia a dia. Solução, sem consultar a API:

1. `processed.json` ganha dois campos opcionais por pasta: caminho do pôster e do fundo, gravados quando a pasta é processada. Quem regrava a entrada (o download de legendas faz isso) preserva os dois.
2. Registros antigos, sem os campos: o app procura os caminhos no cache do TMDb, mesmo vencido. Se não achar, usa o degradê até a pasta ser analisada de novo.

O plano dessas pastas continua sem correspondência (`Match` nulo), para não mudar textos nem botões.

### Guardar as imagens (P)

- Em disco, em `cache/images/`, com limite de 200 MB; ao passar, saem as usadas há mais tempo. As imagens aparecem na hora e também sem internet. O botão que limpa o cache já apaga essa pasta.
- Em memória, limite em torno de 100 MB. Hoje as imagens nunca são liberadas, o que não serve para os tamanhos novos. Cartões carregam o pôster ao ficarem visíveis.
- Falha ao baixar continua silenciosa e pode ser tentada de novo na próxima seleção.

## 7. Telas

### Estrutura geral

- O menu lateral flutua (212 px de largura, a 10 px das bordas, raio 26). O conteúdo começa a 256 px da esquerda.
- **Nenhum conteúdo passa por baixo do menu** (pedido do usuário): pôsteres, listas, textos e botões ficam sempre à direita dele, inclusive ao rolar para o lado. Atrás do vidro só há imagem decorativa: a arte de fundo no Organizar, na série aberta e nas Legendas, e o reflexo na Coleção (seção 6).
- Itens do menu com 40 px. O texto de atribuição ao TMDb continua no rodapé do menu.
- Nas boas-vindas não há menu, como hoje.
- **Janela pequena (P):** o mínimo continua 980×620. Abaixo de 1.100 px de largura, a lista de pastas cai de 300 para 240 px, "Alterar" vira só ícone e o título sobre a arte cai para 40 px. Títulos longos ocupam uma linha. Em Organizar e Legendas eles diminuem até 60% do tamanho para caber; se ainda não couberem, e na série aberta, terminam em reticências, com o nome inteiro na dica.

### Organizar

- **Topo:** título, seletor Séries/Filmes, Analisar (vira Cancelar durante a análise), analisar tudo de novo. Abaixo, a pasta da biblioteca e a chave "Renomear legendas".
- **Pasta da biblioteca (P):** a pílula mostra o caminho. Clicar nele abre o campo de texto, para digitar ou colar como hoje; "Escolher..." abre a janela do sistema.
- **Esquerda:** busca, filtro e o cartão com a lista (linhas de 72 px, pôster 40×60). Durante a análise, o progresso aparece no topo do cartão.
- **Direita:** título, ano e caminho sobre a arte; Alterar, abrir no TMDb, abrir pasta, analisar de novo; abaixo, o cartão de arquivos (linhas de 66 px, nome atual em cima, nome novo editável embaixo).
- **Topo do cartão de arquivos:** marcar/desmarcar todos, "N arquivos de lixo" e "Mostrar já no padrão". O item de lixo abre, ali mesmo, a lista com "Mover selecionados para a Lixeira".
- **Avisos (P):** os da análise inteira (nada mudou, tudo no padrão, TMDb indisponível, títulos dos arquivos) aparecem como cartão sólido entre o título da pasta e a lista de arquivos. Os da pasta (confirmar correspondência, conflitos, mensagem) ficam no topo do cartão de arquivos.
- **Antes da primeira análise e com lista vazia:** as mensagens atuais aparecem num cartão, com o degradê neutro no topo.
- **Barra inferior:** resumo e "Aplicar renomeações". A lista ganha folga no fim para a última linha não ficar presa atrás dela.

### Coleção

- **Duas prateleiras**, em ordem alfabética: "Para completar" (incompletas e com problema, cartões de 214 px) e "Completas" (140 px). Cada cartão tem pôster, título, situação e, nas incompletas, "3 de 26".
- **Limite à esquerda:** a área das prateleiras começa a 232 px, depois do menu. Parada, a primeira capa fica alinhada com o título; ao rolar, as capas somem num esmaecer de 24 px antes de chegar ao menu.
- **Rolagem (P):** com trackpad, `Shift` + roda, setas do teclado e botões nas pontas que surgem ao passar o mouse.
- **Com filtro ou busca (P):** as prateleiras dão lugar a uma grade que quebra linha, melhor para coleções grandes.
- Os quatro filtros, a busca, Exportar (CSV e texto), atualizar tudo e Verificar continuam. Progresso e cancelamento também.
- Clicar num cartão abre a série. Nada é aberto sozinho depois de verificar.

### Série aberta

- Vista dentro de Coleção, com "Coleção" para voltar e setas para a série anterior e a próxima, na ordem visível.
- Voltar (botão ou `Esc`, se não houver diálogo aberto) devolve a posição da rolagem e o foco ao cartão.
- Título, ano, totais, Identificar, abrir no TMDb e atualizar; à direita, o anel de progresso.
- **Temporadas:** seletor horizontal; **com mais de seis, vira uma lista suspensa (P)**. Abre na primeira temporada, como hoje. "Especiais" vem por último e mantém o aviso de que não conta no progresso.
- Tabela com número, título, exibição e situação (na pasta, faltando, ainda não exibido).
- Série sem correspondência ou com erro: mostra a mensagem e o botão Identificar no lugar da tabela.
- Atualizar ou identificar não fecha a série, mesmo que ela deixe de caber no filtro.
- **No tema claro (P)**, a tabela fica em cartão branco e a arte some no fundo claro, como no Organizar. O mockup mostra só o escuro.

### Configurações

- Coluna central de 640 px, com os grupos de hoje e um novo, **Aparência**: Sistema, Claro ou Escuro. Vale na hora e ao abrir o app. O padrão é Sistema.
- **Sem botão Salvar.** Chaves e listas valem na hora. Campos de texto valem ao sair do campo, ao trocar de tela e ao fechar a janela.
- Carregar a tela não pode gravar nada. Gravar mantém o que o Salvar faz hoje: normaliza os idiomas e reativa os sites de legenda desligados por erro (só quando algo deles mudou). Não aparece mais notificação a cada gravação.
- "Testar" continua usando o que está digitado.
- "Pastas ignoradas" e "Arquivos de lixo" abrem o campo de texto ali mesmo **(P)**.

### Telas sem mockup (P)

- **Legendas:** tem a mesma estrutura do Organizar (lista, detalhe, barra inferior), então usa o mesmo esqueleto, com arte. Todos os controles e textos atuais ficam no painel.
- **Histórico, boas-vindas e diálogos:** layout atual com as cores, cartões e controles novos, sem arte.

### Atalhos

`F5`, `Ctrl+Enter` e `Esc` continuam. Na série aberta, `F5` atualiza só aquela série **(P)**.

## 8. Dados que mudam

| Arquivo | Mudança | Arquivos antigos |
| --- | --- | --- |
| `settings.json` | `theme`: `System`, `Light` ou `Dark` | Sem o campo, `System` |
| `processed.json` | `posterPath` e `backdropPath` opcionais por pasta | Sem os campos, ver seção 6 |
| `cache/images/` | Pasta nova | Criada quando preciso |

## 9. Testes e conferência

- **Core:** ler `backdrop_path`, os campos novos dos dois arquivos (com e sem eles), preservar os caminhos ao regravar, limite do cache de imagens.
- **ViewModels (P):** projeto novo `tests/MediaOrganizer.App.Tests`, incluído na solução e na CI (hoje ela roda só os testes do Core). Cobre o que tem mais risco: carregar Configurações não grava, sair do campo grava, abrir/voltar/próxima na Coleção, série que sai do filtro continua aberta.
- **Visual:** cada tela conferida em claro e escuro, em 1280×820 e 980×620, com e sem arte, e com imagem toda branca.
- **Funções:** lista das funções atuais de cada tela, marcada uma a uma na tela nova.
- **Documentação:** imagens do README, SPEC (campos e pasta novos) e ARCHITECTURE (vidro num único componente, versão do Avalonia).

## 10. Ordem de entrega (P)

1. **Base:** Avalonia 12.2.2, cores, vidro, menu flutuante e escolha do tema. O usuário abre no próprio computador e confere o vidro e a fluidez **antes** de as telas serem refeitas.
2. Arte: caminhos, cache de imagens e pastas já processadas.
3. Organizar.
4. Coleção e série aberta.
5. Configurações sem Salvar.
6. Legendas, Histórico, boas-vindas e diálogos.
7. Documentação e imagens.

Cada etapa deixa o app funcionando. Se o vidro falhar na etapa 1, o componente passa a cor sólida e o restante do desenho continua válido.

## 11. Fica a critério de quem implementa

- Nomes de classes, divisão em controles e estilos, e como as telas são virtualizadas.
- Como recortar e esmaecer a arte, desde que não apareça linha na base em nenhum nível de escala do sistema.
- Como desfocar o reflexo do menu. Como é parado, pode ser uma miniatura da capa ampliada, sem custo por quadro.
- Como o caminho da arte chega à tela nas pastas já processadas, sem mexer no `Match`.
- Conferir cedo: listas suspensas abertas a partir de controles sobre a arte devem seguir a cor certa e continuar legíveis.
