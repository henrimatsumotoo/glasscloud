namespace GlassCloud.Models;

/// <summary>De onde vêm os níveis do espectro.</summary>
public enum SpectrumSourceKind
{
    /// <summary>Envelope simulado; não ouve o áudio de verdade.</summary>
    Simulated,

    /// <summary>Analisa a saída de áudio do sistema (loopback WASAPI).</summary>
    Loopback
}

/// <summary>Como o gradiente do espectro é colorido.</summary>
public enum SpectrumColorMode
{
    /// <summary>Preset fixo da referência.</summary>
    Preset,

    /// <summary>3 a 4 tons derivados da cor dominante da capa.</summary>
    Cover
}

/// <summary>Estado persistido em %AppData%\GlassCloud\settings.json.</summary>
public sealed class AppSettings
{
    public const int DefaultSpectrumBars = 64;

    public List<Track> Queue { get; set; } = new();

    public List<Track> Favorites { get; set; } = new();

    public int CurrentIndex { get; set; } = -1;

    public double Volume { get; set; } = 70;

    public bool ShowWidget { get; set; }

    public bool AmbientGlow { get; set; } = true;

    public RepeatMode Repeat { get; set; } = RepeatMode.Off;

    public bool Shuffle { get; set; }

    /// <summary>"Mostrar espectro". Os campos novos têm padrão, então settings.json antigo abre normal.</summary>
    public bool ShowSpectrum { get; set; } = true;

    public SpectrumSourceKind SpectrumSource { get; set; } = SpectrumSourceKind.Simulated;

    /// <summary>Entre 32 e 96; valores fora disso são trazidos para a faixa ao carregar.</summary>
    public int SpectrumBarCount { get; set; } = DefaultSpectrumBars;

    // O espectro espelhado começa branco mesmo para quem usava o gradiente antigo.
    [System.Text.Json.Serialization.JsonPropertyName("MirroredSpectrumColors")]
    public SpectrumColorMode SpectrumColors { get; set; } = SpectrumColorMode.Preset;
}
