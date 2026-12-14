# EShopMicroservices — APIs e estudo do fluxo

Versão baseada no ZIP completo enviado em 02/11/2026, em .NET 8. O cliente Razor Shopping.Web foi removido. Catalog, Basket, Discount gRPC, Ordering e gateway YARP permanecem.

## Onde começar

- [Fluxo completo, com os arquivos e os conceitos](docs/FLUXO-COMPLETO.md)
- [Três projetos pequenos para praticar](docs/PROJETOS-PEQUENOS.md)
- [Alterações e limites da verificação](docs/ALTERACOES.md)
- [Requisições em ordem de execução](src/requests/loja.http)

## Executar o ambiente de estudo

Pré-requisitos: Docker com Compose, suporte às imagens Linux usadas e portas disponíveis. O build usa SDK .NET 8 dentro dos containers; não exige SDK local para esse caminho.

Na pasta `src`:

```bash
docker compose -f compose.study.yml up -d --build
```

Esse arquivo é independente. Não acrescente `docker-compose.override.yml` ao comando. Os arquivos originais, com seus certificados locais do Windows, continuam disponíveis para quem já usa aquela configuração.

O ambiente de estudo usa HTTP local, gRPC HTTP/2 sem TLS e dados fictícios. Seus volumes têm nomes separados dos volumes anteriores, portanto os dados dos ambientes não são migrados nem compartilhados automaticamente. O Compose não inicia a aplicação Razor.

Confira o estado e aguarde as aplicações e o consumidor do Ordering iniciarem:

```bash
docker compose -f compose.study.yml ps
docker compose -f compose.study.yml logs --tail=100 ordering.api discount.grpc
```

Os health checks dos bancos aguardam prontidão; `service_started` para aplicações não significa que a API ou consumidor já estejam prontos. Confirme logs, endpoints /health e conexão do consumidor antes de publicar o primeiro checkout.

| Acesso pelo computador | Endereço |
|---|---|
| Gateway | http://localhost:6004 |
| Produtos pelo gateway | http://localhost:6004/catalog-service/products |
| Basket direto | http://localhost:6001/basket/mafer |
| Catalog direto | http://localhost:6000/products |
| Ordering direto | http://localhost:6003/orders |
| Discount gRPC | localhost:6002, HTTP/2 sem TLS |
| RabbitMQ painel | http://localhost:15672 — usuário study, senha study |

No Postman, uma chamada gRPC precisa de uma requisição do tipo gRPC. Importe `src/Services/Discount/Discount.Grpc/Protos/discount.proto`, conecte a localhost:6002 sem TLS, escolha GetDiscount e envie `{"productName":"IPhone X"}`. Abrir a raiz do gRPC no navegador não testa o método. Não é necessário habilitar reflexão: o proto é fornecido explicitamente.

Execute `src/requests/loja.http` em um cliente compatível, ou copie cada chamada para Postman/Insomnia. Ele usa mafer, com cinco caracteres, e um cliente existente no seed do Ordering para respeitar limitações do código original.

## Observar gRPC e RabbitMQ sem reescrever

Depois de salvar o carrinho, pare Discount:

```bash
docker compose -f compose.study.yml stop discount.grpc
```

Compare GET do carrinho com POST do carrinho. Reinicie:

```bash
docker compose -f compose.study.yml start discount.grpc
```

Para RabbitMQ, inicie Ordering pelo menos uma vez e confirme o consumidor conectado. Então pare apenas Ordering, publique um checkout e observe a fila no painel:

```bash
docker compose -f compose.study.yml stop ordering.api
```

Reinicie e consulte GET /ordering-service/orders/mafer:

```bash
docker compose -f compose.study.yml start ordering.api
```

Confira antes se não havia mensagens antigas ou pedidos anteriores, pois repetições podem criar novos pedidos. Se uma mensagem falhar, veja o log e a fila de erro; não interprete o sucesso do checkout como prova de pedido criado.

Para encerrar preservando os volumes:

```bash
docker compose -f compose.study.yml down
```

## Estado de verificação

Os arquivos JSON/YAML/XML, referências de projetos, solução, remoção do front e caminhos de build foram verificados estaticamente. Não foi possível executar dotnet build nem Docker neste ambiente, pois os dois executáveis não estão instalados. Os resultados indicados nas requisições são esperados pela leitura do código, não resultados de testes executados.
