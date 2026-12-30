# Guia de estudo: o que o projeto já ensina

Escrito em 29/12/2026. Quase todos os documentos estão em inglês; os dois de arquitetura estão em português. Leia pelo GitHub, onde os desenhos aparecem prontos.

Os documentos gerais continuam em `docs/`, porque outras páginas apontam para eles; aqui ficam os links. Os links de código abrem a versão 5da33cb, a que foi lida, para a linha não mudar de lugar.

A ordem do que falta fazer está nas raias, em `docs/roadmap.html`. O GitHub mostra só o código dessa página: abra o arquivo no navegador, a partir da sua cópia do projeto. A [prévia das raias](raias-previa.html), desta pasta, ficou como registro: é anterior ao adiamento do Redis.

## 1. Por que ir do simples ao complexo

Cada peça nova resolve um problema e cria outro. Quem coloca a peça antes de ver o problema paga o custo sem saber o que ganhou. O ciclo que o projeto usa, quando segue bem o método, é este:

1. Fazer o mais simples que funciona.
2. Provocar a falha ou medir o limite, e guardar o resultado.
3. Escolher a menor mudança que resolve.
4. Medir de novo e anotar o custo que a mudança trouxe.

O melhor exemplo está nas etapas 1 a 3 da tabela da seção 3: a correção de uma falha deixou o sistema lento, e só a medição mostrou isso.

## 2. O que ler, nesta ordem

| # | Documento | O que você aprende |
|---|---|---|
| 1 | [Processos do negócio](../process.md) | O que o sistema faz hoje, com quatro desenhos em raias e as regras |
| 2 | [Revisão da arquitetura](../architecture-review.md) | As camadas do código, o que está publicado e quem acessa o quê |
| 2b | [Visão geral da arquitetura](../architecture.md), em inglês | O conjunto: as partes, o ambiente local, as tabelas, os endpoints e por que cada parte existe |
| 3 | [Princípios da arquitetura, ADR 0005](../adr/0005-architecture-principles.md) | Por que as regras de negócio não dependem de banco nem de fila. ADR é o registro de uma decisão, com as opções descartadas |
| 4 | [Requisitos](../requirements-specification.md) | A diferença entre o que o sistema faz (34 requisitos funcionais) e com que qualidade (16 não funcionais) |
| 5 | [Concorrência, ADR 0006](../adr/0006-concurrency.md) | O que acontece quando 12 pedidos chegam juntos |
| 6 | [Trava de linha, ADR 0011](../adr/0011-motorcycle-row-lock.md) | Transação, isolamento e o preço de uma trava |
| 7 | [Tempo da criação do aluguel, #192](../milestone-1/192-rental-creation-time/result.md) | Como descobrir para onde vai o tempo de um pedido |
| 8 | [Eventos sem perda, ADR 0008](../adr/0008-transactional-outbox.md) | Como gravar no banco e avisar outro processo sem perder o aviso |
| 9 | [Medição dos eventos](../outbox-baseline.md) | Quanto custa essa solução, em milissegundos |
| 10 | [Pedido repetido, ADR 0009](../adr/0009-idempotency-key.md) | Como responder duas vezes sem alugar duas vezes |
| 11 | [Arquitetura alvo](../architecture-target.md) | Como o ambiente publicado deve ficar na Milestone 5. **Leia com a seção 6 ao lado** |
| 12 | [Issues da Milestone 2](../milestone-2/README.md) e `docs/roadmap.html` | O que vem por aí. A ordem que vale é a das raias |
| 13 | [Provedor de identidade, ADR 0003](../adr/0003-identity-provider.md) | Login do simples ao complexo: senha, token assinado, OpenID Connect, e como o papel chega à API |
| 14 | [Pagamento e avisos ao vivo, ADR 0012](../adr/0012-payment-events-and-live-updates.md) | Do simples ao complexo: pedido repetido sem cobrar duas vezes, webhook assinado e por que a tela é avisada por SignalR. O provedor de pagamento é um simulador |

Se tiver pouco tempo, leia 2, 5, 6 e 7. Eles cobrem a parte mais forte do projeto para a sua lista.

## 3. As evoluções e a limitação que justificou cada uma

| Etapa | Como era | A prova do limite | O que mudou | O custo novo |
|---|---|---|---|---|
| 1. [Concorrência](../issues/064-concurrency/result.md) | O código conferia se a moto estava livre e depois gravava | [12 pedidos juntos geraram 12 aluguéis da mesma moto](../issues/064-concurrency/evidence/01-defect-reproduced.txt) | O banco passou a recusar o segundo: índice único e versão da linha | O pedido que perde só descobre ao gravar |
| 2. [Placa e aluguel ao mesmo tempo](../milestone-1/188-plate-change-race/result.md) | A placa podia mudar enquanto a moto era alugada, porque a regra envolve duas tabelas | [Teste que falhou no código antigo](../milestone-1/188-plate-change-race/evidence/02-red.txt) | Trava na linha da moto | Criar um aluguel foi de 3 para 7 viagens ao banco |
| 3. [Velocidade](../milestone-1/192-rental-creation-time/result.md) | Com 7 viagens, criar um aluguel levou 174,3 ms. A meta é 100 ms | [Contagem das viagens](../milestone-1/192-rental-creation-time/evidence/01-where-the-time-goes-main.txt), cada uma de uns 14 ms na nuvem | A trava saiu da criação do aluguel: 2 viagens, 85,7 ms e depois 42,4 ms | A proteção passou a depender da chave estrangeira |
| 4. [Eventos sem perda](../milestone-1/056-outbox/result.md) | A moto era salva e o aviso era enviado depois | [Com a fila fora do ar, a API dava erro 500 e a moto ficava salva](../milestone-1/022-worker/result.md) | Moto e aviso são gravados juntos, e outro processo envia (padrão *outbox*) | O aviso demora cerca de meio segundo e pode chegar repetido |
| 5. [Pedido repetido](../milestone-1/073-idempotency-key/result.md) | Se a resposta se perdia, repetir o pedido dava "já tem aluguel ativo" | Testes com o pedido repetido, inclusive 12 cópias juntas | Uma chave identifica o pedido e devolve a primeira resposta | Dois comandos a mais no banco |
| 6. [Banco fora do ar](../milestone-1/211-queue-wait/result.md) | Depois de três tentativas, um aviso bom ia para uma fila que ninguém lê | [De quatro avisos, só um ou dois eram guardados](../milestone-1/211-queue-wait/evidence/01-red.txt) | O aviso espera na fila até o banco voltar | Um aviso parado segura os seguintes |

Os tempos da etapa 3 são o percentil 95: de cada 100 pedidos, 95 levam esse tempo ou menos. São de 30 pedidos por rodada, com um usuário só, na API publicada. Eles variam com o tempo que o processo está ligado.

**Um caso em que o projeto disse não.** Havia uma opção mais sofisticada para achar os eventos, chamada *change data capture* (ler o diário interno do banco). Ela ficou de fora porque [nenhuma medida mostrou que o jeito simples não basta](../adr/0008-transactional-outbox.md), e o documento lista os sinais que mudariam a decisão.

## 4. Onde falta a prova

| Evolução | Situação | O que faltaria medir |
|---|---|---|
| Redis, que guarda respostas prontas na memória ([39](https://github.com/Algorithimo/moto-rental-platform/issues/39)) | Adiada, porque [a medida](../milestone-2/039-redis-cache/measurement.md) não mostrou a necessidade. Com 300 motos, a lista de disponíveis cumpre a meta de 100 ms. Com 100 mil, ela falha, mas um índice e um total mais simples deixaram as consultas cerca de 13 vezes mais rápidas, sem cache | O tempo da API depois do índice e do total simples ([312](https://github.com/Algorithimo/moto-rental-platform/issues/312)). O Redis volta se a meta falhar mesmo assim |
| Kubernetes, que administra vários contêineres ([48](https://github.com/Algorithimo/moto-rental-platform/issues/48)) | Prevista. O motivo escrito é aprender a ferramenta | Um limite do Docker Compose. Como estudo é válido; como necessidade, não está provado |
| Atualização ao vivo das telas ([69](https://github.com/Algorithimo/moto-rental-platform/issues/69)) | Prevista. O problema está descrito, sem medida | Quantas vezes alguém tenta alugar uma moto que acabou de sair |
| Rastros ([41](https://github.com/Algorithimo/moto-rental-platform/issues/41)) | Prevista, com prova indireta: na #192 foi preciso [escrever um programa](../milestone-1/192-rental-creation-time/measure.mjs) só para ver para onde ia o tempo | Repetir aquela análise usando o rastro |
| Listas em páginas ([#207](../milestone-1/207-list-pages/result.md)) | Feita. O teste provou que a lista trazia tudo; o ganho de tempo não foi medido | O tempo com a tabela cheia, antes e depois |
| Processo separado para os eventos ([#22](../milestone-1/022-worker/result.md)) | Feita. O motivo é de projeto: a API desliga quando ninguém usa, e quem lê a fila não pode depender dela. A separação foi testada, a necessidade não foi medida | Os dois juntos e separados, sob carga |

O único teste que procurou um limite foi o das listas de motos, com até 50 clientes e 100 mil motos. No resto (a [medição dos eventos](../outbox-baseline.md) usa uma carga pequena), não sabemos quantos pedidos por segundo o sistema aguenta. **O Redis não se justificou agora, e isso também é aprendizado.**

## 5. A sua lista, tema por tema

**Visto**: há código e documento. **Em parte**: aparece, mas não cobre o tema. **Previsto**: há issue. **Não está**: não aparece, então estude por fora.

### Rede

| Tema | Situação | Onde |
|---|---|---|
| Cliente-servidor | Visto | Desenho 2 da [revisão da arquitetura](../architecture-review.md). O front-end chega na [31](https://github.com/Algorithimo/moto-rental-platform/issues/31) |
| TLS e certificados (a proteção do HTTPS) | Em parte, só na nuvem | A API publicada [não aceita HTTP](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/infra/api.json#L63), e a conexão com o banco [confere o certificado](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/infra/api.json#L100). Localmente é HTTP, e o Azure está desligado desde 29/12/2026. Não achei issue para TLS local |

### Processadores, concorrência e paralelismo

| Tema | Situação | Onde |
|---|---|---|
| Como o processador funciona | Não está | O mais perto é um efeito: com 1/4 de CPU, a API [demora minutos para atingir seu ritmo](../milestone-1/192-rental-creation-time/result.md) |
| Concorrência (várias tarefas em andamento) | Visto, é o ponto forte | [ADR 0006](../adr/0006-concurrency.md) e os [testes com 12 pedidos juntos](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/tests/MotorcycleRental.IntegrationTests/ConcurrencyTests.cs#L46) |
| Paralelismo (tarefas no mesmo instante) | Em parte | API e worker rodam em paralelo, mas o envio de eventos é [um por vez de propósito](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/OutboxRepository.cs#L53), para manter a ordem |
| Processos e threads | Em parte | Dois processos: a [API](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Api/Program.cs) e o [worker](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Worker/Program.cs). As threads ficam por conta do .NET |
| Context switching (o processador trocar de tarefa) | Não está | Nada mede isso |
| Síncrono e assíncrono | Visto | Dentro do código, com `async/await` ([exemplo](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/RentalRepository.cs#L33)). Entre processos, pela fila ([ADR 0008](../adr/0008-transactional-outbox.md)) |
| Bloqueante e não bloqueante | Visto no código | O teste de conexão com a fila [bloqueia](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Infrastructure/Messaging/RabbitMQConnectionProbe.cs#L19) e por isso roda em outra thread; as consultas ao banco não bloqueiam |
| CPU bound e I/O bound (gastar cálculo ou gastar espera) | Visto, com medida | Criar um aluguel é I/O bound: na nuvem, 7 viagens de 14 ms são 98 ms só de espera, contra uns [5 ms fora do banco](../milestone-1/192-rental-creation-time/result.md) |

### Transações e ACID

| Tema | Situação | Onde |
|---|---|---|
| Atomicidade (tudo ou nada) | Visto | [Moto e evento no mesmo commit](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Application/Services/MotorcycleService.cs#L90) |
| Consistência (as regras sempre valem) | Visto | [Um aluguel ativo por moto](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Infrastructure/Data/Configurations/RentalConfiguration.cs#L103), garantido pelo banco |
| Isolamento (uma transação não atrapalha a outra) | Visto | [ADR 0011](../adr/0011-motorcycle-row-lock.md) |
| Durabilidade (o que foi gravado fica) | Em parte | Vem do PostgreSQL. O projeto só provou que [os dados ficam quando a API reinicia](../milestone-1/018-managed-postgres/result.md) |
| Commit e rollback | Visto | [Transação aberta e confirmada à mão](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Infrastructure/Repositories/MotorcycleRepository.cs#L73). Um erro antes do commit desfaz tudo |
| Autocommit (cada comando se confirma sozinho) | Visto, discreto | Criar o aluguel é um comando só, sem transação aberta à mão ([final do ADR 0011](../adr/0011-motorcycle-row-lock.md)) |
| Níveis de isolamento | Em parte | Usa *Read Committed*, em que cada comando vê o que já foi confirmado. *Serializable*, o mais rígido, foi comparado e recusado no ADR 0011. *Repeatable Read* não aparece |

### Escalabilidade e balanceamento

| Tema | Situação | Onde |
|---|---|---|
| Vertical (máquina maior) | Não está | O tamanho é [fixo em 1/4 de CPU](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/infra/api.json#L78). Na nuvem, ninguém mediu com outro |
| Horizontal (mais cópias) | Em parte | As regras no banco e a chave de repetição foram pensadas para várias cópias, mas a API roda com [no máximo uma](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/infra/api.json#L130). A [69](https://github.com/Algorithimo/moto-rental-platform/issues/69) prevê mais de uma |
| Elasticidade e autoscaling (crescer e encolher sozinho) | Em parte | Só entre zero e uma cópia. [Voltar do zero levou 27 segundos](../milestone-1/016-first-deploy/result.md) na primeira medida e 46,4 na última |
| Load balancer de camada 4 e 7 (divide por conexão ou lendo o HTTP) | Não está | O Azure põe uma entrada HTTP na frente da API, mas com uma cópia não há o que dividir |
| Algoritmos de balanceamento | Não está | Nem previsto |

**Uma limitação boa para estudar aqui.** O limite de 100 pedidos por minuto é contado [na memória de cada processo](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Api/Limits/RateLimiting.cs#L17). Com duas cópias da API, cada uma contaria separado, e o limite real chegaria perto do dobro. É minha leitura do código; ninguém testou.

### System design e arquitetura

| Tema | Situação | Onde |
|---|---|---|
| Requisitos funcionais e não funcionais | Visto | [Requisitos](../requirements-specification.md). O NFR-16, de 100 ms, foi medido |
| Tomada de decisão | Visto | [Lista das decisões](../adr/README.md). Boa para treinar entrevista: cada uma tem opções e custos |
| Padrões arquiteturais | Visto | Camadas com dependência para dentro, [cobradas por teste](../adr/0005-architecture-principles.md); outbox; repositório |

### Microsserviços

| Tema | Situação | Onde |
|---|---|---|
| Microsserviços | Não está | O sistema é um monólito em camadas com um segundo processo. API e worker usam o mesmo código e o mesmo banco |
| Coreografia (cada serviço reage a eventos, sem chefe) | Em parte | "Moto criada" gera uma reação em outro processo, mas dentro do mesmo sistema |
| Orquestração (um serviço central comanda os passos) | Não está | |
| Saga (vários passos em bancos diferentes, com desfazer) | Não está | Não há dois bancos a coordenar. O pagamento simulado ([66](https://github.com/Algorithimo/moto-rental-platform/issues/66) a [68](https://github.com/Algorithimo/moto-rental-platform/issues/68)) é o mais perto, e não foi planejado como saga. O outbox costuma ser uma peça das sagas |
| Strangler Fig (trocar um sistema antigo aos poucos) | Não está | Não há sistema antigo sendo substituído |
| Domain-Driven Design (código com o desenho do negócio) | Em parte | Tem as peças menores: [entidades com regras](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Domain/Entities/Rental.cs) e [objetos de valor](https://github.com/Algorithimo/moto-rental-platform/blob/5da33cb/MotorcycleRental/src/MotorcycleRental.Domain/ValueObjects/Plate.cs). Não tem a divisão em contextos, que é a que orienta a separação em microsserviços |

Isso não é defeito. Pela sua própria regra, separar em microsserviços exigiria uma limitação provada, e hoje não há nenhuma.

## 6. Onde os documentos estão atrasados

Situação em 29/12/2026. As decisões desse dia (tudo local primeiro, Azure só no fim) ainda não entraram em todos eles:

- **[Arquitetura alvo](../architecture-target.md)**: desenha o ambiente publicado, que só vem na Milestone 5. A Milestone 2 termina no seu computador: RabbitMQ no lugar do Service Bus, uma imitação local do armazenamento de arquivos para as fotos e Keycloak em contêiner, como mostra a [visão geral](../architecture.md). O Redis do desenho foi adiado.
- **[Revisão da arquitetura](../architecture-review.md)**: descreve a API e o banco no Azure. Eles existem, mas estão parados desde 29/12/2026.
- **ADR 0008, 0009 e 0011**: o começo é a decisão original, e as mudanças estão no fim. Leia até o final.
