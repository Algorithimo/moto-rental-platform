# Guia da API - Motorcycle Rental

Para quem chama a API pela primeira vez: um caminho que funciona, do cadastro da moto à devolução, com o que a API responde a cada requisição. A lista de campos, limites e status de cada endpoint está no documento da API (Swagger, ligado por `Swagger:Enabled`), e as regras das recusas, no [README](../../README.md#respostas-e-erros).

As requisições e respostas abaixo foram enviadas e comparadas em 2026-12-30, na ordem do guia, com o banco vazio (`docs/milestone-1/281-pages-match-code/`). Com o Docker Compose a API responde em `http://127.0.0.1:8080`.

| Marca | Significa |
|---|---|
| `{motoId}`, `{entregadorId}`, `{locacaoId}` e parecidas | Um id de uma resposta anterior |
| `{inicio}`, `{inicio+5}` | Um dia contado a partir do primeiro dia da locação, `yyyy-MM-dd` |
| `"..."` | O campo existe e o valor muda a cada execução |

## Quem chama

A API pergunta quem chama, por um token do provedor de identidade, no cabeçalho `Authorization: Bearer <token>`. Sem token, só respondem os planos de locação, `/health`, `/health/ready` e o documento da API. Com a pilha local no ar, um token das pessoas de teste vem de:

```bash
bash MotorcycleRental/get-token.sh admin     # administrador
bash MotorcycleRental/get-token.sh driver    # entregador
```

O token vale cinco minutos; depois, peça outro. As requisições de `/api/admin` levam o do administrador (`{tokenDoAdministrador}`) e as outras, o do entregador (`{tokenDoEntregador}`): o cabeçalho é sempre o mesmo e só aparece nos exemplos desta seção. Que papel cada operação aceita está no documento da API.

```http
GET /api/admin/motorcycles
Authorization: Bearer {tokenDoAdministrador}
```

```http
HTTP 200

{"success": true, "data": {"items": [], "page": 1, "pageSize": 20, "total": 0}, "message": null, "errors": []}
```

Um token que não vale (vencido, por exemplo; a resposta é a mesma sem token) e o papel errado:

```http
GET /api/admin/motorcycles
Authorization: Bearer token-que-nao-vale
```

```http
HTTP 401
WWW-Authenticate: Bearer

{
  "title": "Unauthorized",
  "status": 401,
  "detail": "Sign in to do this. If you had signed in, sign in again: your session may have ended.",
  "traceId": "..."
}
```

```http
GET /api/admin/motorcycles
Authorization: Bearer {tokenDoEntregador}
```

```http
HTTP 403

{
  "title": "Forbidden",
  "status": 403,
  "detail": "Your account is not allowed to do this. Use an account with the right role.",
  "traceId": "..."
}
```

## Motos (administrador)

### Cadastro

O evento da moto cadastrada é guardado na mesma gravação que a moto. O worker o envia ao RabbitMQ, o lê e, se a moto é do ano de corte (2024 por padrão), grava uma notificação.

```http
POST /api/admin/motorcycles
Content-Type: application/json

{"identifier": "MOTO-2024-001", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234"}
```

```http
HTTP 201

{"success": true, "data": {"id": "{motoId}", "identifier": "MOTO-2024-001", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234", "createdAt": "...", "updatedAt": "..."}, "message": "Motorcycle created successfully", "errors": []}
```

```http
POST /api/admin/motorcycles
Content-Type: application/json

{"identifier": "MOTO-2023-001", "year": 2023, "model": "Yamaha Factor", "plate": "DEF2345"}
```

```http
HTTP 201

{"success": true, "data": {"id": "{outraMotoId}", "identifier": "MOTO-2023-001", "year": 2023, "model": "Yamaha Factor", "plate": "DEF2345", "createdAt": "...", "updatedAt": "..."}, "message": "Motorcycle created successfully", "errors": []}
```

```http
POST /api/admin/motorcycles
Content-Type: application/json

{"identifier": "MOTO-2023-002", "year": 2023, "model": "Honda Biz", "plate": "GHI3456"}
```

```http
HTTP 201

{"success": true, "data": {"id": "{terceiraMotoId}", "identifier": "MOTO-2023-002", "year": 2023, "model": "Honda Biz", "plate": "GHI3456", "createdAt": "...", "updatedAt": "..."}, "message": "Motorcycle created successfully", "errors": []}
```

Placa repetida e placa fora do formato. Um pedido sem um campo obrigatório é recusado com 400, e `errors` diz cada um.

```http
POST /api/admin/motorcycles
Content-Type: application/json

{"identifier": "MOTO-X", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "Plate already exists",
  "traceId": "..."
}
```

```http
POST /api/admin/motorcycles
Content-Type: application/json

{"identifier": "MOTO-X", "year": 2024, "model": "Honda CG 160", "plate": "INVALID"}
```

```http
HTTP 400

{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "plate": [
      "Plate must be in format ABC1234 or ABC1D23"
    ]
  },
  "traceId": "..."
}
```

### Consulta

As listas respondem uma página (sem parâmetros, a primeira, com 20 itens; `pageSize` vai até 100). As motos vêm na ordem das placas; as disponíveis, na ordem dos modelos e depois das placas. `total` é o da lista inteira, com o filtro.

```http
GET /api/admin/motorcycles
```

```http
HTTP 200

{"success": true, "data": {"items": [{"id": "{motoId}", "identifier": "MOTO-2024-001", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234", "createdAt": "...", "updatedAt": "..."}, {"id": "{outraMotoId}", "identifier": "MOTO-2023-001", "year": 2023, "model": "Yamaha Factor", "plate": "DEF2345", "createdAt": "...", "updatedAt": "..."}, {"id": "{terceiraMotoId}", "identifier": "MOTO-2023-002", "year": 2023, "model": "Honda Biz", "plate": "GHI3456", "createdAt": "...", "updatedAt": "..."}], "page": 1, "pageSize": 20, "total": 3}, "message": null, "errors": []}
```

```http
GET /api/admin/motorcycles?plate=ABC
```

```http
HTTP 200

{"success": true, "data": {"items": [{"id": "{motoId}", "identifier": "MOTO-2024-001", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234", "createdAt": "...", "updatedAt": "..."}], "page": 1, "pageSize": 20, "total": 1}, "message": null, "errors": []}
```

```http
GET /api/admin/motorcycles?page=2&pageSize=2
```

```http
HTTP 200

{"success": true, "data": {"items": [{"id": "{terceiraMotoId}", "identifier": "MOTO-2023-002", "year": 2023, "model": "Honda Biz", "plate": "GHI3456", "createdAt": "...", "updatedAt": "..."}], "page": 2, "pageSize": 2, "total": 3}, "message": null, "errors": []}
```

```http
GET /api/admin/motorcycles?page=0&pageSize=101
```

```http
HTTP 400

{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "page": [
      "Page must be at least 1"
    ],
    "pageSize": [
      "Page size must be between 1 and 100"
    ]
  },
  "traceId": "..."
}
```

```http
GET /api/admin/motorcycles/{motoId}
```

```http
HTTP 200

{"success": true, "data": {"id": "{motoId}", "identifier": "MOTO-2024-001", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234", "createdAt": "...", "updatedAt": "..."}, "message": null, "errors": []}
```

### Notificações

Só a moto de 2024 aparece, pouco depois do cadastro (é o worker que grava).

```http
GET /api/admin/notifications
```

```http
HTTP 200

{"success": true, "data": {"items": [{"id": "...", "motorcycleId": "{motoId}", "year": 2024, "storedAt": "...", "identifier": "MOTO-2024-001", "model": "Honda CG 160", "plate": "ABC1234"}], "page": 1, "pageSize": 20, "total": 1}, "message": null, "errors": []}
```

### Alteração da placa

```http
PUT /api/admin/motorcycles/{outraMotoId}/plate
Content-Type: application/json

{"plate": "JKL4567"}
```

```http
HTTP 200

{"success": true, "data": {"id": "{outraMotoId}", "identifier": "MOTO-2023-001", "year": 2023, "model": "Yamaha Factor", "plate": "JKL4567", "createdAt": "...", "updatedAt": "..."}, "message": "Plate updated successfully", "errors": []}
```

```http
PUT /api/admin/motorcycles/{outraMotoId}/plate
Content-Type: application/json

{"plate": "ABC1234"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "Plate already exists",
  "traceId": "..."
}
```

## Entregadores

### Cadastro

Quem se cadastra é a pessoa que entrou, uma vez só. O código do entregador, `identifier`, é feito pela plataforma; um que for enviado é ignorado. `cnhType` é `"A"`, `"B"` ou `"AB"`; um número é recusado.

Antes do cadastro, a pessoa ainda não é um entregador:

```http
GET /api/drivers/me
```

```http
HTTP 404

{
  "title": "Not Found",
  "status": 404,
  "detail": "Driver not found",
  "traceId": "..."
}
```

```http
POST /api/drivers
Content-Type: application/json

{"name": "João Silva", "cnpj": "12345678000195", "birthDate": "1990-05-15", "cnhNumber": "12345678901", "cnhType": "A"}
```

```http
HTTP 201

{"success": true, "data": {"id": "{entregadorId}", "identifier": "{entregadorId}", "name": "João Silva", "cnpj": "12345678000195", "birthDate": "1990-05-15T00:00:00", "cnhNumber": "12345678901", "cnhType": "A", "cnhImageUrl": null, "cnhImageReceived": false, "createdAt": "...", "updatedAt": "..."}, "message": "Driver created successfully", "errors": []}
```

Um segundo cadastro da mesma pessoa, com quaisquer dados:

```http
POST /api/drivers
Content-Type: application/json

{"name": "João Silva", "cnpj": "98765432000198", "birthDate": "1990-05-15", "cnhNumber": "10987654321", "cnhType": "B"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "You are already registered as a driver",
  "traceId": "..."
}
```

O CNPJ ou a CNH de outro entregador também são recusados com 409: `CNPJ already exists` e `CNH already exists`. A pilha local tem uma pessoa de teste entregadora, por isso o guia não os mostra.

Sem a foto da CNH, o entregador não aluga. `cnhImageReceived` diz se ela foi recebida; enquanto for `false`, a locação é recusada:

```http
POST /api/rentals
Content-Type: application/json

{"motorcycleId": "{motoId}", "plan": "Days7"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "The photo of your driving licence was not received. Send it before renting",
  "traceId": "..."
}
```

### Foto da CNH

PNG, BMP ou JPEG de até 5 MB, no campo `file`. O formato é conferido pela extensão do nome e pelo conteúdo, e os dois têm de dizer o mesmo. O servidor dá o nome ao arquivo e o guarda no armazenamento configurado (`Storage:Provider`: na pilha local, o emulador do Azure Blob Storage). Uma foto nova toma o lugar da anterior. `file=<nome>` abaixo indica o arquivo enviado.

```http
POST /api/drivers/{entregadorId}/cnh-image
Content-Type: multipart/form-data

file=cnh.png
```

```http
HTTP 200

{"success": true, "data": {"id": "{entregadorId}", "identifier": "{entregadorId}", "name": "João Silva", "cnpj": "12345678000195", "birthDate": "1990-05-15T00:00:00", "cnhNumber": "12345678901", "cnhType": "A", "cnhImageUrl": "/api/drivers/{entregadorId}/cnh-image", "cnhImageReceived": true, "createdAt": "...", "updatedAt": "..."}, "message": "CNH image updated successfully", "errors": []}
```

```http
POST /api/drivers/{entregadorId}/cnh-image
Content-Type: multipart/form-data

file=cnh.gif
```

```http
HTTP 400

{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "file": [
      "Invalid image format. Only PNG, BMP and JPEG are allowed"
    ]
  },
  "traceId": "..."
}
```

```http
POST /api/drivers/{entregadorId}/cnh-image
Content-Type: multipart/form-data

outro=valor
```

```http
HTTP 400

{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "file": [
      "File is required"
    ]
  },
  "traceId": "..."
}
```

```http
POST /api/drivers/invalid-id/cnh-image
Content-Type: multipart/form-data

file=cnh.png
```

```http
HTTP 400

{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "id": [
      "Must be an id in the format 3fa85f64-5717-4562-b3fc-2c963f66afa6"
    ]
  },
  "traceId": "..."
}
```

```http
POST /api/drivers/00000000-0000-0000-0000-000000000000/cnh-image
Content-Type: multipart/form-data

file=cnh.png
```

```http
HTTP 404

{
  "title": "Not Found",
  "status": 404,
  "detail": "Driver not found",
  "traceId": "..."
}
```

O endereço de `cnhImageUrl` é desta API e devolve a foto, com o mesmo login. Só o próprio entregador e o administrador a leem; sem foto, a resposta é 404 com `No photo of this driver is stored`.

```http
GET /api/drivers/{entregadorId}/cnh-image
```

```http
HTTP 200
Content-Type: image/png
```

### Consulta

Um entregador só alcança o próprio registro e as próprias locações. O id de outro recebe a mesma resposta de um id que não existe. O administrador consulta os de qualquer um, e não envia foto, não aluga e não devolve por ninguém. Quem entrou encontra o próprio registro sem saber o id:

```http
GET /api/drivers/me
```

```http
HTTP 200

{"success": true, "data": {"id": "{entregadorId}", "identifier": "{entregadorId}", "name": "João Silva", "cnpj": "12345678000195", "birthDate": "1990-05-15T00:00:00", "cnhNumber": "12345678901", "cnhType": "A", "cnhImageUrl": "/api/drivers/{entregadorId}/cnh-image", "cnhImageReceived": true, "createdAt": "...", "updatedAt": "..."}, "message": null, "errors": []}
```

```http
GET /api/drivers/{entregadorId}
```

```http
HTTP 200

{"success": true, "data": {"id": "{entregadorId}", "identifier": "{entregadorId}", "name": "João Silva", "cnpj": "12345678000195", "birthDate": "1990-05-15T00:00:00", "cnhNumber": "12345678901", "cnhType": "A", "cnhImageUrl": "/api/drivers/{entregadorId}/cnh-image", "cnhImageReceived": true, "createdAt": "...", "updatedAt": "..."}, "message": null, "errors": []}
```

```http
GET /api/drivers/by-identifier/{entregadorId}
```

```http
HTTP 200

{"success": true, "data": {"id": "{entregadorId}", "identifier": "{entregadorId}", "name": "João Silva", "cnpj": "12345678000195", "birthDate": "1990-05-15T00:00:00", "cnhNumber": "12345678901", "cnhType": "A", "cnhImageUrl": "/api/drivers/{entregadorId}/cnh-image", "cnhImageReceived": true, "createdAt": "...", "updatedAt": "..."}, "message": null, "errors": []}
```

## Locação

### Planos e motos disponíveis

Os preços de cada plano são os que a API responde aqui. `startDate` e `expectedEndDate` são as datas de uma locação feita hoje, contadas no fuso do negócio (`Business:TimeZone`, Brasília). Em toda resposta com uma locação, `motorcycleModel` e `motorcyclePlate` são os que a moto tem agora.

```http
GET /api/rentals/plans
```

```http
HTTP 200

{"success": true, "data": [{"plan": "Days7", "days": 7, "dailyRate": 30, "totalAmount": 210, "earlyReturnPenaltyPercent": 20, "extraDayCharge": 50, "startDate": "{inicio}T00:00:00", "expectedEndDate": "{inicio+7}T00:00:00"}, {"plan": "Days15", "days": 15, "dailyRate": 28, "totalAmount": 420, "earlyReturnPenaltyPercent": 40, "extraDayCharge": 50, "startDate": "{inicio}T00:00:00", "expectedEndDate": "{inicio+15}T00:00:00"}, {"plan": "Days30", "days": 30, "dailyRate": 22, "totalAmount": 660, "earlyReturnPenaltyPercent": 0, "extraDayCharge": 50, "startDate": "{inicio}T00:00:00", "expectedEndDate": "{inicio+30}T00:00:00"}, {"plan": "Days45", "days": 45, "dailyRate": 20, "totalAmount": 900, "earlyReturnPenaltyPercent": 0, "extraDayCharge": 50, "startDate": "{inicio}T00:00:00", "expectedEndDate": "{inicio+45}T00:00:00"}, {"plan": "Days50", "days": 50, "dailyRate": 18, "totalAmount": 900, "earlyReturnPenaltyPercent": 0, "extraDayCharge": 50, "startDate": "{inicio}T00:00:00", "expectedEndDate": "{inicio+50}T00:00:00"}], "message": null, "errors": []}
```

```http
GET /api/motorcycles/available?page=1&pageSize=20
```

```http
HTTP 200

{"success": true, "data": {"items": [{"id": "{terceiraMotoId}", "identifier": "MOTO-2023-002", "year": 2023, "model": "Honda Biz", "plate": "GHI3456", "createdAt": "...", "updatedAt": "..."}, {"id": "{motoId}", "identifier": "MOTO-2024-001", "year": 2024, "model": "Honda CG 160", "plate": "ABC1234", "createdAt": "...", "updatedAt": "..."}, {"id": "{outraMotoId}", "identifier": "MOTO-2023-001", "year": 2023, "model": "Yamaha Factor", "plate": "JKL4567", "createdAt": "...", "updatedAt": "..."}], "page": 1, "pageSize": 20, "total": 3}, "message": null, "errors": []}
```

### Criação

A locação é de quem entrou: o pedido não diz o entregador, e um `driverId` enviado é ignorado. Quem ainda não se cadastrou recebe 409, `Register as a driver before renting`. A foto da CNH é obrigatória: sem ela, a resposta é 409, como mostrado em [Entregadores](#entregadores). O pedido também não tem data: a locação começa no dia seguinte ao do registro, no fuso do negócio (`Business:TimeZone`, Brasília). `plan` é `"Days7"`, `"Days15"`, `"Days30"`, `"Days45"` ou `"Days50"`; um número é recusado.

O cabeçalho opcional `Idempotency-Key`, um valor novo para cada operação, permite reenviar sem repetir o efeito; a devolução também o aceita. As regras estão no [README](../../README.md#repetir-uma-requisição-sem-repetir-o-efeito).

```http
POST /api/rentals
Content-Type: application/json
Idempotency-Key: 8e03978e-40d5-43e8-bc93-6894a57f9324

{"motorcycleId": "{motoId}", "plan": "Days7"}
```

```http
HTTP 201

{"success": true, "data": {"id": "{locacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": null, "expectedEndDate": "{inicio+7}T00:00:00", "dailyRate": 30, "totalAmount": 210, "finalAmount": null, "paymentStatus": null, "plan": "Days7", "status": "Active", "returnDate": null, "penaltyAmount": null, "additionalAmount": null, "createdAt": "...", "updatedAt": "..."}, "message": "Rental created successfully", "errors": []}
```

O mesmo pedido, com a mesma chave, recebe a primeira resposta, sem segunda locação. A mesma chave com outro corpo é recusada.

```http
POST /api/rentals
Content-Type: application/json
Idempotency-Key: 8e03978e-40d5-43e8-bc93-6894a57f9324

{"motorcycleId": "{motoId}", "plan": "Days7"}
```

```http
HTTP 201
Idempotency-Replayed: true

{"success": true, "data": {"id": "{locacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": null, "expectedEndDate": "{inicio+7}T00:00:00", "dailyRate": 30, "totalAmount": 210, "finalAmount": null, "paymentStatus": null, "plan": "Days7", "status": "Active", "returnDate": null, "penaltyAmount": null, "additionalAmount": null, "createdAt": "...", "updatedAt": "..."}, "message": "Rental created successfully", "errors": []}
```

```http
POST /api/rentals
Content-Type: application/json
Idempotency-Key: 8e03978e-40d5-43e8-bc93-6894a57f9324

{"motorcycleId": "{motoId}", "plan": "Days15"}
```

```http
HTTP 422

{
  "title": "Unprocessable Entity",
  "status": 422,
  "detail": "This Idempotency-Key was already used with another request. Use a new key for a new request",
  "traceId": "..."
}
```

Entregador que já tem locação ativa:

```http
POST /api/rentals
Content-Type: application/json

{"motorcycleId": "{outraMotoId}", "plan": "Days7"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "Driver already has an active rental",
  "traceId": "..."
}
```

Outras duas recusas pedem outro entregador, e também respondem 409: com CNH só B, `Driver cannot rent. Only drivers with CNH type A or AB are allowed`; com a moto já alugada, `Motorcycle is not available`.

### Simulação de devolução

No dia previsto, 2 dias antes (multa de 20% das diárias não usadas, no plano de 7 dias) e 3 dias depois (R$ 50 por dia):

```http
POST /api/rentals/{locacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+7}"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+7}T00:00:00", "totalDays": 7, "dailyRate": 30, "baseAmount": 210, "penaltyAmount": 0, "additionalAmount": 0, "finalAmount": 210, "message": "Return on expected date. No additional charges."}, "message": null, "errors": []}
```

```http
POST /api/rentals/{locacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+5}"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+5}T00:00:00", "totalDays": 5, "dailyRate": 30, "baseAmount": 150, "penaltyAmount": 12, "additionalAmount": 0, "finalAmount": 162, "message": "Early return detected. A penalty of R$ 12.00 will be applied."}, "message": null, "errors": []}
```

```http
POST /api/rentals/{locacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+10}"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+10}T00:00:00", "totalDays": 10, "dailyRate": 30, "baseAmount": 210, "penaltyAmount": 0, "additionalAmount": 150, "finalAmount": 360, "message": "Late return detected. An additional fee of R$ 150.00 will be applied."}, "message": null, "errors": []}
```

### Como a data enviada é lida

Envie só o dia, `yyyy-MM-dd`. Se vier com hora, vale para `returnDate` e para `birthDate`:

| Enviado | Dia considerado |
|---|---|
| `2027-01-01` ou `2027-01-01T22:00:00` | O dia escrito, 1º de janeiro |
| `2027-01-01T22:00:00-03:00` (com deslocamento) | O dia daquele momento no fuso do negócio (Brasília): 1º de janeiro |
| `2027-01-02T01:00:00Z` (terminada em `Z`) | O dia escrito, 2 de janeiro, sem conversão, embora em Brasília ainda seja dia 1º |

De `birthDate` e `returnDate` vale só o dia, e as respostas o trazem sem hora e sem `Z`. As três formas, na simulação:

```http
POST /api/rentals/{locacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+5}T22:00:00"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+5}T00:00:00", "totalDays": 5, "dailyRate": 30, "baseAmount": 150, "penaltyAmount": 12, "additionalAmount": 0, "finalAmount": 162, "message": "Early return detected. A penalty of R$ 12.00 will be applied."}, "message": null, "errors": []}
```

```http
POST /api/rentals/{locacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+5}T22:00:00-03:00"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+5}T00:00:00", "totalDays": 5, "dailyRate": 30, "baseAmount": 150, "penaltyAmount": 12, "additionalAmount": 0, "finalAmount": 162, "message": "Early return detected. A penalty of R$ 12.00 will be applied."}, "message": null, "errors": []}
```

```http
POST /api/rentals/{locacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+5}T01:00:00Z"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+5}T00:00:00", "totalDays": 5, "dailyRate": 30, "baseAmount": 150, "penaltyAmount": 12, "additionalAmount": 0, "finalAmount": 162, "message": "Early return detected. A penalty of R$ 12.00 will be applied."}, "message": null, "errors": []}
```

### Moto alugada

A placa de uma moto com locação ativa não muda, e uma moto com locações não é removida.

```http
PUT /api/admin/motorcycles/{motoId}/plate
Content-Type: application/json

{"plate": "MNO5678"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "Cannot update plate while motorcycle has active rentals",
  "traceId": "..."
}
```

```http
DELETE /api/admin/motorcycles/{motoId}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "Motorcycle cannot be deleted because it has rental records",
  "traceId": "..."
}
```

### Devolução

A data vai do que for mais tarde, o início ou hoje, até o fim previsto; depois do fim previsto, só a data de hoje. A moto volta a ficar disponível.

```http
POST /api/rentals/{locacaoId}/return
Content-Type: application/json

{"returnDate": "{inicio+5}"}
```

```http
HTTP 200

{"success": true, "data": {"id": "{locacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": "{inicio+5}T00:00:00", "expectedEndDate": "{inicio+7}T00:00:00", "dailyRate": 30, "totalAmount": 210, "finalAmount": 162, "paymentStatus": "Waiting", "plan": "Days7", "status": "Completed", "returnDate": "{inicio+5}T00:00:00", "penaltyAmount": 12, "additionalAmount": 0, "createdAt": "...", "updatedAt": "..."}, "message": "Rental returned successfully", "errors": []}
```

```http
POST /api/rentals/{locacaoId}/return
Content-Type: application/json

{"returnDate": "{inicio+5}"}
```

```http
HTTP 409

{
  "title": "Conflict",
  "status": 409,
  "detail": "Rental is not active",
  "traceId": "..."
}
```

```http
POST /api/rentals/invalid-id/return
Content-Type: application/json

{"returnDate": "{inicio+5}"}
```

```http
HTTP 400

{
  "title": "Bad Request",
  "status": 400,
  "errors": {
    "id": [
      "Must be an id in the format 3fa85f64-5717-4562-b3fc-2c963f66afa6"
    ]
  },
  "traceId": "..."
}
```

```http
POST /api/rentals/00000000-0000-0000-0000-000000000000/return
Content-Type: application/json

{"returnDate": "{inicio+5}"}
```

```http
HTTP 404

{
  "title": "Not Found",
  "status": 404,
  "detail": "Rental not found",
  "traceId": "..."
}
```

### Plano de 15 dias

Devolver 5 dias antes: multa de 40% sobre as diárias não usadas.

```http
POST /api/rentals
Content-Type: application/json

{"motorcycleId": "{motoId}", "plan": "Days15"}
```

```http
HTTP 201

{"success": true, "data": {"id": "{segundaLocacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": null, "expectedEndDate": "{inicio+15}T00:00:00", "dailyRate": 28, "totalAmount": 420, "finalAmount": null, "paymentStatus": null, "plan": "Days15", "status": "Active", "returnDate": null, "penaltyAmount": null, "additionalAmount": null, "createdAt": "...", "updatedAt": "..."}, "message": "Rental created successfully", "errors": []}
```

```http
POST /api/rentals/{segundaLocacaoId}/simulate-return
Content-Type: application/json

{"returnDate": "{inicio+10}"}
```

```http
HTTP 200

{"success": true, "data": {"returnDate": "{inicio+10}T00:00:00", "totalDays": 10, "dailyRate": 28, "baseAmount": 280, "penaltyAmount": 56, "additionalAmount": 0, "finalAmount": 336, "message": "Early return detected. A penalty of R$ 56.00 will be applied."}, "message": null, "errors": []}
```

### Consultas de locação

As locações de um entregador vêm da mais nova para a mais antiga.

```http
GET /api/rentals/{segundaLocacaoId}
```

```http
HTTP 200

{"success": true, "data": {"id": "{segundaLocacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": null, "expectedEndDate": "{inicio+15}T00:00:00", "dailyRate": 28, "totalAmount": 420, "finalAmount": null, "paymentStatus": null, "plan": "Days15", "status": "Active", "returnDate": null, "penaltyAmount": null, "additionalAmount": null, "createdAt": "...", "updatedAt": "..."}, "message": null, "errors": []}
```

```http
GET /api/rentals/driver/{entregadorId}?page=1&pageSize=20
```

```http
HTTP 200

{"success": true, "data": {"items": [{"id": "{segundaLocacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": null, "expectedEndDate": "{inicio+15}T00:00:00", "dailyRate": 28, "totalAmount": 420, "finalAmount": null, "paymentStatus": null, "plan": "Days15", "status": "Active", "returnDate": null, "penaltyAmount": null, "additionalAmount": null, "createdAt": "...", "updatedAt": "..."}, {"id": "{locacaoId}", "driverId": "{entregadorId}", "motorcycleId": "{motoId}", "motorcycleModel": "Honda CG 160", "motorcyclePlate": "ABC1234", "startDate": "{inicio}T00:00:00", "endDate": "{inicio+5}T00:00:00", "expectedEndDate": "{inicio+7}T00:00:00", "dailyRate": 30, "totalAmount": 210, "finalAmount": 162, "paymentStatus": "Waiting", "plan": "Days7", "status": "Completed", "returnDate": "{inicio+5}T00:00:00", "penaltyAmount": 12, "additionalAmount": 0, "createdAt": "...", "updatedAt": "..."}], "page": 1, "pageSize": 20, "total": 2}, "message": null, "errors": []}
```

```http
GET /api/rentals/driver/00000000-0000-0000-0000-000000000000
```

```http
HTTP 404

{
  "title": "Not Found",
  "status": 404,
  "detail": "Driver not found",
  "traceId": "..."
}
```

## Remoção de moto sem locações

```http
DELETE /api/admin/motorcycles/{outraMotoId}
```

```http
HTTP 200

{"success": true, "data": true, "message": "Motorcycle deleted successfully", "errors": []}
```

## Falha passageira do banco

Uma falha que passa é tentada de novo, até três tentativas; o log da API tem um aviso por nova tentativa: `Attempt 1 of 3 failed for a passing reason; trying again`. Com o banco parado, a alteração da placa responde 500:

```bash
docker compose stop postgres
```

<!-- run: stop-database -->

```http
PUT /api/admin/motorcycles/{terceiraMotoId}/plate
Content-Type: application/json

{"plate": "PQR6789"}
```

```http
HTTP 500

{
  "title": "Internal Server Error",
  "status": 500,
  "detail": "An error occurred while processing your request",
  "traceId": "..."
}
```

<!-- run: expect-log 2 "failed for a passing reason" -->

Com o banco de volta, o mesmo pedido é aceito:

```bash
docker compose start postgres
```

<!-- run: start-database -->

```http
PUT /api/admin/motorcycles/{terceiraMotoId}/plate
Content-Type: application/json

{"plate": "PQR6789"}
```

```http
HTTP 200

{"success": true, "data": {"id": "{terceiraMotoId}", "identifier": "MOTO-2023-002", "year": 2023, "model": "Honda Biz", "plate": "PQR6789", "createdAt": "...", "updatedAt": "..."}, "message": "Plate updated successfully", "errors": []}
```

## Respostas

Um sucesso vem como `{"success": true, "data": ..., "message": ..., "errors": []}`, com 200, ou 201 na criação. Toda recusa é `application/problem+json`, com `errors` por campo ou `detail`; a tabela dos status está no [README](../../README.md#respostas-e-erros).
