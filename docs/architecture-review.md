# Revisão da arquitetura: camadas, implantação e identidades

Três diagramas tirados do código em `main` no commit a025e66 (2026-12-24; os workflows do segundo foram atualizados em 2026-12-29, #281), na revisão que criou as issues #158 a #166. Descrevem o que existe, não o que está planejado; quando uma issue muda o que está desenhado, ela atualiza o diagrama no mesmo pull request. O conjunto, com o ambiente local, as tabelas e os endpoints, está em [architecture.md](architecture.md).

## 1. Camadas: os seis projetos e de quem cada um depende

Fonte: as linhas `ProjectReference` de cada `.csproj`. Seta cheia: referência de projeto. Seta tracejada: projeto de teste.

```mermaid
flowchart TD
  Api["<b>Api</b><br/>controllers, início, middleware"]
  Worker["<b>Worker</b><br/>processo sem HTTP<br/>hospeda o consumidor de eventos<br/>e o despachante da outbox (#56)"]
  Infra["<b>Infrastructure</b><br/>EF Core e PostgreSQL (com a outbox), RabbitMQ,<br/>arquivo em disco, retry"]
  App["<b>Application</b><br/>serviços, validadores,<br/>handler da notificação,<br/>despachante da outbox,<br/>interfaces dos serviços externos<br/>(mensageria, arquivos, retry)"]
  Dom["<b>Domain</b><br/>entidades, objetos de valor, preços,<br/>interfaces dos repositórios"]
  Pay["<b>PaymentSimulator</b><br/>o provedor de pagamento simulado (#67)<br/>não referencia nenhum projeto,<br/>e nenhum o referencia"]
  Api --> App
  Api --> Infra
  Api --> Dom
  Worker --> App
  Worker --> Infra
  Infra --> App
  Infra --> Dom
  App --> Dom
  UT["UnitTests<br/>(inclui os testes de arquitetura)"]
  IT["IntegrationTests"]
  UT -.-> Api
  UT -.-> Worker
  UT -.-> Infra
  UT -.-> App
  UT -.-> Dom
  UT -.-> Pay
  IT -.-> Api
  IT -.-> Worker
  IT -.-> Pay
```

Os testes de arquitetura também carregam o Worker: ele não depende da Api e não guarda regra, só hospeda (princípio 7 do [ADR 0005](adr/0005-architecture-principles.md), #165). As interfaces de mensageria, arquivos e retry saíram do Domain para a Application na #164 (princípio 8). Desde a #56 a API não publica: ela grava o evento junto com a moto, e só o Worker fala com o broker ([ADR 0008](adr/0008-transactional-outbox.md)). O simulador de pagamento faz o papel de um programa de fora: divide com a plataforma só o contrato do [ADR 0012](adr/0012-payment-events-and-live-updates.md) (princípio 9, #67).

## 2. Implantação: o que existe hoje no GitHub e no Azure

O ambiente no Azure está desligado desde 2026-12-29, até a Milestone 5; o desenho mostra como ele é quando ligado. Fonte: `infra/*.json`, `infra/*.sh` e `.github/workflows/`. Não existem hoje no Azure: o Worker (por isso os eventos esperam na tabela `OutboxMessages`), um broker de mensagens (#23), armazenamento de arquivos (#24) e o front-end (só existe na pilha local, #31; a hospedagem é da #308).

```mermaid
flowchart LR
  Cliente(["Qualquer pessoa na internet<br/>(sem login)"])
  subgraph GH["GitHub (repositório público)"]
    Main["branch main"]
    CI["ci.yml<br/>build, testes, verificadores do método,<br/>smoke test do container,<br/>lint, testes e build do front-end<br/>(em todo PR e push na main)"]
    CodeQL["codeql.yml<br/>(PR, push na main e semanal)"]
    Gate["gate.yml<br/>(todo PR)<br/>segredo, arquivo ignorado, pacote vulnerável"]
    Resp["response-time.yml<br/>(manual)"]
    Road["roadmap.yml<br/>(semanal e manual)<br/>roadmap contra o GitHub"]
    Dep["Dependabot<br/>(só correções de segurança)"]
    Login["azure-login.yml<br/>(manual)<br/>só entra no Azure e lista o grupo"]
    Deploy["deploy.yml<br/>(manual desde 2026-12-29)<br/>build e push das 2 imagens,<br/>inicia o job, implanta, smoke test"]
    Main --> CI
    Main --> Deploy
  end
  subgraph AZ["Azure: grupo de recursos rg-moto-rental"]
    Budget["Orçamento com 3 alertas de custo"]
    ACR["Container Registry<br/>imagens api e migrator"]
    subgraph CAE["Ambiente Container Apps"]
      API["ca-moto-rental-api<br/>HTTPS público, 0 a 1 réplica<br/>Messaging=None, Swagger ligado"]
      Job["caj-moto-rental-migrate<br/>job manual: aplica as migrations"]
    end
    Logs["Log Analytics<br/>log-moto-rental"]
    PG[("PostgreSQL Flexible Server B1ms<br/>só token do Entra, sem senha<br/>firewall: serviços do Azure")]
  end
  Cliente -->|HTTPS| API
  Deploy -->|"OIDC, sem segredo"| AZ
  Login -->|"OIDC, sem segredo"| AZ
  Deploy -->|push| ACR
  Deploy -->|"inicia e espera"| Job
  Deploy -->|"nova revisão"| API
  ACR -->|pull| API
  ACR -->|pull| Job
  API -->|"lê e grava linhas"| PG
  Job -->|"DDL: migrations e permissões"| PG
  API --> Logs
  Job --> Logs
```

O servidor do banco pode estar numa região diferente da do resto (`DATABASE_LOCATION` de `infra/database.sh`); as regiões não são escritas aqui porque mudam quando o ambiente é criado de novo.

## 3. Identidades: quem usa cada uma e o que ela pode fazer

Fonte: `infra/github-identity.sh`, `infra/platform.json`, `infra/database.json`, `infra/migration-job.json`, `infra/api.json` e `MotorcycleRental/migrator/` (`run.sh` e `database-roles.sql`).

```mermaid
flowchart TD
  Dono(["Dono da conta<br/>(az login na máquina dele)"])
  GHA(["GitHub Actions<br/>só na branch main"])
  Anon(["Qualquer pessoa na internet"])
  IdDeploy{{"id-moto-rental-deploy<br/>identidade do pipeline"}}
  IdMig{{"id-moto-rental-migrate<br/>identidade das migrations"}}
  IdApp{{"id-moto-rental-app<br/>identidade das aplicações"}}
  RG["Grupo de recursos<br/>rg-moto-rental"]
  ACR["Container Registry"]
  PG[("PostgreSQL")]
  API["API (container app)"]
  Job["Job das migrations"]
  Dono -->|"roda os scripts de infra/:<br/>cria tudo e concede os papéis"| RG
  GHA -->|"OIDC federado, sem segredo"| IdDeploy
  IdDeploy -->|"Contributor<br/>(cria, muda e apaga qualquer recurso do grupo)"| RG
  IdMig -->|"administrador do Entra<br/>(tudo no banco);<br/>nenhum papel no grupo"| PG
  Job -.->|"usa para entrar no banco"| IdMig
  Job -.->|"usa para baixar a imagem"| IdApp
  API -.->|"usa para baixar a imagem<br/>e entrar no banco"| IdApp
  IdApp -->|"AcrPull (só baixar imagem)"| ACR
  IdApp -->|"lê e grava linhas;<br/>não cria nem altera tabela;<br/>não escreve no histórico de migrations"| PG
  Anon -->|"sem identidade: todos os endpoints,<br/>inclusive os de /api/admin"| API
  classDef risco fill:#f8d7da,stroke:#b02a37
  class Anon risco
```

Em vermelho, o ponto que a revisão marca e continua aberto: a API pública não tem login (#26 a #30). O outro foi resolvido na #162: o job rodava com a identidade do pipeline, ao mesmo tempo Contributor do grupo e administradora do banco; agora entra no banco com `id-moto-rental-migrate`, que não tem papel no grupo. As tabelas pertencem a `migrations_owner`, um papel sem login. O que resta: como Contributor, o pipeline ainda pode mudar o job ou os administradores do servidor.

Como a implantação, a fila e as identidades devem ficar está em [architecture-target.md](architecture-target.md).
