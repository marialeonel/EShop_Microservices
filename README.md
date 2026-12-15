# EShop Microservices — uma loja virtual feita em pedacinhos

> Projeto de estudo em **.NET 8** que simula o "motor" de uma loja online (sem tela), dividido em vários pequenos programas independentes que conversam entre si.

---

## 📖 Sumário

1. [O que é este projeto, em uma frase](#-o-que-é-este-projeto-em-uma-frase)
2. [Primeiro, o que é um "microsserviço"?](#-primeiro-o-que-é-um-microsserviço)
3. [As peças da loja](#-as-peças-da-loja)
4. [Como as peças se conversam (o desenho geral)](#-como-as-peças-se-conversam-o-desenho-geral)
5. [A jornada de uma compra, passo a passo](#-a-jornada-de-uma-compra-passo-a-passo)
6. [Glossário: as palavras difíceis explicadas](#-glossário-as-palavras-difíceis-explicadas)
7. [Detalhes de cada serviço (para quem quer ir mais fundo)](#-detalhes-de-cada-serviço-para-quem-quer-ir-mais-fundo)
8. [Como rodar o projeto no seu computador](#-como-rodar-o-projeto-no-seu-computador)
9. [Testando a loja de ponta a ponta](#-testando-a-loja-de-ponta-a-ponta)
10. [Experimentos para ver a mágica acontecer](#-experimentos-para-ver-a-mágica-acontecer)
11. [Limitações conhecidas (e por que existem)](#-limitações-conhecidas-e-por-que-existem)
12. [Organização das pastas](#-organização-das-pastas)
13. [Tecnologias usadas](#-tecnologias-usadas)

---

## 🛒 O que é este projeto, em uma frase

É a **parte de trás (o "back-end")** de uma loja de celulares: tem um **catálogo** de produtos, um **carrinho de compras**, um sistema de **cupons de desconto** e um setor de **pedidos**. Não existe tela bonita para clicar — tudo é feito enviando "mensagens" (requisições) para os serviços, como um aplicativo faria por baixo dos panos.

O objetivo não é vender nada de verdade, e sim **aprender e praticar** como sistemas grandes do mundo real (Amazon, Mercado Livre, iFood…) costumam ser organizados.

---

## 🧩 Primeiro, o que é um "microsserviço"?

Imagine duas formas de montar um restaurante:

| Jeito "tudo junto" (monolito) | Jeito "microsserviços" |
|---|---|
| Uma única pessoa recebe o pedido, cozinha, lava a louça e cobra. | Cada pessoa tem **uma função**: garçom, cozinheiro, caixa, lavador. |
| Se essa pessoa adoece, o restaurante fecha. | Se o lavador falta, o resto continua funcionando (pelo menos por um tempo). |
| Fácil de começar, difícil de crescer. | Mais trabalho para organizar, mas cada parte cresce e muda sozinha. |

Neste projeto a loja foi montada do **segundo jeito**: cada "funcionário" é um programa separado, com **seu próprio banco de dados** (sua própria "gaveta" de anotações), e eles se comunicam por mensagens.

---

## 🏪 As peças da loja

| Peça | Analogia | O que faz | Onde guarda os dados |
|---|---|---|---|
| **Catalog** (Catálogo) | A vitrine / o cardápio | Lista, cadastra, altera e remove produtos (celulares). | PostgreSQL |
| **Basket** (Carrinho) | O carrinho do supermercado | Guarda o que cada cliente quer comprar e calcula o total. Na hora de finalizar, avisa o setor de pedidos. | PostgreSQL + Redis (memória rápida) |
| **Discount** (Desconto) | O fiscal de cupons | Diz se um produto tem cupom de desconto e de quanto. | SQLite (um arquivinho) |
| **Ordering** (Pedidos) | O setor de expedição | Recebe os pedidos finalizados e os registra. | SQL Server |
| **API Gateway** (YARP) | A recepção / portaria | Porta de entrada única: recebe todas as requisições e encaminha para o serviço certo. Também impede excesso de chamadas. | — |
| **RabbitMQ** | O quadro de recados / correio interno | Leva mensagens de um serviço para outro **sem que eles precisem estar conversando ao mesmo tempo**. | Filas próprias |
| **BuildingBlocks** | A "caixa de ferramentas" comum | Código compartilhado: tratamento de erros, validação, registro de logs, formato das mensagens. | — |

---

## 🗺️ Como as peças se conversam (o desenho geral)

```mermaid
flowchart LR
    U([👤 Cliente / App]) -->|HTTP| G[🚪 API Gateway<br/>YARP :6004]

    G -->|/catalog-service| C[📦 Catalog API]
    G -->|/basket-service| B[🛒 Basket API]
    G -->|/ordering-service| O[📋 Ordering API]

    C --- CDB[(PostgreSQL<br/>CatalogDb)]
    B --- BDB[(PostgreSQL<br/>BasketDb)]
    B --- R[(Redis<br/>cache)]
    O --- ODB[(SQL Server<br/>OrderDb)]

    B -->|gRPC: 'tem desconto?'| D[🏷️ Discount gRPC]
    D --- DDB[(SQLite)]

    B -->|publica 'carrinho finalizado'| MQ{{🐇 RabbitMQ}}
    MQ -->|entrega a mensagem| O
```

Existem **três tipos de conversa** acontecendo aqui:

1. **HTTP/REST** (cliente → gateway → serviços): é o jeito comum da internet, o mesmo que seu navegador usa. "Me dá a lista de produtos" → "Aqui está".
2. **gRPC** (Basket → Discount): uma ligação telefônica **direta e muito rápida** entre dois serviços. O carrinho pergunta e espera a resposta na hora.
3. **Mensageria / RabbitMQ** (Basket → Ordering): é como **deixar um bilhete no quadro de recados**. O carrinho deixa o recado "esse cliente finalizou a compra" e segue a vida; o setor de pedidos pega o recado quando puder. Se o setor de pedidos estiver desligado, o recado **fica esperando** na fila e não se perde.

---

## 🚶 A jornada de uma compra, passo a passo

Vamos acompanhar a cliente **"mafer"** comprando 2 iPhones X:

```mermaid
sequenceDiagram
    actor Cliente
    participant GW as Gateway
    participant Cat as Catalog
    participant Bas as Basket
    participant Dis as Discount
    participant MQ as RabbitMQ
    participant Ord as Ordering

    Cliente->>GW: 1. Quais produtos existem?
    GW->>Cat: GET /products
    Cat-->>Cliente: Lista (iPhone X custa 950)

    Cliente->>GW: 2. Coloca 2 iPhones no carrinho
    GW->>Bas: POST /basket
    Bas->>Dis: Tem cupom para "IPhone X"?
    Dis-->>Bas: Sim, 150 de desconto
    Bas-->>Cliente: Carrinho salvo (preço 800 cada, total 1600)

    Cliente->>GW: 3. Finalizar compra (checkout)
    GW->>Bas: POST /basket/checkout
    Bas->>MQ: Recado: "mafer finalizou a compra"
    Bas-->>Cliente: OK! (e apaga o carrinho)

    MQ->>Ord: 4. Entrega o recado
    Ord->>Ord: Cria o pedido no banco

    Cliente->>GW: 5. Quais são meus pedidos?
    GW->>Ord: GET /orders/mafer
    Ord-->>Cliente: Pedido aparece na lista
```

Em palavras:

1. **Olhar a vitrine** — a cliente pede a lista de produtos ao **Catalog**. O iPhone X custa **950**.
2. **Encher o carrinho** — ela manda para o **Basket** "quero 2 iPhones X por 950". Antes de salvar, o Basket **liga para o Discount** perguntando se há cupom. Há: **150 de desconto**. O preço vira 800 cada, total **1600**. O carrinho é salvo no banco **e** numa memória rápida (Redis), para que as próximas consultas sejam instantâneas.
3. **Finalizar a compra** — ao fazer o *checkout*, o Basket **não cria o pedido ele mesmo**. Ele apenas deixa um recado no **RabbitMQ** dizendo "a mafer finalizou, total X, endereço Y, pagamento Z" e apaga o carrinho.
4. **O pedido nasce** — o **Ordering** está "escutando" a fila. Quando o recado chega, ele cria um pedido novo no seu banco de dados.
5. **Consultar pedidos** — a cliente pergunta ao Ordering e vê o pedido criado.

> 💡 **Por que tanta volta?** Porque assim o carrinho continua funcionando mesmo se o setor de pedidos estiver fora do ar ou sobrecarregado. Os pedidos ficam esperando na fila e são processados quando o Ordering voltar.

---

## 📚 Glossário: as palavras difíceis explicadas

| Termo | Explicação simples |
|---|---|
| **API** | Um "balcão de atendimento" de um programa: você faz um pedido num formato combinado e recebe uma resposta. |
| **Endpoint** | Um "guichê" específico desse balcão. Ex.: `GET /products` é o guichê "listar produtos". |
| **GET / POST / PUT / DELETE** | Os verbos das requisições: **buscar**, **criar**, **alterar** e **apagar**. |
| **Banco de dados** | Onde as informações ficam guardadas de forma permanente. |
| **Cache (Redis)** | Uma "memória de curto prazo" muito rápida. Em vez de procurar no arquivo toda vez, guarda uma cópia à mão. |
| **API Gateway** | A recepção do prédio: você sempre entra pela mesma porta e ela te manda para o andar certo. |
| **Rate limiting** | Uma catraca que só deixa passar X pessoas por vez. Aqui: no máximo **5 chamadas a cada 10 segundos** no setor de pedidos. |
| **gRPC** | Um jeito de dois programas conversarem muito rápido, com um "contrato" (arquivo `.proto`) que define exatamente as perguntas e respostas. |
| **Mensageria / Fila** | Um correio interno: quem envia não precisa esperar quem recebe. A mensagem fica guardada até ser lida. |
| **RabbitMQ** | O programa que faz o papel desse correio. |
| **MassTransit** | Uma biblioteca que facilita usar o RabbitMQ dentro do código .NET. |
| **Evento** | Um aviso de que "algo aconteceu". Ex.: "carrinho finalizado", "pedido criado". |
| **Docker / Container** | Uma "caixinha" que leva o programa e tudo o que ele precisa para rodar igual em qualquer computador. |
| **Docker Compose** | Uma "receita" que liga várias caixinhas de uma vez, já conectadas entre si. |
| **Health check** | Um "você está bem?" que dá para perguntar a cada serviço (endereço `/health`). |
| **Seed** | Dados de exemplo que o sistema cria sozinho na primeira vez que liga (produtos, clientes, cupons). |
| **Migration** | Um script que cria/atualiza as tabelas do banco de dados automaticamente. |
| **CQRS** | Separar as operações que **mudam** algo (*Commands*) das que só **leem** (*Queries*). Deixa o código mais organizado. |
| **MediatR** | Um "carteiro" dentro do próprio serviço: o endpoint entrega o pedido para ele, e ele leva até quem sabe resolver (o *Handler*). |
| **Vertical Slice** | Organizar o código por **funcionalidade** (tudo sobre "criar produto" numa pasta) em vez de por tipo de arquivo. |
| **Clean Architecture / DDD** | Um jeito de organizar código complexo em camadas, deixando as **regras de negócio** no centro, protegidas de detalhes técnicos (banco, web, etc.). |

---

## 🔍 Detalhes de cada serviço (para quem quer ir mais fundo)

### 📦 Catalog API — o catálogo

- **Pasta:** [src/Services/Catalog/CatalogApi](src/Services/Catalog/CatalogApi)
- **Banco:** PostgreSQL, usado através do **Marten**, que permite guardar objetos inteiros como documentos JSON (estilo "banco de documentos") sem precisar desenhar tabelas.
- **Organização:** *Vertical Slice* + *CQRS*. Cada funcionalidade tem sua pasta em `Products/Commands` (criar, alterar, apagar) ou `Products/Queries` (listar, buscar por id, buscar por categoria).
- **Validação:** ao criar um produto, o sistema exige nome, categoria, imagem e preço maior que zero. Se faltar algo, devolve erro 400 explicando o problema.
- **Dados iniciais:** em ambiente de desenvolvimento, já cria 7 celulares (iPhone X, Samsung 10, Huawei Plus, Xiaomi Mi 9, HTC U11+ Plus, LG G7 ThinQ e Panasonic Lumix).

| Ação | Rota |
|---|---|
| Listar produtos (com paginação) | `GET /products?pageNumber=1&pageSize=10` |
| Buscar um produto | `GET /products/{id}` |
| Buscar por categoria | `GET /products/category/{categoria}` |
| Criar produto | `POST /products` |
| Alterar produto | `PUT /products` |
| Apagar produto | `DELETE /products/{id}` |
| Saúde do serviço | `GET /health` |

### 🛒 Basket API — o carrinho

- **Pasta:** [src/Services/Basket/BasketApi](src/Services/Basket/BasketApi)
- **Banco:** PostgreSQL (via Marten), onde **o nome do usuário é a chave** do carrinho — cada pessoa tem um carrinho só.
- **Cache com Redis:** foi usado o padrão **Decorator** ([CachedBasketRepository.cs](src/Services/Basket/BasketApi/Data/CachedBasketRepository.cs)). É como colocar uma "capa" em volta do acesso ao banco: antes de ir ao banco, olha no Redis; se achar, responde na hora. Ao salvar ou apagar, atualiza os dois.
- **Desconto via gRPC:** ao salvar o carrinho, para cada item pergunta ao Discount se existe cupom e já subtrai o valor ([StoreBasketHandler.cs](src/Services/Basket/BasketApi/Basket/Commands/StoreBasket/StoreBasketHandler.cs)).
- **Checkout:** busca o carrinho, monta a mensagem `BasketCheckoutEvent` com total, endereço e pagamento, publica no RabbitMQ e apaga o carrinho ([CheckoutBasketHandler.cs](src/Services/Basket/BasketApi/Basket/Commands/CheckoutBasket/CheckoutBasketHandler.cs)).

| Ação | Rota |
|---|---|
| Ver carrinho | `GET /basket/{userName}` |
| Criar/substituir carrinho | `POST /basket` |
| Apagar carrinho | `DELETE /basket/{userName}` |
| Finalizar compra | `POST /basket/checkout` |
| Saúde do serviço | `GET /health` (verifica Postgres e Redis) |

### 🏷️ Discount gRPC — os cupons

- **Pasta:** [src/Services/Discount/Discount.Grpc](src/Services/Discount/Discount.Grpc)
- **Contrato:** [discount.proto](src/Services/Discount/Discount.Grpc/Protos/discount.proto) define 4 operações: `GetDiscount`, `CreateDiscount`, `UpdateDiscount` e `DeleteDiscount`.
- **Banco:** SQLite (um único arquivo), acessado com **Entity Framework Core**. A tabela é criada automaticamente quando o serviço liga (*migration*).
- **Cupons iniciais:** iPhone X → **150** de desconto; Samsung 10 → **100** de desconto.
- **Se não houver cupom:** devolve desconto **0** em vez de dar erro, para não travar o carrinho.
- Este serviço **não passa pelo Gateway**: só o Basket conversa com ele, por dentro.

### 📋 Ordering API — os pedidos

É o serviço mais elaborado, dividido em **4 camadas** seguindo *Clean Architecture* e *DDD*:

```
Ordering.API            → a "porta de entrada" (endpoints HTTP)
Ordering.Application    → os "casos de uso" (criar pedido, listar, reagir a eventos)
Ordering.Domain         → o "coração": as regras do negócio (o que é um pedido válido)
Ordering.Infrastructure → os detalhes técnicos (banco SQL Server, migrations, dados iniciais)
```

Pense numa cebola 🧅: o **Domain** fica no centro e não sabe nada sobre banco ou internet. As camadas de fora dependem das de dentro, nunca o contrário. Assim dá para trocar o banco de dados, por exemplo, sem mexer nas regras de negócio.

Destaques:

- **Value Objects** ([ValueObjects/](src/Services/Ordering/Ordering.Domain/ValueObjects)): em vez de usar textos e números "soltos", existem tipos com regras próprias, como `OrderName`, `Address` e `Payment`. Um `OrderId` nunca pode ser confundido com um `CustomerId`, mesmo que os dois sejam códigos.
- **Aggregate** ([Order.cs](src/Services/Ordering/Ordering.Domain/Models/Order.cs)): o pedido é o "chefe" dos seus itens. Só dá para adicionar/remover itens através dele, e ele garante que quantidade e preço sejam maiores que zero. O total é calculado automaticamente.
- **Eventos de domínio:** quando um pedido é criado ou alterado, ele "anota" um evento (`OrderCreatedEvent`, `OrderUpdatedEvent`). Na hora de salvar no banco, um **interceptor** ([DispatchDomainEventsInterceptor.cs](src/Services/Ordering/Ordering.Infrastructure/Data/Interceptors/DispatchDomainEventsInterceptor.cs)) dispara esses eventos para quem estiver interessado.
- **Auditoria automática** ([AuditableEntityInterceptor.cs](src/Services/Ordering/Ordering.Infrastructure/Data/Interceptors/AuditableEntityInterceptor.cs)): toda vez que algo é salvo, o sistema preenche sozinho "criado em", "criado por", "alterado em" e "alterado por".
- **Consumidor do RabbitMQ** ([BasketCheckoutEventHandler.cs](src/Services/Ordering/Ordering.Application/Orders/EventHandlers/Integration/BasketCheckoutEventHandler.cs)): é quem "lê o recado" do checkout e transforma em um comando de criar pedido.
- **Feature flag** (`OrderFullfilment`): um "interruptor" na configuração que liga/desliga a publicação de um aviso de "pedido criado" para outros sistemas. Está **desligado** por padrão.
- **Dados iniciais:** 2 clientes (mehmet e john), 4 produtos e 2 pedidos de exemplo.

| Ação | Rota |
|---|---|
| Listar pedidos (paginado) | `GET /orders` |
| Pedidos por nome | `GET /orders/{orderName}` |
| Pedidos de um cliente | `GET /orders/customer/{customerId}` |
| Criar pedido | `POST /orders` |
| Alterar pedido | `PUT /orders` |
| Apagar pedido | `DELETE /orders/{id}` |
| Saúde do serviço | `GET /health` |

### 🚪 YARP API Gateway — a portaria

- **Pasta:** [src/ApiGateways/YarpApiGateway](src/ApiGateways/YarpApiGateway)
- Usa o **YARP** (*Yet Another Reverse Proxy*, da Microsoft). Toda a "tabela de encaminhamento" está em [appsettings.json](src/ApiGateways/YarpApiGateway/appsettings.json):

| Se a requisição começa com… | …vai para |
|---|---|
| `/catalog-service/...` | Catalog API |
| `/basket-service/...` | Basket API |
| `/ordering-service/...` | Ordering API (com limite de 5 chamadas a cada 10 s) |

O prefixo é removido antes de repassar. Ex.: `http://localhost:6004/catalog-service/products` chega ao Catalog como `/products`.

### 🧰 BuildingBlocks — a caixa de ferramentas compartilhada

- **Pasta:** [src/BuildingBlocks](src/BuildingBlocks)
- **CQRS** (`ICommand`, `IQuery` e seus *handlers*): moldes que todos os serviços seguem.
- **ValidationBehavior:** antes de executar qualquer comando, roda as regras de validação automaticamente. É como um segurança que confere os documentos antes de deixar entrar.
- **LoggingBehavior:** registra no log o início e o fim de cada operação e **avisa se alguma demorar mais de 3 segundos**.
- **CustomExceptionHandler:** transforma qualquer erro numa resposta padronizada e legível (404 para "não encontrado", 400 para "dados inválidos", 500 para "erro interno").
- **Paginação:** modelos para devolver listas em "páginas".
- **BuildingBlocks.Messaging:** a configuração do MassTransit/RabbitMQ e o formato da mensagem `BasketCheckoutEvent`, usado tanto por quem envia (Basket) quanto por quem recebe (Ordering).

---

## ▶️ Como rodar o projeto no seu computador

### O que você precisa ter instalado

- **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** (já vem com o Docker Compose).
- Só isso! Não é preciso instalar .NET, bancos de dados nem RabbitMQ: tudo roda dentro dos containers.
- As portas **5432, 5433, 6379, 1433, 5672, 15672 e 6000 a 6004** precisam estar livres.

### Subindo tudo

Abra um terminal na pasta `src` e rode:

```powershell
docker compose -f compose.study.yml up -d --build
```

> ⚠️ Use **apenas** o arquivo `compose.study.yml`. Ele é independente e foi preparado para estudo (HTTP simples, sem certificados). Os arquivos `docker-compose.yml` + `docker-compose.override.yml` são a configuração original, que depende de certificados HTTPS do Windows e do Visual Studio.

Na primeira vez demora alguns minutos (ele baixa imagens e compila os serviços). Para ver se está tudo de pé:

```powershell
docker compose -f compose.study.yml ps
```

Para acompanhar os logs do Ordering e do Discount:

```powershell
docker compose -f compose.study.yml logs --tail=100 ordering.api discount.grpc
```

> ℹ️ Os bancos têm *health check* e só liberam os serviços quando estão prontos. Mas um serviço aparecer como "iniciado" não garante que ele já terminou de carregar. Confira os endereços `/health` antes de testar.

### Endereços úteis

| O quê | Endereço |
|---|---|
| Gateway (porta de entrada) | http://localhost:6004 |
| Produtos pelo gateway | http://localhost:6004/catalog-service/products |
| Catalog direto | http://localhost:6000/products |
| Basket direto | http://localhost:6001/basket/mafer |
| Ordering direto | http://localhost:6003/orders |
| Discount (gRPC) | `localhost:6002` — HTTP/2 sem TLS |
| Painel do RabbitMQ | http://localhost:15672 — usuário `study`, senha `study` |

### Desligando

```powershell
docker compose -f compose.study.yml down
```

Os dados ficam guardados em volumes do Docker e voltam na próxima vez que você subir o ambiente.

---

## 🧪 Testando a loja de ponta a ponta

O arquivo [src/requests/loja.http](src/requests/loja.http) tem **13 requisições em ordem**, reproduzindo a jornada de compra descrita acima. Ele pode ser executado direto no **VS Code** (extensão *REST Client*), no **Visual Studio** ou no **Rider**, ou copiado para Postman/Insomnia.

Resumo do roteiro:

| # | O que faz | Resultado esperado |
|---|---|---|
| 1–3 | Verifica a saúde de Catalog, Basket e Ordering | `200 Healthy` |
| 4–5 | Lista produtos e consulta o iPhone X | Preço original **950** |
| 6 | Cria o carrinho da "mafer" com 2 iPhones X | Basket consulta o Discount antes de salvar |
| 7 | Consulta o carrinho | Preço **800** cada, total **1600** |
| 8 | Consulta pedidos da "mafer" antes do checkout | Para comparar depois |
| 9 | Faz o checkout (dados fictícios) | `isSuccess: true` |
| 10 | Consulta o carrinho de novo | `404` — foi apagado |
| 11 | Consulta pedidos da "mafer" | Um pedido novo aparece |
| 12 | Pedidos do cliente de exemplo | Inclui os pedidos do *seed* |
| 13 | Apaga um carrinho (teste separado) | — |

### Testando o gRPC no Postman

1. Crie uma requisição do tipo **gRPC** (não HTTP).
2. Importe o arquivo `src/Services/Discount/Discount.Grpc/Protos/discount.proto`.
3. Conecte em `localhost:6002` **sem TLS**.
4. Escolha o método `GetDiscount` e envie: `{"productName":"IPhone X"}`.
5. A resposta deve trazer `amount: 150`.

> Abrir `localhost:6002` no navegador só mostra uma mensagem de aviso: o navegador não sabe "falar" gRPC.

---

## 🔬 Experimentos para ver a mágica acontecer

### 1. O que acontece se o serviço de desconto cair?

Depois de criar um carrinho, desligue o Discount:

```powershell
docker compose -f compose.study.yml stop discount.grpc
```

- **Consultar** o carrinho (`GET`) continua funcionando (ele já está salvo e em cache).
- **Salvar** o carrinho (`POST`) falha, porque o Basket precisa perguntar o desconto e ninguém atende.

Ligue de novo:

```powershell
docker compose -f compose.study.yml start discount.grpc
```

👉 Isso mostra a diferença de uma comunicação **síncrona** (gRPC): quem pergunta depende de quem responde estar no ar.

### 2. O que acontece se o setor de pedidos cair?

Garanta que o Ordering já foi iniciado ao menos uma vez (para a fila existir no RabbitMQ). Então desligue só ele:

```powershell
docker compose -f compose.study.yml stop ordering.api
```

Faça um checkout. Ele **funciona normalmente**! Abra o painel do RabbitMQ (http://localhost:15672) e veja a mensagem **esperando na fila**. Agora ligue o Ordering de novo:

```powershell
docker compose -f compose.study.yml start ordering.api
```

A mensagem é consumida e o pedido aparece em `GET /ordering-service/orders/mafer`.

👉 Isso mostra a força da comunicação **assíncrona** (mensageria): o recado não se perde, só espera.

> Cuidado: repetir o checkout várias vezes cria vários pedidos. E um checkout com sucesso significa "recado entregue ao correio", **não** "pedido criado". Se algo der errado no consumo, confira os logs do Ordering e a fila de erro no RabbitMQ.

---

## ⚠️ Limitações conhecidas (e por que existem)

Este é um projeto de **estudo**, baseado num curso de referência. Algumas simplificações do código original foram mantidas de propósito:

- **O nome do pedido precisa ter exatamente 5 letras.** A regra está em [OrderName.cs](src/Services/Ordering/Ordering.Domain/ValueObjects/OrderName.cs). Por isso o usuário de teste é `mafer` (5 letras). Com outro tamanho, o checkout "funciona", mas o pedido não é criado.
- **O pedido criado pelo checkout não usa os itens reais do carrinho.** O consumidor no Ordering monta o pedido com **dois itens fixos** (total 1400), independentemente do que estava no carrinho. Veja [BasketCheckoutEventHandler.cs](src/Services/Ordering/Ordering.Application/Orders/EventHandlers/Integration/BasketCheckoutEventHandler.cs).
- **O `customerId` precisa existir** no banco de pedidos. Use o do cliente de exemplo (`58c49479-ec65-4de2-86e7-033c546291aa`), que já está no `loja.http`.
- **O gateway limita o Ordering a 5 chamadas a cada 10 segundos.** Se você testar rápido demais, vai receber erro `503`. É de propósito, para demonstrar *rate limiting*.
- **A auditoria grava sempre o mesmo usuário fixo** como autor das alterações, porque não há sistema de login.
- **Não há autenticação nem tela (front-end).** O cliente web em Razor do curso original foi removido; ficou só o back-end.
- **Dados de cartão são fictícios** e trafegam sem criptografia. Nunca use dados reais.
- **Credenciais de bancos e do RabbitMQ estão no próprio arquivo de configuração**, o que é aceitável só em ambiente local de estudo.

---

## 📁 Organização das pastas

```
EShop_Microservices/
├── README.md                       ← este arquivo
├── LICENSE                         ← licença MIT
└── src/
    ├── eshop-microsservices.sln    ← "solução" que agrupa todos os projetos (.NET)
    ├── compose.study.yml           ← receita Docker para estudo (use esta!)
    ├── docker-compose.yml          ← receita Docker original
    ├── docker-compose.override.yml ← complemento da receita original (HTTPS/Windows)
    ├── requests/
    │   └── loja.http               ← roteiro de testes da compra completa
    ├── ApiGateways/
    │   └── YarpApiGateway/         ← a portaria (gateway)
    ├── BuildingBlocks/
    │   ├── BuildingBlocks/         ← ferramentas comuns (CQRS, validação, erros, logs)
    │   └── BuildingBlocks.Messaging/ ← mensageria (MassTransit + eventos)
    └── Services/
        ├── Catalog/CatalogApi/     ← catálogo de produtos
        ├── Basket/BasketApi/       ← carrinho de compras
        ├── Discount/Discount.Grpc/ ← cupons de desconto (gRPC)
        └── Ordering/               ← pedidos, em 4 camadas
            ├── Ordering.API/
            ├── Ordering.Application/
            ├── Ordering.Domain/
            └── Ordering.Infrastructure/
```

---

## 🛠️ Tecnologias usadas

| Categoria | Tecnologia | Para que serve aqui |
|---|---|---|
| Linguagem / plataforma | **C# / .NET 8 (ASP.NET Core)** | Base de todos os serviços |
| Endpoints | **Carter** (Minimal APIs) | Definir as rotas de forma enxuta |
| Organização interna | **MediatR** | Implementar CQRS e os "behaviors" de validação e log |
| Validação | **FluentValidation** | Regras como "nome é obrigatório" |
| Conversão de objetos | **Mapster** | Copiar dados de um formato para outro automaticamente |
| Banco de documentos | **Marten** + **PostgreSQL** | Catalog e Basket |
| Cache | **Redis** | Acelerar a leitura do carrinho |
| ORM relacional | **Entity Framework Core** | Ordering (SQL Server) e Discount (SQLite) |
| Comunicação síncrona | **gRPC** | Basket → Discount |
| Comunicação assíncrona | **RabbitMQ** + **MassTransit** | Basket → Ordering |
| Gateway | **YARP** | Roteamento e limite de requisições |
| Decorator | **Scrutor** | Colocar o cache "em volta" do repositório do carrinho |
| Feature flags | **Microsoft.FeatureManagement** | Ligar/desligar funcionalidades por configuração |
| Monitoramento | **AspNetCore.HealthChecks** | Endereços `/health` que checam bancos e cache |
| Infraestrutura | **Docker** + **Docker Compose** | Subir tudo com um comando |

---

## 📄 Licença

Distribuído sob a licença **MIT** — veja o arquivo [LICENSE](LICENSE).
