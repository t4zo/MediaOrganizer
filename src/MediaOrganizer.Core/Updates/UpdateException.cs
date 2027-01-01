namespace MediaOrganizer.Core.Updates;

public enum UpdateFailure
{
    /// <summary>Esta versão não traz um arquivo que o app possa usar.</summary>
    Unavailable,
    /// <summary>O download não chegou ao fim.</summary>
    Interrupted,
    /// <summary>O arquivo baixado não é o que o GitHub publicou.</summary>
    Mismatch,
    /// <summary>O sistema não deixou abrir a versão nova.</summary>
    DidNotOpen,
    /// <summary>Há outra janela do app aberta.</summary>
    AnotherWindow,
}

/// <summary>A atualização parou. A versão atual continua no lugar.</summary>
public sealed class UpdateException(UpdateFailure failure, Exception? inner = null) : Exception($"Atualização: {failure}.", inner)
{
    public UpdateFailure Failure { get; } = failure;
}
