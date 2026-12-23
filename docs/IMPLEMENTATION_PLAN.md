# ModaFácil Implementation Plan

> **Para agentes implementadores:** este plano só pode ser executado após aprovação do proprietário. Cada fase deve terminar com o teste indicado e revisão do diff. Não executar as fases enquanto este plano não for aprovado.

**Objetivo:** implementar o MVP do ModaFácil para catálogo público, conta verificada por e-mail, negociação interna, controle de estoque e vendas próprias da loja.

**Arquitetura:** monólito modular ASP.NET Core, um deployável e um banco relacional via EF Core. O frontend fica no mesmo projeto. Não haverá microsserviços; detalhes de UI, banco, identidade e fornecedores permanecem propostas até aprovação.

**Stack:** .NET 10 LTS, ASP.NET Core com Razor Pages/Tailwind CSS, Entity Framework Core/PostgreSQL e SignalR para o chat futuro. E-mail de produção e armazenamento de fotos ainda não foram selecionados. O MVP não integra gateway de pagamento.

**Especificação:** [`docs/ARCHITECTURE.md`](ARCHITECTURE.md), [`docs/DATABASE.md`](DATABASE.md), requisitos [`AGENTS.md`](../AGENTS.md).

## Restrições globais

- O MVP vende somente peças pertencentes à loja.
- Não incluir troca, consignação, anúncios de terceiros, comissão ou mensagens automáticas pelo WhatsApp.
- Catálogo e preços são públicos; conversar exige conta com e-mail confirmado e telefone de contato.
- Até 8 fotos por anúncio, até 8 MB por arquivo.
- Variações por tamanho e cor têm saldo separado e o mesmo preço do produto.
- Oferta só reserva após aceite do Admin; reserva vencida precisa de liberação manual.
- Preço não muda durante oferta/reserva ativa.
- Depois da confirmação do pedido, abrir WhatsApp da equipe com mensagem pronta; cliente envia manualmente.
- Pagamento é combinado externamente pelo WhatsApp ou presencialmente; equipe registra o recebimento e eventual reembolso no ModaFácil.
- Venda concluída só depois de encontro confirmado manualmente pela equipe.
- Pedido de devolução pós-venda sem prazo automático; Admin decide. Devolução aprovada é reembolsada antes da inspeção, e só pode voltar ao saldo após recebimento/inspeção.
- Não tratar abertura/envio de mensagem como prova de pagamento; aplicar controle de acesso no servidor.
- Uma aplicação de produção, sem microsserviços, cache distribuído, fila ou backplane SignalR no MVP.
- O proprietário desenvolverá sozinho; escala de referência: 100 clientes e 500 peças.

## Gates de decisão antes das fases dependentes

| Decisão | Alternativas | Recomendação para o MVP | Bloqueia |
|---|---|---|---|
| UI | Razor Pages/MVC; Blazor Web App; API + SPA | **Aprovado:** Razor Pages e Tailwind CSS no mesmo projeto | Nenhum para a Fase 2 |
| Banco | PostgreSQL; SQL Server; SQLite | **Aprovado:** PostgreSQL com EF Core/Npgsql; hospedagem pendente | Hospedagem, backup e deploy |
| Login | Senha + código de confirmação; código sem senha em todo login | **Aprovado:** Identity, e-mail/senha e código de confirmação de 6 dígitos, 10 minutos, 5 tentativas, 60 segundos para reenvio e uso único | Nenhum para a Fase 2 |
| WhatsApp da equipe | `5569992117425`; número configurado sem integração API | Usar o número informado pela equipe | URL `wa.me` do rascunho |
| Dados de pedido | Meios externos de pagamento aceitos | Cliente confirma tamanho/cor, quantidade e local antes de abrir WhatsApp | Formulário e mensagem |
| E-mail | Provedor transacional escolhido pela operação | Um serviço transacional simples com limites/custo conhecidos | Envio real de código |
| Fotos | Armazenamento de objetos de provedor escolhido | **Fase 3:** abstração com disco local em dev e fake em testes; `JPEG`/`PNG`/`WebP` validados por magic bytes; provedor de produção pendente | Upload de produção |
| Fuso/fechamento | Fuso da loja e limite de reserva | Configurar fuso IANA da loja; não assumir que fim do dia é 23:59 de Manaus | `ExpiresAtUtc` correto |
| Conteúdo catálogo | Título e lista de categorias; regra de cor/tamanho repetidos | **Aprovado na Fase 3:** `Title` obrigatório, tabela `Category` administrada pelo Admin com seed inicial, `Size`/`Color` normalizados únicos por `(ProductId, Size, Color)` e condição diferente em anúncio separado | Nenhum para a Fase 3 |

As recomendações acima não estão aprovadas. Fazer as escolhas nos ADRs correspondentes antes de executar tarefas que dependem delas.

## Fase 0 — decisões e preparação do repositório

### Tarefa 0.1 — fechar decisões dependentes

**Arquivos:** ADRs 0002–0006 e este plano.

- [x] Aprovar framework da UI: Razor Pages e Tailwind CSS.
- [ ] Selecionar serviço de hospedagem compatível com PostgreSQL; o provider já foi aprovado.
- [x] Definir código de e-mail somente para confirmação de conta; seis dígitos, dez minutos, cinco tentativas, sessenta segundos de reenvio e uso único.
- [ ] Usar `5569992117425` no link do WhatsApp; confirmar métodos externos de pagamento e dados de comprovante.
- [ ] Definir métodos de pagamento externos aceitos e o que Admin precisa registrar como confirmação/comprovante; não haverá gateway no MVP.
- [ ] Selecionar serviço de e-mail e armazenamento de fotos.
- [ ] Confirmar timezone da loja, título do anúncio, origem das categorias, regra de variantes repetidas e estado do preço em cancelamento.
- [ ] Registrar cada escolha como Accepted no ADR correspondente.

**Aceitação:** todas as decisões acima que afetam execução têm opção aprovada e valores/configuração claros; não ficam credenciais no repositório.

**Verificações:** leitura cruzada de `AGENTS.md`, arquitetura, banco e ADRs; conferir que nenhuma recomendação pendente aparece como requisito aprovado. Não há teste de código nesta fase.

## Fase 1 — base .NET 10 e solução única

### Task 1: Alinhar solução, framework e teste (Fase 1)

**Arquivos:** `ModaFacil.slnx`, `TrocaFacil.slnx`, `ModaFacil/ModaFacil.csproj`, `ModaFacil/Properties/launchSettings.json`, `tests/ModaFacil.Tests/ModaFacil.Tests.csproj`.

- [x] Manter `ModaFacil.slnx` como solução canônica.
- [x] Remover `TrocaFacil.slnx` obsoleta, que apontava para caminho inexistente; a busca no repositório não encontrou outras referências de projeto.
- [x] Atualizar TargetFramework para `net10.0` e versão do `Microsoft.AspNetCore.OpenApi` para a linha 10 compatível.
- [x] Criar projeto `tests/ModaFacil.Tests` e adicioná-lo à solução.
- [x] Escolher xUnit e `Microsoft.AspNetCore.Mvc.Testing` como harness de teste.
- [x] Ajustar o launch profile para o nome `ModaFacil` e remover o arquivo HTTP de exemplo e referências técnicas antigas dos arquivos de projeto.
- [x] Remover `/weatherforecast` e o modelo de exemplo; manter apenas OpenAPI em desenvolvimento para verificar a inicialização.

**Aceitação:** há uma solução canônica com app e teste; build do app e build do projeto de teste funcionam em .NET 10; `dotnet sln ModaFacil.slnx list` mostra os dois projetos; não há referências quebradas a `TrocaFacil.csproj`.

**Testes/verificações:** `dotnet build ModaFacil.slnx` e `dotnet test ModaFacil.slnx`; o teste smoke confirma que a aplicação inicia e responde OpenAPI, e um teste de regressão exige 404 para `/weatherforecast`. O build paralelo falhou sem diagnóstico somente dentro do sandbox; dois nós e o comando padrão passaram fora dele com zero avisos/erros. Para verificações dentro do sandbox, `--m:1` contorna essa restrição do ambiente.

## Fase 2 — persistência e identidade

### Tarefa 2.1 — mapear o provider relacional e Identity

**Arquivos:** `ModaFacil/Infrastructure/Persistence/ModaFacilDbContext.cs`, configurações EF em `ModaFacil/Infrastructure/Persistence/Configurations/`, registro em `Program.cs`, `tests/ModaFacil.Tests/Infrastructure/`.

- [x] Adicionar o provider Npgsql e configurar connection string fora do Git.
- [x] Configurar ASP.NET Core Identity, `ApplicationUser`, papéis Customer/Admin e cookie.
- [x] Configurar políticas `CustomerVerified` e `AdminOnly`; cadastro público atribui somente Customer.
- [x] Criar a primeira migração para Identity e código de verificação.
- [x] Definir bootstrap controlado do único Admin com variáveis de ambiente, sem credencial padrão no código.

**Aceitação:** persistência e Identity iniciam com o provider escolhido; migração sobe banco novo; usuário público não consegue virar Admin; dados de telefone não aparecem em endpoints públicos.

**Testes:** integração de registro e confirmação de e-mail; usuário sem confirmação não abre conversa; usuário autenticado Customer recebe 403 em ação Admin; Admin autorizado consegue passar política; configuração sem segredo falha de modo explícito.

**Progresso da Fase 2:** migration inicial aplicada em PostgreSQL 18.7 descartável, com nove tabelas conferidas e bootstrap de um Admin validado. A autorização foi testada por política; as ações de conversa e administração pertencem às fases posteriores, quando os respectivos endpoints existirão. Em Razor Pages, negação de acesso autenticado redirecionará à página de acesso negado.

### Tarefa 2.2 — enviar e verificar código de e-mail

**Arquivos:** `ModaFacil/Accounts/`, contrato de e-mail em `ModaFacil/Infrastructure/Email/`, testes em `tests/ModaFacil.Tests/Accounts/`.

- [x] Implementar contrato de envio, caixa de saída local em desenvolvimento e fake nos testes; provedor de produção segue pendente.
- [x] Implementar código de uso único, expiração, cooldown e limite de tentativas aprovados.
- [x] Coletar telefone obrigatório sem validação automática por WhatsApp.
- [x] Garantir que códigos não sejam retornados pelas páginas nem gravados em logs.

**Aceitação:** fluxo de conta confirma e-mail, recusa código inválido/expirado/reutilizado e não oferece envio WhatsApp.

**Testes:** código correto confirma uma vez; código expirado, incorreto e repetido falha; cooldown e limite de tentativas aplicam; resposta não revela se outro e-mail já existe.

**Progresso da Fase 2:** testes cobrem cadastro, telefone obrigatório, login antes/depois da confirmação, logout, papéis, políticas, seis dígitos, expiração, cinco tentativas, reenvio com senha e recuperação de falha de entrega. E-mail de produção permanece pendente de aprovação.

## Fase 3 — catálogo, variações e fotos

### Tarefa 3.1 — cadastrar produto e estoque

**Arquivos:** `ModaFacil/Catalog/`, configurações EF e migração; testes em `tests/ModaFacil.Tests/Catalog/`.

- [x] Implementar Product, Category e ProductVariant conforme `DATABASE.md`.
- [x] Implementar estados propostos Draft/Published/Hidden/Archived após aprovação do fluxo administrativo.
- [x] Validar campos obrigatórios, conservação enumerada, preço BRL não negativo, quantidade e variante.
- [x] Permitir várias variantes de tamanho/cor com estoque separado e preço herdado do produto.
- [x] Admin cria/edita/publica/oculta produto; cliente não altera catálogo.

**Aceitação:** uma peça única e um produto com várias unidades são representáveis; preço é igual entre variantes; categoria, descrição, tamanho, marca, condição, preço e foto são obrigatórios conforme requisito; produto não publicado não aparece publicamente.

**Testes:** validação de cada enum/quantidade/preço; publicação e ocultação; saldo de variante; filtros por categoria/tamanho/marca/preço/texto; consulta pública não inclui campos privados.

### Tarefa 3.2 — upload e consulta de imagens

**Arquivos:** `ModaFacil/Catalog/` e implementação de storage em `ModaFacil/Infrastructure/Storage/`; testes `tests/ModaFacil.Tests/Catalog/ProductImageTests.cs`.

- [x] Integrar storage escolhido (abstração com disco local em desenvolvimento e fake em testes; provedor de produção pendente). Persistir chave, ordem, MIME real e tamanho.
- [x] Rejeitar mais de oito fotos, arquivo maior que 8 MB, conteúdo não-imagem e extensão/MIME divergente.
- [x] Permitir reordenação/exclusão pelo Admin e servir foto no catálogo sem expor caminho físico.

**Progresso da Fase 3:** domínio, serviço, endpoints de imagem, páginas públicas/administrativas, migration `AddCatalog` e testes (`CatalogServiceTests`, `ImageFileValidatorTests` e `CatalogPageTests`) implementados com 31/31 testes aprovados. Armazenamento de objetos de produção permanece pendente (ADR 0006).

**Aceitação:** até oito imagens válidas são exibidas na ordem; inválidas são recusadas e não deixam registro órfão.

**Testes:** limites 8/9 arquivos, 8 MB/8 MB+1 byte, tipo inválido, chave inexistente e ordenação.

## Fase 4 — conversa e oferta

### Tarefa 4.1 — conversa persistida e chat em tempo real

**Arquivos:** `ModaFacil/Conversations/`, hub SignalR e autorização, testes `tests/ModaFacil.Tests/Conversations/`.

- [x] Customer confirmado abre conversa sobre produto; mensagens persistem antes de publicar no grupo SignalR.
- [x] Admin pode consultar/intermediar; Customer acessa apenas as próprias conversas.
- [x] Validar corpo e tamanho de mensagem com limites definidos na implementação (1..2000 caracteres).
- [x] Link WhatsApp é ação manual; não criar API de mensagem automática.

**Aceitação:** histórico continua após reconexão; mensagens só chegam a participantes autorizados; visitante não cria conversa.

**Testes:** leitura e envio por participante; negação de terceiro; autorização na entrada do grupo SignalR; persistência e entrega; mensagens inválidas; cliente anônimo.

### Tarefa 4.2 — ofertas e decisão administrativa

**Arquivos:** `ModaFacil/Sales/`, endpoints/páginas e testes `tests/ModaFacil.Tests/Sales/OfferServiceTests.cs`.

- [x] Customer cria oferta com variante, quantidade e preço proposto.
- [x] Admin aceita ou recusa; sem contraoferta no MVP.
- [x] Snapshot do preço efetivamente aceito é imutável.
- [x] Oferta pendente não reserva estoque.

**Progresso da Fase 4:** conversas, mensagens, hub SignalR (`/hubs/chat`), ofertas, bloqueio de alteração de preço com oferta ativa, migration `AddConversationsAndOffers` e testes (`ConversationServiceTests`, `OfferServiceTests` e `ConversationPageTests`) implementados com 39/39 testes aprovados. Reserva atômica e concorrência permanecem para a Fase 5.

**Aceitação:** comprador acompanha estado; oferta recusada não muda estoque; alteração de preço é bloqueada enquanto há oferta/reserva ativa e permitida após encerrar.

**Testes:** criação, aceite, recusa, alteração de preço com oferta pendente/ativa/encerrada, autorização e estado inválido.

## Fase 5 — reserva e concorrência

### Tarefa 5.1 — aceite atômico e reserva manual

**Arquivos:** `ModaFacil/Sales/`, escrita condicional EF/provider, testes de integração `tests/ModaFacil.Tests/Sales/ReservationServiceTests.cs`.

- [x] Aceite de oferta e incremento de reservado ocorrem em uma transação.
- [x] Bloquear quantidade insuficiente e concorrência com token/atualização condicional do provider real.
- [x] Calcular fim do dia com timezone configurável (`Store:TimeZoneId`, padrão `America/Porto_Velho`) e salvar UTC.
- [x] Passou `ExpiresAtUtc`: mostrar “aguardando liberação manual”, sem job liberar saldo.
- [x] Cancelamento do comprador antes do pagamento libera quantidade; Admin pode liberar reserva vencida e registrar ação.

**Progresso da Fase 5:** entidades `Sale` e `Reservation`, `StoreOptions` configurável, aceite atômico com atualização condicional SQL para PostgreSQL (e semáforo para testes InMemory), liberação manual pelo Admin, cancelamento pelo comprador antes do pagamento, migration `AddSalesAndReservations` e 45/45 testes aprovados. Confirmar formalmente o fuso horário da loja antes de produção.

**Aceitação:** duas tentativas simultâneas para a última unidade produzem no máximo uma reserva; nenhuma falha deixa saldo parcialmente alterado; estoque só volta quando regra de cancelamento permite.

**Testes:** integração paralela com o provider escolhido; sem saldo; quantidade parcial; timeout/transação rollback; limite de fuso/virada do dia; liberação manual; cancelamento antes do pagamento.

## Fase 6 — pagamento e venda

### Tarefa 6.1 — confirmar pedido e abrir WhatsApp

**Arquivos:** `ModaFacil/Sales/`, tela de confirmação, builder de mensagem/URL, testes `tests/ModaFacil.Tests/Sales/WhatsAppOrderLinkTests.cs`.

- [x] Após oferta aceita, permitir ao Customer confirmar tamanho/cor, quantidade e local e confirmar o pedido.
- [x] Gerar número do pedido e URL codificada para WhatsApp da equipe.
- [x] Incluir produto, valor aceito, tamanho/cor, quantidade, local e número do pedido.
- [x] Deixar explícito na UI que WhatsApp abre rascunho e o cliente precisa tocar em enviar.
- [x] Não marcar pagamento, mensagem enviada ou venda concluída a partir do link.

**Aceitação:** cliente confirma os dados e abre o texto pronto com valores do banco; mensagem está URL-encoded; o estado permanece sem pagamento até ação Admin; conta não autorizada não confirma pedido alheio.

**Testes:** conteúdo completo/escaping Unicode e espaços; URL com número correto da equipe; campos faltantes recusados; link não muda pagamento; cliente alheio recebe 403.

### Tarefa 6.2 — registrar pagamento e reembolso externos

**Arquivos:** `ModaFacil/Payments/`, ações Admin de pagamento/cancelamento/devolução, testes `tests/ModaFacil.Tests/Payments/ManualPaymentRecordTests.cs`.

- [x] Admin registra pagamento que foi combinado/realizado externamente, conforme métodos aprovados.
- [x] Admin registra referência não sensível, valor, método/canal se definidos e momento da confirmação.
- [x] Registrar cancelamento antes/depois de pagamento, decisão Admin e reembolso externo efetivamente feito.
- [x] Nunca marcar pago por abertura do link ou texto enviado no WhatsApp.

**Progresso da Fase 6:** `WhatsAppOrderLinkBuilder` (número `5569992117425`, modelo aprovado sem data), confirmação do pedido pelo cliente com aviso explícito de rascunho, `PaymentRecord` / `PaymentService` (registro manual de pagamento e reembolso externos pelo Admin), migration `AddPaymentRecords` e 50/50 testes aprovados.

**Aceitação:** somente Admin confirma pagamento externo; estados e histórico são persistidos; texto/abertura de WhatsApp não altera pagamento; reembolso fica registrado apenas depois de executado externamente.

**Testes:** autorização Customer/Admin; valor inválido; registro duplicado; cancelamento pago/sem pagamento; refund registrado; estados após expiração da reserva.

## Fase 7 — encontro, conclusão e devolução

### Tarefa 7.1 — reunião e conclusão de venda

**Arquivos:** `ModaFacil/Sales/`, `ModaFacil/Meetings/` (ou campos simples em Sale), testes `tests/ModaFacil.Tests/Sales/CompletionTests.cs`.

- [ ] Guardar local fixo ou instrução de local combinado; usar endereço de loja somente após fornecimento/configuração pelo proprietário.
- [ ] Admin marca encontro/venda concluída.
- [ ] Na conclusão, reduzir saldo físico e reserva atomicamente.

**Aceitação:** estado concluído só por Admin; nenhuma unidade continua reservada nem aparece disponível após venda concluída.

**Testes:** localização fixa/alternativa, transição de conclusão, saldo e replay idempotente de comando.

### Tarefa 7.2 — pedido de cancelamento/devolução e inspeção

**Arquivos:** `ModaFacil/Returns/`, telas/contratos Admin e testes `tests/ModaFacil.Tests/Returns/`.

- [ ] Customer solicita cancelamento pago pré-encontro; Admin aceita/recusa e registra refund externo manual.
- [ ] Customer solicita devolução depois da conclusão sem prazo automático.
- [ ] Admin aprova/recusa caso a caso. Devolução aprovada exige registro do refund antes de inspeção.
- [ ] Registrar recebimento e inspeção; só então Admin pode recolocar quantidade em saldo disponível.

**Aceitação:** refund precede inspeção; unidade não reaparece no catálogo antes de inspeção; decisão e atores ficam auditáveis.

**Testes:** pedido permitido nos estados certos, Admin decide, ordem refund-inspection, tentativa prematura de restock negada, inspeção restock e não-restock.

## Fase 8 — verificação de MVP e operação

### Tarefa 8.1 — executar regressão e revisar segurança

**Arquivos:** conjunto de testes e documentação operacional.

- [ ] Executar todos os testes unitários e integração no provider selecionado.
- [ ] Rodar fluxo de ponta a ponta: visitante filtra catálogo → confirma e-mail/cria conta → conversa → oferta → Admin aceita → reserva → cliente confirma dados e abre mensagem WhatsApp → equipe combina e registra pagamento externo → equipe conclui → pedido de devolução → refund externo registrado → inspeção → estoque decidido.
- [ ] Revisar acesso público/privado, AdminOnly, limite de imagens, mensagem WhatsApp, logs sem OTP/dados sensíveis e tratamento de erros.
- [ ] Documentar variáveis de ambiente, secrets externos, migração e procedimento de backup/restore.

**Aceitação:** fluxo MVP demonstrável, testes passam no banco compatível com produção, nenhum segredo está versionado, backup e restauração foram exercitados antes de produção.

## Estratégia de testes

- **Unidade:** regras de oferta, transições, preço, reembolso/devolução e cálculo de disponibilidade.
- **Integração com banco:** EF Core e migrações no provider escolhido; constraints e concorrência de estoque com duas conexões/tarefas simultâneas.
- **API/UI:** usuário anônimo, Customer confirmado, Customer não confirmado e Admin; dados privados nunca aparecem no catálogo.
- **SignalR:** conexão autenticada e autorização por conversa, persistência e reconexão.
- **WhatsApp:** testar só montagem/URL codificada e estado do pedido. Não abrir WhatsApp real em testes; o cliente envia manualmente.
- **Pagamento:** testar somente registro manual autorizado, transições e referência externa; não executar pagamentos reais automatizados.
- **Upload:** número/tamanho/tipo, ordem, autorização e falha no storage.
- **E2E manual ou automatizado:** compra, pagamento presencial, cancelamento, venda concluída e devolução aprovada com refund antes da inspeção.
- Testes não devem depender de WhatsApp real. E-mail e armazenamento devem usar fake/local nos testes.

## Dependências entre fases

```text
Fase 0 (decisões)
  -> Fase 1 (net10, solução, testes)
  -> Fase 2 (banco, conta, Admin)
  -> Fase 3 (catálogo)
  -> Fase 4 (conversa/oferta)
  -> Fase 5 (reserva concorrente)
  -> Fase 6 (pagamento)
  -> Fase 7 (conclusão/devolução)
  -> Fase 8 (regressão/operação)
```

Registro de pagamentos externos pode começar após Fase 5; não há checkout online no MVP. Link WhatsApp requer número da equipe e semântica definida para a data. Catálogo local e UI podem ser desenvolvidos após fechar UI/provider, mas upload de produção aguarda storage. Não iniciar implementação antes da aprovação deste plano.
