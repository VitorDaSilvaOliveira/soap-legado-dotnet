using System.Globalization;
using SoapLegado.Core;
using SoapLegado.Demo.Calculadora;

// Dois jeitos de consumir SOAP em .NET:
//  1) cliente GERADO a partir do WSDL (dotnet-svcutil -> WCF), para serviço document/literal;
//  2) envelope MONTADO À MÃO (HttpClient + LINQ to XML), para serviço RPC/encoded que o svcutil não suporta.

var ptBr = CultureInfo.GetCultureInfo("pt-BR");

Console.WriteLine("== 1) Cliente gerado pelo WSDL (Calculator, document/literal, SOAP 1.1) ==");
try
{
    var calculadora = new CalculatorSoapClient(CalculatorSoapClient.EndpointConfiguration.CalculatorSoap);
    var soma = await calculadora.AddAsync(20, 22);
    var produto = await calculadora.MultiplyAsync(6, 7);
    Console.WriteLine($"Add(20, 22)      = {soma}");
    Console.WriteLine($"Multiply(6, 7)   = {produto}");
    await calculadora.CloseAsync();
}
catch (Exception ex)
{
    // Serviço público de demonstração: pode estar fora do ar. Não impede a parte 2.
    Console.WriteLine($"Calculator indisponível agora: {ex.Message}");
}

Console.WriteLine();
Console.WriteLine("== 2) Envelope à mão (Banco Central / SGS, Axis RPC/encoded) ==");

var series = args.Length > 0
    ? args.Select(long.Parse).ToArray()
    : new long[] { 432, 1, 433 };   // Meta Selic, Dólar venda, IPCA mensal

using var http = new HttpClient();
var sgs = new BcbSgsClient(http);

foreach (var codigo in series)
{
    try
    {
        var serie = await sgs.ObterUltimoValorAsync(codigo);
        Console.WriteLine($"[{serie.Codigo}] {serie.Nome}: {serie.Valor.ToString(ptBr)} {serie.Unidade} em {serie.Data:dd/MM/yyyy}");
    }
    catch (SoapFaultException fault)
    {
        Console.WriteLine($"[{codigo}] o serviço recusou (soap:Fault {fault.FaultCode}), sem retentativa.");
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"[{codigo}] falha de comunicação: {ex.Message}");
    }
}

Console.WriteLine();
Console.WriteLine("== 3) Erro de negócio: série inexistente vira SoapFaultException ==");
try
{
    await sgs.ObterUltimoValorAsync(999_999_999);
}
catch (SoapFaultException fault)
{
    var resumo = fault.FaultString.Split('\n')[0];
    Console.WriteLine($"soap:Fault capturado -> {fault.FaultCode}: {resumo[..Math.Min(resumo.Length, 90)]}...");
}
