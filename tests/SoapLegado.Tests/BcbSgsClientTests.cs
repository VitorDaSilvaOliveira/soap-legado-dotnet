using System.Net;
using System.Xml.Linq;
using SoapLegado.Core;

namespace SoapLegado.Tests;

public class BcbSgsClientTests
{
    private static readonly XNamespace Soap = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";
    private static readonly XNamespace Ws = "http://publico.ws.casosdeuso.sgs.pec.bcb.gov.br";

    // Sem espera de verdade entre tentativas; guarda as esperas pedidas para conferir o backoff
    private static (BcbSgsClient cliente, HandlerFalso handler, List<TimeSpan> esperas) Criar(int maxTentativas = 3)
    {
        var handler = new HandlerFalso();
        var esperas = new List<TimeSpan>();
        var opcoes = new OpcoesRetentativa
        {
            MaxTentativas = maxTentativas,
            EsperaInicial = TimeSpan.FromSeconds(1),
            Esperar = (tempo, _) => { esperas.Add(tempo); return Task.CompletedTask; }
        };
        return (new BcbSgsClient(new HttpClient(handler), opcoes), handler, esperas);
    }

    // ======================
    // Envelope
    // ======================

    [Fact]
    public void Envelope_segue_o_estilo_RPC_encoded_do_WSDL()
    {
        var xml = XDocument.Parse(BcbSgsClient.MontarEnvelopeUltimoValor(432));

        var operacao = xml.Root!.Element(Soap + "Body")!.Element(Ws + "getUltimoValorXML");
        Assert.NotNull(operacao);
        Assert.Equal("http://schemas.xmlsoap.org/soap/encoding/", (string?)operacao!.Attribute(Soap + "encodingStyle"));

        var parametro = operacao.Element("in0");
        Assert.NotNull(parametro);
        Assert.Equal("xsd:long", (string?)parametro!.Attribute(Xsi + "type"));
        Assert.Equal("432", parametro.Value);
    }

    [Fact]
    public async Task Requisicao_vai_como_SOAP_1_1_com_SOAPAction_vazio()
    {
        var (cliente, handler, _) = Criar();
        handler.Responde(HttpStatusCode.OK, RespostasSgs.SelicSucesso);

        await cliente.ObterUltimoValorAsync(432);

        var requisicao = Assert.Single(handler.Requisicoes);
        Assert.Equal(HttpMethod.Post, requisicao.Method);
        Assert.Equal("text/xml", requisicao.Content!.Headers.ContentType!.MediaType);
        Assert.Equal("\"\"", Assert.Single(requisicao.Headers.GetValues("SOAPAction")));
        Assert.Contains("<in0", handler.Corpos[0]);
    }

    // ======================
    // Resposta
    // ======================

    [Fact]
    public async Task Le_o_XML_que_vem_escapado_dentro_da_string_SOAP()
    {
        var (cliente, handler, _) = Criar();
        handler.Responde(HttpStatusCode.OK, RespostasSgs.SelicSucesso);

        var serie = await cliente.ObterUltimoValorAsync(432);

        Assert.Equal(432, serie.Codigo);
        Assert.Equal("Taxa de juros - Meta Selic definida pelo Copom", serie.Nome);
        Assert.Equal("% a.a.", serie.Unidade);
        Assert.Equal(13.75m, serie.Valor);                    // "13,75" em pt-BR
        Assert.Equal(new DateOnly(2026, 12, 9), serie.Data);  // DIA/MES/ANO separados
    }

    [Fact]
    public void Serie_mensal_sem_DIA_e_valor_com_separador_de_milhar()
    {
        var serie = BcbSgsClient.InterpretarUltimoValor(RespostasSgs.ValorComMilhar);

        Assert.Equal(1234567.89m, serie.Valor);
        Assert.Equal(new DateOnly(2026, 10, 1), serie.Data);
    }

    [Fact]
    public void Resposta_sem_SERIE_explica_o_motivo_vindo_do_servico()
    {
        var erro = Assert.Throws<FormatException>(() => BcbSgsClient.InterpretarUltimoValor(RespostasSgs.SemSerie));
        Assert.Contains("Série sem valores", erro.Message);
    }

    // ======================
    // Erros e retentativa
    // ======================

    [Fact]
    public async Task SOAP_Fault_com_HTTP_500_vira_SoapFaultException_e_nao_repete()
    {
        var (cliente, handler, esperas) = Criar();
        handler.Responde(HttpStatusCode.InternalServerError, RespostasSgs.Fault);

        var fault = await Assert.ThrowsAsync<SoapFaultException>(() => cliente.ObterUltimoValorAsync(999_999_999));

        Assert.Equal("soapenv:Server.userException", fault.FaultCode);
        Assert.Contains("TRANSACTION_ROLLEDBACK", fault.FaultString);
        Assert.Single(handler.Requisicoes);   // erro de negócio: uma chamada só
        Assert.Empty(esperas);
    }

    [Fact]
    public async Task Servico_fora_do_ar_tenta_de_novo_com_espera_exponencial_e_recupera()
    {
        var (cliente, handler, esperas) = Criar(maxTentativas: 4);
        handler
            .Responde(HttpStatusCode.ServiceUnavailable, RespostasSgs.PaginaHtmlDoProxy)
            .Falha(new HttpRequestException("Conexão recusada"))
            .Responde(HttpStatusCode.GatewayTimeout, "")
            .Responde(HttpStatusCode.OK, RespostasSgs.SelicSucesso);

        var serie = await cliente.ObterUltimoValorAsync(432);

        Assert.Equal(13.75m, serie.Valor);
        Assert.Equal(4, handler.Requisicoes.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4) }, esperas);
    }

    [Fact]
    public async Task Desiste_depois_do_limite_de_tentativas()
    {
        var (cliente, handler, _) = Criar(maxTentativas: 3);
        handler
            .Responde(HttpStatusCode.ServiceUnavailable, "")
            .Responde(HttpStatusCode.ServiceUnavailable, "")
            .Responde(HttpStatusCode.ServiceUnavailable, "");

        var erro = await Assert.ThrowsAsync<HttpRequestException>(() => cliente.ObterUltimoValorAsync(432));

        Assert.Contains("3 tentativa(s)", erro.Message);
        Assert.Equal(3, handler.Requisicoes.Count);
    }

    [Fact]
    public async Task Erro_HTTP_nao_transitorio_nao_repete()
    {
        var (cliente, handler, _) = Criar();
        handler.Responde(HttpStatusCode.NotFound, RespostasSgs.PaginaHtmlDoProxy);

        var erro = await Assert.ThrowsAsync<HttpRequestException>(() => cliente.ObterUltimoValorAsync(432));

        Assert.Equal(HttpStatusCode.NotFound, erro.StatusCode);
        Assert.Single(handler.Requisicoes);
    }

    [Fact]
    public async Task Cancelamento_pedido_pelo_chamador_nao_e_tratado_como_timeout()
    {
        var (cliente, handler, _) = Criar();
        handler.Falha(new TaskCanceledException());
        using var cancelado = new CancellationTokenSource();
        cancelado.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cliente.ObterUltimoValorAsync(432, cancelado.Token));
    }
}
