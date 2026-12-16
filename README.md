# EShop Microservices (.NET 8)

> Arquitetura de back-end de um e-commerce construída com **microsserviços independentes em .NET 8**, utilizando comunicação síncrona (REST/gRPC), mensageria assíncrona (RabbitMQ), múltiplos bancos de dados (*Polyglot Persistence*) e orquestração via Docker.

---

## 🎯 Visão Geral

Este projeto implementa o motor de uma loja virtual (sem interface gráfica), estruturado para simular desafios reais de sistemas distribuídos de alta escala:

* **Desacoplamento:** Cada domínio de negócio roda como um serviço isolado, com seu próprio banco de dados (*Database-per-Service*).
* **Comunicação Híbrida:** Requisições HTTP/REST via API Gateway, chamadas internas de baixa latência via gRPC e eventos assíncronos via mensageria.
* **Arquiteturas Variadas:** Aplicação prática de *Vertical Slice Architecture*, *Clean Architecture*, *Domain-Driven Design (DDD)* e *CQRS*.

---

## 🏗️ Arquitetura e Serviços

```mermaid
flowchart LR
    U([👤 Cliente / App]) -->|HTTP| G[🚪 API Gateway<br/>YARP :6004]

    G -->|/catalog-service| C[📦 Catalog API]
    G -->|/basket-service| B[🛒 Basket API]
    G -->|/ordering-service| O[📋 Ordering API]

    C --- CDB[(PostgreSQL<br/>CatalogDb)]
    B --- BDB[(PostgreSQL<br/>BasketDb)]
    B --- R[(Redis<br/>Cache)]
    O --- ODB[(SQL Server<br/>OrderDb)]

    B -->|gRPC: consulta desconto| D[🏷️ Discount gRPC]
    D --- DDB[(SQLite)]

    B -->|publica evento de checkout| MQ{{🐇 RabbitMQ}}
    MQ -->|consome evento| O
```

| Serviço / Componente | Responsabilidade | Banco / Infraestrutura | Padrões e Destaques |
| :--- | :--- | :--- | :--- |
| **API Gateway (YARP)** | Ponto único de entrada, roteamento reverso e controle de tráfego. | — | *Reverse Proxy*, *Rate Limiting* (5 req/10s no Ordering). |
| **Catalog API** | Gerenciamento completo (CRUD) do catálogo de produtos. | PostgreSQL (via Marten) | *Vertical Slice*, *CQRS*, *Document DB* transacional. |
| **Basket API** | Gestão do carrinho de compras, cálculo de descontos e checkout. | PostgreSQL + Redis | *Cache-Aside*, *Decorator Pattern* (Scrutor), cliente gRPC. |
| **Discount gRPC** | Serviço interno de consulta e gestão de cupons de desconto. | SQLite (via EF Core) | Comunicação binária via **gRPC / Protobuf**, *N-Layer*. |
| **Ordering API** | Processamento, persistência e consulta de pedidos finalizados. | SQL Server (via EF Core) | *Clean Architecture* (4 camadas), *DDD Tático*, *Feature Flags*. |
| **RabbitMQ + MassTransit** | Barramento de eventos para comunicação assíncrona entre serviços. | Message Broker | *Publish/Subscribe*, resiliência a falhas de serviço. |
| **BuildingBlocks** | Bibliotecas compartilhadas entre os microsserviços. | — | *MediatR*, *FluentValidation*, *Logging*, *Exception Handling*. |

---

## 🔄 Fluxo de Compra (Ponta a Ponta)

```mermaid
sequenceDiagram
    actor Cliente
    participant GW as API Gateway
    participant Cat as Catalog API
    participant Bas as Basket API
    participant Dis as Discount gRPC
    participant MQ as RabbitMQ
    participant Ord as Ordering API

    Cliente->>GW: 1. Consulta catálogo de produtos
    GW->>Cat: GET /products
    Cat-->>Cliente: Lista (ex: iPhone X = 950)

    Cliente->>GW: 2. Adiciona itens ao carrinho
    GW->>Bas: POST /basket
    Bas->>Dis: gRPC: GetDiscount("IPhone X")
    Dis-->>Bas: Desconto de 150
    Bas-->>Cliente: Carrinho salvo no Postgres + Redis (total: 800/un)

    Cliente->>GW: 3. Finaliza compra (Checkout)
    GW->>Bas: POST /basket/checkout
    Bas->>MQ: Publica BasketCheckoutEvent
    Bas-->>Cliente: 200 OK (carrinho limpo)

    MQ->>Ord: 4. Entrega mensagem da fila
    Ord->>Ord: Cria e persiste o pedido no SQL Server

    Cliente->>GW: 5. Consulta histórico de pedidos
    GW->>Ord: GET /orders/mafer
    Ord-->>Cliente: Retorna pedido criado
```

1. **Consulta (REST):** O cliente busca produtos passando pelo API Gateway.
2. **Carrinho e Desconto (gRPC + Cache):** Ao salvar o carrinho, o **Basket** consulta o **Discount** via gRPC (comunicação síncrona de alta velocidade), aplica o desconto e persiste os dados no PostgreSQL e no Redis (*Cache-Aside*).
3. **Checkout Assíncrono (RabbitMQ):** Ao finalizar a compra, o **Basket** publica um evento (`BasketCheckoutEvent`) no RabbitMQ e limpa o carrinho, liberando o usuário imediatamente.
4. **Processamento do Pedido:** O **Ordering** consome o evento da fila e registra o pedido. Caso o serviço de pedidos esteja temporariamente indisponível, a mensagem permanece segura na fila até ser processada.

---

## 🛠️ Stack Tecnológica

* **Linguagem & Framework:** C# 12, .NET 8, ASP.NET Core Minimal APIs (Carter)
* **Arquitetura & Padrões:** Clean Architecture, Vertical Slice, DDD (Aggregates, Value Objects, Strongly Typed IDs, Domain Events), CQRS, Repository, Decorator, Cache-Aside
* **Bibliotecas .NET:** MediatR, FluentValidation, Mapster, Scrutor, MassTransit, Microsoft.FeatureManagement
* **Bancos de Dados & ORMs:** PostgreSQL (Marten), SQL Server (EF Core), SQLite (EF Core), Redis
* **Comunicação & Gateway:** REST/HTTP, gRPC (Protobuf), RabbitMQ, YARP Reverse Proxy
* **Infraestrutura & Observabilidade:** Docker, Docker Compose, AspNetCore.HealthChecks

---

## ▶️ Como Executar Localmente

**Pré-requisito:** [Docker Desktop](https://www.docker.com/products/docker-desktop/) instalado (portas `5432`, `5433`, `6379`, `1433`, `5672`, `15672` e `6000–6004` livres).

1. Na pasta `src`, inicie todos os containers:
   ```bash
   docker compose -f compose.study.yml up -d --build
   ```
   *(O arquivo `compose.study.yml` já configura toda a rede e os serviços em HTTP local sem necessidade de certificados SSL do Visual Studio).*

2. Verifique o status dos serviços:
   ```bash
   docker compose -f compose.study.yml ps
   ```

3. **Endereços principais:**
   * **API Gateway:** `http://localhost:6004` (ex: `GET http://localhost:6004/catalog-service/products`)
   * **RabbitMQ Management:** `http://localhost:15672` (usuário: `study` / senha: `study`)
   * **Health Checks:** `/health` disponível nas portas `6000` (Catalog), `6001` (Basket) e `6003` (Ordering)

4. Para encerrar o ambiente:
   ```bash
   docker compose -f compose.study.yml down
   ```

---

## 🧪 Testes e Cenários de Resiliência

O repositório inclui o arquivo [`src/requests/loja.http`](src/requests/loja.http) com uma coleção sequencial de requisições (compatível com VS Code *REST Client*, Visual Studio e Rider) cobrindo todo o ciclo de compra:

* **Teste de Resiliência Assíncrona:** Ao pausar o container `ordering.api` (`docker compose -f compose.study.yml stop ordering.api`), o checkout continua funcionando normalmente — as mensagens ficam retidas na fila do RabbitMQ e são processadas automaticamente assim que o serviço volta ao ar.
* **Teste de Dependência Síncrona:** Ao pausar o `discount.grpc`, consultas (`GET`) ao carrinho continuam respondendo via cache Redis, mas atualizações (`POST`) falham devido à dependência síncrona para cálculo de descontos.

---

## 📁 Estrutura do Repositório

```text
EShop_Microservices/
├── README.md
└── src/
    ├── eshop-microsservices.sln
    ├── compose.study.yml              # Orquestração Docker para execução local
    ├── requests/loja.http             # Coleção de testes HTTP ponta a ponta
    ├── ApiGateways/
    │   └── YarpApiGateway/            # Proxy reverso e rate limiting
    ├── BuildingBlocks/
    │   ├── BuildingBlocks/            # Abstrações CQRS, behaviors (log/validação) e exceptions
    │   └── BuildingBlocks.Messaging/  # Configuração MassTransit e contratos de eventos
    └── Services/
        ├── Catalog/CatalogApi/        # Vertical Slice + Marten (PostgreSQL)
        ├── Basket/BasketApi/          # Vertical Slice + Redis + Cliente gRPC
        ├── Discount/Discount.Grpc/    # N-Layer + Servidor gRPC + SQLite
        └── Ordering/                  # Clean Architecture + DDD + SQL Server
            ├── Ordering.API/
            ├── Ordering.Application/
            ├── Ordering.Domain/
            └── Ordering.Infrastructure/
```

> **Nota sobre o escopo:** Por ser um projeto focado em arquitetura de back-end, a camada de front-end foi omitida, as credenciais locais estão expostas nos arquivos de configuração para facilitar a execução e algumas regras de domínio (como tamanho fixo de `OrderName` em 5 caracteres e dados de seed) foram mantidas conforme o domínio de referência.
