using System.Globalization;
using System.Net;
using System.Text;
using System.Xml.Linq;

namespace SoapLegado.Core;

/// <summary>
/// Cliente do SGS (Sistema Gerenciador de Séries Temporais) do Banco Central.
///
/// O serviço é Apache Axis rodando em WebSphere, no estilo SOAP 1.1 RPC/encoded.
/// O dotnet-svcutil / WCF Core não gera cliente para "encoded", então o envelope é
/// montado e lido "na mão" com HttpClient + LINQ to XML.
///
/// Particularidades do legado tratadas aqui:
///  - o retorno é um XML (ISO-8859-1) escapado DENTRO de uma string do SOAP: dois parses;
///  - número com vírgula decimal (pt-BR) e data quebrada em DIA/MES/ANO;
///  - erro vem como soap:Fault com HTTP 500 (não confundir com 500 de servidor fora do ar).
/// </summary>
public sealed class BcbSgsClient
{
    public static readonly Uri EnderecoPadrao = new("https://www3.bcb.gov.br/wssgs/services/FachadaWSSGS");

    private static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";
    private static readonly XNamespace Xsd = "http://www.w3.org/2001/XMLSchema";
    private static readonly XNamespace Ws = "http://publico.ws.casosdeuso.sgs.pec.bcb.gov.br";
    private const string SoapEncoding = "http://schemas.xmlsoap.org/soap/encoding/";
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly HashSet<HttpStatusCode> StatusTransitorios = new()
    {
        HttpStatusCode.RequestTimeout,
        HttpStatusCode.TooManyRequests,
        HttpStatusCode.BadGateway,
        HttpStatusCode.ServiceUnavailable,
        HttpStatusCode.GatewayTimeout
    };

    private readonly HttpClient _http;
    private readonly OpcoesRetentativa _opcoes;
    private readonly Uri _endereco;

    public BcbSgsClient(HttpClient http, OpcoesRetentativa? opcoes = null, Uri? endereco = null)
    {
        _http = http;
        _opcoes = opcoes ?? new OpcoesRetentativa();
        _endereco = endereco ?? EnderecoPadrao;
    }

    /// <summary>Último valor publicado da série (ex.: 432 = Meta Selic, 1 = Dólar venda).</summary>
    public async Task<SerieValor> ObterUltimoValorAsync(long codigoSerie, CancellationToken ct = default)
    {
        var envelope = MontarEnvelopeUltimoValor(codigoSerie);
        var resposta = await EnviarComRetentativaAsync(envelope, ct);
        return InterpretarUltimoValor(resposta);
    }

    // ======================
    // Envelope (requisição)
    // ======================

    public static string MontarEnvelopeUltimoValor(long codigoSerie)
    {
        var envelope = new XElement(Soap + "Envelope",
            new XAttribute(XNamespace.Xmlns + "soapenv", Soap),
            new XAttribute(XNamespace.Xmlns + "xsi", Xsi),
            new XAttribute(XNamespace.Xmlns + "xsd", Xsd),
            new XAttribute(XNamespace.Xmlns + "ws", Ws),
            new XElement(Soap + "Body",
                new XElement(Ws + "getUltimoValorXML",
                    new XAttribute(Soap + "encodingStyle", SoapEncoding),       // RPC/encoded: cada parâmetro leva o tipo
                    new XElement("in0", new XAttribute(Xsi + "type", "xsd:long"), codigoSerie))));

        return "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + envelope.ToString(SaveOptions.DisableFormatting);
    }

    // ======================
    // Transporte + retentativa
    // ======================

    private async Task<string> EnviarComRetentativaAsync(string envelope, CancellationToken ct)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            if (tentativa > 1)
                await _opcoes.Esperar(_opcoes.EsperaAntesDa(tentativa), ct);

            try
            {
                return await EnviarAsync(envelope, ct);
            }
            catch (Exception ex) when (EhTransitoria(ex, ct))
            {
                if (tentativa >= _opcoes.MaxTentativas)
                    throw new HttpRequestException($"SGS indisponível após {tentativa} tentativa(s): {ex.Message}", ex);
                // senão: espera e tenta de novo
            }
        }
    }

    private async Task<string> EnviarAsync(string envelope, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(_opcoes.TimeoutPorTentativa);

        using var requisicao = new HttpRequestMessage(HttpMethod.Post, _endereco)
        {
            Content = new StringContent(envelope, Encoding.UTF8, "text/xml")      // SOAP 1.1 = text/xml
        };
        requisicao.Headers.Add("SOAPAction", "\"\"");                              // o WSDL declara soapAction=""

        using var resposta = await _http.SendAsync(requisicao, timeout.Token);
        var corpo = await resposta.Content.ReadAsStringAsync(timeout.Token);

        // SOAP 1.1 devolve Fault com HTTP 500: olhar o corpo ANTES do status
        var fault = LerFault(corpo);
        if (fault != null)
            throw fault;

        if (!resposta.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)resposta.StatusCode} sem soap:Fault", null, resposta.StatusCode);

        return corpo;
    }

    private static bool EhTransitoria(Exception ex, CancellationToken ct) => ex switch
    {
        SoapFaultException => false,                                               // o serviço respondeu: repetir não muda nada
        HttpRequestException { StatusCode: null } => true,                         // rede / DNS / conexão caiu
        HttpRequestException h => StatusTransitorios.Contains(h.StatusCode!.Value),
        OperationCanceledException => !ct.IsCancellationRequested,                 // timeout da tentativa (não foi o chamador que cancelou)
        _ => false
    };

    // ======================
    // Resposta
    // ======================

    public static SerieValor InterpretarUltimoValor(string respostaSoap)
    {
        var documento = XDocument.Parse(respostaSoap);

        var fault = LerFault(documento);
        if (fault != null)
            throw fault;

        var retorno = documento.Descendants().FirstOrDefault(e => e.Name.LocalName == "getUltimoValorXMLReturn")
            ?? throw new FormatException("Resposta SOAP sem o elemento getUltimoValorXMLReturn.");

        // O conteúdo é outro XML, escapado dentro de uma string: segundo parse
        var interno = XDocument.Parse(retorno.Value);
        var serie = interno.Root?.Element("SERIE");
        if (serie == null)
        {
            var descricao = (string?)interno.Root?.Attribute("descricao") ?? "sem descrição";
            throw new FormatException($"O SGS não devolveu a série: {descricao}");
        }

        var data = serie.Element("DATA") ?? throw new FormatException("Série sem DATA.");
        var dia = int.TryParse((string?)data.Element("DIA"), out var d) ? d : 1;    // série mensal pode vir sem DIA

        return new SerieValor(
            Codigo: long.Parse(Texto(serie, "CODIGO"), CultureInfo.InvariantCulture),
            Nome: Texto(serie, "NOME"),
            Unidade: Texto(serie, "UNIDADE"),
            Periodicidade: Texto(serie, "PERIODICIDADE"),
            Data: new DateOnly(int.Parse(Texto(data, "ANO")), int.Parse(Texto(data, "MES")), dia),
            Valor: decimal.Parse(Texto(serie, "VALOR"), NumberStyles.Number, PtBr));
    }

    private static SoapFaultException? LerFault(string corpo)
    {
        try
        {
            return LerFault(XDocument.Parse(corpo));
        }
        catch (System.Xml.XmlException)
        {
            return null;                                                           // não é XML (ex.: página HTML de erro do proxy)
        }
    }

    private static SoapFaultException? LerFault(XDocument documento)
    {
        var fault = documento.Descendants(Soap + "Fault").FirstOrDefault();
        if (fault == null)
            return null;

        return new SoapFaultException(
            ((string?)fault.Element("faultcode") ?? "").Trim(),
            ((string?)fault.Element("faultstring") ?? "").Trim());
    }

    private static string Texto(XElement pai, string nome) =>
        ((string?)pai.Element(nome))?.Trim() ?? throw new FormatException($"Campo {nome} ausente na resposta do SGS.");
}
