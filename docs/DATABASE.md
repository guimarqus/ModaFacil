# Modelo de dados proposto — ModaFácil

**Status:** PostgreSQL e Identity aprovados na Fase 2; tabelas dos módulos posteriores continuam propostas.

**Requisitos fonte:** [`AGENTS.md`](../AGENTS.md). Regras de domínio devem permanecer no projeto único `ModaFacil`; EF Core mapeia persistência.

## Princípios

- Um banco relacional é a fonte de verdade para catálogo, ofertas, estoque, pagamentos registrados e histórico de devolução.
- IDs internos são GUID/UUID ou o tipo padrão do provedor, a escolher junto com o banco. Valores monetários são `decimal`, nunca ponto flutuante.
- Preços são persistidos em moeda local (BRL), com precisão de duas casas; a moeda pode ser fixa no MVP.
- Datas são gravadas em UTC. O fuso da loja define o fim do dia para reserva e ainda precisa ser escolhido/configurado.
- O estado é explícito e as transições são validadas no servidor.
- Não incluir tabelas de comissão, consignante, troca ou marketplace no MVP.
- Pagamentos são combinados fora do sistema; não coletar ou armazenar dados de cartão.

## Entidades e tabelas

### `ApplicationUser` (ASP.NET Core Identity)

Identidade e perfil. Campos de produto: nome de exibição, telefone obrigatório e privado, confirmação do e-mail e timestamp de criação. Identity fornece IDs, hash de senha, lockout e tabelas de papel/claims. O login usa e-mail e senha; código de seis dígitos confirma o e-mail uma única vez.

`EmailVerificationCode` guarda hash e salt do código, envio, expiração, contador de tentativas, consumo e token de concorrência. Há no máximo um registro por usuário; o novo envio substitui o anterior.

Papéis propostos: `Customer` e `Admin`. Registro público só cria `Customer`; criação do primeiro Admin é bootstrap controlado, não endpoint público.

### `Category`

- `Id`, `Name`, `Slug`, `IsActive`, timestamps.
- `Slug` único.
- A origem/manutenção de categorias (lista inicial, edição pelo Admin ou lista estática) precisa de decisão. Recomendação: tabela pequena com categorias ativas, administradas no painel.

### `Product`

- `Id`, `Title` (campo necessário à UX, ainda não confirmado como requisito), `Description`, `BrandName`, `CategoryId`.
- `Condition`: enum/código para NovoComEtiqueta, NovoSemEtiqueta, Excelente, Bom, ComMarcasDeUso.
- `UnitPrice` (BRL, decimal(12,2)), `Status`, `CreatedAtUtc`, `UpdatedAtUtc`, `PublishedAtUtc`, `CreatedByUserId`.
- Status propostos: Draft, Published, Hidden, Archived.
- Índices para status, categoria, marca normalizada e preço; busca textual simples inicialmente, sem mecanismo externo.
- `BrandName` como texto normalizado no MVP, em vez de tabela de marcas, salvo necessidade de vocabulário controlado.

### `ProductVariant`

- `Id`, `ProductId`, `Size`, `Color`, `OnHandQuantity`, `ReservedQuantity`, `ConcurrencyToken`.
- Quantidade disponível é `OnHandQuantity - ReservedQuantity`; nunca pode ser negativa.
- Um anúncio de peça única é uma variante com saldo 1; vários exemplares são saldo > 1; variações de tamanho/cor são variantes separadas.
- Todas as variantes do produto usam `Product.UnitPrice`, conforme regra aprovada.
- Índice único proposto em `(ProductId, Size, Color)`, se a combinação representar variante única. A regra para duas peças de mesma cor/tamanho mas condição distinta está pendente.
- `OnHandQuantity >= 0`, `ReservedQuantity >= 0` e `ReservedQuantity <= OnHandQuantity` são invariantes.

### `ProductImage`

- `Id`, `ProductId`, `StorageKey`, `SortOrder`, `ContentType`, `SizeBytes`, `CreatedAtUtc`.
- Máximo de oito registros por produto e 8 MB por arquivo, validados na aplicação; chave de objeto única.
- Fotos não são salvas como blob no banco.

### `Conversation` e `Message`

`Conversation`: `Id`, `ProductId`, `CustomerId`, `Status`, `CreatedAtUtc`, `LastMessageAtUtc`.

`Message`: `Id`, `ConversationId`, `SenderUserId`, `Body`, `CreatedAtUtc`, `ReadAtUtc` (recibo de leitura é opcional e não confirmado; omitir até necessidade).

Relações: Product 1:N Conversation; Customer/ApplicationUser 1:N Conversation; Conversation 1:N Message; ApplicationUser 1:N Message. Admins autorizados podem participar de qualquer conversa conforme política; clientes só veem as próprias.

### `Offer`

- `Id`, `ConversationId`, `ProductVariantId`, `CustomerId`, `Quantity`, `ProposedUnitPrice`, `Status`, `CreatedAtUtc`, `DecisionAtUtc`, `DecidedByAdminId`.
- `AcceptedUnitPrice` é snapshot do preço aceito para preservar a transação.
- Status propostos: Pending, Accepted, Rejected, CancelledByCustomer.
- Não existe contraoferta no MVP.
- Oferta pendente não reserva estoque. Aceite só é persistido junto com criação da reserva.
- Uma oferta pode apontar para quantidade maior que 1; quantidade disponível deve ser validada na aceitação.

### `Sale` e `Reservation`

`Sale`: pedido criado a partir de oferta aceita; `Id`, `OrderNumber` (único, gerado pelo sistema), `OfferId` (único), `CustomerId`, `ProductVariantId`, `Quantity`, `AcceptedUnitPrice`, `TotalAmount`, `MeetingLocation`, `Status`, `CreatedAtUtc`, `OrderConfirmedAtUtc`, `CompletedAtUtc`, `CancelledAtUtc`.

`Reservation`: `Id`, `SaleId` (único), `ProductVariantId`, `Quantity`, `Status`, `AcceptedAtUtc`, `ExpiresAtUtc`, `ReleasedAtUtc`, `ReleasedByAdminId`, `ReleaseReason`.

- Reserva nasce quando Admin aceita uma oferta.
- Depois que o cliente preenche os dados do pedido e confirma, o sistema monta uma mensagem e um link `wa.me` para a equipe. A abertura do link não comprova que o cliente enviou a mensagem.
- `ExpiresAtUtc` corresponde ao fim do dia no fuso configurado da loja, convertido para UTC.
- Ao passar o prazo, a disponibilidade não é liberada automaticamente. A aplicação sinaliza reserva vencida pendente de ação administrativa; Admin precisa cancelar/liberar.
- Cancelamento do cliente antes do pagamento libera a quantidade na mesma transação que cancela a negociação.
- Conclusão da venda baixa saldo físico e encerra a reserva.
- A representação separada de Sale/Reservation é proposta; pode ser condensada se a UI e os estados aprovados forem simples.

### `PaymentRecord`

- `Id`, `SaleId`, `Amount`, `ArrangementChannel` (WhatsApp ou Presencial), `Method` (opcional até a lista de métodos ser definida), `Status`, `ExternalReference` (opcional e não sensível), `CreatedAtUtc`, `RecordedByAdminId`, `RefundRecordedAtUtc`, `RefundReference`.
- Cliente e equipe combinam pagamento fora do ModaFácil; o sistema não cria checkout Pix/cartão e não chama gateway.
- Admin registra manualmente pagamento confirmado e eventual reembolso externo. Abrir WhatsApp ou confirmar pedido não altera o pagamento para confirmado.
- A lista de meios aceitos, comprovantes necessários e suporte a pagamento parcial ainda precisam ser definidos.
- Não persistir conteúdo de cartão, senha de banco ou credenciais.

### `CancellationRequest`

- `Id`, `SaleId`, `RequestedByUserId`, `Reason`, `Status`, `RequestedAtUtc`, `DecidedAtUtc`, `DecidedByAdminId`, `RefundRecordedAtUtc`, `RefundReference`.
- Customer pode pedir cancelamento depois de pago e antes do encontro; Admin decide.
- Admin também pode cancelar uma negociação em qualquer etapa.
- Quando aprovado e pago, equipe executa reembolso externamente e registra o resultado no sistema.
- O efeito exato no saldo antes de o reembolso manual ocorrer ainda é uma decisão de negócio pendente. Recomendação: só soltar reserva quando Admin aprovar o cancelamento; registrar refund pendente separadamente.

### `ReturnRequest` e `ReturnInspection`

`ReturnRequest`: `Id`, `SaleId`, `CustomerId`, `Reason`, `Status`, `RequestedAtUtc`, `DecidedAtUtc`, `DecidedByAdminId`, `RefundRecordedAtUtc`, `RefundReference`, `ItemReceivedAtUtc`.

`ReturnInspection`: `Id`, `ReturnRequestId`, `InspectedByAdminId`, `InspectedAtUtc`, `Condition`, `Notes`, `RestockApproved`.

- Cliente pode solicitar depois da venda concluída; sistema não aplica prazo limite.
- Admin analisa caso a caso.
- Se aprovado, Admin registra reembolso antes da inspeção física.
- Após a aprovação, a peça permanece fora do saldo disponível até recebimento e inspeção.
- A inspeção define se a unidade pode voltar ao saldo físico; decisão e motivo ficam registrados.

### `Meeting` (opcional, proposta)

`Id`, `SaleId`, `Kind` (Store ou AgreedElsewhere), `AddressOrInstructions`, `CreatedByAdminId`.

Como existe local fixo e alternativa caso a caso, um registro simples por venda é suficiente. Endereço e horários da loja ainda não foram fornecidos. Se a operação não precisar de histórico separado, os campos podem ficar em Sale até aparecer necessidade.

## Relacionamentos principais

```mermaid
erDiagram
  ApplicationUser ||--o{ Conversation : inicia
  ApplicationUser ||--o{ Message : envia
  Category ||--o{ Product : categoriza
  Product ||--|{ ProductVariant : possui
  Product ||--o{ ProductImage : mostra
  Product ||--o{ Conversation : assunto
  Conversation ||--o{ Message : contem
  Conversation ||--o{ Offer : recebe
  ProductVariant ||--o{ Offer : objeto
  Offer ||--o| Sale : aceita_em
  Sale ||--o| Reservation : reserva
  Sale ||--o{ Payment : recebe
  Sale ||--o{ CancellationRequest : pode_ter
  Sale ||--o{ ReturnRequest : pode_ter
  ReturnRequest ||--o| ReturnInspection : inspecionada
  Sale ||--o| Meeting : combina
```

O diagrama expressa proposta. Restrições de cardinalidade para pedidos repetidos de cancelamento/devolução serão definidas ao escolher o fluxo de UI.

## Estados de negócio propostos

As enumerações são recomendação de persistência e podem mudar durante o refinamento, sem alterar regras confirmadas.

### Oferta

```text
Pending -> Accepted
Pending -> Rejected
Pending -> CancelledByCustomer
```

Oferta recusada/cancelada não altera estoque. Aceitação transacional cria Sale e Reservation.

### Reserva

```text
Active -> ReleasedByCustomerCancellation
Active -> AwaitingAdminRelease (prazo passou; saldo continua reservado)
Active/AwaitingAdminRelease -> ReleasedByAdmin
Active -> ConvertedToCompletedSale
```

O estado `AwaitingAdminRelease` pode ser derivado de `ExpiresAtUtc <= now` enquanto `Status=Active`; não é necessário job de fundo.

### Venda e pagamento

```text
ReservedAwaitingOrderDetails -> OrderConfirmedWhatsAppReady -> AwaitingExternalPayment -> PaidAwaitingMeeting -> Completed
ReservedAwaitingOrderDetails/OrderConfirmedWhatsAppReady/AwaitingExternalPayment -> Cancelled
PaidAwaitingMeeting -> CancellationRequested -> Cancelled (Admin decide)
Completed -> ReturnRequested -> ReturnApprovedAwaitingItem -> RefundRecordedAwaitingInspection -> Inspected
Completed -> ReturnRequested -> ReturnRejected
```

`OrderConfirmedWhatsAppReady` só representa que os dados foram confirmados no ModaFácil e que a URL do rascunho foi gerada. Não representa que a mensagem foi enviada. O pagamento ocorre fora do sistema; Admin registra confirmação externa manualmente. O registro de pagamento possui estado separado: Confirmed e RefundRecorded; não há checkout nem estado de webhook.

### Devolução aprovada

```text
Request -> Approved -> RefundRecorded -> ItemReceived -> Inspected -> (Restocked | NotRestocked)
```

Reembolso ocorre antes de ItemReceived/Inspected, conforme regra confirmada. A decisão sobre voltar ao estoque só ocorre após inspeção.

## Concorrência e integridade do estoque

Problema a evitar: duas ofertas aceitas simultaneamente reservarem a última unidade.

Recomendação:

1. Use uma transação relacional ao aceitar oferta.
2. Atualize a linha de ProductVariant de forma condicional: só incremente `ReservedQuantity` se `OnHandQuantity - ReservedQuantity >= @quantity` e a oferta ainda estiver Pending.
3. Exija uma linha afetada para ambas as mudanças. Se nenhuma linha for afetada, retornar conflito (`409`) e manter oferta/estoque intactos.
4. Grave estado Accepted, Sale e Reservation na mesma transação; rollback em erro.
5. Configure token de concorrência de EF Core no registro de estoque/oferta. Detalhe depende do provedor: token gerenciado pela aplicação funciona entre SQL Server/PostgreSQL; `rowversion` é específico do SQL Server.
6. Em cancelamento pré-pagamento, reduzir `ReservedQuantity` atomicamente. Em conclusão, reduzir `ReservedQuantity` e `OnHandQuantity` na mesma transação. Em devolução, não aumentar estoque antes da inspeção.
7. Não implementar lock distribuído, cache de saldo ou job de expiração no MVP.

O comando SQL exato fica para após a seleção do provider. Uma trava somente em memória não é suficiente porque não protege mais de uma instância/processo nem sobrevive a reinícios.

## Índices e constraints propostos

- `ProductVariant(ProductId, Size, Color)` único, sujeito à regra de variantes repetidas.
- `ProductImage(ProductId, SortOrder)` único.
- Índices de catálogo em `Product(Status, CategoryId, UnitPrice)`, `Product(BrandName)` e texto pesquisável.
- `Offer(Status, CreatedAtUtc)`, `Offer(CustomerId, CreatedAtUtc)`.
- `Reservation(Status, ExpiresAtUtc)`, `Reservation(ProductVariantId)`.
- `Sale(OrderNumber)` único.
- Índice em `PaymentRecord(SaleId, CreatedAtUtc)` para histórico administrativo.
- `Sale(OfferId)` único; `Reservation(SaleId)` único.
- Checks para saldo não negativo, quantidade maior que zero, preço e valor não negativos e imagem com bytes <= 8 MB.
- A regra de no máximo oito imagens pode ser garantida no serviço de catálogo dentro de transação; contagem não é facilmente expressa como `CHECK` SQL comum.

## Busca, migrações e backup

- Começar com consulta SQL/EF Core paginada e filtros indexáveis; 500 peças não justificam engine de busca separada.
- Migrações EF Core versionadas no repositório e aplicadas em etapa controlada do deploy, nunca automaticamente em todo start de produção sem gate.
- Definir provedor, backup, frequência e restauração antes de produção; RPO/RTO ainda não definidos.
