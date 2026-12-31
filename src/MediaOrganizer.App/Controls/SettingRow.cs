using Avalonia;
using Avalonia.Controls;

namespace MediaOrganizer.App.Controls;

/// <summary>Uma linha de Configurações: nome à esquerda, controle à direita e, embaixo, a explicação e o resultado do teste.</summary>
public sealed class SettingRow : ContentControl
{
    public static readonly StyledProperty<string?> LabelProperty = AvaloniaProperty.Register<SettingRow, string?>(nameof(Label));

    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<SettingRow, string?>(nameof(Description));

    public static readonly StyledProperty<string?> StatusProperty = AvaloniaProperty.Register<SettingRow, string?>(nameof(Status));

    /// <summary>Vazio quando o próprio controle traz o nome (uma chave liga/desliga, por exemplo).</summary>
    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string? Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string? Status
    {
        get => GetValue(StatusProperty);
        set => SetValue(StatusProperty, value);
    }
}
