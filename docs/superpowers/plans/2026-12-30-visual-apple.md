# Novo visual (estilo Apple, com vidro) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** trocar o visual do MediaOrganizer pelo desenho aprovado (arte da série em destaque, menu e controles de vidro, tema claro e escuro) sem perder nenhuma função.

**Architecture:** o vidro fica num único controle (`GlassPanel`) e a arte de fundo em outro (`ArtBackdrop`), desenhado pela janela atrás do menu; cada página só informa qual arte quer (`PageArt`). Organizar e Legendas usam o mesmo esqueleto (`MediaPage`). O Core ganha os caminhos das imagens e o cache delas em disco, sem dependência de interface.

**Tech Stack:** .NET 10, Avalonia 12.2.2 (tema Fluent, `BackdropEffect`), CommunityToolkit.Mvvm, xunit.v3 4.0.2 com Microsoft.Testing.Platform, Avalonia.Headless.

**Spec:** [`docs/superpowers/specs/2026-12-30-visual-apple-design.md`](../specs/2026-12-30-visual-apple-design.md). Leia junto: cores, medidas e comportamento de cada tela estão lá e não se repetem aqui.

## Global Constraints

- Avalonia `12.2.2` em `AvaloniaVersion`; nenhuma dependência nova no app. Só o projeto de testes ganha `Avalonia.Headless` e `Avalonia.Skia`.
- Build com `-warnaserror`; publicação com *trimming*, em arquivo único, em Windows, Linux e macOS.
- O Core não depende de interface. Regra de negócio não vai para ViewModel.
- `settings.json` e `processed.json` antigos continuam sendo lidos.
- Contraste mínimo de 4,5:1 em textos, mesmo com imagem de fundo toda branca.
- Nenhum conteúdo passa por baixo do menu lateral (área `x < 232`), nem ao rolar para o lado.
- Nenhuma tela usa `BackdropEffect` nem cor literal: vidro só por `GlassPanel`, cor só por token.
- Textos, avisos e atalhos atuais continuam iguais (`F5`, `Ctrl+Enter`, `Esc`).
- Interface e comentários em português; nomes no código em inglês; `x:DataType` em todo `DataTemplate`.
- Fonte Inter, já embutida. Janela mínima 980×620.

## Ajustes ao desenho

Testes feitos ao preparar o plano, em cópia descartável, mostraram cinco pontos que o desenho não fixava:

1. **Texto direto sobre a arte usa só a cor principal.** Com arte branca, a secundária cai para 2,15:1.
2. **Texto de estado ou secundário nunca fica sobre fundo de seleção.** No escuro cai para até 3,77:1. Na linha selecionada ele usa a cor Texto; o ícone mantém a cor. Etiquetas de estado não têm fundo.
3. **Na série aberta, o véu da esquerda se estende até o fim do título.** Títulos longos passariam para a parte clara da imagem.
4. **O vidro tem duas camadas:** sombra num `Border` externo, desfoque num interno com `ClipToBounds`. Numa camada só, sobra um degrau escuro nos cantos.
5. **`Avalonia.Headless.XUnit` não aceita o xunit 4 do projeto.** Os testes usam `HeadlessUnitTestSession`, do pacote base.

Também verificado: lista suspensa aberta de controle escuro em janela clara sai escura; `VirtualizingStackPanel` horizontal cria só os itens visíveis; `Shift` + roda e setas já rolam a lista; roda comum passa para a página; grade com 500 cartões abre em 639 ms e rola a 23 ms por quadro só em CPU, então não precisa de virtualização.

## Review Focus

Cada linha ganhou um teste na tarefa indicada.

1. Digitar o caminho da biblioteca e apertar `F5` sem sair do campo: vale o caminho digitado (Tarefa 10).
2. Abrir uma série enquanto a verificação da coleção ainda roda: ela continua aberta e as novas entram na lista sem mexer nela (Tarefa 11).
3. Imagem cortada no cache em disco (queda de energia, disco cheio): é descartada e baixada de novo, em vez de sumir para sempre (Tarefa 7).
4. Pasta com nome de *release* de 90 caracteres na janela mínima: o título fica numa linha, com reticências, e os botões continuam na tela (Tarefa 10).
5. "Limpar cache" durante o download de imagens: o app não fecha com erro e avisa se algo não pôde ser apagado (Tarefa 7).

## Arquivos

| Arquivo | Responsabilidade |
| --- | --- |
| `src/MediaOrganizer.App/Styles/Tokens.axaml` (novo) | Todas as cores, claro e escuro |
| `src/MediaOrganizer.App/Styles/AppStyles.axaml` | Tipografia e controles |
| `src/MediaOrganizer.App/Controls/GlassPanel.cs` + `.axaml` (novos) | O único lugar com vidro |
| `src/MediaOrganizer.App/Controls/ArtBackdrop.cs` + `.axaml` (novos) | Imagem, véu, esmaecer, degradê neutro |
| `src/MediaOrganizer.App/Controls/MenuReflection.cs` (novo) | Reflexo das capas atrás do menu |
| `src/MediaOrganizer.App/Controls/PosterImage.cs` + `.axaml` (novos) | Pôster que carrega ao ficar visível |
| `src/MediaOrganizer.App/Controls/PathPill.cs` + `.axaml` (novos) | Caminho que vira campo de texto |
| `src/MediaOrganizer.App/Controls/MediaPage.cs` + `.axaml` (novos) | Esqueleto de Organizar e Legendas |
| `src/MediaOrganizer.App/Controls/PosterList.cs`, `Shelf.cs` + `.axaml` (novos) | Grade e prateleira de cartões |
| `src/MediaOrganizer.App/Controls/ProgressRing.cs` (novo) | Anel de progresso da série |
| `src/MediaOrganizer.App/Services/ImageLoader.cs` (substitui `PosterLoader.cs`) | Memória, disco e rede das imagens |
| `src/MediaOrganizer.App/Services/AppThemes.cs` (novo) | Aplica Sistema/Claro/Escuro |
| `src/MediaOrganizer.App/ViewModels/PageArt.cs` (novo) | Arte que a página pede à janela |
| `src/MediaOrganizer.App/ViewModels/CollectionSync.cs` (novo) | Atualiza listas sem recriá-las |
| `src/MediaOrganizer.App/Views/SeriesView.axaml` (novo) | Série aberta, separada de `CollectionView` |
| `src/MediaOrganizer.Core/Metadata/MediaArt.cs`, `ImageCache.cs` (novos) | Caminhos, tamanhos e cache em disco |
| `tests/MediaOrganizer.App.Tests/` (novo) | Testes de ViewModel e de tela |

Comandos usados em todas as tarefas:

```bash
dotnet build MediaOrganizer.slnx -c Release -warnaserror
```

```bash
dotnet test --project tests/MediaOrganizer.App.Tests -c Release --no-build --filter-class "*NomeDaClasse"
```

Antes de cada commit, rodam os dois projetos de teste inteiros, em paralelo. "Falha esperada" num primeiro passo pode ser erro de compilação pelo tipo que ainda não existe.

---

# Etapa 1: base

### Task 1: Avalonia 12.2.2 e projeto de testes de tela

**Files:**
- Modify: `Directory.Packages.props`, `MediaOrganizer.slnx`, `.github/workflows/ci.yml`, `src/MediaOrganizer.App/MediaOrganizer.App.csproj`, `src/MediaOrganizer.App/Services/ServiceRegistration.cs`, `src/MediaOrganizer.App/App.axaml.cs`, `tests/MediaOrganizer.Core.Tests/TestSupport.cs`
- Create: `tests/MediaOrganizer.App.Tests/MediaOrganizer.App.Tests.csproj`, `Support/Ui.cs`, `Support/AppHarness.cs`, `Support/FakeNet.cs`, `Support/ViewChecks.cs`
- Test: `tests/MediaOrganizer.App.Tests/HarnessTests.cs`

**Interfaces — Produces:**

```csharp
internal static ServiceProvider Build(DataPaths paths, Action<IServiceCollection>? configure = null); // ServiceRegistration

internal static class Ui            // uma sessão headless com Skia para o projeto inteiro
{
    public static Task Run(Action test);
    public static Task Run(Func<Task> test);
}

internal sealed class FakeNet(FakeTmdb tmdb) : HttpMessageHandler   // image.tmdb.org → Images; o resto → tmdb
{
    public Dictionary<string, byte[]> Images { get; }               // chave "w342/capa.jpg"; ausente = 404
    public List<string> ImageRequests { get; }
    public TaskCompletionSource? HoldImages { get; set; }           // segura as respostas de imagem até completar
}

internal sealed class AppHarness : IDisposable   // serviços reais sobre TempLibrary, com a chave "test-key" e a pasta já configuradas
{
    public AppHarness(Action<AppHarness> arrange, int width = 1280, int height = 820, ThemeVariant? theme = null);
    public TempLibrary Library { get; }
    public FakeTmdb Tmdb { get; }
    public FakeNet Net { get; }
    public MainWindow Window { get; }
    public MainWindowViewModel Shell { get; }
    public T Get<T>() where T : notnull;
    public void Go(Page page);
    public void Pump();                          // Dispatcher.UIThread.RunJobs()
    public Task WaitAsync(Func<bool> condition); // até 5 s, depois falha
    public void Shot(string name);               // PNG em artifacts/telas/, já ignorada pelo git
    public static byte[] SolidImage(int width, int height, Color color);
}

internal static class ViewChecks
{
    public static IReadOnlyCollection<ICommand> Commands(Visual root);          // Button, itens de Flyout, HotKey e KeyBindings
    public static IReadOnlyList<Control> IconButtonsWithoutName(Visual root);   // sem TextBlock e sem AutomationProperties.Name ou ToolTip.Tip
    public static IReadOnlyList<Control> Inside(Rect area, Visual root);        // TextBlock, Image, Button e TextBox visíveis, já recortados pelos ancestrais
}
```

`FakeTmdb.Show` ganha `string? poster = null, string? backdrop = null` no fim da assinatura.

- [ ] **Step 1:** Criar o projeto como cópia do csproj de `Core.Tests`, com `Avalonia.Headless` e `Avalonia.Skia` (versões por `$(AvaloniaVersion)`), referência ao App e `TestSupport.cs`/`FakeHttp.cs` como `<Compile Include … Link>`. No App, `<InternalsVisibleTo Include="MediaOrganizer.App.Tests" />`. Incluir na solução.
- [ ] **Step 2:** Escrever o teste:

```csharp
[Fact]
public Task AnalyzesThroughTheRealServices() => Ui.Run(async () =>
{
    using var app = new AppHarness(a =>
    {
        a.Library.File("Dark/Dark S01E01.mkv");
        a.Tmdb.Search("Dark", "en-US", (70523, "Dark", "Dark", "de")).Show(70523, "Dark", "Dark", "de")
            .Season(70523, 1, "de", (1, "Geheimnisse"));
    });
    var organize = app.Get<OrganizeViewModel>();
    await organize.AnalyzeCommand.ExecuteAsync(null);
    Assert.Equal("1 de 1 para renomear", Assert.Single(organize.Folders).StatusText);
    app.Pump();
    Assert.Contains(organize.AnalyzeCommand, ViewChecks.Commands(app.Window));
});
```

- [ ] **Step 3:** Rodar. Esperado: falha de compilação (`AppHarness`, `Build(paths, …)`).
- [ ] **Step 4:** Implementar. O TMDb falso entra por `services.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => net))`. `Ui` usa `UseSkia().WithInterFont().UseHeadless(new() { UseHeadlessDrawing = false })` sobre `App`. `App.axaml.cs` passa `DataPaths.Resolve()`. `AvaloniaVersion` vai a `12.2.2`.
- [ ] **Step 5:** Na CI, trocar o passo "Testes" por dois comandos, um por projeto.
- [ ] **Step 6:** Build e testes. Esperado: 0 avisos; Core com 372 aprovados e 1 ignorado; App aprovado.
- [ ] **Step 7:** Publicar `linux-x64` com `-warnaserror`. Esperado: sem avisos de *trimming*.
- [ ] **Step 8:** Commit: `Atualiza o Avalonia para 12.2.2 e cria os testes de tela`.

### Task 2: cores e controles

**Files:**
- Create: `src/MediaOrganizer.App/Styles/Tokens.axaml`
- Modify: `src/MediaOrganizer.App/App.axaml`, `src/MediaOrganizer.App/Styles/AppStyles.axaml`, todas as `Views/*.axaml` que usam tokens renomeados
- Test: `tests/MediaOrganizer.App.Tests/TokenTests.cs`, `SourceRulesTests.cs`

**Interfaces — Produces:** tokens, na ordem da tabela da seção 4 do desenho: `AppBackgroundBrush`, `CardBrush`, `TextBrush`, `MutedTextBrush`, `SeparatorBrush`, `FillBrush`, `ListSelectionBrush`, `NavSelectionBrush`, `AccentBrush`, `AccentTextBrush`, `WarningBrush`, `SuccessBrush`, `DangerBrush`. Mais `OnDangerBrush` (`#FFFFFF`/`#1A1A1C`), `PosterBadgeBrush` (`#C715181C` nos dois temas), `OverlayBrush` (o atual) e `PopupShadow`. Somem `SidebarBrush`, `CardBorderBrush`, `SubtleBrush` e os `*SoftBrush`.

Classes de estilo: `TextBlock.h1` (28 negrito), `h2` (20 negrito), `h3` (15 seminegrito), `heroTitle` (56), `seriesTitle` (84), `muted`, `caption`, `status` + `.review/.done/.problem`; `Border.card` (raio 22), `banner`; `Button` (pílula de 40), `Button.accent` e `Button.danger` (44), `Button.subtle`, `Button.icon` (redondo de 40); `ListBox.nav`, `ListBox.folders`; `TabStrip.segmented`; `ToggleSwitch`; `TextBox.newname`.

- [ ] **Step 1:** Escrever `TokenTests.TextIsReadable(string theme, string surface, string text)`, em `[Theory]` para os dois temas. Exige `Contrast(text, surface) >= 4.5` para: `TextBrush`, `MutedTextBrush`, `AccentTextBrush`, `WarningBrush`, `SuccessBrush` e `DangerBrush` sobre `AppBackgroundBrush` e `CardBrush`; `TextBrush` sobre `CardBrush` + `ListSelectionBrush`; `MutedTextBrush` sobre `CardBrush` + `FillBrush`; branco sobre `AccentBrush`; `OnDangerBrush` sobre `DangerBrush`. O contraste compõe o alfa antes de medir (WCAG 2). Pior valor já calculado: 4,64.
- [ ] **Step 2:** Escrever `SourceRulesTests.ViewsUseOnlyTokens`: nenhum `Views/*.axaml` contém `"#` seguido de 6 ou 8 hexadecimais; e `BlurOnlyInGlassPanel`: `BackdropEffect` só aparece em `Controls/GlassPanel.*`. A raiz é achada subindo até `MediaOrganizer.slnx`.
- [ ] **Step 3:** Rodar. Esperado: falha (tokens ausentes; sombras literais em `MainWindow.axaml`).
- [ ] **Step 4:** Implementar. `Accent` das paletas Fluent recebe os valores de Destaque. `Button:pressed` usa `scale(0.97)`. Foco: contorno de 2 px em `AccentTextBrush`, afastado 2 px. `Border.row.dimmed` troca opacidade por `MutedTextBrush`. Em linha selecionada, `caption` e `status` usam `TextBrush`.
- [ ] **Step 5:** Rodar os testes. Esperado: aprovados. Tirar `Shot` das cinco páginas nos dois temas e olhar uma a uma: nada ilegível nem cortado, ainda com o layout antigo.
- [ ] **Step 6:** Commit: `Troca as cores e os controles pelo novo estilo`.

### Task 3: o vidro

**Files:**
- Create: `src/MediaOrganizer.App/Controls/GlassPanel.cs`, `GlassPanel.axaml`
- Modify: `src/MediaOrganizer.App/App.axaml` (inclui o tema do controle)
- Test: `tests/MediaOrganizer.App.Tests/GlassPanelTests.cs`

**Interfaces — Produces:**

```csharp
public enum GlassKind { Controls, Sidebar, BottomBar }

/// <summary>O vidro do app. Trocar de técnica (ou de biblioteca) mexe só aqui.</summary>
public sealed class GlassPanel : ContentControl   // CornerRadius padrão 20
{
    public static readonly StyledProperty<GlassKind> KindProperty;
    public static readonly DirectProperty<GlassPanel, bool> IsSolidProperty; // alto contraste do sistema
    internal static bool? ForceSolid { get; set; }                            // só para testes
}
```

- [ ] **Step 1:** Escrever os testes, com listras vermelhas e douradas de 20 px atrás do vidro:

```csharp
Assert.True(Variation(row: insideGlass) < 0.35 * Variation(row: outsideGlass));   // Blurs
Assert.True(Distance(insideCorner, justBelowCorner) < 24);                        // CornerHasNoStep (distância RGB na mesma listra)
Assert.Equal(FreshWindow(offset: 333), Scrolled(to: 333));                        // RedrawsWhenContentScrolls, byte a byte
Assert.Equal(Color.Parse("#FF15181C"), CenterPixel(solidDarkControls));           // HighContrastIsSolid
Assert.Equal(expectedTint, Tint(kind, theme));                                    // Theory: as 6 cores da seção 5
```

- [ ] **Step 2:** Rodar. Esperado: falha de compilação.
- [ ] **Step 3:** Implementar. Template: `Border` externo só com `CornerRadius` e `BoxShadow`; dentro, `Border` com `ClipToBounds`, cor, contorno e `BackdropEffect = new BlurEffect { Radius = 40 }`; dentro, `ContentPresenter`. As cores do vidro são recursos do próprio `GlassPanel.axaml`. `IsSolid` lê `PlatformSettings.GetColorValues().ContrastPreference` e acompanha `ColorValuesChanged`; sólido usa a mesma cor com alfa `FF` e nenhum efeito.
- [ ] **Step 4:** Rodar os testes. Esperado: aprovados.
- [ ] **Step 5:** Commit: `Cria o componente de vidro`.

### Task 4: menu flutuante e escolha do tema

**Files:**
- Modify: `src/MediaOrganizer.Core/State/AppSettings.cs`, `src/MediaOrganizer.App/Views/MainWindow.axaml`, `App.axaml.cs`, `ViewModels/SettingsViewModel.cs`, `Views/SettingsView.axaml`
- Create: `src/MediaOrganizer.App/Services/AppThemes.cs`
- Test: `tests/MediaOrganizer.Core.Tests/SettingsTests.cs`, `tests/MediaOrganizer.App.Tests/ShellTests.cs`

**Interfaces — Produces:**

```csharp
public enum AppTheme { System, Light, Dark }            // Core; AppSettings.Theme { get; set; } = AppTheme.System
internal static class AppThemes { public static void Apply(AppTheme theme); }  // Application.Current.RequestedThemeVariant
public IReadOnlyList<string> ThemeOptions { get; }      // SettingsViewModel: ["Sistema", "Claro", "Escuro"]
public int ThemeIndex { get; set; }                     // aplica e grava na hora
```

- [ ] **Step 1:** Escrever os testes: `settings.json` sem `theme` → `System`; `Dark` grava `"theme": "Dark"` e volta igual; `ThemeIndex = 2` muda `Window.ActualThemeVariant` para `Dark` e grava; carregar a tela não grava; nas cinco páginas, em 1280×820 e 980×620, `Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, app.Window.Height), pageHost))`; nas boas-vindas a lista de navegação não aparece.
- [ ] **Step 2:** Rodar. Esperado: falha.
- [ ] **Step 3:** Implementar. A janela vira `Panel` com, nesta ordem: lugar da arte (vazio), `ContentControl` da página (`x:Name="PageHost"`, margem esquerda 232), `GlassPanel Kind="Sidebar"` (212 de largura, margem 10, raio 26), diálogo e notificação. Com a margem de 24 das páginas, o conteúdo começa em 256. Itens do menu com 40 px e raio 12. Atribuição ao TMDb no rodapé, em `TextBrush`. Card "Aparência" no topo de Configurações. O tema salvo é aplicado antes de criar a janela.
- [ ] **Step 4:** Rodar os testes. Esperado: aprovados.
- [ ] **Step 5:** Commit: `Adiciona o menu flutuante e a escolha do tema`.

### Task 5: janela de conferência e parada para o usuário

Na etapa 1 nenhuma tela tem imagem atrás do vidro. Sem uma janela própria, não haveria o que conferir.

**Files:**
- Create: `src/MediaOrganizer.App/Views/GlassCheckWindow.axaml` + `.cs` (temporária, sai na Tarefa 17)
- Modify: `src/MediaOrganizer.App/App.axaml.cs`
- Test: `tests/MediaOrganizer.App.Tests/GlassCheckTests.cs`

**Interfaces — Produces:** argumento `--vidro` abre `GlassCheckWindow` no lugar da janela principal: 60 capas desenhadas por código que rolam sozinhas nos dois sentidos, os três usos do vidro por cima, botões "Claro/Escuro" e "Vidro/Sólido", e quadros por segundo por `RendererDiagnostics.DebugOverlays = RendererDebugOverlays.Fps`.

- [ ] **Step 1:** Escrever o teste: a janela abre com 60 capas e 3 `GlassPanel`; "Sólido" deixa os três com `IsSolid == true`.
- [ ] **Step 2:** Rodar (falha), implementar, rodar (aprovado).
- [ ] **Step 3:** Publicar para o sistema do usuário (`win-x64`, `osx-arm64` ou `linux-x64`), com `-warnaserror`.
- [ ] **Step 4:** Commit: `Adiciona a janela de conferência do vidro`. Push.
- [ ] **Step 5: PARAR.** Enviar o executável e pedir ao usuário que confira: o vidro desfoca de verdade, os cantos são limpos, a rolagem é fluida (60 quadros ou o máximo do monitor), textos nítidos na escala dele e o app normal abre e funciona. **Só seguir para a etapa 2 com o "sim" dele.** Se o vidro falhar, `IsSolid` passa a ser sempre `true` e o resto do plano continua válido.

---

# Etapa 2: arte

### Task 6: caminhos das imagens no Core

**Files:**
- Create: `src/MediaOrganizer.Core/Metadata/MediaArt.cs`
- Modify: `src/MediaOrganizer.Core/Metadata/TmdbModels.cs`, `State/ProcessedState.cs`, `State/ProcessedStore.cs`, `Planning/PlanModels.cs`, `LibraryAnalyzer.cs`
- Test: `tests/MediaOrganizer.Core.Tests/ArtTests.cs`

**Interfaces — Produces:**

```csharp
public sealed record MediaArt(string? PosterPath, string? BackdropPath);
public enum TmdbImageSize { W154, W342, W1280 }
public static class TmdbImages { public static string Url(string path, TmdbImageSize size); } // https://image.tmdb.org/t/p/w342/capa.jpg

// BackdropPath entra depois de PosterPath em TvSearchResult, TvDetails, MovieSearchResult, MovieDetails e MediaCandidate
public MediaArt Art { get; }                                   // MediaCandidate; PosterUrl só sai na Tarefa 7
public sealed record ProcessedEntry(string Hash, int TmdbId, DateTimeOffset ProcessedAt, string? PosterPath = null, string? BackdropPath = null);
public void MarkProcessed(LibraryFolder folder, int tmdbId, MediaArt? art = null); // null preserva os caminhos do mesmo tmdbId
public MediaArt? SavedArt { get; init; }                       // FolderPlan: arte de pasta já processada, com Match nulo
public MediaArt? Art => Match?.Art ?? SavedArt;                // FolderPlan
```

- [ ] **Step 1:** Escrever os testes, com `Show(70523, …, poster: "/capa.jpg", backdrop: "/fundo.jpg")`:

```csharp
Assert.Equal(new MediaArt("/capa.jpg", "/fundo.jpg"), plan.Art);                          // ReadsBackdropFromTmdb
Assert.Equal("/fundo.jpg", harness.Processed.Get(plan.Folder.Key)!.BackdropPath);         // SavesArtWhenProcessed
// AlreadyProcessedFolderKeepsArt: segunda análise
Assert.Null(second.Match);
Assert.Equal(FolderStatus.AlreadyProcessed, second.Status);
Assert.Equal(new MediaArt("/capa.jpg", "/fundo.jpg"), second.Art);
Assert.Equal(requestsBefore, _tmdb.Requests.Count);
// OldEntryUsesExpiredCache: entrada sem os campos + resposta vencida em MetadataCache(dir, TimeSpan.Zero)
Assert.Equal("/fundo.jpg", plan.Art!.BackdropPath);
// OldEntryWithoutCacheHasNoArt
Assert.Null(plan.Art); Assert.Empty(_tmdb.Requests);
// SubtitleDownloadPreservesArt: MarkProcessed(folder, id) depois de MarkProcessed(folder, id, art)
Assert.Equal(art.BackdropPath, processed.Get(folder.Key)!.BackdropPath);
// OtherTitleDropsOldArt: MarkProcessed(folder, outroId)
Assert.Null(processed.Get(folder.Key)!.BackdropPath);
```

- [ ] **Step 2:** Rodar. Esperado: falha de compilação.
- [ ] **Step 3:** Implementar. No ramo `AlreadyProcessed`: usa os campos da entrada; se os dois forem nulos, `_cachedMatcher.GetDetailsAsync(folder.Kind, knownId, ct)`, com `TmdbUnreachableException` → `null`. A análise não regrava o arquivo. As duas chamadas de `MarkProcessed` em `LibraryAnalyzer` passam a arte da correspondência; `SubtitleDownloader` não muda.
- [ ] **Step 4:** Rodar os testes do Core inteiros. Esperado: aprovados, sem alterar nenhum existente.
- [ ] **Step 5:** Commit: `Lê e guarda os caminhos do pôster e do fundo`.

### Task 7: cache e carregamento de imagens

**Files:**
- Create: `src/MediaOrganizer.Core/Metadata/ImageCache.cs`, `src/MediaOrganizer.App/Services/ImageLoader.cs`, `Controls/PosterImage.cs`, `Controls/PosterImage.axaml`
- Delete: `src/MediaOrganizer.App/Services/PosterLoader.cs`
- Modify: `src/MediaOrganizer.Core/Metadata/TmdbModels.cs`, `ServiceRegistration.cs`, `ViewModels/{FolderViewModel,OrganizeViewModel,SeriesReportViewModel,CollectionViewModel,SubtitleFolderViewModel,SubtitlesViewModel,MatchDialogViewModel,SettingsViewModel,MainWindowViewModel}.cs`, as views com pôster
- Test: `tests/MediaOrganizer.Core.Tests/ImageCacheTests.cs`, `tests/MediaOrganizer.App.Tests/ImageLoaderTests.cs`, `PosterImageTests.cs`

**Interfaces — Consumes:** `TmdbImages.Url`, `MediaArt`. **Produces:**

```csharp
public sealed class ImageCache(string directory, long maxBytes, TimeProvider? time = null)
{
    public const long DefaultMaxBytes = 200L * 1024 * 1024;
    public byte[]? Get(string key);              // renova a data de uso
    public void Set(string key, byte[] content); // passou do limite: apaga os usados há mais tempo
    public void Remove(string key);
}

public sealed class ImageLoader(HttpClient http, ImageCache disk, long memoryLimit = 100L * 1024 * 1024)
{
    public Bitmap? Peek(string? path, TmdbImageSize size);            // só memória
    public Task<Bitmap?> LoadAsync(string? path, TmdbImageSize size); // memória → disco → rede; null em falha
}

public sealed class PosterImage : TemplatedControl
{
    public static readonly StyledProperty<string?> PathProperty;
    public static readonly StyledProperty<TmdbImageSize> SizeProperty;       // padrão W154
    public static readonly StyledProperty<Geometry?> IconProperty;           // sem imagem
    public static readonly AttachedProperty<ImageLoader?> LoaderProperty;    // herdada; definida na MainWindow
}
```

`FolderViewModel`, `SeriesReportViewModel`, `SubtitleFolderViewModel` e `CandidateViewModel` trocam `Poster`/`LoadPosterAsync` por `string? PosterPath`. `MediaCandidate.PosterUrl` sai. `MatchDialogViewModel` perde o parâmetro do carregador. `MainWindowViewModel.Images` expõe o `ImageLoader`.

- [ ] **Step 1:** Testes do cache, com relógio que avança 1 s por leitura e limite de 300 bytes: gravar `a`, `b`, `c` de 100 bytes, ler `a`, gravar `d` → `b` é `null`; `a`, `c`, `d` existem. Depois de apagar a pasta por fora, `Get` devolve `null` e `Set` volta a funcionar. Duas instâncias na mesma pasta não lançam exceção.
- [ ] **Step 2:** Testes do carregador:

```csharp
Assert.Same(await loader.LoadAsync("/a.jpg", W342), await loader.LoadAsync("/a.jpg", W342)); // 1 pedido só
Assert.NotNull(await otherLoaderSameDisk.LoadAsync("/a.jpg", W342));                         // sem rede, vem do disco
Assert.Null(await loader.LoadAsync("/falha.jpg", W342)); Assert.NotNull(await loader.LoadAsync("/falha.jpg", W342)); // falha não fica guardada
Assert.NotNull(await loader.LoadAsync("/cortada.jpg", W342));  // arquivo do disco cortado em 5%, 50% e 90%, ou com zeros no fim (o Skia abre imagens incompletas): baixa de novo e substitui
Assert.Null(small.Peek("/1.jpg", W342));                       // memoryLimit de 3 imagens, depois de carregar 4
```

- [ ] **Step 3:** Teste do limpar cache: com `Net.HoldImages` ativo e um arquivo de `cache/images` aberto sem compartilhamento, `ClearCacheCommand` não lança exceção em nenhum sistema. No Windows, onde o arquivo aberto impede apagar, a notificação é "Parte do cache está em uso. Tente de novo."; nos outros, a atual.
- [ ] **Step 4:** Testes de `PosterImage`: numa lista de 500, só as visíveis pedem imagem (`Net.ImageRequests.Count < 40`); trocar `Path` antes da resposta mostra a segunda; sem `Path`, aparece o ícone.
- [ ] **Step 5:** Rodar. Esperado: falha de compilação.
- [ ] **Step 6:** Implementar. Arquivos em `cache/images/`, com o nome no hash XxHash128 usado por `MetadataCache`; chave `"w342/capa.jpg"`; "último uso" é a data de modificação. O total em bytes é lido na primeira gravação e recontado ao passar do limite. Decodificar fora da thread de interface. Ao sair da memória, a imagem só perde a referência, sem `Dispose` (pode estar na tela). `PosterImage` usa `EffectiveViewportChanged` e solta a imagem ao sair da árvore. `SettingsViewModel.ClearCache` trata `IOException` e `UnauthorizedAccessException`.
- [ ] **Step 7:** Rodar os testes. Esperado: aprovados.
- [ ] **Step 8:** Commit: `Guarda as imagens em disco e limita a memória`.

### Task 8: arte de fundo e reflexo do menu

**Files:**
- Create: `src/MediaOrganizer.App/ViewModels/PageArt.cs`, `Controls/ArtBackdrop.cs`, `Controls/ArtBackdrop.axaml`, `Controls/MenuReflection.cs`
- Modify: `ViewModels/MainWindowViewModel.cs`, `Views/MainWindow.axaml`
- Test: `tests/MediaOrganizer.App.Tests/PageArtTests.cs`, `ArtBackdropTests.cs`

**Interfaces — Consumes:** `ImageLoader`. **Produces:**

```csharp
public enum ArtLayout { None, Header, Series }            // altura 0, 424 e 560
public interface IHasPageArt { PageArt Art { get; } }     // implementada pelos ViewModels de página

public sealed partial class PageArt(ImageLoader images) : ObservableObject
{
    public ArtLayout Layout { get; set; }
    public double TextRight { get; set; }                 // borda direita do texto sobre a arte, em px da janela
    public Bitmap? Backdrop { get; }
    public IReadOnlyList<Bitmap> MenuPosters { get; }     // 0 a 2
    public Task ShowAsync(string? backdropPath);          // W1280
    public Task ReflectAsync(IReadOnlyList<string?> posterPaths); // W154
}

public PageArt? PageArt { get; }                          // MainWindowViewModel: (CurrentPage as IHasPageArt)?.Art
```

- [ ] **Step 1:** Testes de `PageArt`: pedir A (presa) e depois B → fica B, mesmo que A chegue por último; caminho nulo → `Backdrop` nulo; imagem que demora mais de 150 ms → `Backdrop` nulo enquanto carrega (nunca a arte do título anterior).
- [ ] **Step 2:** Testes de `ArtBackdrop`, com arte branca, claro e escuro:

```csharp
Assert.True(Contrast(White, PixelAt(x: 640, y: 200)) >= 4.5);           // Header
Assert.True(Contrast(White, PixelAt(x: art.TextRight, y: 250)) >= 4.5); // Series, TextRight = 900
Assert.True(MaxStep(column: 640, from: 270, to: 440) <= 6);             // sem linha na base, em SetRenderScaling 1, 1.25, 1.5 e 2
Assert.True(Contrast(White, PixelAt(640, 200, noImage)) >= 4.5);        // degradê neutro
```

- [ ] **Step 3:** Testes de `MenuReflection`: com capa vermelha e azul, o vidro do menu fica avermelhado em `y = 315` e azulado em `y = 730`; os pixels fora do contorno do menu são iguais aos de uma janela sem capas; sem capas, o menu é igual ao de Histórico.
- [ ] **Step 4:** Rodar. Esperado: falha de compilação.
- [ ] **Step 5:** Implementar.
  - Imagem em `UniformToFill`, alinhada ao centro e ao topo, trocada por `TransitioningContentControl` com `CrossFade` de 200 ms.
  - Véus da seção 6 do desenho por cima. Na série, o véu lateral fica em `#99` até `max(45% da largura, TextRight + 24)` e cai até `#33` nos 37% seguintes.
  - Imagem e véus juntos recebem um `OpacityMask` vertical: opaco até 66% da altura e transparente a 99% (Header); até 54% e a 98% (Series).
  - Degradê neutro: `#30363B` → `#1B1F22`, sem véu, com o mesmo recorte.
  - `MenuReflection` ocupa o contorno exato do menu e recorta nele. Reduz cada capa a 6×9 px e a desenha ampliada com interpolação alta: a primeira em `y` 130 a 500, a segunda em 570 a 890, sumindo em 60 px em cada ponta. Com uma capa só, ela vai de 130 até o fim. No escuro, `#99081416` por cima.
  - Os valores de cor ficam como recursos nos controles.
- [ ] **Step 6:** Rodar os testes. Esperado: aprovados.
- [ ] **Step 7:** Commit: `Adiciona a arte de fundo e o reflexo no menu`.

---

# Etapa 3: Organizar

### Task 9: esqueleto da página e campo de caminho

**Files:**
- Create: `src/MediaOrganizer.App/Controls/MediaPage.cs`, `MediaPage.axaml`, `PathPill.cs`, `PathPill.axaml`
- Test: `tests/MediaOrganizer.App.Tests/MediaPageTests.cs`, `PathPillTests.cs`

**Interfaces — Consumes:** `GlassPanel`. **Produces:**

```csharp
public sealed class MediaPage : TemplatedControl   // pseudoclasse :compact quando Bounds.Width < 868 (janela < 1100)
{
    // StyledProperty<object?>, cada uma um lugar da página:
    Toolbar, LibraryBar, ListTools, List, Hero, HeroActions, Notices, Body, BottomBar, Empty
    public static readonly StyledProperty<bool> HasResultsProperty; // false: mostra Empty no lugar de List, Hero, Body e BottomBar
}

public sealed class PathPill : TemplatedControl
{
    public static readonly StyledProperty<string> TextProperty;      // TwoWay; atualiza a cada tecla, como hoje
    public static readonly StyledProperty<string?> PlaceholderTextProperty;
    public static readonly StyledProperty<ICommand?> ChooseCommandProperty;
    public bool IsEditing { get; }
    public void BeginEdit();                                         // abre o campo com o texto selecionado
}
```

- [ ] **Step 1:** Testes de `MediaPage`: lista com 300 px em 1280 e 240 em 980; `Hero` termina em `y <= 280` nos dois tamanhos (abaixo disso a arte já some no claro); `Toolbar`, `LibraryBar`, `ListTools`, `Hero` e `HeroActions` têm `ActualThemeVariant == Dark` com o app claro, e `Body` tem `Light`.
- [ ] **Step 2:** Testes de `PathPill`: clicar no caminho abre o campo com o texto selecionado; digitar atualiza `Text` na hora; `Enter` e sair do campo fecham; `Esc` fecha, devolve o texto anterior e não chega à janela; com `Text` vazio, começa aberto; caminho longo termina em reticências e tem dica com o caminho inteiro.
- [ ] **Step 3:** Rodar (falha), implementar, rodar (aprovado). Medidas: margem 18 no topo e 24 nas laterais; linhas de 40 px com 14 entre elas; `ListTools` e `Hero` começam em `y` 126; `Hero` com 142 px, alinhado embaixo; colunas a 24 px; barra inferior em `GlassPanel Kind="BottomBar"` de 62 px, a 14 px da base. Os cinco lugares sobre a arte ficam em `ThemeVariantScope` escuro.
- [ ] **Step 4:** Commit: `Cria o esqueleto das páginas com arte`.

### Task 10: tela Organizar

**Files:**
- Modify: `src/MediaOrganizer.App/Views/OrganizeView.axaml`, `ViewModels/OrganizeViewModel.cs`, `ViewModels/FolderViewModel.cs`, `Icons.cs`
- Test: `tests/MediaOrganizer.App.Tests/OrganizeTests.cs`

**Interfaces — Consumes:** `MediaPage`, `PathPill`, `PageArt`, `PosterImage`, `FolderPlan.Art`. **Produces:** `OrganizeViewModel : IHasPageArt` (`Layout = Header`); em `FolderViewModel`: `string Title` (`Match?.PreferredTitle ?? Name`), `string Subtitle` (`"2017, em E:\Series\Dark"`; sem ano, só `"em …"`), `bool IsJunkOpen { get; set; }`, `string JunkText` (`"3 arquivos de lixo"`, `"1 arquivo de lixo"`).

- [ ] **Step 1:** Escrever os testes. `AllCommandsAreReachable` é a lista de funções da tela: com pastas em cada estado, a união dos comandos encontrados contém `ChooseFolder`, `Analyze`, `CancelAnalysis`, `ForceAnalyze`, `UseFileTitles`, `RetryTmdb`, `Apply` e, da pasta, `ChangeMatch`, `ConfirmMatch`, `Reanalyze`, `OpenTmdb`, `OpenFolder`, `SelectAll` e `TrashJunk`. Os demais:

```csharp
// TypedPathIsUsedByF5WithoutLeavingTheField
pill.BeginEdit(); app.Window.KeyTextInput(otherLibrary); app.Window.KeyPressQwerty(PhysicalKey.F5, RawInputModifiers.None);
await app.WaitAsync(() => organize.HasResults);
Assert.Equal(otherLibrary, organize.LibraryPath);

// LongNameStaysOnOneLine (980×620, pasta com 90 caracteres)
Assert.True(title.Bounds.Height < 60);
Assert.All(heroButtons, b => Assert.True(RightEdge(b) <= 980 - 24));

// LastRowIsAboveTheBottomBar (60 arquivos, rolagem no fim)
Assert.True(Bottom(lastRow) <= Top(bottomBar));

// SelectionChangesArt; AlreadyProcessedFolderHasArt; WhiteArtIsReadable (nos dois temas, título e subtítulo >= 4.5)
Assert.Empty(ViewChecks.IconButtonsWithoutName(view));
Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, 820), pageHost));
```

- [ ] **Step 2:** Rodar. Esperado: falha.
- [ ] **Step 3:** Implementar no ViewModel: `OnSelectedFolderChanged` e o fim de `RunFolderAsync`, `UseFileTitlesAsync` e `RunAnalysisAsync` chamam `Art.ShowAsync(SelectedFolder?.Plan.Art?.BackdropPath)`.
- [ ] **Step 4:** Implementar a view, com os textos atuais, em `MediaPage`:
  - `Toolbar`: "Organizar", seletor Séries/Filmes, Analisar/Cancelar no mesmo lugar, analisar tudo de novo. `LibraryBar`: `PathPill` e chave "Renomear legendas".
  - `ListTools`: busca e filtro. `List`: cartão com progresso e contagens no topo e linhas de 72 px (pôster 40×60, nome, estado, ícone).
  - `Hero`: título em uma linha, com reticências e dica, e subtítulo. `HeroActions`: Alterar (só ícone em `:compact`), TMDb, abrir pasta, analisar de novo.
  - `Notices`: os quatro avisos gerais, em cartão sólido. `Body`: avisos da pasta, título original quando diferente, marcar/desmarcar todos, lixo, "Mostrar já no padrão" e linhas de 66 px (nome atual em cima, `TextBox.newname` embaixo).
  - O botão de lixo alterna `IsJunkOpen`, que troca a lista de arquivos pela de lixo, com "Mover selecionados para a Lixeira".
  - A lista de arquivos usa `VirtualizingStackPanel` e tem 90 px de folga no fim. `F5` e `Ctrl+Enter` ficam onde estão hoje.
- [ ] **Step 5:** Rodar os testes. Esperado: aprovados.
- [ ] **Step 6:** `Shot` em claro/escuro × 1280×820/980×620 × com arte, sem arte e arte branca, mais os estados vazio, analisando, "nada mudou", TMDb indisponível, conflito e lixo aberto. Comparar com os mockups e corrigir as diferenças.
- [ ] **Step 7:** Commit: `Refaz a tela Organizar`. Publicar `linux-x64` com `-warnaserror`. Push.

---

# Etapa 4: Coleção

### Task 11: comportamento da Coleção

**Files:**
- Create: `src/MediaOrganizer.App/ViewModels/CollectionSync.cs`
- Modify: `src/MediaOrganizer.App/ViewModels/CollectionViewModel.cs`, `SeriesReportViewModel.cs`, `MainWindowViewModel.cs`
- Test: `tests/MediaOrganizer.App.Tests/CollectionViewModelTests.cs`

**Interfaces — Produces:**

```csharp
internal static class CollectionSync { public static void Apply<T>(ObservableCollection<T> target, IReadOnlyList<T> wanted); } // só remove, insere e move o que mudou
public interface IHandlesBack { bool TryGoBack(); }

// CollectionViewModel : IHasPageArt, IHandlesBack — OpenSeries substitui SelectedSeries
public ObservableCollection<SeriesReportViewModel> ToComplete { get; }  // IsIncomplete || IsProblem
public ObservableCollection<SeriesReportViewModel> Completed { get; }
public bool ShowShelves { get; }                                        // FilterIndex == 0 && SearchText == ""
public SeriesReportViewModel? OpenSeries { get; }
public SeriesReportViewModel? LastOpened { get; }                       // cartão que recebe o foco ao voltar
OpenCommand(SeriesReportViewModel), BackCommand, PreviousCommand, NextCommand
RefreshCurrentCommand   // com série aberta, atualiza só ela; sem, executa AnalyzeCommand

// SeriesReportViewModel
public IReadOnlyList<SeasonReportViewModel> AllSeasons { get; }         // regulares e, por último, Especiais
public SeasonReportViewModel? SelectedSeason { get; set; }              // começa na primeira
public bool UseSeasonList { get; }                                      // mais de 6 temporadas regulares
public string PresentText { get; }                                      // "3 de 26"
public string TotalsText { get; }                                       // "2017, 3 temporadas, 26 episódios"
```

- [ ] **Step 1:** Escrever os testes:
  - `NothingOpensAfterAnalysis`; as prateleiras ficam em ordem alfabética e "com problema" entra em `ToComplete`.
  - `NextFollowsVisibleOrder`: `ToComplete` seguida de `Completed`; com filtro, `VisibleSeries`. Nas pontas, `CanExecute` é falso.
  - `SeriesThatLeavesTheFilterStaysOpen`: filtro Incompletas, a série aberta fica completa ao atualizar → `OpenSeries` não muda, `VisibleSeries` não a contém e Próxima abre a que ocupou o lugar dela.
  - `OpenSeriesSurvivesRunningAnalysis`: abrir a primeira que aparece com a verificação em andamento → ao terminar, `OpenSeries` é a mesma instância.
  - `RefreshCurrentUpdatesOnlyTheOpenSeries`: os pedidos novos são todos `tv/{id da série}…`.
  - `RefreshKeepsSeason`: temporada 2 selecionada continua selecionada depois de atualizar.
  - `EscClosesDialogBeforeSeries`: com diálogo aberto, `Esc` fecha o diálogo e a série continua; o segundo `Esc` volta.
  - `SyncKeepsUntouchedItems`: `CollectionSync.Apply([a,b,c,d], [a,c,e,d])` gera só uma remoção e uma inserção.
- [ ] **Step 2:** Rodar (falha), implementar, rodar (aprovado). `CloseDialogCommand` cancela o diálogo se houver um; senão, chama `(CurrentPage as IHandlesBack)?.TryGoBack()`. A posição da série aberta é guardada em índice, para Próxima/Anterior quando ela sai da ordem. Trocar a pasta da biblioteca fecha a série.
- [ ] **Step 3:** Commit: `Separa a série aberta da lista na Coleção`.

### Task 12: prateleiras e grade

**Files:**
- Create: `src/MediaOrganizer.App/Controls/PosterList.cs`, `Shelf.cs`, `Shelf.axaml`
- Modify: `src/MediaOrganizer.App/Views/CollectionView.axaml` + `.cs`, `ViewModels/CollectionViewModel.cs`
- Test: `tests/MediaOrganizer.App.Tests/CollectionViewTests.cs`

**Interfaces — Consumes:** Tarefas 7, 8 e 11. **Produces:** `PosterList : ListBox` (`ICommand? OpenCommand`; clique, `Enter` e `Espaço` abrem; as setas só movem o foco) e `Shelf : PosterList` (horizontal, com botões nas pontas).

- [ ] **Step 1:** Escrever os testes:

```csharp
Assert.Equal(256, Left(firstCard));                                                // parada, alinhada ao título
Assert.Equal(PixelsOf(menuArea, atRest), PixelsOf(menuArea, scrolledBy: 600));     // nada passa sob o menu
Assert.Empty(ViewChecks.Inside(new Rect(0, 0, 232, 820), pageHost));               // também depois de rolar
```

  Mais: `Shift` + roda rola a prateleira, roda comum rola a página; 12 setas para a direita levam ao 13º cartão, visível; os botões das pontas só aparecem com o mouse em cima e só onde há o que rolar; `Enter` abre; voltar devolve a mesma rolagem e o foco ao cartão; digitar na busca troca para a grade. Comandos da tela: `ChooseFolder`, `RefreshCurrent`, `AnalyzeCancel`, `RefreshAll`, `ExportCsv`, `ExportText`, `Open`.
- [ ] **Step 2:** Rodar. Esperado: falha.
- [ ] **Step 3:** Implementar. Topo em vidro que segue o tema: título, busca, Exportar, atualizar tudo, Verificar/Cancelar (Verificar usa `RefreshCurrentCommand` com `HotKey="F5"`, que funciona mesmo com a lista escondida); embaixo, os quatro filtros como `TabStrip.segmented` e `PathPill`. Prateleiras a partir de `x = 232`, com 24 px de recuo interno e `OpacityMask` horizontal de 24 px; "Para completar" com cartões de 214 px e "Completas" de 140. Cartão: `PosterImage` `W342`, etiqueta em `PosterBadgeBrush` dentro de `ThemeVariantScope` escuro, sem desfoque, título em uma linha, `PresentText` nas incompletas. Grade: `PosterList` com `WrapPanel` e cartões de 176 px. Lista e série ficam as duas na árvore e trocam por `IsVisible`, o que preserva a rolagem. `Art.ReflectAsync` recebe a primeira capa de cada prateleira, ou a da grade, só quando ela muda.
- [ ] **Step 4:** Rodar os testes. Esperado: aprovados.
- [ ] **Step 5:** `Shot` nos dois temas e tamanhos, com 3 e 200 séries, filtro ativo, verificando, estado vazio e capas brancas. Conferir o contraste do menu na Coleção escura, que não tem mockup.
- [ ] **Step 6:** Commit: `Refaz a tela Coleção com prateleiras`.

### Task 13: série aberta

**Files:**
- Create: `src/MediaOrganizer.App/Views/SeriesView.axaml` + `.cs`, `Controls/ProgressRing.cs`
- Modify: `src/MediaOrganizer.App/Views/CollectionView.axaml`, `ViewModels/CollectionViewModel.cs`
- Test: `tests/MediaOrganizer.App.Tests/SeriesViewTests.cs`

**Interfaces — Consumes:** Tarefas 8 e 11. **Produces:** `ProgressRing : Control` (`double Value`, de 0 a 100; 48 px).

- [ ] **Step 1:** Escrever os testes: abrir muda `Art.Layout` para `Series` e pede o fundo, voltar muda para `None`; 6 temporadas mostram seletor e 7, lista suspensa; "Especiais" é a última, com o texto "não contam no progresso da série"; sem correspondência aparecem a mensagem e Identificar, sem tabela; título de 40 letras fica numa linha e, com arte branca, tem contraste `>= 4.5` até o último caractere, nos dois temas. `F5` com a série aberta atualiza só ela. Comandos: `Back`, `Previous`, `Next` e, da série, `Identify`, `OpenTmdb`, `Refresh`.
- [ ] **Step 2:** Rodar. Esperado: falha.
- [ ] **Step 3:** Implementar. A página inteira rola sobre a arte fixa. Topo: voltar "Coleção" à esquerda, setas à direita. Título de 84 px (40 abaixo de 1.100 px de janela), `TotalsText`, botões de 44 px; à direita, em vidro, o anel, "3 na pasta" e "Faltam 23". Seletor de temporadas e resumo da temporada em vidro. Tabela em cartão: cabeçalho de 36 px, linhas de 42, colunas Número, Título, Exibição e Situação (9/57/17/17%). O code-behind informa a borda direita do título e do subtítulo a `Art.TextRight`.
- [ ] **Step 4:** Rodar os testes (aprovados). `Shot` nos dois temas e tamanhos, com arte, sem arte, arte branca, atualizando e com erro.
- [ ] **Step 5:** Commit: `Adiciona a vista da série aberta`. Publicar `linux-x64` com `-warnaserror`. Push.

---

# Etapa 5: Configurações

### Task 14: Configurações sem botão Salvar

**Files:**
- Modify: `src/MediaOrganizer.App/ViewModels/SettingsViewModel.cs`, `MainWindowViewModel.cs`, `OrganizeViewModel.cs`, `Views/SettingsView.axaml` + `.cs`, `Views/MainWindow.axaml.cs`
- Test: `tests/MediaOrganizer.App.Tests/SettingsTests.cs`

**Interfaces — Produces:** `public interface ICommitsEdits { void CommitEdits(); }`, implementada por `SettingsViewModel`; `MainWindowViewModel.CommitEdits()`, chamada antes de trocar de página e em `MainWindow.OnClosing`. `SaveCommand` sai.

- [ ] **Step 1:** Escrever os testes:

```csharp
File.Delete(settingsFile); vm.Reloaded(); Assert.False(File.Exists(settingsFile));      // LoadingWritesNothing
vm.IncludeSpecials = false; Assert.False(new SettingsStore(paths).Current.IncludeSpecials); // SwitchSavesAtOnce
vm.ApiKey = "nova"; Assert.Equal("test-key", Saved().TmdbApiKey);                       // TextWaits…
Focus(apiKeyBox); Focus(otherBox); Assert.Equal("nova", Saved().TmdbApiKey);            // …until the field loses focus
```

  Mais: trocar de página e fechar a janela com o cursor no campo gravam; `"PT-br;en"` vira a forma normalizada de `SubtitleLanguages.NormalizeList`, sem nova gravação; um site desligado por erro continua desligado ao mudar "Incluir especiais" e volta ao mudar a chave dele; nenhuma notificação aparece ao gravar; "Testar" usa o texto ainda não gravado; mudar "Renomear legendas" aqui aparece em Organizar. Comandos: os 6 `Test*`, os 6 `Open*` de sites, `OpenDataFolder`, `ClearCache` e `ClearProcessed`.
- [ ] **Step 2:** Rodar. Esperado: falha.
- [ ] **Step 3:** Implementar no ViewModel. `Reloaded()` liga um `_loading` que bloqueia a gravação. Chaves, listas e `OpenSubtitlesSyncLimit` gravam em `OnPropertyChanged`. Textos marcam `_textChanged` e gravam em `CommitEdits()`, que não faz nada sem mudança. A gravação é o corpo do `Save()` atual; `ResetDisabled()` só roda se `OpenSubtitles`, `SubDl` ou `SubSource` mudou. `OrganizeViewModel.Refreshed()` relê `RenameSubtitles`.
- [ ] **Step 4:** Implementar a view: coluna central de 640 px; cartões Aparência, TMDb, Análise, Legendas e Dados do aplicativo, com linhas "nome, explicação e controle à direita"; `CheckBox` vira `ToggleSwitch`; "Pastas ignoradas" e "Arquivos de lixo" mostram a contagem e abrem o campo no lugar. Um só `LostFocus` na view chama `CommitEdits()`. O texto "As alterações valem a partir da próxima análise." continua.
- [ ] **Step 5:** Rodar os testes (aprovados). `Shot` nos dois temas e tamanhos, no topo e no fim da rolagem.
- [ ] **Step 6:** Commit: `Grava as configurações sem botão Salvar`. Push.

---

# Etapa 6: telas restantes

### Task 15: Legendas

**Files:**
- Modify: `src/MediaOrganizer.App/Views/SubtitlesView.axaml`, `ViewModels/SubtitlesViewModel.cs`, `SubtitleFolderViewModel.cs`
- Test: `tests/MediaOrganizer.App.Tests/SubtitlesViewTests.cs`

**Interfaces — Consumes:** `MediaPage`, `PathPill`, `PageArt`. **Produces:** `SubtitlesViewModel : IHasPageArt` (`Layout = Header`, arte de `Plan.Match?.Art`).

- [ ] **Step 1:** Escrever os testes. Comandos: `ChooseFolder`, `Analyze`, `AnalyzeCancel`, `RefreshAll`, `DownloadSelected`, `OpenSettings`; da pasta, `Identify`, `EmbedExisting`, `Refresh`, `Download`, `SelectAll`; do vídeo, `VerifySync`, `VerifySyncCancel`. Mais: a seleção muda a arte; última linha acima da barra inferior; nada sob o menu; botões de ícone com nome.
- [ ] **Step 2:** Rodar (falha) e implementar em `MediaPage`: avisos dos sites em `Notices`; os dois progressos no topo do cartão da lista; cota, destino das legendas e dica do destino na barra inferior, que cresce se precisar. A folga no fim da lista segue a altura dela. Seletor de idioma, opções, sincronia, ajuste de tempos e etiquetas ficam nas linhas atuais, com os mesmos textos.
- [ ] **Step 3:** Rodar (aprovado). `Shot` nos dois temas e tamanhos, com faltantes, completo, sem correspondência, baixando e sincronia verificada.
- [ ] **Step 4:** Commit: `Refaz a tela Legendas`.

### Task 16: Histórico, boas-vindas e diálogos

**Files:**
- Modify: `src/MediaOrganizer.App/Views/{HistoryView,OnboardingView,MatchDialogView,ConfirmDialogView,MainWindow}.axaml`, `Styles/AppStyles.axaml`
- Test: `tests/MediaOrganizer.App.Tests/OtherViewsTests.cs`

- [ ] **Step 1:** Escrever os testes. Comandos de Histórico: `Undo`, `RemoveBackups`. Boas-vindas: `OpenTmdb`, `ChooseFolder`, `TestKey`, `Finish`, `ContinueWithoutKey`. Correspondência: `Search`, `Confirm`, `Cancel`. Confirmação: `Confirm`, `Cancel`. Notificação: `RunAction`, `Dismiss`. Mais: `Esc` fecha cada diálogo; o diálogo de correspondência cabe em 980×620; a notificação fica acima da barra inferior; nada sob o menu.
- [ ] **Step 2:** Rodar (falha) e implementar: layout atual com os tokens, cartões de raio 22 e controles novos, sem arte e sem vidro nos diálogos (cartão sólido sobre `OverlayBrush`).
- [ ] **Step 3:** Rodar (aprovado). `Shot` de cada uma nos dois temas e tamanhos.
- [ ] **Step 4:** Commit: `Aplica o novo estilo às telas restantes`. Push.

---

# Etapa 7: fechamento

### Task 17: documentação, imagens e conferência final

**Files:**
- Delete: `src/MediaOrganizer.App/Views/GlassCheckWindow.axaml` + `.cs`, `tests/MediaOrganizer.App.Tests/GlassCheckTests.cs`, o argumento `--vidro`
- Modify: `README.md`, `docs/SPEC.md`, `docs/ARCHITECTURE.md`, `CONTRIBUTING.md`, `docs/images/*.png`, o estado no documento de desenho
- Create: `tests/MediaOrganizer.App.Tests/DocsImages.cs`

- [ ] **Step 1:** `docs/SPEC.md`: `theme` em `settings.json`; `posterPath` e `backdropPath` em `processed.json`, quando são gravados e preservados; `cache/images/` com 200 MB; na Coleção, prateleiras, série aberta e `F5`; Configurações sem Salvar.
- [ ] **Step 2:** `docs/ARCHITECTURE.md`: `Controls/` e `tests/MediaOrganizer.App.Tests/` na estrutura; em Decisões, "Vidro num único componente (`GlassPanel`)" e "Avalonia 12.2 ou mais novo (`BackdropEffect`)". `README.md`: linha de `cache/` e textos que citam "Salvar". `CONTRIBUTING.md`: o segundo comando de teste.
- [ ] **Step 3:** `DocsImages`, ignorado sem a variável `DOCS_IMAGES=1`, recria as imagens de `docs/images/` com capas e fundos desenhados por código (nunca arte real, que tem direitos autorais), nas telas de hoje mais `series.png` e `settings.png`.
- [ ] **Step 4:** Conferência final: comparar cada tela com a versão anterior ao plano (`git show <commit base>:src/MediaOrganizer.App/Views/<tela>.axaml`) e marcar cada `Binding` de texto, campo e aviso na tela nova. O que faltar é corrigido.
- [ ] **Step 5:** Build, os dois projetos de teste e publicação `win-x64`, `linux-x64` e `osx-arm64`, todas com `-warnaserror`. Esperado: 0 avisos e tudo aprovado.
- [ ] **Step 6:** Commit: `Atualiza a documentação e as imagens`. Push. Enviar ao usuário o executável do sistema dele para a conferência final, avisando que Windows e macOS só foram compilados aqui, não abertos.
