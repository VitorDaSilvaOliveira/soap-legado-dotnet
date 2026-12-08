namespace SoapLegado.Core;

/// <summary>Último valor de uma série temporal do SGS (Banco Central).</summary>
public sealed record SerieValor(
    long Codigo,
    string Nome,
    string Unidade,
    string Periodicidade,
    DateOnly Data,
    decimal Valor);
