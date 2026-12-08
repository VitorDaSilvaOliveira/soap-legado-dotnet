# soap-legado-dotnet

Estudo prático de **integração com webservices SOAP legados em .NET 10**, dos
dois jeitos que aparecem no dia a dia:

| | Serviço | Estilo | Como foi consumido |
|---|---|---|---|
| 1 | Calculator (público, ASMX) | SOAP 1.1 document/literal | Cliente **gerado a partir do WSDL** com `dotnet-svcutil` (WCF Core) |
| 2 | SGS do **Banco Central** (Apache Axis / WebSphere) | SOAP 1.1 **RPC/encoded** | **Envelope montado à mão** com `HttpClient` + LINQ to XML |

O caso 2 é o motivo do projeto: o WCF Core e o `dotnet-svcutil` **não suportam
RPC/encoded**, um estilo comum em serviços antigos (Axis 1.x, Java EE). Aí não
tem ferramenta que gere o cliente, e é preciso entender o protocolo.

## O que o cliente do Banco Central trata

- **Envelope RPC/encoded:** `soapenv:encodingStyle` na operação e `xsi:type`
  em cada parâmetro (`xsd:long`), `SOAPAction: ""` como o WSDL declara.
- **XML dentro de XML:** o retorno é uma *string* que contém outro documento
  XML (ISO-8859-1) escapado. São dois parses.
- **Formato brasileiro:** valor com vírgula decimal e milhar (`1.234.567,89`) e
  data quebrada em `DIA/MES/ANO` (série mensal vem sem `DIA`).
- **SOAP Fault com HTTP 500:** no SOAP 1.1 o erro de negócio vem com status
  500. O cliente lê o corpo **antes** do status para não confundir "o serviço
  recusou" com "o servidor caiu".
- **Resiliência:** retentativa com espera exponencial (1s, 2s, 4s…) **só** para
  falha transitória (rede, timeout, HTTP 408/429/502/503/504). `soap:Fault`
  não é repetido, porque repetir a mesma requisição não muda a resposta.
  Timeout por tentativa e respeito ao cancelamento do chamador.

## Rodando

```bash
dotnet run --project src/SoapLegado.Demo            # Selic, Dólar e IPCA
dotnet run --project src/SoapLegado.Demo -- 432 1   # escolhendo as séries
dotnet test
```

Saída real:

```
== 1) Cliente gerado pelo WSDL (Calculator, document/literal, SOAP 1.1) ==
Add(20, 22)      = 42
Multiply(6, 7)   = 42

== 2) Envelope à mão (Banco Central / SGS, Axis RPC/encoded) ==
[432] Taxa de juros - Meta Selic definida pelo Copom: 13,75 % a.a. em 09/12/2026
[1] Taxa de câmbio - Livre - Dólar americano (venda) - diário: 5,6706 u.m.c./US$ em 07/12/2026
[433] Índice nacional de preços ao consumidor-amplo (IPCA): 0,14 Var. % mensal em 01/10/2026

== 3) Erro de negócio: série inexistente vira SoapFaultException ==
soap:Fault capturado -> soapenv:Server.userException: org.omg.CORBA.TRANSACTION_ROLLEDBACK: ...
```

## Testes e CI

- **xUnit**, sem internet: um `HttpMessageHandler` falso devolve respostas
  copiadas do serviço real e simula queda de rede, 503, 504 e 404.
- Cobrem: formato do envelope, cabeçalhos SOAP 1.1, os dois parses, formato
  pt-BR, Fault sem retentativa, recuperação após falhas com backoff
  exponencial, desistência no limite e cancelamento.
- **GitHub Actions** (`.github/workflows/ci.yml`): restore, build e testes a
  cada push/PR, com resultado (`.trx`) e cobertura publicados como artefato.

## Regerar o cliente do WSDL

```bash
dotnet tool install -g dotnet-svcutil
dotnet-svcutil "http://www.dneonline.com/calculator.asmx?WSDL" \
  --outputDir ServiceReference --namespace "*,SoapLegado.Demo.Calculadora" --sync
```

(A versão 8 da ferramenta pede o runtime do .NET 9. Com só o .NET 10
instalado, rode com `DOTNET_ROLL_FORWARD=Major`.)

## Estrutura

```
src/SoapLegado.Core     BcbSgsClient (envelope, transporte, retentativa, parse)
src/SoapLegado.Demo     console com os 3 cenários + cliente gerado (ServiceReference/)
tests/SoapLegado.Tests  testes xUnit com rede simulada
```
