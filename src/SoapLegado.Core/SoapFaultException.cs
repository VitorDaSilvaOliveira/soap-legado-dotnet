namespace SoapLegado.Core;

/// <summary>
/// Erro devolvido pelo próprio serviço dentro do envelope (soap:Fault).
/// É erro de negócio/servidor do lado de lá: repetir a mesma requisição não resolve,
/// então NÃO entra na retentativa.
/// </summary>
public sealed class SoapFaultException : Exception
{
    public string FaultCode { get; }
    public string FaultString { get; }

    public SoapFaultException(string faultCode, string faultString)
        : base($"SOAP Fault [{faultCode}]: {faultString}")
    {
        FaultCode = faultCode;
        FaultString = faultString;
    }
}
