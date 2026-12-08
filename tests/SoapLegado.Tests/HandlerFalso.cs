using System.Net;
using System.Text;

namespace SoapLegado.Tests;

/// <summary>
/// Substitui a rede: devolve as respostas da fila, na ordem, e guarda o que recebeu.
/// Um item da fila pode ser uma resposta ou uma exceção (simula a rede caindo).
/// </summary>
internal sealed class HandlerFalso : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage>> _respostas = new();

    public List<HttpRequestMessage> Requisicoes { get; } = new();
    public List<string> Corpos { get; } = new();

    public HandlerFalso Responde(HttpStatusCode status, string corpo)
    {
        _respostas.Enqueue(() => new HttpResponseMessage(status)
        {
            Content = new StringContent(corpo, Encoding.UTF8, "text/xml")
        });
        return this;
    }

    public HandlerFalso Falha(Exception ex)
    {
        _respostas.Enqueue(() => throw ex);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requisicoes.Add(request);
        Corpos.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));

        if (_respostas.Count == 0)
            throw new InvalidOperationException("O teste não configurou resposta para esta chamada.");

        return _respostas.Dequeue()();
    }
}
