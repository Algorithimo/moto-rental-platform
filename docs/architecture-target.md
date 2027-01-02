# Arquitetura alvo: como a implantação, a fila e as identidades devem ficar

Esta página mostra o destino, não o estado atual. O que existe hoje está em [architecture-review.md](architecture-review.md), conferido no código. O destino desta página é o ambiente publicado, da Milestone 5; o ambiente local está em [architecture.md](architecture.md). O que está aqui vem do [ADR 0002](adr/0002-azure-services-and-cost.md) e das issues abertas: cada peça nova traz a issue que a cria, e o desenho muda quando a issue mudar.

Legenda: na cor padrão do diagrama, o que já existe; em verde, o que ainda não existe (com a issue); em amarelo tracejado, o que ainda depende de uma decisão.

## 1. Implantação publicada, na Milestone 5 (migração para o Azure)

```mermaid
flowchart TB
  Admin(["Administrador"])
  Driver(["Entregador"])
  subgraph GH["GitHub — repositório público"]
    direction LR
    Main["branch main"] --> CI["ci.yml<br/>lint, testes e build do front (#31) e<br/>teste ponta a ponta (#38), já existem"] --> Deploy["deploy.yml<br/>API, Worker, migrations e front"]
  end
  IdP["Provedor de identidade OIDC<br/>login e papéis (local: Keycloak, ADR 0003; publicado: #30)"]
  Web["Front-end Angular<br/>hospedagem estática (#308)<br/>local: contêiner nginx (#31)"]
  subgraph AZ["Azure — grupo de recursos rg-moto-rental"]
    ACR["Container Registry"]
    subgraph CAE["Ambiente Container Apps"]
      API["API<br/>valida o token (#28), limite de taxa (#161),<br/>CORS só do front (#159, #31)"]
      Worker["Worker<br/>como acorda é decidido na #23"]
      Job["Job das migrations<br/>com identidade própria (#162)"]
    end
    subgraph DADOS["Serviços gerenciados de dados e mensagens"]
      SB[["Service Bus Basic<br/>1 fila + mensagens mortas (#23)"]]
      Blob[("Blob Storage<br/>fotos da CNH, container privado (#24)")]
      Redis[("Azure Managed Redis<br/>cache de disponibilidade e planos (#40)<br/>adiado (D184)")]
      PG[("PostgreSQL<br/>+ tabela outbox (#56)")]
    end
    Mon["Azure Monitor<br/>Log Analytics + Application Insights:<br/>traces e métricas (o envio existe desde a #41)"]
    Alert["Alerta de falha da API e do deploy (#166)"]
    Budget["Orçamento com 3 alertas de custo"]
  end
  Admin --> Web
  Driver --> Web
  Web -->|"login"| IdP
  Web -->|"HTTPS + token"| API
  API -.->|"confere o token"| IdP
  Deploy -->|OIDC| ACR
  Deploy --> Job
  Deploy --> API
  Deploy --> Worker
  Deploy --> Web
  API -->|"grava moto + evento na mesma transação"| PG
  Worker -->|"publica o evento da outbox"| SB
  SB -->|"entrega"| Worker
  Worker -->|"grava a notificação"| PG
  API -->|"foto"| Blob
  API <-->|"cache"| Redis
  Job -->|"migrations"| PG
  API --> Mon
  Worker --> Mon
  Mon --> Alert
  classDef novo fill:#d1e7dd,stroke:#0f5132
  classDef decidir fill:#fff3cd,stroke:#b8860b,stroke-dasharray:5 4
  class Worker,SB,Blob,Alert novo
  class IdP,Web,Redis decidir
```

O provedor de identidade local é o Keycloak ([ADR 0003](adr/0003-identity-provider.md)). A decidir: qual provedor de identidade no ambiente publicado (issue #30) e qual hospedagem estática para o front (issue #308). O Azure Monitor já tem o workspace de logs; o Application Insights entra na migração (Milestone 5): a #41 envia traces e métricas só para o painel local. O Milestone 3 (Terraform e Kubernetes local) não muda este desenho, e a migração para o Azure depende dele. O Redis (#39) foi adiado: só entra se a meta de 100 ms falhar mesmo depois da #312 (D184).

Cada ambiente usa um broker só: RabbitMQ no Docker Compose local, Azure Service Bus na nuvem. Os dois ficam atrás da mesma interface e a configuração `Messaging:Provider` escolhe qual usar. A API publicada (desligada desde 2026-12-29) está configurada com `Messaging:Provider=None`: não há fila na nuvem até a #23.

## 2. A fila: do cadastro da moto até a notificação

```mermaid
sequenceDiagram
  autonumber
  actor Adm as Administrador
  participant API
  participant PG as PostgreSQL
  participant SB as Service Bus (fila)
  participant W as Worker
  Adm->>API: cadastra a moto (com token)
  API->>PG: grava a moto e o evento na outbox, na mesma transação — issue 56
  API-->>Adm: 201, moto criada
  Note over API,SB: a publicação sai do caminho da requisição
  W->>PG: lê os eventos à espera, em ordem — issue 56
  W->>SB: envia o evento, com o mesmo ID em toda tentativa
  W->>PG: marca o evento como enviado
  SB->>W: entrega — issue 23
  W->>PG: se a moto é do ano de corte e o ID é novo, grava a notificação
  Note over PG,W: se a falha não puder passar, depois de várias tentativas a mensagem vai para a fila de mensagens mortas,<br/>e uma falha que passa deixa a mensagem na fila
  Adm->>API: consulta as notificações
  API-->>Adm: lista com a notificação
```

Hoje, no ambiente local, isso já funciona com o RabbitMQ no lugar do Service Bus (#56, [ADR 0008](adr/0008-transactional-outbox.md)). A primeira versão desta página punha o envio na API e o Worker acordando só pela fila. Com o envio no Worker, a fila sozinha não o acorda: ela só recebe algo quando ele já está de pé. A #23 precisa escolher entre acordá-lo também pela outbox e manter uma réplica ligada. Se o Service Bus Basic não tiver fila de mensagens mortas (ponto não confirmado no ADR 0002), a escolha entre o plano Standard e uma segunda fila volta ao dono do repositório na #23.

## 3. Identidades

```mermaid
flowchart TB
  GHA(["GitHub Actions, só na main"])
  Dono(["Dono da conta (az login)"])
  Pessoa(["Administrador ou entregador"])
  IdDeploy{{"id do pipeline"}}
  IdMig{{"id das migrations (#162)"}}
  IdApp{{"id das aplicações"}}
  IdP["Provedor de identidade OIDC<br/>(local: Keycloak; publicado: #30)"]
  RG["Grupo de recursos"]
  PG[("PostgreSQL")]
  ACR["Container Registry"]
  SB[["Service Bus"]]
  Blob[("Blob Storage")]
  API["API"]
  Dono -->|"roda os scripts que concedem papéis"| RG
  GHA -->|"OIDC federado"| IdDeploy
  IdDeploy -->|"Contributor do grupo;<br/>deixa de administrar o banco"| RG
  IdMig -->|"administra o banco;<br/>nenhum papel no grupo"| PG
  IdApp -->|"AcrPull"| ACR
  IdApp -->|"lê e grava linhas"| PG
  IdApp -->|"envia e recebe na fila (#23)"| SB
  IdApp -->|"lê e grava fotos (#24)"| Blob
  Pessoa -->|"login"| IdP
  Pessoa -->|"token com papel: admin ou entregador"| API
  API -.->|"usa"| IdApp
  classDef novo fill:#d1e7dd,stroke:#0f5132
  classDef decidir fill:#fff3cd,stroke:#b8860b,stroke-dasharray:5 4
  class SB,Blob novo
  class IdP decidir
```

Desde a #162 o job das migrations usa uma identidade própria, `id-moto-rental-migrate`, administradora do banco e sem papel no grupo de recursos (risco RK-29); desde a #28 a API exige um token do provedor de identidade, que no ambiente publicado ainda não existe (risco RK-01, issue #30), e cada entregador só alcança o que é dele (#29).

## 4. Camadas do código

A forma das camadas não muda; o desenho está em [architecture-review.md](architecture-review.md). O que muda por dentro: Service Bus e Blob Storage entram como novas implementações na Infrastructure (#23, #24). Já feito: as interfaces de serviços externos estão na Application, e a regra dos formatos da foto e as regras para criar uma locação estão no Domain (#164); o Worker entra nos testes de arquitetura (#165).
