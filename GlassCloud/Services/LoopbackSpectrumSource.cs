using System;
using NAudio.Dsp;
using NAudio.Wave;

namespace GlassCloud.Services;

/// <summary>
/// Fonte real: analisa o que sai pelas caixas (loopback WASAPI do dispositivo de saída padrão).
/// Só as magnitudes ficam em memória — nada é gravado em disco nem enviado pela rede, e o
/// próprio <see cref="WasapiLoopbackCapture"/> descarta os buffers depois de lidos.
/// </summary>
public sealed class LoopbackSpectrumSource : ISpectrumSource
{
    public const string Label = "Espectro real (loopback)";

    /// <summary>Bloco da FFT: 2048 pontos ≈ 43 ms em 48 kHz, resolução de ~23 Hz.</summary>
    public const int FftSize = 2048;

    private const int FftBits = 11; // log2(2048)

    private readonly object _sync = new();
    private readonly float[] _mono = new float[FftSize];
    private readonly Complex[] _complex = new Complex[FftSize];
    private readonly float[] _smooth = new float[SpectrumSmoother.MaxBars];
    private readonly float[] _latest = new float[SpectrumSmoother.MaxBars];
    private readonly float[] _window = new float[FftSize];
    private int _buffered;
    private readonly float[] _frameBands = new float[SpectrumSmoother.MaxBars];
    private int _bandCount = 64;
    private SpectrumAnalysis.Band[] _bands = Array.Empty<SpectrumAnalysis.Band>();
    private int _sampleRate;
    private int _channels = 2;
    private WasapiLoopbackCapture? _capture;
    private bool _running;
    private string? _failure;

    public bool IsPlaying { get; set; }

    public LoopbackSpectrumSource()
    {
        Array.Fill(_window, 1f);
        SpectrumAnalysis.Hann(_window, _window);
    }

    /// <summary>A view não está visível: nem vale a pena calcular.</summary>
    public bool Suspend { get; set; }

    /// <summary>Falso quando a captura não abriu ou o dispositivo morreu; a UI cai na simulada.</summary>
    public bool IsAvailable => _failure is null;

    public bool IsActive => IsAvailable && IsPlaying && !Suspend;

    public string Description => Label;

    /// <summary>Mensagem discreta para a UI quando não dá para analisar o áudio do sistema.</summary>
    public string? Status => _failure;

    public void Start()
    {
        lock (_sync)
        {
            if (_running || _failure is not null)
            {
                return;
            }

            try
            {
                _capture = new WasapiLoopbackCapture();
                _sampleRate = _capture.WaveFormat.SampleRate;
                _channels = Math.Max(1, _capture.WaveFormat.Channels);
                RebuildBands();
                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;
                _capture.StartRecording();
                _running = true;
            }
            catch (Exception exception)
            {
                _failure = "Não foi possível analisar o áudio do sistema; usando o espectro simulado. ("
                    + exception.Message + ")";
                StopInternal();
            }
        }
    }

    /// <summary>Um dispositivo saiu pela tangente (headset, HDMI): a próxima leitura recomeça.</summary>
    public void RestartAfterDeviceChange()
    {
        lock (_sync)
        {
            StopInternal();
            _failure = null;
            _running = false;
        }

        Start();
    }

    public void Stop()
    {
        lock (_sync)
        {
            StopInternal();
        }
    }

    /// <summary>Quantas bandas a próxima leitura terá (32–96).</summary>
    public void SetBandCount(int count)
    {
        lock (_sync)
        {
            count = Math.Clamp(count, SpectrumSmoother.MinBars, SpectrumSmoother.MaxBars);
            if (count == _bandCount)
            {
                return;
            }

            _bandCount = count;
            RebuildBands();
        }
    }

    public void GetBands(Span<float> dest)
    {
        lock (_sync)
        {
            var count = Math.Min(dest.Length, _latest.Length);
            for (var index = 0; index < count; index++)
            {
                // Sem nenhum bloco ainda, entrega zero; depois, o último quadro calculado.
                dest[index] = _latest[index];
            }
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        lock (_sync)
        {
            if (!_running || !IsActive || sender != _capture)
            {
                _buffered = 0;
                return;
            }

            if (_bands.Length != _bandCount)
            {
                RebuildBands();
            }

            var blocking = _channels * 4; // float32 intercalado
            var samples = e.BytesRecorded / blocking;
            var take = Math.Min(samples, FftSize);
            var keep = Math.Min(_buffered, FftSize - take);
            if (keep > 0 && keep < _buffered)
                Array.Copy(_mono, _buffered - keep, _mono, 0, keep);
            _buffered = keep;
            for (var offset = (samples - take) * blocking; offset + blocking <= e.BytesRecorded; offset += blocking)
            {
                float sum = 0;
                for (var channel = 0; channel < _channels; channel++)
                {
                    sum += BitConverter.ToSingle(e.Buffer, offset + channel * 4);
                }

                _mono[_buffered++] = sum / _channels;
            }

            // Uma única FFT por bloco recebido, sempre sobre o trecho mais recente: se o bloco
            // acumulou mais que duas janelas, o que ficou para trás é descartado.
            if (_buffered == FftSize)
            {
                ComputeFrame();
                _buffered = 0;
            }
        }
    }

    private void ComputeFrame()
    {
        // Bloco mais recente, com janela de Hann (cálculo puro, testado).
        for (var index = 0; index < FftSize; index++)
        {
            _mono[index] *= _window[index];
        }

        SpectrumAnalysis.MagnitudeBands(_complex, _mono, FftBits, _bands, _frameBands, _bandCount);

        // Suavização leve para o quadro não piscar entre blocos.
        for (var band = 0; band < _bandCount; band++)
        {
            _smooth[band] = SpectrumSmoother.Smooth(_smooth[band], _frameBands[band], 0.25, 9.0, 7.0);
            _latest[band] = _smooth[band];
        }
    }

    private void RebuildBands() =>
        _bands = SpectrumAnalysis.LogBands(Math.Max(8000, _sampleRate), FftSize, _bandCount);

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        lock (_sync)
        {
            if (!_running || sender != _capture)
            {
                return;
            }

            StopInternal();
            _running = false;
            _failure = e.Exception is null
                ? "A análise do áudio do sistema parou; usando o espectro simulado."
                : "O dispositivo de saída mudou ou falhou; usando o espectro simulado.";
        }
    }

    private void StopInternal()
    {
        if (_capture is null)
        {
            return;
        }

        var capture = _capture;
        capture.DataAvailable -= OnDataAvailable;
        capture.RecordingStopped -= OnRecordingStopped;
        _capture = null;
        _running = false;
        _buffered = 0;
        Array.Clear(_smooth);
        Array.Clear(_latest);
        // Dispose aguarda a thread do WASAPI. Nunca espere por ela no compositor ou sob _sync.
        _ = Task.Run(() => ReleaseCapture(capture));
    }

    private static void ReleaseCapture(WasapiLoopbackCapture capture)
    {
        try
        {
            capture.StopRecording();
        }
        catch (Exception)
        {
            // Dispositivo já foi embora; nada a liberar.
        }

        try
        {
            capture.Dispose();
        }
        catch (Exception)
        {
        }

    }
}
