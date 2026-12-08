namespace SoapLegado.Core;

/// <summary>
/// Retentativa com espera exponencial (1s, 2s, 4s...) só para falha transitória:
/// rede, timeout e HTTP 408/429/502/503/504 sem soap:Fault no corpo.
/// </summary>
public sealed class OpcoesRetentativa
{
    public int MaxTentativas { get; init; } = 3;
    public TimeSpan EsperaInicial { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan TimeoutPorTentativa { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Como esperar entre tentativas. Os testes trocam por uma espera instantânea.</summary>
    public Func<TimeSpan, CancellationToken, Task> Esperar { get; init; } = Task.Delay;

    public TimeSpan EsperaAntesDa(int tentativa) =>
        TimeSpan.FromTicks(EsperaInicial.Ticks * (1L << (tentativa - 2)));   // 2ª tentativa = 1x, 3ª = 2x, 4ª = 4x...
}
