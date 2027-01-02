# MediaOrganizer 1.5: próximos episódios, atualização pelo app e pendências

Estado: **aprovado em 01/01/2027**, com os nomes dos botões de Configurações trocados pelo usuário e, depois, a atualização com um clique incluída a pedido dele. Implementado na versão 1.5.0.

| Coleção | Configurações → Sobre |
| --- | --- |
| ![Coleção](2027-01-01-versao-1-5-design/colecao.webp) | ![Sobre](2027-01-01-versao-1-5-design/sobre.webp) |

As fotos são de um esboço descartável, com séries e capas de exemplo.

Itens marcados com **(P)** são decisões de quem escreveu o documento, não pedidos do usuário.

## 1. Intenção

A Coleção diz o que falta do que já saiu, mas não o que está para sair. O app também não conta quando há uma versão nova. E duas coisas pequenas incomodam: um botão Cancelar que não cancela e uma configuração que se perde se a gravação falhar.

### Fora do escopo

- Atualizar sozinho, sem clique.
- Assinatura paga da Apple ou da Microsoft.
- Notificações do sistema, calendário, verificação da Coleção ao abrir o app.
- Filmes na Coleção, pasta de entrada, capas e `.nfo` para Plex, Jellyfin ou Kodi.

### O que seria um fracasso

- Um aviso de erro porque o computador está sem internet ao abrir o app.
- A prateleira dizer "Hoje" para o que saiu ontem.
- O aviso de versão aparecer para quem já está na versão mais nova.
- Uma atualização que falha deixar a pessoa sem o app, ou reiniciar no meio de uma renomeação.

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

## 3. Versão nova

**Abordagem.**

| Abordagem | A favor | Contra |
| --- | --- | --- |
| 1. Avisar e abrir a página da versão | Simples | A pessoa baixa e troca o arquivo à mão |
| **2. O app baixar, se trocar e reabrir** (escolhida) | Um clique | Mais código; no Mac só um teste real confirma |
| 3. Biblioteca Velopack | Pronta | Muda a forma de distribuir o app |

A 1 continua existindo como saída para quando a 2 não for possível.

O bloqueio de programas baixados no Windows e no Mac depende de uma marca que os navegadores põem no arquivo. Um download feito pelo próprio app normalmente não a recebe. O app nunca remove essas marcas nem contorna um bloqueio: se o sistema não deixar abrir a versão nova, ele desiste e abre a página.

### A consulta

`GET https://api.github.com/repos/t4zo/MediaOrganizer/releases/latest`, que já ignora pré-lançamentos. Nada sobre a pessoa ou a biblioteca vai no pedido.

- Ao abrir o app, se a opção estiver ligada e a última consulta que deu certo tiver mais de 24 horas, ou uma data no futuro (relógio corrigido) **(P)**.
- Com 10 s de limite e sem novas tentativas **(P)**. Qualquer falha ao abrir é silenciosa e não conta como consulta.
- O resultado fica em `data/update.json` (`checkedAt`, `latest`), para o aviso continuar nas aberturas seguintes do mesmo dia.
- Só vale como nova uma versão maior que a atual, comparada por número: 1.10.0 é maior que 1.9.0.

### No menu

No pé, acima do crédito do TMDb: "Versão 1.6.0" e "Já disponível". Clicar leva a Configurações, no grupo Sobre **(P)**: é onde está o botão, e a página do GitHub levaria de volta ao download à mão. Não aparece nas boas-vindas nem com a opção desligada.

O texto usa a cor principal do menu, e só o ícone é roxo **(P)**. Medido no esboço, sobre o reflexo de capas pretas no tema claro, o roxo cai para 3,70:1, abaixo do mínimo de 4,5:1 para textos; a cor principal fica em 9,15:1 ou mais.

### Em Configurações, grupo "Sobre" (último da tela)

- "MediaOrganizer 1.5.0", com o botão **Buscar atualização**. Quando há versão nova, também **Atualizar**; durante o download, ele vira **Cancelar**.
- "Ver o que mudou", só quando há versão nova: abre `https://github.com/t4zo/MediaOrganizer/releases/latest` no navegador.
- A chave "Avisar quando sair uma versão nova", ligada de fábrica: "Consulta o GitHub no máximo uma vez por dia. Nada é baixado nem instalado sozinho."

| Situação | Texto embaixo da versão |
| --- | --- |
| há versão nova | A versão 1.6.0 está disponível. Ao atualizar, o app fecha e abre de novo. |
| há versão nova, mas o app não consegue se trocar | A versão 1.6.0 está disponível. Atualizar abre a página para baixar. |
| busca manual, sem novidade | Você já tem a versão mais nova. |
| busca manual falhou | Não foi possível consultar o GitHub. Tente de novo mais tarde. |
| baixando | Baixando a versão 1.6.0: 40% |
| baixada, com uma tarefa em andamento | A versão 1.6.0 está pronta. O app reinicia quando terminar o que está fazendo. |
| trocando | Abrindo a versão 1.6.0… |
| nada consultado agora | (vazio) |

### A atualização

1. **Pode?** O app precisa reconhecer o próprio pacote (Windows x64, Linux x64, Mac arm64 ou x64) e poder gravar na pasta onde está. Rodando do código-fonte, numa pasta protegida ou direto de um download que o Mac isolou, não pode: **Atualizar** abre a página.
2. **Baixar** para `data/update/`, só de `https://github.com/t4zo/MediaOrganizer/releases/download/…`, conferindo tamanho e SHA-256 com os que o GitHub informa. Sem esse código na resposta, abre a página **(P)**. 30 s sem receber nada é queda de conexão **(P)**.
3. **Esperar** terminar o que mexe em arquivos: renomear, baixar legendas, embutir e desfazer. Uma análise em andamento não segura a atualização **(P)**.
4. **Trocar.** O app abre a versão nova a partir de `data/update/`, sem janela. Ela avisa que abriu, espera a antiga fechar, copia-se para o lugar e abre o app já trocado, com o aviso "MediaOrganizer atualizado para a versão 1.6.0."

O arquivo mantém o nome e o lugar que a pessoa escolheu. `data/` não é tocada, a não ser por `data/update/`, apagada na abertura seguinte.

**Por que a versão nova faz a troca.** Testado em 01/01/2027 com o executável publicado para Linux: trocar o arquivo com o app rodando derruba o app (`Bus error`), porque o .NET continua lendo o próprio arquivo. Pelo caminho acima, a versão nova avisou em 0,3 s e a troca levou 0,13 s depois de fechar a antiga. Se ela não conseguir nem abrir, a antiga não chega a fechar.

**Quando falha**

| Falha | O que acontece |
| --- | --- |
| Conexão caiu | "O download foi interrompido. Tente de novo." |
| Cancelado | Volta ao texto de versão disponível |
| Tamanho ou SHA-256 não confere | "O arquivo baixado não confere com o publicado. Baixe pela página.", e a página abre |
| A versão nova não abriu em 30 s | "O sistema não deixou abrir a versão nova. Baixe pela página.", e a página abre |
| Outra janela do app aberta | "Feche a outra janela do MediaOrganizer e tente de novo." **(P)** |
| A troca falhou depois de fechar | A versão antiga reabre com "Não foi possível trocar o programa. Baixe a versão nova pela página.", e a página abre |

Em todos os casos a versão atual continua no lugar e funcionando.

### A versão num lugar só (P)

O app passa a ler a própria versão do programa compilado, inclusive na identificação que manda aos sites. Um teste confere se `build.sh` e `build.ps1` trazem o mesmo número: errado, o aviso apareceria para todo mundo.

### Limites

- Quem está na 1.4.0 não recebe aviso e troca à mão. O clique único vale da 1.5.0 em diante.
- **Não testado:** Windows e Mac. O teste automático do GitHub passa a fazer uma troca de verdade nos três sistemas. Ele não mostra a reação de um antivírus nem a proteção do macOS para programas que alteram outros em Aplicativos; isso fica para um teste no Mac do usuário.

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
- O app só executa o que baixou do endereço acima e conferiu.
