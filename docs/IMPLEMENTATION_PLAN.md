# ModaFÃ¡cil Implementation Plan

> Este plano reflete as decisÃµes aprovadas e o estado auditado do repositÃ³rio. As Fases 1â€“7 foram executadas; a Fase 8 permanece pendente.

**Objetivo:** implementar o MVP do ModaFÃ¡cil para catÃ¡logo pÃºblico, conta verificada por e-mail, negociaÃ§Ã£o interna, controle de estoque e vendas prÃ³prias da loja.

**Arquitetura:** monÃ³lito modular ASP.NET Core, um deployÃ¡vel e um banco PostgreSQL via EF Core. O frontend Razor Pages/Tailwind fica no mesmo projeto. NÃ£o haverÃ¡ microsserviÃ§os.

**Stack:** .NET 10 LTS, ASP.NET Core com Razor Pages/Tailwind CSS, Entity Framework Core/PostgreSQL e SignalR local para o chat. E-mail de produÃ§Ã£o e armazenamento de fotos ainda nÃ£o foram selecionados. O MVP nÃ£o integra gateway de pagamento.

**EspecificaÃ§Ã£o:** [`docs/ARCHITECTURE.md`](ARCHITECTURE.md), [`docs/DATABASE.md`](DATABASE.md), requisitos [`AGENTS.md`](../AGENTS.md).

**Estado auditado (24/12/2026):** Fases 1â€“7 implementadas; relatÃ³rio e evidÃªncias em [`docs/AUDIT_REPORT.md`](AUDIT_REPORT.md). A contagem anterior de testes em cada fase Ã© histÃ³rica, nÃ£o representa a suÃ­te atual.

## RestriÃ§Ãµes globais

- O MVP vende somente peÃ§as pertencentes Ã  loja.
- NÃ£o incluir troca, consignaÃ§Ã£o, anÃºncios de terceiros, comissÃ£o ou mensagens automÃ¡ticas pelo WhatsApp.
- CatÃ¡logo e preÃ§os sÃ£o pÃºblicos; conversar exige conta com e-mail confirmado e telefone de contato.
- AtÃ© 8 fotos por anÃºncio, atÃ© 8 MB por arquivo.
- VariaÃ§Ãµes por tamanho e cor tÃªm saldo separado e o mesmo preÃ§o do produto.
- Oferta sÃ³ reserva apÃ³s aceite do Admin; reserva vencida precisa de liberaÃ§Ã£o manual.
- PreÃ§o nÃ£o muda durante oferta/reserva ativa.
- Depois da confirmaÃ§Ã£o do pedido, abrir WhatsApp da equipe com mensagem pronta; cliente envia manualmente.
- Pagamento Ã© combinado externamente pelo WhatsApp ou presencialmente; equipe registra o recebimento e eventual reembolso no ModaFÃ¡cil.
- Venda concluÃ­da sÃ³ depois de encontro confirmado manualmente pela equipe.
- Pedido de devoluÃ§Ã£o pÃ³s-venda sem prazo automÃ¡tico; Admin decide. DevoluÃ§Ã£o aprovada Ã© reembolsada antes da inspeÃ§Ã£o, e sÃ³ pode voltar ao saldo apÃ³s recebimento/inspeÃ§Ã£o.
- NÃ£o tratar abertura/envio de mensagem como prova de pagamento; aplicar controle de acesso no servidor.
- Uma aplicaÃ§Ã£o de produÃ§Ã£o, sem microsserviÃ§os, cache distribuÃ­do, fila ou backplane SignalR no MVP.
- O proprietÃ¡rio desenvolverÃ¡ sozinho; escala de referÃªncia: 100 clientes e 500 peÃ§as.

## Gates de decisÃ£o antes das fases dependentes

| DecisÃ£o | Alternativas | RecomendaÃ§Ã£o para o MVP | Bloqueia |
|---|---|---|---|
| UI | Razor Pages/MVC; Blazor Web App; API + SPA | **Aprovado:** Razor Pages e Tailwind CSS no mesmo projeto | Nenhum para a Fase 2 |
| Banco | PostgreSQL; SQL Server; SQLite | **Aprovado:** PostgreSQL com EF Core/Npgsql; hospedagem pendente | Hospedagem, backup e deploy |
| Login | Senha + cÃ³digo de confirmaÃ§Ã£o; cÃ³digo sem senha em todo login | **Aprovado:** Identity, e-mail/senha e cÃ³digo de confirmaÃ§Ã£o de 6 dÃ­gitos, 10 minutos, 5 tentativas, 60 segundos para reenvio e uso Ãºnico | Nenhum para a Fase 2 |
| WhatsApp da equipe | `5569992117425`; nÃºmero configurado sem integraÃ§Ã£o API | Usar o nÃºmero informado pela equipe | URL `wa.me` do rascunho |
| Dados de pedido | Meios externos de pagamento aceitos | Cliente confirma tamanho/cor, quantidade e local antes de abrir WhatsApp | FormulÃ¡rio e mensagem |
| E-mail | Provedor transacional escolhido pela operaÃ§Ã£o | Um serviÃ§o transacional simples com limites/custo conhecidos | Envio real de cÃ³digo |
| Fotos | Armazenamento de objetos de provedor escolhido | **Fase 3:** abstraÃ§Ã£o com disco local em dev e fake em testes; `JPEG`/`PNG`/`WebP` validados por magic bytes; provedor de produÃ§Ã£o pendente | Upload de produÃ§Ã£o |
| Fuso/fechamento | Fuso da loja e limite de reserva | Configurar fuso IANA da loja; nÃ£o assumir que fim do dia Ã© 23:59 de Manaus | `ExpiresAtUtc` correto |
| ConteÃºdo catÃ¡logo | TÃ­tulo e lista de categorias; regra de cor/tamanho repetidos | **Aprovado na Fase 3:** `Title` obrigatÃ³rio, tabela `Category` administrada pelo Admin com seed inicial, `Size`/`Color` normalizados Ãºnicos por `(ProductId, Size, Color)` e condiÃ§Ã£o diferente em anÃºncio separado | Nenhum para a Fase 3 |

As recomendaÃ§Ãµes acima nÃ£o estÃ£o aprovadas. Fazer as escolhas nos ADRs correspondentes antes de executar tarefas que dependem delas.

## Fase 0 â€” decisÃµes e preparaÃ§Ã£o do repositÃ³rio

### Tarefa 0.1 â€” fechar decisÃµes dependentes

**Arquivos:** ADRs 0002â€“0006 e este plano.

- [x] Aprovar framework da UI: Razor Pages e Tailwind CSS.
- [ ] Selecionar serviÃ§o de hospedagem compatÃ­vel com PostgreSQL; o provider jÃ¡ foi aprovado.
- [x] Definir cÃ³digo de e-mail somente para confirmaÃ§Ã£o de conta; seis dÃ­gitos, dez minutos, cinco tentativas, sessenta segundos de reenvio e uso Ãºnico.
- [x] Usar `5569992117425` no link manual do WhatsApp, sem data e sem envio automÃ¡tico.
- [ ] Definir mÃ©todos de pagamento externos aceitos e o que Admin precisa registrar como confirmaÃ§Ã£o/comprovante; nÃ£o haverÃ¡ gateway no MVP.
- [ ] Selecionar serviÃ§o de e-mail e armazenamento de fotos.
- [x] Definir tÃ­tulo obrigatÃ³rio, categoria administrada, variantes normalizadas por tamanho/cor e preÃ§o herdado.
- [ ] Confirmar fuso de operaÃ§Ã£o, endereÃ§o/horÃ¡rios do local e dados de comprovante/mÃ©todos aceitos.
- [ ] Registrar cada escolha como Accepted no ADR correspondente.

**AceitaÃ§Ã£o:** todas as decisÃµes acima que afetam execuÃ§Ã£o tÃªm opÃ§Ã£o aprovada e valores/configuraÃ§Ã£o claros; nÃ£o ficam credenciais no repositÃ³rio.

**VerificaÃ§Ãµes:** leitura cruzada de `AGENTS.md`, arquitetura, banco e ADRs; conferir que nenhuma recomendaÃ§Ã£o pendente aparece como requisito aprovado. NÃ£o hÃ¡ teste de cÃ³digo nesta fase.

## Fase 1 â€” base .NET 10 e soluÃ§Ã£o Ãºnica

### Task 1: Alinhar soluÃ§Ã£o, framework e teste (Fase 1)

**Arquivos:** `ModaFacil.slnx`, `TrocaFacil.slnx`, `ModaFacil/ModaFacil.csproj`, `ModaFacil/Properties/launchSettings.json`, `tests/ModaFacil.Tests/ModaFacil.Tests.csproj`.

- [x] Manter `ModaFacil.slnx` como soluÃ§Ã£o canÃ´nica.
- [x] Remover `TrocaFacil.slnx` obsoleta, que apontava para caminho inexistente; a busca no repositÃ³rio nÃ£o encontrou outras referÃªncias de projeto.
- [x] Atualizar TargetFramework para `net10.0` e versÃ£o do `Microsoft.AspNetCore.OpenApi` para a linha 10 compatÃ­vel.
- [x] Criar projeto `tests/ModaFacil.Tests` e adicionÃ¡-lo Ã  soluÃ§Ã£o.
- [x] Escolher xUnit e `Microsoft.AspNetCore.Mvc.Testing` como harness de teste.
- [x] Ajustar o launch profile para o nome `ModaFacil` e remover o arquivo HTTP de exemplo e referÃªncias tÃ©cnicas antigas dos arquivos de projeto.
- [x] Remover `/weatherforecast` e o modelo de exemplo; manter apenas OpenAPI em desenvolvimento para verificar a inicializaÃ§Ã£o.

**AceitaÃ§Ã£o:** hÃ¡ uma soluÃ§Ã£o canÃ´nica com app e teste; build do app e build do projeto de teste funcionam em .NET 10; `dotnet sln ModaFacil.slnx list` mostra os dois projetos; nÃ£o hÃ¡ referÃªncias quebradas a `TrocaFacil.csproj`.

**Testes/verificaÃ§Ãµes:** `dotnet build ModaFacil.slnx` e `dotnet test ModaFacil.slnx`; o teste smoke confirma que a aplicaÃ§Ã£o inicia e responde OpenAPI, e um teste de regressÃ£o exige 404 para `/weatherforecast`. O build paralelo falhou sem diagnÃ³stico somente dentro do sandbox; dois nÃ³s e o comando padrÃ£o passaram fora dele com zero avisos/erros. Para verificaÃ§Ãµes dentro do sandbox, `--m:1` contorna essa restriÃ§Ã£o do ambiente.

## Fase 2 â€” persistÃªncia e identidade

### Tarefa 2.1 â€” mapear o provider relacional e Identity

**Arquivos:** `ModaFacil/Infrastructure/Persistence/ModaFacilDbContext.cs`, configuraÃ§Ãµes EF em `ModaFacil/Infrastructure/Persistence/Configurations/`, registro em `Program.cs`, `tests/ModaFacil.Tests/Infrastructure/`.

- [x] Adicionar o provider Npgsql e configurar connection string fora do Git.
- [x] Configurar ASP.NET Core Identity, `ApplicationUser`, papÃ©is Customer/Admin e cookie.
- [x] Configurar polÃ­ticas `CustomerVerified` e `AdminOnly`; cadastro pÃºblico atribui somente Customer.
- [x] Criar a primeira migraÃ§Ã£o para Identity e cÃ³digo de verificaÃ§Ã£o.
- [x] Definir bootstrap controlado do Ãºnico Admin com variÃ¡veis de ambiente, sem credencial padrÃ£o no cÃ³digo.

**AceitaÃ§Ã£o:** persistÃªncia e Identity iniciam com o provider escolhido; migraÃ§Ã£o sobe banco novo; usuÃ¡rio pÃºblico nÃ£o consegue virar Admin; dados de telefone nÃ£o aparecem em endpoints pÃºblicos.

**Testes:** integraÃ§Ã£o de registro e confirmaÃ§Ã£o de e-mail; usuÃ¡rio sem confirmaÃ§Ã£o nÃ£o abre conversa; usuÃ¡rio autenticado Customer recebe 403 em aÃ§Ã£o Admin; Admin autorizado consegue passar polÃ­tica; configuraÃ§Ã£o sem segredo falha de modo explÃ­cito.

**Progresso da Fase 2:** migration inicial aplicada em PostgreSQL 18.7 descartÃ¡vel, com nove tabelas conferidas e bootstrap de um Admin validado. A autorizaÃ§Ã£o foi testada por polÃ­tica; as aÃ§Ãµes de conversa e administraÃ§Ã£o pertencem Ã s fases posteriores, quando os respectivos endpoints existirÃ£o. Em Razor Pages, negaÃ§Ã£o de acesso autenticado redirecionarÃ¡ Ã  pÃ¡gina de acesso negado.

### Tarefa 2.2 â€” enviar e verificar cÃ³digo de e-mail

**Arquivos:** `ModaFacil/Accounts/`, contrato de e-mail em `ModaFacil/Infrastructure/Email/`, testes em `tests/ModaFacil.Tests/Accounts/`.

- [x] Implementar contrato de envio, caixa de saÃ­da local em desenvolvimento e fake nos testes; provedor de produÃ§Ã£o segue pendente.
- [x] Implementar cÃ³digo de uso Ãºnico, expiraÃ§Ã£o, cooldown e limite de tentativas aprovados.
- [x] Coletar telefone obrigatÃ³rio sem validaÃ§Ã£o automÃ¡tica por WhatsApp.
- [x] Garantir que cÃ³digos nÃ£o sejam retornados pelas pÃ¡ginas nem gravados em logs.

**AceitaÃ§Ã£o:** fluxo de conta confirma e-mail, recusa cÃ³digo invÃ¡lido/expirado/reutilizado e nÃ£o oferece envio WhatsApp.

**Testes:** cÃ³digo correto confirma uma vez; cÃ³digo expirado, incorreto e repetido falha; cooldown e limite de tentativas aplicam; resposta nÃ£o revela se outro e-mail jÃ¡ existe.

**Progresso da Fase 2:** testes cobrem cadastro, telefone obrigatÃ³rio, login antes/depois da confirmaÃ§Ã£o, logout, papÃ©is, polÃ­ticas, seis dÃ­gitos, expiraÃ§Ã£o, cinco tentativas, reenvio com senha e recuperaÃ§Ã£o de falha de entrega. E-mail de produÃ§Ã£o permanece pendente de aprovaÃ§Ã£o.

## Fase 3 â€” catÃ¡logo, variaÃ§Ãµes e fotos

### Tarefa 3.1 â€” cadastrar produto e estoque

**Arquivos:** `ModaFacil/Catalog/`, configuraÃ§Ãµes EF e migraÃ§Ã£o; testes em `tests/ModaFacil.Tests/Catalog/`.

- [x] Implementar Product, Category e ProductVariant conforme `DATABASE.md`.
- [x] Implementar estados propostos Draft/Published/Hidden/Archived apÃ³s aprovaÃ§Ã£o do fluxo administrativo.
- [x] Validar campos obrigatÃ³rios, conservaÃ§Ã£o enumerada, preÃ§o BRL nÃ£o negativo, quantidade e variante.
- [x] Permitir vÃ¡rias variantes de tamanho/cor com estoque separado e preÃ§o herdado do produto.
- [x] Admin cria/edita/publica/oculta produto; cliente nÃ£o altera catÃ¡logo.

**AceitaÃ§Ã£o:** uma peÃ§a Ãºnica e um produto com vÃ¡rias unidades sÃ£o representÃ¡veis; preÃ§o Ã© igual entre variantes; categoria, descriÃ§Ã£o, tamanho, marca, condiÃ§Ã£o, preÃ§o e foto sÃ£o obrigatÃ³rios conforme requisito; produto nÃ£o publicado nÃ£o aparece publicamente.

**Testes:** validaÃ§Ã£o de cada enum/quantidade/preÃ§o; publicaÃ§Ã£o e ocultaÃ§Ã£o; saldo de variante; filtros por categoria/tamanho/marca/preÃ§o/texto; consulta pÃºblica nÃ£o inclui campos privados.

### Tarefa 3.2 â€” upload e consulta de imagens

**Arquivos:** `ModaFacil/Catalog/` e implementaÃ§Ã£o de storage em `ModaFacil/Infrastructure/Storage/`; testes `tests/ModaFacil.Tests/Catalog/ProductImageTests.cs`.

- [x] Integrar storage escolhido (abstraÃ§Ã£o com disco local em desenvolvimento e fake em testes; provedor de produÃ§Ã£o pendente). Persistir chave, ordem, MIME real e tamanho.
- [x] Rejeitar mais de oito fotos, arquivo maior que 8 MB, conteÃºdo nÃ£o-imagem e extensÃ£o/MIME divergente.
- [x] Permitir reordenaÃ§Ã£o/exclusÃ£o pelo Admin e servir foto no catÃ¡logo sem expor caminho fÃ­sico.

**Progresso da Fase 3:** domÃ­nio, serviÃ§o, handlers/pÃ¡ginas e migration `AddCatalog` implementados. A busca agora aplica filtros no PostgreSQL, o upload limita concorrÃªncia com transaÃ§Ã£o serializÃ¡vel e a UI Admin permite ajustar saldo fÃ­sico. Storage de produÃ§Ã£o permanece pendente (ADR 0006).

**AceitaÃ§Ã£o:** atÃ© oito imagens vÃ¡lidas sÃ£o exibidas na ordem; invÃ¡lidas sÃ£o recusadas e nÃ£o deixam registro Ã³rfÃ£o.

**Testes:** limites 8/9 arquivos, 8 MB/8 MB+1 byte, tipo invÃ¡lido, chave inexistente e ordenaÃ§Ã£o.

## Fase 4 â€” conversa e oferta

### Tarefa 4.1 â€” conversa persistida e chat em tempo real

**Arquivos:** `ModaFacil/Conversations/`, hub SignalR e autorizaÃ§Ã£o, testes `tests/ModaFacil.Tests/Conversations/`.

- [x] Customer confirmado abre conversa sobre produto; mensagens persistem antes de publicar no grupo SignalR.
- [x] Admin pode consultar/intermediar; Customer acessa apenas as prÃ³prias conversas.
- [x] Validar corpo e tamanho de mensagem com limites definidos na implementaÃ§Ã£o (1..2000 caracteres).
- [x] Link WhatsApp Ã© aÃ§Ã£o manual; nÃ£o criar API de mensagem automÃ¡tica.

**AceitaÃ§Ã£o:** histÃ³rico continua apÃ³s reconexÃ£o; mensagens sÃ³ chegam a participantes autorizados; visitante nÃ£o cria conversa.

**Testes:** leitura e envio por participante; negaÃ§Ã£o de terceiro; autorizaÃ§Ã£o na entrada do grupo SignalR; persistÃªncia e entrega; mensagens invÃ¡lidas; cliente anÃ´nimo.

### Tarefa 4.2 â€” ofertas e decisÃ£o administrativa

**Arquivos:** `ModaFacil/Sales/`, endpoints/pÃ¡ginas e testes `tests/ModaFacil.Tests/Sales/OfferServiceTests.cs`.

- [x] Customer cria oferta com variante, quantidade e preÃ§o proposto.
- [x] Admin aceita ou recusa; sem contraoferta no MVP.
- [x] Snapshot do preÃ§o efetivamente aceito Ã© imutÃ¡vel.
- [x] Oferta pendente nÃ£o reserva estoque.

**Progresso da Fase 4:** conversas/mensagens persistidas, autorizaÃ§Ã£o por participante, cliente SignalR local e oferta implementados. O browser E2E do fluxo ainda serÃ¡ validado na Fase 8.

**AceitaÃ§Ã£o:** comprador acompanha estado; oferta recusada nÃ£o muda estoque; alteraÃ§Ã£o de preÃ§o Ã© bloqueada enquanto hÃ¡ oferta/reserva ativa e permitida apÃ³s encerrar.

**Testes:** criaÃ§Ã£o, aceite, recusa, alteraÃ§Ã£o de preÃ§o com oferta pendente/ativa/encerrada, autorizaÃ§Ã£o e estado invÃ¡lido.

## Fase 5 â€” reserva e concorrÃªncia

### Tarefa 5.1 â€” aceite atÃ´mico e reserva manual

**Arquivos:** `ModaFacil/Sales/`, escrita condicional EF/provider, testes de integraÃ§Ã£o `tests/ModaFacil.Tests/Sales/ReservationServiceTests.cs`.

- [x] Aceite de oferta e incremento de reservado ocorrem em uma transaÃ§Ã£o.
- [x] Bloquear quantidade insuficiente e concorrÃªncia com token/atualizaÃ§Ã£o condicional do provider real.
- [x] Calcular fim do dia com timezone configurÃ¡vel (`Store:TimeZoneId`, padrÃ£o `America/Porto_Velho`) e salvar UTC.
- [x] Passou `ExpiresAtUtc`: mostrar â€œaguardando liberaÃ§Ã£o manualâ€, sem job liberar saldo.
- [x] Cancelamento do comprador antes do pagamento libera quantidade; Admin pode liberar reserva vencida e registrar aÃ§Ã£o.

**Progresso da Fase 5:** entidades e atualizaÃ§Ã£o condicional PostgreSQL persistidas; testes de concorrÃªncia usam DbContexts independentes contra banco descartÃ¡vel real. `SemaphoreSlim` continua exclusivamente como conveniÃªncia do provider InMemory. Confirmar fuso antes de produÃ§Ã£o.

**AceitaÃ§Ã£o:** duas tentativas simultÃ¢neas para a Ãºltima unidade produzem no mÃ¡ximo uma reserva; nenhuma falha deixa saldo parcialmente alterado; estoque sÃ³ volta quando regra de cancelamento permite.

**Testes:** integraÃ§Ã£o paralela com o provider escolhido; sem saldo; quantidade parcial; timeout/transaÃ§Ã£o rollback; limite de fuso/virada do dia; liberaÃ§Ã£o manual; cancelamento antes do pagamento.

## Fase 6 â€” pagamento e venda

### Tarefa 6.1 â€” confirmar pedido e abrir WhatsApp

**Arquivos:** `ModaFacil/Sales/`, tela de confirmaÃ§Ã£o, builder de mensagem/URL, testes `tests/ModaFacil.Tests/Sales/WhatsAppOrderLinkTests.cs`.

- [x] ApÃ³s oferta aceita, permitir ao Customer confirmar tamanho/cor, quantidade e local e confirmar o pedido.
- [x] Gerar nÃºmero do pedido e URL codificada para WhatsApp da equipe.
- [x] Incluir produto, valor aceito, tamanho/cor, quantidade, local e nÃºmero do pedido.
- [x] Deixar explÃ­cito na UI que WhatsApp abre rascunho e o cliente precisa tocar em enviar.
- [x] NÃ£o marcar pagamento, mensagem enviada ou venda concluÃ­da a partir do link.

**AceitaÃ§Ã£o:** cliente confirma os dados e abre o texto pronto com valores do banco; mensagem estÃ¡ URL-encoded; o estado permanece sem pagamento atÃ© aÃ§Ã£o Admin; conta nÃ£o autorizada nÃ£o confirma pedido alheio.

**Testes:** conteÃºdo completo/escaping Unicode e espaÃ§os; URL com nÃºmero correto da equipe; campos faltantes recusados; link nÃ£o muda pagamento; cliente alheio recebe 403.

### Tarefa 6.2 â€” registrar pagamento e reembolso externos

**Arquivos:** `ModaFacil/Payments/`, aÃ§Ãµes Admin de pagamento/cancelamento/devoluÃ§Ã£o, testes `tests/ModaFacil.Tests/Payments/ManualPaymentRecordTests.cs`.

- [x] Admin registra pagamento que foi combinado/realizado externamente, conforme mÃ©todos aprovados.
- [x] Admin registra referÃªncia nÃ£o sensÃ­vel, valor, mÃ©todo/canal se definidos e momento da confirmaÃ§Ã£o.
- [x] Registrar cancelamento antes/depois de pagamento, decisÃ£o Admin e reembolso externo efetivamente feito.
- [x] Nunca marcar pago por abertura do link ou texto enviado no WhatsApp.

**Progresso da Fase 6:** link manual configurÃ¡vel; pagamento sÃ³ Ã© registrado apÃ³s pedido confirmado com reserva ativa; unicidade por venda e transiÃ§Ã£o condicional protegem duplicidade concorrente. Nenhum gateway ou interaÃ§Ã£o real com WhatsApp foi adicionado.

**AceitaÃ§Ã£o:** somente Admin confirma pagamento externo; estados e histÃ³rico sÃ£o persistidos; texto/abertura de WhatsApp nÃ£o altera pagamento; reembolso fica registrado apenas depois de executado externamente.

**Testes:** autorizaÃ§Ã£o Customer/Admin; valor invÃ¡lido; registro duplicado; cancelamento pago/sem pagamento; refund registrado; estados apÃ³s expiraÃ§Ã£o da reserva.

## Fase 7 â€” encontro, conclusÃ£o e devoluÃ§Ã£o

### Tarefa 7.1 â€” reuniÃ£o e conclusÃ£o de venda

**Arquivos:** `ModaFacil/Sales/`, `ModaFacil/Meetings/` (ou campos simples em Sale), testes `tests/ModaFacil.Tests/Sales/CompletionTests.cs`.

- [x] Guardar local combinado em `Sale.MeetingLocation`; sem inventar endereÃ§o fixo.
- [x] Admin pode atualizar o local e marcar a venda concluÃ­da.
- [x] Na conclusÃ£o, reduzir saldo fÃ­sico e reservado atomicamente; comando repetido Ã© idempotente.

**AceitaÃ§Ã£o:** estado concluÃ­do sÃ³ por Admin; nenhuma unidade continua reservada nem aparece disponÃ­vel apÃ³s venda concluÃ­da.

**Testes:** `CompletionAndAftercareTests` e `PostgresConcurrencyTests` cobrem transiÃ§Ã£o, saldo e concorrÃªncia. ValidaÃ§Ã£o final executada: sete testes de integraÃ§Ã£o PostgreSQL dentro da suÃ­te completa.

### Tarefa 7.2 â€” pedido de cancelamento/devoluÃ§Ã£o e inspeÃ§Ã£o

**Arquivos:** `ModaFacil/Sales/SaleAftercareService.cs`, `ModaFacil/Sales/SaleAftercareRequest.cs`, handlers da conversa e testes em `tests/ModaFacil.Tests/Sales/`.

- [x] Customer solicita cancelamento pago prÃ©-encontro; Admin aceita/recusa e registra reembolso externo executado.
- [x] Customer solicita devoluÃ§Ã£o apÃ³s conclusÃ£o sem prazo automÃ¡tico configurado.
- [x] Admin decide caso a caso; reembolso externo precede inspeÃ§Ã£o.
- [x] Admin registra recebimento e, em etapa separada, inspeÃ§Ã£o e decisao de reposiÃ§Ã£o; somente a decisÃ£o de reposiÃ§Ã£o incrementa estoque.

**AceitaÃ§Ã£o:** refund precede inspeÃ§Ã£o; unidade nÃ£o reaparece no catÃ¡logo antes de inspeÃ§Ã£o; decisÃ£o e atores ficam auditÃ¡veis.

**Testes:** `CompletionAndAftercareTests`; estados, autorizaÃ§Ã£o, reembolso e inspeÃ§Ã£o validados. ConcorrÃªncia de estoque coberta em PostgreSQL real; fluxos de pÃ³s-venda tambÃ©m executados com EF InMemory, sem alegar prova de concorrÃªncia para esses fluxos.

## Fase 8 â€” verificaÃ§Ã£o de MVP e operaÃ§Ã£o

### Tarefa 8.1 â€” executar regressÃ£o e revisar seguranÃ§a

**Arquivos:** conjunto de testes e documentaÃ§Ã£o operacional.

- [ ] Executar todos os testes unitÃ¡rios e integraÃ§Ã£o no provider selecionado.
- [ ] Rodar fluxo de ponta a ponta: visitante filtra catÃ¡logo â†’ confirma e-mail/cria conta â†’ conversa â†’ oferta â†’ Admin aceita â†’ reserva â†’ cliente confirma dados e abre mensagem WhatsApp â†’ equipe combina e registra pagamento externo â†’ equipe conclui â†’ pedido de devoluÃ§Ã£o â†’ refund externo registrado â†’ inspeÃ§Ã£o â†’ estoque decidido.
- [ ] Revisar acesso pÃºblico/privado, AdminOnly, limite de imagens, mensagem WhatsApp, logs sem OTP/dados sensÃ­veis e tratamento de erros.
- [ ] Documentar variÃ¡veis de ambiente, secrets externos, migraÃ§Ã£o e procedimento de backup/restore.

**AceitaÃ§Ã£o:** fluxo MVP demonstrÃ¡vel, testes passam no banco compatÃ­vel com produÃ§Ã£o, nenhum segredo estÃ¡ versionado, backup e restauraÃ§Ã£o foram exercitados antes de produÃ§Ã£o.

## EstratÃ©gia de testes

- **Unidade:** regras de oferta, transiÃ§Ãµes, preÃ§o, reembolso/devoluÃ§Ã£o e cÃ¡lculo de disponibilidade.
- **IntegraÃ§Ã£o com banco:** EF Core e migraÃ§Ãµes no provider escolhido; constraints e concorrÃªncia de estoque com duas conexÃµes/tarefas simultÃ¢neas.
- **API/UI:** usuÃ¡rio anÃ´nimo, Customer confirmado, Customer nÃ£o confirmado e Admin; dados privados nunca aparecem no catÃ¡logo.
- **SignalR:** conexÃ£o autenticada e autorizaÃ§Ã£o por conversa, persistÃªncia e reconexÃ£o.
- **WhatsApp:** testar sÃ³ montagem/URL codificada e estado do pedido. NÃ£o abrir WhatsApp real em testes; o cliente envia manualmente.
- **Pagamento:** testar somente registro manual autorizado, transiÃ§Ãµes e referÃªncia externa; nÃ£o executar pagamentos reais automatizados.
- **Upload:** nÃºmero/tamanho/tipo, ordem, autorizaÃ§Ã£o e falha no storage.
- **E2E manual ou automatizado:** compra, pagamento presencial, cancelamento, venda concluÃ­da e devoluÃ§Ã£o aprovada com refund antes da inspeÃ§Ã£o.
- Testes nÃ£o devem depender de WhatsApp real. E-mail e armazenamento devem usar fake/local nos testes.

## DependÃªncias entre fases

```text
Fase 0 (decisÃµes)
  -> Fase 1 (net10, soluÃ§Ã£o, testes)
  -> Fase 2 (banco, conta, Admin)
  -> Fase 3 (catÃ¡logo)
  -> Fase 4 (conversa/oferta)
  -> Fase 5 (reserva concorrente)
  -> Fase 6 (pagamento)
  -> Fase 7 (conclusÃ£o/devoluÃ§Ã£o)
  -> Fase 8 (regressÃ£o/operaÃ§Ã£o)
```

Registro de pagamentos externos pode comeÃ§ar apÃ³s Fase 5; nÃ£o hÃ¡ checkout online no MVP. Link WhatsApp requer nÃºmero da equipe e semÃ¢ntica definida para a data. CatÃ¡logo local e UI podem ser desenvolvidos apÃ³s fechar UI/provider, mas upload de produÃ§Ã£o aguarda storage. NÃ£o iniciar implementaÃ§Ã£o antes da aprovaÃ§Ã£o deste plano.
