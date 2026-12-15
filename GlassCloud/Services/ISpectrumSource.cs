namespace GlassCloud.Services;

/// <summary>
/// Fonte de níveis para o espectro. A view só conhece esta interface, então a fonte simulada
/// e a de loopback são intercambiáveis.
/// </summary>
public interface ISpectrumSource
{
    /// <summary>Valores de 0 a 1, um por barra.</summary>
    void GetBands(Span<float> dest);

    /// <summary>Quando falso, a view deixa as barras descer ao mínimo e para de animar.</summary>
    bool IsActive { get; }

    /// <summary>Descreve a fonte para a interface (curta).</summary>
    string Description { get; }
}
