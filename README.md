# Motorcycle Rental API

[![CI](https://github.com/Algorithimo/moto-rental-platform/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Algorithimo/moto-rental-platform/actions/workflows/ci.yml)

> Plano, método e decisões do projeto: [roadmap](docs/roadmap.md), [escopo do método](docs/scope.md), [registros de decisão de arquitetura](docs/adr/README.md). O que o código faz hoje, passo a passo e com arquivo e linha, está em [docs/process.md](docs/process.md); o [diagnóstico](docs/diagnosis.md) é o registro do código em 2026-12-22.

API para gerenciar aluguel de motos e entregadores, em .NET 10 com PostgreSQL e RabbitMQ. Nasceu como solução de um desafio de back-end ([enunciado de origem](MotorcycleRental/docs/README.md)) e está sendo evoluída para um produto publicado.

## Estado atual

- Roda em uma máquina com um comando: o Docker Compose constrói as imagens da API, do worker, do simulador de pagamento e do front-end e os inicia com o banco e o broker. A API foi publicada no Azure, e o ambiente está desligado desde 2026-12-29 até a migração para o Azure ([roadmap](docs/roadmap.md), Milestone 5): hoje nada responde numa URL pública. O worker e o broker nunca foram publicados (veja [Nuvem (Azure)](#nuvem-azure)).
- Tem testes unitários das regras de locação e devolução, dos objetos de valor (placa, CNPJ, CNH) e dos validadores de entrada (`MotorcycleRental/tests/MotorcycleRental.UnitTests`) e testes de integração do cadastro, da locação e da devolução contra um PostgreSQL em contêiner, criado pelas migrations, e do evento de moto cadastrada passando pela tabela de saída e por um RabbitMQ em contêiner, também com o broker parado (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests`). Um workflow do GitHub Actions compila e roda todos os testes a cada pull request e a cada push na `main`, com relatório de cobertura (`.github/workflows/ci.yml`). O mesmo workflow segue num navegador, contra uma pilha nova, o caminho inteiro: o administrador cadastra uma moto e vê a notificação; um entregador se cadastra, envia a foto, aluga, devolve e vê o pagamento simulado confirmado (`web/e2e/happy-path.spec.ts`, `MotorcycleRental/end-to-end.sh`); quando um passo falha, o trace e a captura da tela ficam guardados no pipeline por 7 dias. A API pede um token do provedor de identidade (o Keycloak do Compose, com duas pessoas de teste) e cada operação aceita um papel (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/AuthorizationMatrixTests.cs`), e cada entregador só alcança o que é dele (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/CrossDriverTests.cs`). Cada lacuna tem sua issue no [roadmap](docs/roadmap.md).
- O front-end (`web/`, Angular 21), em http://localhost:4200, leva a pessoa à tela de entrada do Keycloak e mostra o menu do papel dela, administrador ou entregador, e não o do outro (`web/src/app/auth/guards.ts`, `web/src/app/shell/shell.ts`). O token de acesso fica só na memória da página, é renovado quando a API responde 401 (`web/src/app/auth/auth.interceptor.ts`), e sair encerra também a sessão no Keycloak (`web/src/app/auth/oidc-provider.ts`). O administrador vê as motos em páginas, procura por parte da placa e cadastra uma moto, com as recusas da API mostradas no lugar de cada campo (`web/src/app/motorcycles/motorcycle-list.ts`, `web/src/app/motorcycles/motorcycle-form.ts`). Ele também vê as notificações, da mais nova para a mais antiga, em páginas; uma nova aparece sozinha, porque a tela pergunta de novo a cada 5 segundos (`web/src/app/notifications/notification-list.ts`, `web/src/app/api/ask-again.ts`). O entregador se cadastra (`web/src/app/registration/sign-up-form.ts`), envia a foto da CNH em PNG, BMP ou JPEG, com o andamento do envio (`web/src/app/registration/licence-photo.ts`), e vê o que está guardado sobre ele (`web/src/app/registration/registration.ts`). O entregador também aluga: escolhe o plano e uma moto livre em páginas (`web/src/app/rental/available.ts`), vê a moto, o plano, as datas e o total antes de confirmar, com cada recusa da API no lugar dela e uma nova tentativa que não aluga duas vezes (`web/src/app/rental/confirm.ts`), e vê as suas locações (`web/src/app/rental/rentals.ts`, `web/src/app/rental/rental.ts`). Na devolução ele escolhe o dia, vê os dias usados, a multa ou o valor dos dias extras e o valor final antes de confirmar; uma devolução sem resposta é tentada de novo com a mesma chave (`web/src/app/rental/return.ts`). Depois, a tela do pagamento, que é simulado, passa de aguardando a confirmado sem recarregar (`web/src/app/rental/payment.ts`), e a lista de motos livres muda sozinha e diz quais acabaram de ser alugadas (`web/src/app/rental/available.ts`). As três telas perguntam o estado de novo a cada 5 segundos; o canal ao vivo ainda não existe. A página `/status` diz se a API responde.
- Este README só afirma o que existe no código, e cada afirmação aponta o arquivo. Dos passos de execução abaixo, foram executados em 2026-12-22 o PostgreSQL e o RabbitMQ do Compose, as migrations e a API com um cenário de 35 requisições ([docs/issues/004-dotnet10](docs/issues/004-dotnet10/result.md)); o pgAdmin não foi iniciado.

## Tecnologias

| Tecnologia | Para quê | Onde |
|---|---|---|
| .NET 10 (LTS), ASP.NET Core | API | `MotorcycleRental/src/MotorcycleRental.Api/MotorcycleRental.Api.csproj` |
| PostgreSQL com Entity Framework Core 10 | Persistência | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/AppDbContext.cs` |
| RabbitMQ | Evento de moto cadastrada, enviado e lido pelo worker | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs`, `MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs` |
| FluentValidation | Validação das requisições | `MotorcycleRental/src/MotorcycleRental.Application/Validators/CreateMotorcycleRequestValidator.cs` |
| Serilog | Logs no console e em arquivo | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs` |
| OpenTelemetry | Traces e métricas da API e do worker, enviados por OTLP | `MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry/TelemetryRegistration.cs` |
| Aspire Dashboard 17.0.1 | Painel local dos traces e das métricas | `MotorcycleRental/docker-compose.yml` |
| Swagger (Swashbuckle) | Página de documentação da API, ligada pela configuração `Swagger:Enabled` | `MotorcycleRental/src/MotorcycleRental.Api/Program.cs` |
| Keycloak 26.8.4 | Provedor de identidade local, com os papéis `admin` e `driver`; a API só acredita num token dele | `MotorcycleRental/keycloak/import/moto-rental-realm.json`, `MotorcycleRental/docker-compose.yml` |
| Angular 21, TypeScript | Front-end | `web/package.json` |
| oidc-client-ts | Entrada, renovação e saída pelo provedor de identidade (OpenID Connect, com PKCE) | `web/src/app/auth/oidc-provider.ts` |
| Vitest e angular-eslint | Testes e lint do front-end | `web/angular.json`, `web/eslint.config.js` |
| Playwright 1.66.1 | Teste ponta a ponta no navegador (Chromium) | `web/e2e/package.json`, `web/e2e/playwright.config.ts` |
| nginx | Serve os arquivos do front-end, a configuração dele e os cabeçalhos de segurança | `web/nginx.conf.template` |
| Docker | Imagens da API, do worker e do simulador de pagamento, do mesmo Dockerfile, e a do front-end, todas com usuário sem privilégios | `MotorcycleRental/Dockerfile`, `web/Dockerfile` |
| Docker Compose | A API, o worker, o PostgreSQL, o pgAdmin, o RabbitMQ, o Keycloak, o simulador de pagamento, o painel de traces e métricas e o front-end locais; a API só inicia depois de o banco e o broker estarem saudáveis | `MotorcycleRental/docker-compose.yml` |

## Estrutura

```
MotorcycleRental/
├── src/
│   ├── MotorcycleRental.Domain/          entidades, objetos de valor, regras do negócio, interfaces dos repositórios
│   ├── MotorcycleRental.Application/     serviços, DTOs, validadores, interfaces dos serviços externos
│   ├── MotorcycleRental.Infrastructure/  banco, repositórios, mensageria, arquivos
│   ├── MotorcycleRental.Api/             controllers, middleware, inicialização
│   ├── MotorcycleRental.Worker/          processo sem HTTP que envia e consome os eventos
│   └── MotorcycleRental.PaymentSimulator/ simula o provedor de pagamento; não move dinheiro real
├── docs/                                 enunciado de origem, guia de cenários, diagrama do banco
├── tests/                                testes unitários e de integração
├── Dockerfile
├── docker-compose.yml
├── keycloak/                             o provedor de identidade local: pessoas de teste, papéis e banco
├── init-env.sh                           grava as senhas locais em .env
├── get-token.sh                          mostra um token de uma das pessoas de teste
├── check-ports.sh                        confere se o Compose publica as portas só na própria máquina
├── check-realm.sh                        confere o arquivo do provedor de identidade
└── smoke-test.sh
```

O front-end fica em `web/`, na raiz.

A árvore não é completa.

`Api` e `Infrastructure` dependem de `Application` e `Domain`; `Domain` não depende de nenhum outro projeto. `PaymentSimulator` não referencia nenhum e nenhum o referencia.

## Como rodar localmente

### Tudo em contêineres, com um comando

Pré-requisito: Docker com Compose.

```bash
git clone https://github.com/Algorithimo/moto-rental-platform.git
cd moto-rental-platform/MotorcycleRental
bash init-env.sh
docker compose up -d --build --wait
```

O `init-env.sh` grava o arquivo `.env`, com uma senha aleatória para cada serviço local e para cada pessoa de teste, os três segredos do simulador de pagamento, a chave do armazenamento das fotos e o token do painel de traces. O arquivo não é versionado. Se ele já existir, o script só acrescenta as senhas que faltam e deixa as outras linhas como estão: quem já tinha a pilha roda o script de novo antes do próximo `docker compose`, que sem isso para com a mensagem `run "bash init-env.sh" in this folder first`.

- Front-end: http://localhost:4200 (e não `127.0.0.1:4200`, que o navegador trata como outra origem e a API e o Keycloak recusam); entre com uma das [pessoas de teste](#token-de-uma-pessoa-de-teste)
- API: http://localhost:8080/health/ready e http://localhost:8080/swagger
- Painel do RabbitMQ: http://localhost:15672
- pgAdmin: http://localhost:5050
- Fotos da CNH: um emulador do Azure Blob Storage (Azurite) na porta 10000, que só responde a quem tem a chave do `.env`
- Traces e métricas: http://localhost:18888, com o token `TELEMETRY_DASHBOARD_TOKEN` do `.env` (veja [Traces e métricas](#traces-e-métricas))
- Console do Keycloak: http://localhost:8180/admin, usuário `admin`, senha `KEYCLOAK_ADMIN_PASSWORD` do `.env`

A pilha responde só na própria máquina: cada porta é publicada em `127.0.0.1` (`MotorcycleRental/docker-compose.yml`), e nenhuma outra máquina da rede a alcança. No Linux isso pede Docker Engine 28.0.0 ou mais novo: antes dele, máquinas do mesmo segmento de rede alcançavam portas publicadas no loopback ([documentação do Docker](https://docs.docker.com/engine/network/port-publishing/)). Uma pilha que já está de pé mantém as portas antigas até os contêineres serem recriados (`docker compose up -d`, com os mesmos serviços).

A API do Compose roda como na nuvem (ambiente Production); as migrations na partida, o Swagger e o RabbitMQ são ligados por variáveis de ambiente no `docker-compose.yml` (veja "Configuração"). Para parar e apagar os dados: `docker compose down --volumes`, que apaga juntos os entregadores e as contas do Keycloak, porque os dois ficam no mesmo PostgreSQL, e as fotos.

#### Token de uma pessoa de teste

O Keycloak sobe com duas contas de teste, inventadas: `admin@example.test`, com o papel `admin`, e `driver@example.test`, com o papel `driver` (`MotorcycleRental/keycloak/import/moto-rental-realm.json`). As senhas são aleatórias e ficam no `.env` da máquina. Na pasta `MotorcycleRental`, num shell bash (no Windows, o Git Bash):

```bash
bash get-token.sh admin --claims      # o conteúdo do token; o papel está em "roles"
TOKEN=$(bash get-token.sh driver)     # o token de acesso, que vale 5 minutos
```

Só `/health`, `/health/ready`, os planos de locação e o documento da API respondem sem token. O resto pede o cabeçalho `Authorization: Bearer <token>`, e cada operação aceita um papel: o administrador cuida das motos, lê as notificações e a fila de eventos; o entregador se cadastra, envia a foto, aluga e devolve; os dois leem as motos disponíveis, e o administrador lê qualquer entregador e qualquer locação (`MotorcycleRental/src/MotorcycleRental.Api/Security/Policies.cs`). Sem token válido a resposta é 401, e com outro papel, 403. O entregador é a pessoa do token: só enxerga e altera o que é dele, e o registro de outro responde 404, como um id que não existe (`MotorcycleRental/src/MotorcycleRental.Application/Common/Caller.cs`). Quem entrou e ainda não se cadastrou recebe 409 ao tentar alugar.

```bash
curl -H "Authorization: Bearer $(bash get-token.sh admin)" http://127.0.0.1:8080/api/admin/motorcycles
```

Na página do Swagger, aberta em http://localhost:8080/swagger (e não em `127.0.0.1`, que o Keycloak não aceita), "Authorize" leva à tela de entrada do Keycloak ou recebe um token colado.

As contas são criadas na primeira partida, e daí em diante ficam no banco: apagar o `.env` e gravar outro não muda a senha das pessoas nem a do console, e uma mudança no arquivo do realm não chega a uma pilha que já existe. Nos dois casos o caminho é `docker compose down --volumes`, que também apaga os entregadores.

O Keycloak pede perto de 600 MB de memória (o limite do contêiner é 1 GB), uma imagem de 751 MB e cerca de um minuto na primeira partida.

Para conferir se a pilha está utilizável, `bash MotorcycleRental/smoke-test.sh` (na raiz) confere que nenhuma porta do Compose é publicada fora do loopback (`MotorcycleRental/check-ports.sh`) e que o arquivo do Keycloak não traz senha nem papel a mais (`MotorcycleRental/check-realm.sh`), constrói as imagens, sobe a API, o worker, o Keycloak, o simulador de pagamento e o front-end com banco, broker e o emulador das fotos em um projeto do Compose separado, consulta `/health` e `/health/ready` sem token, confere que os quatro processos não rodam como root, que o simulador e o painel de traces não estão na rede do agente cliente, que a API e o worker enviam ao painel e funcionam sem ele, que o identificador do cadastro de uma moto está no log do worker, na linha do evento dela, recusa uma cobrança sem o segredo e aceita com ele, que a API reconhece o evento dessa cobrança na primeira tentativa e recusa um sem assinatura, pega um token de cada pessoa de teste e confere o papel nele, cadastra uma moto do ano de corte (recusada sem token e ao entregador, aceita do administrador), espera o worker gravar a notificação, envia uma foto da CNH e a lê de volta, confere a página do front-end, os cabeçalhos e os endereços da API e do Keycloak que ela recebe, que a API aceita a origem da página e nenhuma outra, e que o Keycloak conhece a página e o endereço de volta da entrada, e remove tudo. Além do Docker, o script precisa do Node na máquina (as conferências). O pipeline roda o mesmo script a cada pull request. Executado em 2026-12-30 numa cópia descartável da pilha ([a saída](docs/milestone-2/032-angular-login/evidence/smoke-red-green.txt)).

#### Simulador de pagamento

**É um simulador: nenhum dinheiro real se move, e não existe dado de cartão nem de banco.** Ele faz o papel do provedor de pagamento: recebe a cobrança de uma locação e, 2 segundos depois, envia um evento assinado que diz que ela foi paga. O contrato é o [ADR 0012](docs/adr/0012-payment-events-and-live-updates.md); o código, `MotorcycleRental/src/MotorcycleRental.PaymentSimulator`. A plataforma pede a ele a cobrança de cada devolução (veja [Cobrança da devolução](#cobrança-da-devolução)) e recebe o evento, que marca a locação como paga (veja [Confirmação do pagamento](#confirmação-do-pagamento)). Um evento que ela não aceita é enviado até 8 vezes.

São dois endereços, cada um com o seu segredo, gravado no `.env`:

| Endereço | Segredo | Para quê |
|---|---|---|
| `PUT http://localhost:8090/charges/{id da locação}` | `PAYMENT_CHARGE_SECRET` | Pedir uma cobrança |
| `GET` e `PUT http://localhost:8091/mode` | `PAYMENT_CONTROL_SECRET` | Ler e trocar o modo das entregas, num teste |

Na pasta `MotorcycleRental`, num shell bash:

```bash
set -a; . ./.env; set +a
curl -X PUT -H "Authorization: Bearer $PAYMENT_CHARGE_SECRET" -d '{"amountInCents":21000,"currency":"BRL"}' \
  http://localhost:8090/charges/00000000-0000-4000-8000-000000000001     # 201 {"simulated":true}
curl -X PUT -H "Authorization: Bearer $PAYMENT_CONTROL_SECRET" -d '{"mode":"twice"}' http://localhost:8091/mode
```

A mesma cobrança outra vez responde 200; com outro valor, 409. Um evento que não recebe 2xx é enviado de novo depois de 5, 10, 20, 40, 80, 160 e 320 segundos, e depois disso o simulador desiste até alguém pedir a mesma cobrança. O modo vale para todas as cobranças até ser trocado:

| Modo | O que faz |
|---|---|
| `normal` | Envia o evento uma vez, com a assinatura certa |
| `refuse` | Recusa a cobrança com 422 e não envia evento |
| `twice` | Envia o mesmo evento duas vezes |
| `outOfOrder` | Segura o evento de uma cobrança até sair o da seguinte (ou por 60 segundos) |
| `invalidSignature` | Assina com um segredo errado |
| `oldEvent` | Assina com a hora de uma hora atrás |

As cobranças ficam só na memória. Depois de reiniciar o simulador, a mesma cobrança responde 201 de novo e o evento dela tem o mesmo identificador; um evento que esperava nova tentativa só volta quando a cobrança é pedida outra vez, e uma cobrança recusada é esquecida.

As configurações são variáveis de ambiente (`MotorcycleRental/src/MotorcycleRental.PaymentSimulator/SimulatorSettings.cs`); com um valor errado ele não sobe e diz qual é:

| Chave | Padrão |
|---|---|
| `Webhook:Url`, para onde vai o evento | Nenhum; no Compose, `http://api:8080/api/webhooks/payments` |
| `Webhook:Secret`, com que o evento é assinado (`whsec_` e de 24 a 64 bytes em base64) | Nenhum |
| `Charges:Secret`, `Controls:Secret`; os três segredos são diferentes | Nenhum |
| `Charges:Url`, `Controls:Url` | `http://+:8080`, `http://+:8081` (dentro do contêiner) |
| `Webhook:ConfirmAfterSeconds`, `Webhook:TimeoutSeconds`, `Webhook:FirstRetrySeconds`, até 3600 | `2`, `10`, `5` |
| `Webhook:Attempts` | `8` |

### API pelo SDK, dependências no Compose

Pré-requisitos: SDK do .NET 10 (o `global.json` da raiz aceita qualquer 10.0.x), Docker com Compose e um shell bash (no Windows, o Git Bash).

```bash
git clone https://github.com/Algorithimo/moto-rental-platform.git
cd moto-rental-platform/MotorcycleRental

# Senhas locais (arquivo .env) e PostgreSQL, pgAdmin e RabbitMQ, sem o contêiner da API
bash init-env.sh
docker compose up -d --wait postgres pgadmin rabbitmq
# O provedor de identidade: a API só acredita num token dele
docker compose up -d --wait keycloak

# As credenciais não estão nos arquivos de configuração: entram por variáveis de ambiente
set -a; . ./.env; set +a
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=5432;Database=motorcycle_rental_dev;Username=postgres;Password=$POSTGRES_PASSWORD"
export Messaging__Provider=RabbitMQ RabbitMQ__HostName=127.0.0.1 RabbitMQ__UserName=admin RabbitMQ__Password="$RABBITMQ_PASSWORD"

# 127.0.0.1 e não localhost: no Windows, localhost tenta antes o ::1, onde nada responde, e cada conexão nova espera 2 s

# No ambiente Development a API aplica as migrations ao subir
cd src/MotorcycleRental.Api
dotnet run

# Em outro terminal, com as mesmas variáveis: o worker, que envia e consome os eventos e grava as notificações
cd src/MotorcycleRental.Worker
dotnet run
```

- Swagger: http://localhost:5067/swagger (porta em `MotorcycleRental/src/MotorcycleRental.Api/Properties/launchSettings.json`)
- Painel do RabbitMQ: http://localhost:15672
- pgAdmin: http://localhost:5050

Os usuários desses serviços estão em `MotorcycleRental/docker-compose.yml`; as senhas, no arquivo `MotorcycleRental/.env` que o `init-env.sh` gravou na sua máquina.

A API não fala com o broker: o cadastro de moto grava o evento no banco e responde 201 com o broker parado ou sem broker configurado. Quem envia e consome os eventos é o worker, que se recusa a subir sem `Messaging__Provider=RabbitMQ` e encerra quando não alcança o broker na partida. **Onde não há worker em execução, os eventos esperam na tabela `OutboxMessages` e nenhuma notificação aparece.** Com `RabbitMQ` na API e sem alcançá-lo, `/health/ready` ainda responde 503.

### Front-end pelo Angular CLI

Pré-requisito: Node 24 (`web/.nvmrc`). Com a API rodando pelo SDK, como acima:

```bash
# Se a pilha estiver de pé, pare antes o contêiner do front-end, que usa a mesma porta:
# (em MotorcycleRental/) docker compose stop web
cd web
npm ci
npm start          # http://localhost:4200, falando com a API em http://localhost:5067 (web/public/config.json)
npm run lint
npm test
npm run build
```

No contêiner, o endereço da API é a variável `API_URL` do serviço `web`, e o do provedor de identidade, a `OIDC_ISSUER` (`MotorcycleRental/docker-compose.yml`). O nginx entrega os dois à página em `/config.json`: uma imagem serve qualquer ambiente. Sem uma delas o contêiner não fica saudável.

### Nuvem (Azure)

Os serviços e o custo estão decididos no [ADR 0002](docs/adr/0002-azure-services-and-cost.md). Com a Azure CLI instalada e `az login` feito:

```bash
bash infra/bootstrap.sh     # grupo de recursos em North Central US e orçamento mensal com alertas por e-mail; pode rodar de novo
bash infra/teardown.sh      # apaga tudo o que o projeto tem no Azure; pede o nome do grupo para confirmar

# Identidade do pipeline: credencial federada (OIDC) para a branch main, sem chave guardada
GITHUB_REPOSITORY=dono/repositorio bash infra/github-identity.sh

# Onde a API roda: registro de imagens, identidades da API e das migrations, ambiente do Container Apps e logs; pode rodar de novo
bash infra/platform.sh

# Banco: PostgreSQL gerenciado, sem senha (entra-se com token do Microsoft Entra); pode rodar de novo
bash infra/database.sh

# Publicar: só à mão desde 2026-12-29, até a migração para o Azure ser retomada
gh workflow run deploy.yml --ref main

# Voltar para uma versão anterior: publica uma imagem que já está no registro (a tag é o commit)
gh workflow run deploy.yml --ref main -f tag=<commit completo da versão anterior>
```

O pipeline entra no Azure com um token que o GitHub assina; não existe segredo no repositório. A identidade só enxerga o grupo de recursos do projeto, e o workflow `.github/workflows/azure-login.yml` confere isso quando iniciado à mão ([docs/milestone-1/014-oidc](docs/milestone-1/014-oidc/result.md)).

O orçamento só avisa (50%, 80% e 100% de 10 dólares por mês); quem interrompe o gasto é o `teardown.sh`. Nenhum identificador de assinatura fica no repositório: os scripts usam a conta em que a CLI está. Executado em 2026-12-22 ([docs/milestone-1/013-azure-bootstrap](docs/milestone-1/013-azure-bootstrap/result.md)).

O ambiente no Azure existe e está desligado desde 2026-12-29 até a migração: hoje nada responde numa URL pública. O que segue descreve o ambiente ligado. A API roda no Azure Container Apps, de zero a uma réplica do menor tamanho, com banco gerenciado e por enquanto sem broker e sem worker (os eventos das motos cadastradas esperam no banco): `/health`, `/health/ready` e o Swagger respondem na URL pública. Depois de alguns minutos sem requisições a réplica é desligada; a primeira requisição seguinte espera a subida (27 segundos na medição de 2026-12-22). A imagem é puxada do registro com identidade gerenciada, sem senha. A publicação é iniciada à mão desde 2026-12-29 (antes, acontecia a cada merge na `main`): o workflow `deploy.yml` constrói a imagem, marca com o commit, publica e roda `infra/smoke-test-api.sh`, que falha se a revisão nova não ficar pronta ou se o `/health` dela não responder 200. Para voltar atrás, o mesmo workflow publica a imagem de um commit anterior; os commits publicados aparecem em `gh run list --workflow deploy.yml` ([docs/milestone-1/017-continuous-deploy](docs/milestone-1/017-continuous-deploy/result.md)). O banco é um PostgreSQL gerenciado que não tem senha: o servidor só aceita tokens do Microsoft Entra, a API entra com a identidade gerenciada dela (um papel que lê e grava linhas, sem poder alterar tabelas) e as migrations são aplicadas antes de cada publicação por um job que roda dentro do Azure com uma identidade só dele (`infra/migration-job.json`), que administra o banco e não tem papel em nenhum recurso; a identidade do pipeline não entra no banco, e as tabelas pertencem a um papel sem login ([docs/milestone-1/162-migration-identity](docs/milestone-1/162-migration-identity/plan.md)). O job fica dentro do Azure por causa do firewall: o do banco só admite o Azure, e um runner do GitHub pode estar fora dele, então o workflow apenas dispara o job e espera (`infra/migrate-database.sh`). O smoke test da publicação pergunta `/health/ready`, que consulta o banco ([docs/milestone-1/018-managed-postgres](docs/milestone-1/018-managed-postgres/result.md)). O `teardown.sh` apaga tudo isso junto com o grupo e leva perto de meia hora ([docs/milestone-1/016-first-deploy](docs/milestone-1/016-first-deploy/result.md)).

### Configuração

O que a API faz ao subir depende de configuração, e não do nome do ambiente (`MotorcycleRental/src/MotorcycleRental.Api/Program.cs`). Os arquivos `appsettings` não trazem credenciais; um teste confere (`MotorcycleRental/tests/MotorcycleRental.UnitTests/Application/VersionedSettingsTests.cs`).

| Chave | Valores | Padrão | Em Development |
|---|---|---|---|
| `ConnectionStrings:DefaultConnection` | Conexão do PostgreSQL | Vazio | Vazio |
| `Messaging:Provider` | `None`, `RabbitMQ`; outro valor impede a partida | `None` | `None` |
| `RabbitMQ:HostName`, `UserName`, `Password` | Usados quando o provedor é `RabbitMQ` | Vazios | Vazios |
| `Storage:Provider` | Só na API: onde ficam as fotos da CNH. `Folder`, uma pasta ao lado da API, que se perde com o contêiner; `AzureBlob`, o Azure Blob Storage ou um emulador dele; outro valor impede a partida. O Compose usa `AzureBlob` | `Folder` | `Folder` |
| `Storage:ConnectionString` | A conexão do armazenamento, obrigatória com `AzureBlob`: sem ela, ou com um texto que não se lê, a API não sobe | Vazia | Vazia |
| `Notifications:CutoffYear` | Ano das motos que geram notificação | `2024` | `2024` |
| `Business:TimeZone` | Só na API: fuso horário do negócio, em nome IANA. É dele o dia de "hoje" (início da locação, idade do entregador, ano aceito para uma moto) e o dia de uma data enviada com deslocamento (`2026-12-31T22:00:00-03:00`), qualquer que seja o fuso da máquina. Uma data terminada em `Z` não é convertida: vale o dia escrito (`2027-01-01T01:00:00Z` é 1º de janeiro, embora em Brasília ainda seja 31 de dezembro). O formato documentado é `yyyy-MM-dd`, sem essa dúvida. Um nome desconhecido impede a partida | `America/Sao_Paulo` | `America/Sao_Paulo` |
| `Outbox:PollingIntervalSeconds` | Só no worker: segundos entre duas buscas por eventos à espera; aceita fração | `1` | `1` |
| `Outbox:BatchSize` | Só no worker: quantos eventos são enviados em cada transação | `20` | `20` |
| `Outbox:MaxRetryDelaySeconds` | Só no worker: maior espera entre tentativas quando o envio falha. A espera começa no intervalo de busca e dobra a cada falha | `60` | `60` |
| `Outbox:RemoveSentAfterDays` | Só no worker: depois de quantos dias do envio um evento é apagado da tabela; maior que zero | `7` | `7` |
| `Payments:Provider` | Só no worker: a quem as cobranças são pedidas. `None`, a ninguém: elas esperam, e o worker avisa no log ao subir; `Http`, a um provedor que fala o contrato do [ADR 0012](docs/adr/0012-payment-events-and-live-updates.md); outro valor impede a partida. O Compose usa `Http`, com o simulador | `None` | `None` |
| `Payments:Url`, `Payments:Secret` | Só no worker: o endereço do provedor e o segredo com que ele reconhece a plataforma, obrigatórios com `Http`; sem um deles o worker não sobe | Vazios | Vazios |
| `Payments:PollingIntervalSeconds`, `Payments:BatchSize` | Só no worker: segundos entre duas buscas por cobranças a pedir, e quantas são pedidas ao mesmo tempo | `1`, `10` | `1`, `10` |
| `Payments:AttemptTimeoutSeconds` | Só no worker: quanto espera a resposta de um pedido | `10` | `10` |
| `Payments:FirstRetryDelaySeconds`, `Payments:MaxRetryDelaySeconds` | Só no worker: espera depois da primeira falha, que dobra a cada nova falha, e a maior espera | `5`, `300` | `5`, `300` |
| `Payments:AskAgainAfterSeconds` | Só no worker: depois de quanto tempo uma cobrança aceita é pedida de novo, enquanto a confirmação não chega | `3600` | `3600` |
| `Payments:Webhook:Secret` | Só na API: o segredo com que ela confere os eventos do provedor de pagamento, o mesmo do provedor (`whsec_` e de 24 a 64 bytes em base64). Sem ele a API sobe, avisa no log, e o endereço dos eventos não existe; com um valor em outra forma, ela não sobe | Vazio | O do `.env` |
| `Payments:Webhook:ToleranceSeconds` | Só na API: a diferença aceita entre a hora do evento e a da API, para mais e para menos, de 1 a 3600 | `300` | `300` |
| `LiveUpdates:Enabled` | Só na API: `true`, `false`. Com `false` os dois endereços do canal ao vivo não existem | `true` | `true` |
| `LiveUpdates:PollingIntervalSeconds`, `LiveUpdates:RoundTimeoutSeconds` | Só na API: segundos entre duas leituras das mudanças, feitas só enquanto há alguém conectado, e quanto cada uma pode demorar | `1`, `5` | `1`, `5` |
| `LiveUpdates:LookBackSeconds`, `LiveUpdates:RemoveAfterMinutes` | Só na API: quanto cada leitura volta atrás da anterior, para não perder o que foi gravado com atraso, e depois de quantos minutos uma mudança é apagada, tempo que precisa ser maior que o primeiro | `60`, `60` | `60`, `60` |
| `Telemetry:OtlpEndpoint` | Na API e no worker: para onde vão os traces e as métricas, um endereço `http` ou `https` que receba OTLP por HTTP. Sem ele nada é registrado nem enviado; com um valor que não é um endereço, o processo não sobe. No Compose, `http://telemetry:18890` | Vazio | Vazio |
| `Swagger:Enabled` | `true`, `false` | `false` | `true` |
| `Swagger:AuthorizationUrl`, `Swagger:TokenUrl` | Endereços do provedor de identidade que o navegador abre; com os dois, a página do Swagger oferece a tela de entrada dele. Sem eles, recebe só um token colado | Vazios | O Keycloak local |
| `Authentication:Issuer` | Emissor dos tokens em que a API acredita, comparado letra por letra. Obrigatório: sem ele a API não sobe, e não existe configuração que desligue a proteção | Vazio | `http://localhost:8180/realms/moto-rental` |
| `Authentication:MetadataAddress` | Onde a API lê o documento e as chaves do provedor, quando não é o endereço do emissor | O do emissor | O Keycloak em `127.0.0.1` |
| `Authentication:Audience`, `Authentication:RoleClaim` | Para quem o token precisa ter sido emitido, e o campo dele que traz os papéis | `moto-rental-api`, `roles` | Os mesmos |
| `Authentication:RequireHttpsMetadata` | `true`, `false`: `false` aceita ler as chaves por http, só para a máquina local | `true` | `false` |
| `Cors:AllowedOrigins` | Lista de origens de onde um navegador pode chamar a API (`Cors__AllowedOrigins__0=https://...`); as outras não recebem `Access-Control-Allow-Origin`. O navegador pode guardar por 10 minutos a resposta do preflight de uma origem permitida (`Access-Control-Max-Age`, em `MotorcycleRental/src/MotorcycleRental.Api/Program.cs`) | Vazia: nenhuma origem | `http://localhost:4200` (o front-end local, #31; no Compose, a variável `Cors__AllowedOrigins__0` do serviço `api`) |
| `RateLimit:PermitsPerMinute` | Requisições que cada endereço de cliente pode fazer numa janela de um minuto; acima disso a resposta é 429 com `Retry-After`. O endereço é o mais à direita de `X-Forwarded-For` (o que a entrada da plataforma acrescenta) ou, sem o cabeçalho, o da conexão. Dos endereços de saúde, só `/health` não conta; `/health/ready`, `/health/outbox` e `/health/charges` contam como os demais endereços. O documento da API (`/swagger/v1/swagger.json`) e cada arquivo da sua página contam como os demais endereços. O preflight de CORS (`OPTIONS` com `Origin` e `Access-Control-Request-Method`) conta no mesmo limite, em qualquer endereço, `/health` incluído. 0 ou menos desliga o limite. `RateLimit:WindowSeconds` (padrão 60) muda a janela, para os testes | `100` | `100` |
| `RequestLimits:MaxJsonBodyBytes` | Maior corpo de uma requisição, em bytes; acima disso a resposta é 413 e nada é gravado | `65536` | `65536` |
| `RequestLimits:MaxPhotoBytes` | Maior foto da CNH, em bytes; acima disso a resposta é 413 e nada é gravado | `5242880` | `5242880` |
| `Idempotency:KeyLifetimeHours` | Por quantas horas, a partir da primeira requisição, a resposta de uma `Idempotency-Key` é guardada; maior que zero | `24` | `24` |
| `Idempotency:ClaimSeconds` | Por quantos segundos uma requisição que ainda não respondeu segura a chave; depois disso a próxima com a mesma chave é executada. Maior que zero | `60` | `60` |
| `Idempotency:RemoveAfterHours` | Quantas horas depois de vencida uma chave é apagada; maior que zero, e maior que a operação mais lenta, para que a resposta dela ainda seja guardada | `24` | `24` |
| `Database:MigrateOnStartup` | `true`, `false` | `false` | `true` |
| `Database:Authentication` | `Password` (a senha vem na conexão), `ManagedIdentity` (a conexão não traz senha: cada conexão nova entra com um token do Microsoft Entra da identidade gerenciada, a de `AZURE_CLIENT_ID` quando definida); outro valor impede a partida | `Password` | `Password` |

As quatro chaves `Outbox` precisam ser maiores que zero, ou o worker não sobe (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/OutboxSetting.cs`). As seis de tempo e quantidade de `Payments` também (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Payments/PaymentSetting.cs`). As três `Idempotency` também, ou a API não sobe (`MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencySettings.cs`).

Em variável de ambiente, os dois-pontos viram dois sublinhados: `Swagger__Enabled=true`.

### Traces e métricas

Cada requisição à API deixa um trace, com os comandos SQL que executou e o tempo de cada um; cada pedido de cobrança do worker ao provedor de pagamento também deixa o seu, com a chamada dentro dele. O cadastro de uma moto é um trace só, da requisição até a gravação da notificação: ele passa pela fila de eventos do banco e pelo RabbitMQ (`MotorcycleRental/src/MotorcycleRental.Application/Outbox/EventTrace.cs`). No Compose, eles e as métricas (requisições, conexões do banco, runtime) aparecem no painel em http://localhost:18888.

O identificador do trace é um texto só: vem no cabeçalho `X-Request-ID` de toda resposta, em `traceId` nas recusas e em cada linha do log daquela requisição (`MotorcycleRental/src/MotorcycleRental.Api/Telemetry/RequestIdentifier.cs`). Para ver uma requisição:

```bash
docker compose logs api worker | grep <X-Request-ID>       # as linhas do log
# http://localhost:18888/traces/detail/<X-Request-ID>       o trace, no navegador
```

- Só sai do processo o que está numa lista de nomes (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Telemetry/OnlyAllowedNames.cs`): nem o caminho da requisição, nem a mensagem de uma exceção, nem os valores de um comando SQL.
- Os endereços de `/health`, as recusas por excesso de requisições (429) e as buscas do worker na fila não deixam trace.
- O painel guarda o que recebe enquanto está de pé. Com ele parado, os traces se perdem, e a API e o worker seguem como antes.
- Uma tentativa de enviar o evento que falhou não aparece no trace do cadastro: com o RabbitMQ parado o trace mostra só o cadastro, e o envio aparece quando dá certo. As falhas ficam na tabela de eventos (tentativas e último erro) e no log do worker, com o identificador do trace.
- Para seguir uma locação ou uma moto pelo id dela, `bash MotorcycleRental/follow.sh <id>` lista os traces na ordem do tempo, com o endereço de cada um no painel. Os passos, os limites e as métricas básicas estão em [docs/follow-a-rental.md](docs/follow-a-rental.md).

## O que a API faz

As regras de negócio, numeradas e com arquivo e linha, estão em [docs/process.md](docs/process.md). Resumo:

**Motos (administrador)** — `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Admin/MotorcyclesController.cs`
- Cadastra moto com identificador, ano, modelo e placa. A placa pode ser enviada em minúsculas ou com espaços em volta e é guardada em maiúsculas. A placa é única (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/MotorcycleConfiguration.cs`); o identificador não é.
- Lista as motos, em páginas, com filtro por placa; altera a placa; remove a moto que não tem locações.
- O cadastro grava a moto e o evento dela na mesma transação (`MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs`). Um processo próprio (o worker, `MotorcycleRental/src/MotorcycleRental.Worker`) envia o evento ao RabbitMQ, lê da fila e o entrega à regra da aplicação (`MotorcycleRental/src/MotorcycleRental.Application/Notifications/MotorcycleCreatedHandler.cs`), que grava na tabela `MotorcycleEvents` os eventos de motos do ano de corte: 2024, ou o valor da configuração `Notifications:CutoffYear`. O mesmo evento entregue duas vezes é gravado uma vez.

**Entregadores** — `MotorcycleRental/src/MotorcycleRental.Api/Controllers/Driver/DriversController.cs`
- Cadastra com identificador, nome, CNPJ, data de nascimento, número e tipo da CNH (A, B ou AB). Identificador, CNPJ e número da CNH são únicos (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/DriverConfiguration.cs`). Idade mínima de 18 anos.
- Recebe a foto da CNH em PNG, BMP ou JPEG, de até 5 MB, e confere o conteúdo além do nome (`MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/LicencePhotoFormats.cs`). Na pilha do Compose ela fica num emulador do Azure Blob Storage, sem acesso público (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Storage/BlobStorageService.cs`). Uma foto nova remove a anterior; de duas enviadas no mesmo instante, uma é gravada e a outra recebe 409 (`MotorcycleRental/src/MotorcycleRental.Application/Services/DriverService.cs`).
- Devolve a foto ao próprio entregador e ao administrador, no endereço que vem no cadastro (`cnhImageUrl`).

**Locações** — `MotorcycleRental/src/MotorcycleRental.Api/Controllers/RentalsController.cs`
- Planos de 7, 15, 30, 45 e 50 dias, a R$ 30, 28, 22, 20 e 18 por dia (`MotorcycleRental/src/MotorcycleRental.Domain/Pricing/RentalPlanCatalog.cs`).
- Só aluga quem tem CNH do tipo A ou AB (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs`).
- Só aluga quem já enviou a foto da CNH: sem ela, a locação recebe 409 ("The photo of your driving licence was not received. Send it before renting") e nada é gravado (`MotorcycleRental/src/MotorcycleRental.Domain/Entities/Driver.cs`). O cadastro diz em `cnhImageReceived` se a foto foi recebida.
- A locação começa no dia seguinte ao da criação, contado no fuso do negócio (`Business:TimeZone`, Brasília); o cliente não escolhe a data.
- Simula e processa a devolução. Antes do previsto: multa de 20% (plano de 7 dias) ou 40% (plano de 15 dias) sobre as diárias não usadas. Uma devolução no próprio dia do início cobra uma diária, e a multa, quando o plano tem, incide sobre as restantes. Depois do previsto: R$ 50 por dia adicional. Uma data de devolução anterior ao início é recusada. A devolução também recusa uma data anterior ao dia em que é registrada, contado em Brasília, e uma data posterior ao fim previsto, a não ser que seja o próprio dia do registro: a locação já atrasada só aceita a data de hoje. A moto entregue num dia e registrada no seguinte é cobrada pelo dia seguinte. A simulação aceita qualquer data a partir do início, menos uma tão distante que o valor passe do maior que uma locação guarda, recusada com 400.
- A devolução grava junto a cobrança do valor final, e a resposta dela não espera o provedor de pagamento (`MotorcycleRental/src/MotorcycleRental.Application/Services/RentalService.cs`).

### O que diverge do enunciado

A tabela de divergências de [docs/process.md](docs/process.md) diz, para cada item, a issue que o corrigiu. Nenhuma continua com issue aberta; a que resta, o status de locação cancelada, nunca foi requisito.

## Evento de moto cadastrada

```mermaid
graph LR
    A[Cadastro da moto] -->|mesma transação| B[(Motorcycles e OutboxMessages)]
    B --> C[Worker: despachante]
    C --> D[RabbitMQ]
    D --> E[Worker: consumidor]
    E --> F[Grava em MotorcycleEvents se o ano for o de corte]
```

Exchange `motorcycle.events`, fila `motorcycle.created.2024`, chave `motorcycle.created` (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQOptions.cs`). A moto e o evento são gravados juntos ou nenhum é gravado. O despachante (`MotorcycleRental/src/MotorcycleRental.Application/Outbox/OutboxDispatcher.cs`) envia os eventos à espera na ordem do cadastro e só marca um como enviado quando o broker confirma que ele está numa fila (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQPublisher.cs`).

- Se o envio falha, o evento guarda o número de tentativas e o último erro, é tentado de novo sem limite de vezes, e os que vêm depois dele esperam.
- Um worker que cai depois de enviar e antes de marcar envia o mesmo evento outra vez, com o mesmo identificador; o consumidor descarta a repetição.
- O consumidor trata um evento de cada vez; os outros esperam na fila (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/MotorcycleEventConsumer.cs`).
- Se o tratamento falha por algo que pode passar, como o banco fora do ar, o evento volta para a fila e é tentado de novo sem limite de vezes, com uma espera que dobra de 1 a 60 segundos (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/EventFailure.cs`). Um evento que não pode ser tratado vai para a fila `motorcycle.failed.dlq` depois de três tentativas; nada lê essa fila.
- Com mais de um worker, um envia de cada vez (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/OutboxRepository.cs`).
- Um evento enviado é apagado 7 dias depois (`Outbox:RemoveSentAfterDays`) pelo worker, ao subir e depois a cada hora (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/SentEventsRemovalService.cs`); um evento à espera nunca é apagado. No ambiente publicado ainda não há worker (#23): nenhum evento é enviado, e nenhum há para apagar.

### Quanto o outbox está atrasado

`GET /health/outbox` é respondido pela API (`MotorcycleRental/src/MotorcycleRental.Api/Health/OutboxStateEndpoint.cs`), então funciona também com o worker parado:

```json
{ "waiting": 3, "oldestAgeSeconds": 5400, "oldestAttempts": 0 }
```

- `waiting`: quantos eventos ainda não foram enviados.
- `oldestAgeSeconds`: há quantos segundos o primeiro da fila espera, em segundos inteiros. Como ele segura os demais, é o atraso da fila. 0 quando nada espera.
- `oldestAttempts`: quantas vezes o envio dele foi tentado.

Como ler:

| Valores | O que indicam |
|---|---|
| Antigo e com 0 tentativas | Ninguém está tentando enviar: não há worker em execução |
| Antigo e com muitas tentativas | O worker tenta e falha: o broker não responde, ou esse evento não pode ser enviado (o motivo está em `LastError` da linha e no log do worker) |
| Muitos à espera e recentes | Um lote sendo enviado |

O despachante grava o que fez no fim de cada rodada: durante uma rodada longa (broker que não responde), os eventos já enviados ainda contam e a tentativa em curso não aparece. A resposta não traz conteúdo, identificador nem texto de erro de evento, e não há alerta nem limite definido. O worker também registra no log, a cada rodada em que há evento à espera, a idade e as tentativas do mais antigo.

A decisão e as alternativas do outbox estão no [ADR 0008](docs/adr/0008-transactional-outbox.md). Quanto um evento demora do cadastro até a notificação, numa carga pequena e local, está em [docs/outbox-baseline.md](docs/outbox-baseline.md) (em inglês), para comparar com uma mudança futura.

## Cobrança da devolução

A devolução grava, na mesma transação, a cobrança do valor final na tabela `Payments`: uma por locação, em centavos. O worker (`MotorcycleRental/src/MotorcycleRental.Application/Payments/ChargeRequester.cs`) pede cada uma ao provedor de pagamento, que hoje é o [simulador](#simulador-de-pagamento): nenhum dinheiro real se move. A cobrança tem o identificador da locação, então pedir de novo é pedir a mesma.

- Se o provedor não responde, ou responde um erro, a cobrança guarda as tentativas e o último erro e é pedida de novo, sem limite de vezes, com uma espera que dobra de 5 segundos a 5 minutos. As outras cobranças e as notificações das motos não esperam por ela.
- Se ele recusa de vez (422), a cobrança fica `Refused` e não é pedida de novo. A locação continua concluída, e o entregador pode alugar outra vez.
- Aceita não quer dizer paga: enquanto a confirmação não chega, a mesma cobrança é pedida de novo a cada hora.
- Uma locação devolvida antes da #320 não tem cobrança.

`GET /health/charges`, só para o administrador (`MotorcycleRental/src/MotorcycleRental.Api/Health/ChargeStateEndpoint.cs`), mostra como elas estão:

```json
{ "waiting": 1, "oldestAgeSeconds": 24, "mostAttempts": 3, "refused": 0, "unconfirmed": 2, "oldestUnconfirmedAgeSeconds": 5400 }
```

`waiting` conta as que o provedor nunca aceitou. Antigas e com 0 tentativas: não há worker em execução, ou ele não tem provedor (`Payments:Provider`). Com muitas tentativas: o provedor não responde ou recusa o segredo, e o motivo está em `LastError` da linha e no log do worker. `refused` são as recusadas de vez. `unconfirmed` conta as que o provedor aceitou e ninguém confirmou, e `oldestUnconfirmedAgeSeconds` há quantos segundos a mais antiga delas foi aceita pela primeira vez. Logo depois de uma devolução há sempre alguma por instantes; uma idade de horas quer dizer que as confirmações não chegam ou são recusadas. Não há alerta.

### Confirmação do pagamento

O provedor avisa que a locação foi paga por um evento assinado, em `POST /api/webhooks/payments` (`MotorcycleRental/src/MotorcycleRental.Api/Webhooks/PaymentWebhookEndpoint.cs`). O contrato (cabeçalhos, assinatura e corpo) é o do [ADR 0012](docs/adr/0012-payment-events-and-live-updates.md). O endereço não pede token: quem prova de quem é o evento é a assinatura, conferida sobre os bytes recebidos antes de ler o corpo.

| O que chega | Resposta | O que muda |
|---|---|---|
| Assinatura certa, hora a no máximo 5 minutos, valor igual ao cobrado | 204 | A cobrança passa a `Paid`, com o identificador do evento |
| O mesmo evento de novo, dois ao mesmo tempo, ou outro evento de uma locação já paga | 204 | Nada: ela é paga uma vez só (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/PaymentRepository.cs`) |
| Assinatura errada, ou hora fora da tolerância | 400 | Nada; o log diz qual das duas, a resposta não |
| Locação sem cobrança, corpo que não se lê ou outro tipo de evento | 204, para o provedor parar de enviar | Nada |
| Outro valor ou outra moeda | 204 | Nada: a locação continua à espera, e o log tem um erro com os dois valores |
| Banco fora do ar | 500, e o provedor envia de novo | Nada, ou o pagamento uma vez só |

A locação diz como está o pagamento dela em `paymentStatus`: `Waiting`, `Paid`, `Refused`, ou `null` quando não há cobrança (ativa, ou devolvida antes da #320). A resposta de uma devolução repetida com a mesma `Idempotency-Key` é a primeira, então pode dizer `Waiting` de uma locação já paga; a leitura da locação diz o estado de agora.

Se a API e o provedor tiverem segredos diferentes, ou relógios a mais de 5 minutos, toda confirmação é recusada e a locação continua `Waiting`. O `/health/charges` conta essas cobranças em `unconfirmed`; o motivo só o log diz.

### Atualizações ao vivo

Quem está conectado é avisado do que mudou, por WebSocket (SignalR), em um endereço para cada papel (`MotorcycleRental/src/MotorcycleRental.Api/LiveUpdates/LiveEndpoints.cs`). As telas ainda não o escutam (etapa 2 da #70): leem o estado de novo a cada 5 s.

| Endereço | Aviso | Quando | Quem recebe |
|---|---|---|---|
| `/api/live/driver` | `paymentChanged`, `{ "rentalId", "status" }` | A cobrança foi paga, ou recusada de vez | Só o entregador da locação, em todas as páginas que tem abertas |
| `/api/live/driver` | `availabilityChanged`, `{ "motorcycleId", "available" }` | Uma moto foi alugada ou devolvida | Todos os entregadores |
| `/api/live/administrator` | `notificationAdded`, `{ "notificationId" }` | Uma notificação foi gravada | Todos os administradores |

Um aviso é só uma dica: leva identificadores, pode chegar duas vezes ou se perder, e o estado é lido da API. As mudanças são gravadas por gatilhos do banco, no mesmo comando do fato, e cada instância da API as lê uma vez por segundo enquanto há alguém conectado a ela.

O token vai no endereço (`?access_token=`), porque o navegador não põe cabeçalho em um WebSocket; só nesses dois endereços ele vale ali, e não aparece no log. Sem token válido a resposta é 401; com o outro papel, ou de uma página fora de `Cors:AllowedOrigins`, 403; o que não é WebSocket, 400 ou 405. A conexão é encerrada quando o token vence.

## Novas tentativas

`MotorcycleRental/src/MotorcycleRental.Infrastructure/Services/RetryService.cs` é um laço escrito à mão: até 3 tentativas, com 1 segundo de espera entre elas, só para uma falha que pode passar (tempo esgotado, conexão perdida com o banco), reconhecida por `MotorcycleRental/src/MotorcycleRental.Infrastructure/Services/TransientFailures.cs`. A recusa de uma regra de negócio ou do domínio é respondida na primeira tentativa. É usado nas operações de moto (`MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs`), e não nas de entregador e de locação. Nenhuma biblioteca de resiliência é usada.

## Endpoints

| Método | Endpoint | O que faz |
|---|---|---|
| GET | `/api/admin/notifications` | Notificações gravadas, da mais nova para a mais antiga (`page`, `pageSize` até 100) |
| GET | `/api/admin/motorcycles` | Lista motos, em páginas (filtro opcional por placa) |
| GET | `/api/admin/motorcycles/{id}` | Busca moto |
| POST | `/api/admin/motorcycles` | Cadastra moto |
| PUT | `/api/admin/motorcycles/{id}/plate` | Altera a placa |
| DELETE | `/api/admin/motorcycles/{id}` | Remove moto |
| GET | `/api/drivers/{id}` | Busca entregador |
| GET | `/api/drivers/by-identifier/{identifier}` | Busca entregador pelo identificador |
| GET | `/api/drivers/me` | O cadastro de quem entrou; 404 se a pessoa ainda não se cadastrou |
| POST | `/api/drivers` | Cadastra quem entrou como entregador, uma vez; o identificador é criado pela plataforma |
| POST | `/api/drivers/{id}/cnh-image` | Envia a foto da CNH |
| GET | `/api/drivers/{id}/cnh-image` | A foto da CNH, a própria imagem; 404 se não houver |
| GET | `/api/motorcycles/available` | Motos sem locação ativa, em páginas |
| GET | `/api/rentals/plans` | Planos: dias, diária, total, multa da devolução antecipada, valor do dia extra e as datas de uma locação feita hoje |
| GET | `/api/rentals/{id}` | Busca locação |
| GET | `/api/rentals/driver/{driverId}` | Locações de um entregador, da mais nova para a mais antiga, em páginas |
| POST | `/api/rentals` | Cria uma locação de quem entrou |
| POST | `/api/rentals/{id}/simulate-return` | Simula a devolução |
| POST | `/api/rentals/{id}/return` | Processa a devolução |
| POST | `/api/webhooks/payments` | Recebe o evento assinado do provedor de pagamento; só existe com `Payments:Webhook:Secret`. Não está no Swagger |
| GET | `/api/live/driver`, `/api/live/administrator` | O canal ao vivo de cada papel, só por WebSocket. Não está no Swagger |
| GET | `/health` | Responde se o processo está de pé; não confere banco nem broker |
| GET | `/health/ready` | 200 quando o banco aceita conexão e, se houver broker configurado, ele também; 503 caso contrário; 429 acima do limite de requisições do endereço |
| GET | `/health/outbox` | Atraso do outbox: eventos à espera, há quantos segundos o mais antigo da fila espera e quantas vezes foi tentado; 503 quando o banco não responde; 429 acima do limite de requisições do endereço. Não entra no `/health/ready` |
| GET | `/health/charges` | Cobranças que o provedor ainda não aceitou, há quantos segundos a mais antiga espera, o maior número de tentativas entre elas, quantas foram recusadas de vez, quantas foram aceitas e não confirmadas e há quantos segundos a mais antiga destas foi aceita; 503 e 429 como em `/health/outbox`. Não entra no `/health/ready` |

As listas de motos, de motos disponíveis e de locações de um entregador, e a de notificações, respondem uma página em `data`: `items`, `page`, `pageSize` e `total` (o da lista inteira). Sem parâmetros vem a primeira página, com 20 itens; `pageSize` vai até 100; uma página depois do fim vem vazia, com o total; página ou tamanho fora do intervalo recebe 400 com o campo.

Toda rota pede um token do provedor de identidade, com o papel que a operação aceita, menos `/api/rentals/plans`, `/health` e `/health/ready` (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/AuthorizationMatrixTests.cs`).

### Tempo de resposta

Toda resposta da API traz o cabeçalho `Server-Timing: app;dur=<milissegundos>`, o tempo que a requisição passou na aplicação até a resposta começar (`MotorcycleRental/src/MotorcycleRental.Api/Middleware/RequestLoggingMiddleware.cs`); o documento da API (`/swagger/v1/swagger.json`) e a sua página também o trazem. O workflow `.github/workflows/response-time.yml`, disparado à mão, mede por esse cabeçalho o percentil 95 de cada endpoint do caminho principal da API publicada e falha acima de 100 ms; como rodar está em [perf/README.md](perf/README.md), e a decisão, no [ADR 0010](docs/adr/0010-response-time-measurement.md). Cada execução deixa motos, entregadores e locações marcados com `perf-` no banco.

### Respostas e erros

Uma resposta de sucesso tem o envelope `success`, `data`, `message` e `errors` (`MotorcycleRental/src/MotorcycleRental.Application/DTOs/Common/ApiResponse.cs`). Toda recusa tem um só formato, *problem details* (RFC 9457, `application/problem+json`), escrito por uma classe (`MotorcycleRental/src/MotorcycleRental.Api/Errors/ErrorAnswer.cs`); a decisão está no [ADR 0007](docs/adr/0007-error-shape-and-status-codes.md).

| Status | Quando |
|---|---|
| 200 | Consulta, alteração, simulação e devolução |
| 201 | Cadastro de moto, de entregador e de locação, com o endereço do registro em `Location` (`MotorcycleRental/src/MotorcycleRental.Api/Controllers/BaseController.cs`) |
| 400 | Erro no pedido. `errors` traz cada campo errado e o que é aceito, todos na mesma resposta (`MotorcycleRental/src/MotorcycleRental.Api/Requests/RequestBodyFormatter.cs`) |
| 404, 405, 415 | Registro ou endereço que não existe, método ou tipo de conteúdo não aceito |
| 409 | O pedido está certo e uma regra de negócio o recusa; o motivo está em `detail`. Também quando a primeira requisição com a mesma `Idempotency-Key` ainda está em andamento, com `Retry-After` |
| 422 | A `Idempotency-Key` já foi usada com outro corpo (`MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs`) |
| 413, 429 | Corpo grande demais, requisições demais (`MotorcycleRental/src/MotorcycleRental.Api/Limits`) |
| 500 | O sistema não conseguiu fazer; o texto da exceção só aparece em `Development` |

```json
{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "name": ["Name is required"],
    "cnhType": ["Must be one of: A, B, AB"],
    "birthDate": ["Must be a date in the format yyyy-MM-dd, for example 2026-12-31"]
  },
  "traceId": "..."
}
```

Um teste percorre todos os endpoints e confere o formato (`MotorcycleRental/tests/MotorcycleRental.IntegrationTests/EveryEndpointTests.cs`). `/health` e `/health/ready` respondem em texto; `/health/outbox` e `/health/charges` respondem um JSON sem o envelope.

### Repetir uma requisição sem repetir o efeito

`POST /api/rentals` e `POST /api/rentals/{id}/return` aceitam o cabeçalho opcional `Idempotency-Key`: um valor criado pelo cliente, novo para cada operação, de 1 a 255 caracteres. Se a resposta se perde, o cliente envia a mesma requisição com a mesma chave e recebe a primeira resposta, byte a byte, com `Idempotency-Replayed: true`; a operação não é aplicada de novo (`MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs`).

- Uma recusa (4xx) também é repetida: depois de corrigir a causa, use uma chave nova. Uma resposta 5xx não é guardada, e a mesma chave executa de novo.
- Mesma chave com outro corpo: 422. Mesma chave enquanto a primeira ainda está em andamento: 409 com `Retry-After`. Chave malformada: 400.
- A chave vale para uma pessoa, um método e um endereço: duas pessoas com a mesma chave não veem a resposta uma da outra.
- A resposta fica 24 horas na tabela `IdempotencyKeys`; as linhas vencidas não valem mais e são apagadas 24 horas depois de vencidas (`Idempotency:RemoveAfterHours`) pela própria API, localmente e no ambiente publicado, depois de responder a uma requisição que usou uma chave nova; sem requisições com chave nova, as últimas vencidas ficam (`MotorcycleRental/src/MotorcycleRental.Api/Idempotency/IdempotencyMiddleware.cs`). Quem decide qual requisição é a primeira é um índice único do banco (`MotorcycleRental/src/MotorcycleRental.Infrastructure/Idempotency/IdempotencyStore.cs`), porque a API pode ter mais de uma réplica.

Sem o cabeçalho nada muda. Outro endpoint passa a aceitar a chave com o atributo `[Idempotent]` na action. As opções e os custos estão no [ADR 0009](docs/adr/0009-idempotency-key.md).

### Exemplos

```json
POST /api/admin/motorcycles
{
  "identifier": "MOTO-2024-001",
  "year": 2024,
  "model": "Honda CG 160",
  "plate": "ABC1D23"
}
```

A placa segue o formato `ABC1234` ou `ABC1D23`, aceito também em minúsculas ou com espaços em volta, e é guardada em maiúsculas (`MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/Plate.cs`).

```json
POST /api/drivers
{
  "name": "Nome de Exemplo",
  "cnpj": "12345678000195",
  "birthDate": "1990-05-15",
  "cnhNumber": "12345678901",
  "cnhType": "A"
}
```

```json
POST /api/rentals
{
  "motorcycleId": "00000000-0000-0000-0000-000000000000",
  "plan": "Days7"
}
```

Os campos são os dos registros em `MotorcycleRental/src/MotorcycleRental.Application/DTOs`. Um caminho do cadastro à devolução, com a resposta de cada requisição, está em [MotorcycleRental/docs/Guia_API.md](MotorcycleRental/docs/Guia_API.md).

## Modelo de dados

![Modelo do banco](MotorcycleRental/docs/database_model_diagram.svg)

Sete tabelas: `Motorcycles`, `Drivers`, `Rentals`, `Payments` (a cobrança de cada devolução e a sua confirmação), `MotorcycleEvents`, `OutboxMessages` (os eventos à espera de envio e os já enviados) e `IdempotencyKeys` (as chaves das requisições e a primeira resposta de cada uma). `Payments`, as duas últimas e a coluna `Subject` de `Drivers` (a pessoa do provedor de identidade) ainda não estão na imagem. Índices e restrições estão nas configurações em `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations`, e o esquema nas migrations em `MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Migrations`.

## Comandos

```bash
# Na raiz do repositório
dotnet build MotorcycleRental/MotorcycleRental.sln
dotnet test MotorcycleRental/MotorcycleRental.sln                      # precisa do Docker em execução
dotnet test MotorcycleRental/tests/MotorcycleRental.UnitTests          # unitários e de arquitetura, sem Docker

# Em MotorcycleRental/
docker compose up -d --build --wait    # a API, o worker, o simulador de pagamento, o front-end e as dependências
docker compose down

# Em web/: o front-end
npm ci && npm run lint && npm test && npm run build

# Na raiz: teste de fumaça da imagem
bash MotorcycleRental/smoke-test.sh

# Na raiz: teste ponta a ponta, com a pilha de desenvolvimento parada (os nomes e as portas são os mesmos)
(cd web/e2e && npm ci && npx playwright install --only-shell chromium)
bash MotorcycleRental/end-to-end.sh
```
