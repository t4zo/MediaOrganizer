# MediaOrganizer 1.5: próximos episódios, aviso de versão nova e pendências

Estado: **aprovado em 01/01/2027**, com os nomes dos botões de Configurações trocados pelo usuário. Ainda não implementado.

| Coleção | Configurações → Sobre |
| --- | --- |
| ![Coleção](2027-01-01-versao-1-5-design/colecao.webp) | ![Sobre](2027-01-01-versao-1-5-design/sobre.webp) |

As fotos são de um esboço descartável, com séries e capas de exemplo.

Itens marcados com **(P)** são decisões de quem escreveu o documento, não pedidos do usuário.

## 1. Intenção

A Coleção diz o que falta do que já saiu, mas não o que está para sair. O app também não conta quando há uma versão nova. E duas coisas pequenas incomodam: um botão Cancelar que não cancela e uma configuração que se perde se a gravação falhar.

### Fora do escopo

- O app baixar ou instalar a própria atualização.
- Notificações do sistema, calendário, verificação da Coleção ao abrir o app.
- Filmes na Coleção, pasta de entrada, capas e `.nfo` para Plex, Jellyfin ou Kodi.

### O que seria um fracasso

- Um aviso de erro porque o computador está sem internet ao abrir o app.
- A prateleira dizer "Hoje" para o que saiu ontem.
- O aviso de versão aparecer para quem já está na versão mais nova.

## 2. Próximos episódios

**Abordagem.** Uma prateleira no topo da Coleção (escolhida), um filtro novo ou uma tela só para isso. A prateleira mostra as estreias sem a pessoa procurar e usa dados que a verificação já busca.

**O que entra.** Para cada série, a primeira data entre hoje e hoje + 30 dias (inclusive) que tenha episódio de temporada regular fora da pasta. O cartão traz todos os episódios dessa data. Especiais não entram.

Um episódio que sai hoje e não está na pasta continua contando como faltando em "Para completar" e também aparece aqui como "Hoje".

**Ordem.** Por data; no mesmo dia, por nome da série.

**Textos.**

| Situação | Texto na capa |
| --- | --- |
| hoje / amanhã | `Hoje` / `Amanhã` |
| de 2 a 6 dias | dia da semana: `Segunda`, `Terça`, … `Sábado`, `Domingo` |
| de 7 a 30 dias | `10 de jan`; no dia 1, `1º de fev` **(P)** |

| Episódios do dia | Texto sob o nome |
| --- | --- |
| um | `S01E02 Half Loop` (só `S01E02` se o TMDb não tiver o título) |
| vários, seguidos, da mesma temporada | `S01E02–E04` |
| vários, com falhas ou de temporadas diferentes | `S01E02 e mais 2` **(P)** |

Dias e meses não dependem do idioma do sistema **(P)**.

**Na tela.** Título "Próximos episódios" com "nos próximos 30 dias" ao lado, cartões do tamanho dos de "Completas" e a data numa etiqueta escura sobre a capa. Sem nenhuma estreia, a prateleira não aparece. Com filtro ou busca, some junto com as outras.

**Abrir e voltar.** Clicar abre a série. Ao voltar, o foco fica no cartão da prateleira de onde ela foi aberta: a mesma série também está em outra. Dentro da série, anterior e próxima seguem a ordem de "Para completar" e "Completas", como hoje **(P)**.

**De um dia para o outro.** As datas são refeitas ao voltar para a tela Coleção e quando a janela volta a ser a ativa, sem consultar o TMDb **(P)**.

**Limites.** A prateleira depende de clicar em **Verificar**, como o resto da tela. As respostas do TMDb ficam guardadas por 7 dias, então uma data remarcada pode demorar a aparecer; ↻ busca na hora.

## 3. Aviso de versão nova

**Abordagem.**

| Abordagem | A favor | Contra |
| --- | --- | --- |
| **1. Avisar e abrir a página da versão** (escolhida) | Simples; a pessoa decide | Ela baixa e troca o arquivo à mão |
| 2. O app baixar e se substituir | Um clique | Sem assinatura, Mac e Windows podem bloquear a versão baixada |
| 3. Biblioteca Velopack | Atualização completa | Muda a forma de distribuir o app |

**A consulta.** `GET https://api.github.com/repos/t4zo/MediaOrganizer/releases/latest`, que já ignora pré-lançamentos. Nada sobre a pessoa ou a biblioteca vai no pedido.

- Ao abrir o app, se a opção estiver ligada e a última consulta que deu certo tiver mais de 24 horas, ou uma data no futuro (relógio corrigido) **(P)**.
- Com 10 s de limite e sem novas tentativas **(P)**. Qualquer falha ao abrir é silenciosa e não conta como consulta.
- O resultado fica em `data/update.json` (`checkedAt`, `latest`), para o aviso continuar nas aberturas seguintes do mesmo dia.
- Só vale como nova uma versão maior que a atual, comparada por número: 1.10.0 é maior que 1.9.0.

**No menu.** No pé, acima do crédito do TMDb: "Versão 1.6.0" e "Ver o que mudou". Clicar abre `https://github.com/t4zo/MediaOrganizer/releases/latest` no navegador. Não aparece nas boas-vindas nem com a opção desligada.

O texto usa a cor principal do menu, e só o ícone é roxo, diferente da foto **(P)**. Medido no esboço, sobre o reflexo de capas pretas no tema claro, o roxo cai para 3,70:1, abaixo do mínimo de 4,5:1 para textos; a cor principal fica em 9,15:1 ou mais.

**Em Configurações, grupo "Sobre"** (último da tela):

- "MediaOrganizer 1.5.0", com o botão **Buscar atualização**. Quando há versão nova, também **Atualizar**, que abre a mesma página.
- A chave "Avisar quando sair uma versão nova", ligada de fábrica: "Consulta o GitHub no máximo uma vez por dia. Nada é baixado nem instalado sozinho."

| Situação | Texto embaixo da versão |
| --- | --- |
| há versão nova | A versão 1.6.0 está disponível. Atualizar abre a página para baixar. |
| busca manual, sem novidade | Você já tem a versão mais nova. |
| busca manual falhou | Não foi possível consultar o GitHub. Tente de novo mais tarde. |
| nada consultado agora | (vazio) |

"Atualizar" não instala: o texto ao lado diz isso, para o nome não prometer demais **(P)**.

**A versão num lugar só (P).** O app passa a ler a própria versão do programa compilado, inclusive na identificação que manda aos sites. Um teste confere se `build.sh` e `build.ps1` trazem o mesmo número: errado, o aviso apareceria para todo mundo.

**Limite.** Quem está na 1.4.0 não recebe aviso: a 1.5.0 é a primeira que consulta.

## 4. Pendências pequenas

- **Cancelar** interrompe a verificação em andamento, seja ela de "Verificar"/"Procurar", "Atualizar tudo" (Coleção) ou "Procurar de novo nos sites" (Legendas). O que já ficou pronto continua na tela, como hoje.
- **Configuração não gravada.** Se a última gravação falhou, o app tenta de novo ao fechar a janela. Se falhar outra vez, fecha mesmo assim: segurar a janela aberta seria pior **(P)**.

## 5. Restrições

- Nenhuma dependência nova. Compilação sem avisos; publicação com *trimming*, em arquivo único, nos três sistemas.
- O Core não depende de interface; regra de negócio não vai para ViewModel.
- `settings.json` antigo continua sendo lido. O campo novo, `checkForUpdates`, vale `true` quando não existe.
- Contraste mínimo de 4,5:1 em textos, com qualquer capa atrás do menu.
- Telas só usam cores dos tokens. Nada passa por baixo do menu. Janela mínima 980×620.
- Testes não acessam a internet.
