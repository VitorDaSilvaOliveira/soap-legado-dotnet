namespace SoapLegado.Tests;

/// <summary>Respostas copiadas do serviço real do Banco Central (FachadaWSSGS).</summary>
internal static class RespostasSgs
{
    public const string SelicSucesso =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\" xmlns:xsd=\"http://www.w3.org/2001/XMLSchema\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><soapenv:Body><ns1:getUltimoValorXMLResponse soapenv:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\" xmlns:ns1=\"http://publico.ws.casosdeuso.sgs.pec.bcb.gov.br\"><getUltimoValorXMLReturn xsi:type=\"soapenc:string\" xmlns:soapenc=\"http://schemas.xmlsoap.org/soap/encoding/\">"
        + "&lt;?xml version='1.0' encoding='ISO-8859-1'?&gt;\n&lt;resposta status='2' descricao='Processado com sucesso'&gt;\n&lt;SERIE&gt;\n\t&lt;NOME&gt;Taxa de juros - Meta Selic definida pelo Copom&lt;/NOME&gt;\n\t&lt;CODIGO&gt;432&lt;/CODIGO&gt;\n\t&lt;PERIODICIDADE&gt;D&lt;/PERIODICIDADE&gt;\n\t&lt;UNIDADE&gt;% a.a.&lt;/UNIDADE&gt;\n\t&lt;DATA&gt;\n\t\t&lt;DIA&gt;9&lt;/DIA&gt;\n\t\t&lt;MES&gt;12&lt;/MES&gt;\n\t\t&lt;ANO&gt;2026&lt;/ANO&gt;\n\t&lt;/DATA&gt;\n\t&lt;VALOR&gt;13,75&lt;/VALOR&gt;\n&lt;/SERIE&gt;\n&lt;/resposta&gt;"
        + "</getUltimoValorXMLReturn></ns1:getUltimoValorXMLResponse></soapenv:Body></soapenv:Envelope>";

    public const string ValorComMilhar =
        "<soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\"><soapenv:Body><ns1:getUltimoValorXMLResponse xmlns:ns1=\"http://publico.ws.casosdeuso.sgs.pec.bcb.gov.br\"><getUltimoValorXMLReturn>"
        + "&lt;resposta status='2'&gt;&lt;SERIE&gt;&lt;NOME&gt;Série mensal&lt;/NOME&gt;&lt;CODIGO&gt;7&lt;/CODIGO&gt;&lt;PERIODICIDADE&gt;M&lt;/PERIODICIDADE&gt;&lt;UNIDADE&gt;R$&lt;/UNIDADE&gt;"
        + "&lt;DATA&gt;&lt;MES&gt;10&lt;/MES&gt;&lt;ANO&gt;2026&lt;/ANO&gt;&lt;/DATA&gt;&lt;VALOR&gt;1.234.567,89&lt;/VALOR&gt;&lt;/SERIE&gt;&lt;/resposta&gt;"
        + "</getUltimoValorXMLReturn></ns1:getUltimoValorXMLResponse></soapenv:Body></soapenv:Envelope>";

    public const string SemSerie =
        "<soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\"><soapenv:Body><ns1:getUltimoValorXMLResponse xmlns:ns1=\"http://publico.ws.casosdeuso.sgs.pec.bcb.gov.br\"><getUltimoValorXMLReturn>"
        + "&lt;resposta status='0' descricao='Série sem valores'/&gt;"
        + "</getUltimoValorXMLReturn></ns1:getUltimoValorXMLResponse></soapenv:Body></soapenv:Envelope>";

    public const string Fault =
        "<?xml version=\"1.0\" encoding=\"utf-8\"?><soapenv:Envelope xmlns:soapenv=\"http://schemas.xmlsoap.org/soap/envelope/\"><soapenv:Body><soapenv:Fault><faultcode>soapenv:Server.userException</faultcode><faultstring>org.omg.CORBA.TRANSACTION_ROLLEDBACK: javax.transaction.TransactionRolledbackException</faultstring><detail/></soapenv:Fault></soapenv:Body></soapenv:Envelope>";

    public const string PaginaHtmlDoProxy = "<html><body><h1>503 Service Unavailable</h1></body></html>";
}
