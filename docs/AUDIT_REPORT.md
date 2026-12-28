# Auditoria técnica do ModaFácil

**Data da atualização:** 28/12/2026
**Branch verificada:** `feature/modafacil-phase-8`
**Escopo:** revisão das Fases 1–8, validação PostgreSQL, navegador, assets, backup/restauração e correções de regressão. Nenhum deploy ou merge foi feito neste ciclo.

## Estado inicial e método

O trabalho anterior auditou as Fases 1–6 e implementou a Fase 7. Neste ciclo foi lido o estado atualizado do repositório e usado Playwright CLI com PostgreSQL local descartável, conta/peça/cliente sintéticos e sem acessar serviços externos. As screenshots da página vazia foram preservadas como linha de base de conteúdo; screenshots com peça sintética estão em `docs/artifacts/phase8/`.

No início desta fase, o restore apresentava NU1900 porque variáveis globais de proxy apontavam para `http://127.0.0.1:9`. Após removê-las somente no processo de restauração, `dotnet restore ModaFacil.slnx` concluiu sem NU1900 e sem desabilitar a auditoria de vulnerabilidades.

## Situação por fase

| Fase | Classificação auditada | Evidência e observação |
|---|---|---|
| 1 — fundação | Implementada e validada | `ModaFacil.slnx`, `ModaFacil/Program.cs`, configuração e `ApplicationSmokeTests.cs`; aplicação inicia e assets locais são verificados pelo smoke test. |
| 2 — identidade e persistência | Implementada e validada, com limite operacional | `ModaFacil/Accounts/EmailVerificationService.cs`, `ModaFacil/Infrastructure/Persistence/ModaFacilDbContext.cs`, políticas em `Program.cs` e `EmailVerificationTests.cs`. Fluxos e regras OTP têm testes; envio de e-mail de produção continua decisão pendente. |
| 3 — catálogo | Implementada e validada após correção | `ModaFacil/Catalog/CatalogService.cs`, páginas `Pages/Catalog` e `Pages/Admin/Catalog`; busca/filtros agora são aplicados no banco. Upload é limitado e transacional; produção ainda precisa escolher storage. |
| 4 — conversas | Implementada e validada | `ModaFacil/Conversations`, Hub e `Pages/Conversations/Details.cshtml`; browser confirmou persistência, envio/recebimento entre sessões sintéticas, conexão SignalR e histórico após recarga. |
| 5 — ofertas e reservas | Implementada e validada em PostgreSQL para concorrência crítica | `ModaFacil/Sales/OfferService.cs`, `ReservationService.cs` e `PostgresConcurrencyTests.cs`: ofertas concorrentes não reservam duas vezes a última unidade; release concorrente não reduz estoque duas vezes. SemaphoreSlim permanece somente no caminho InMemory. |
| 6 — pagamento externo e WhatsApp | Implementada e validada após correção | `ModaFacil/Payments/PaymentService.cs`, `WhatsAppOrderLinkTests.cs`, `ManualPaymentRecordTests.cs` e testes PostgreSQL. Pagamento é externo e só Admin registra; WhatsApp usa link com mensagem pré-preenchida manual, sem data, sem automação. |
| 7 — encontro, conclusão e pós-venda | Implementada neste ciclo e validada | `SaleCompletionService`, `SaleAftercareService`, handlers da conversa, migration e testes unitários/integração. Conclusão é idempotente; cancelamento/devolução exige decisão Admin, reembolso externo registrado e inspeção antes de eventual reposição. |
| 8 — estabilização | Implementada e validada tecnicamente | Build, 73 testes, 11 casos PostgreSQL, migrations em banco novo, assets, E2E sintético e backup/restauração descartáveis. Não significa aptidão para produção: e-mail, storage, hospedagem, fuso e administração de usuários permanecem pendentes. |

## Inconsistências encontradas e correções

| ID | Severidade | Evidência/problema | Impacto | Solução e teste | Estado |
|---|---|---|---|---|---|
| AUD-01 | P1 | `Payments/PaymentService.cs`: validação anterior permitia registrar pagamento sem pedido confirmado/reserva ativa; corrida de duas gravações podia duplicar o registro. | Estado financeiro incorreto e registro duplicado. | Verificação de estado e reserva, transição condicional em transação e índice único de pagamento por venda. `ManualPaymentRecordTests` e `PostgresConcurrencyTests.Concurrent_payment_records_create_one_external_payment`. | Corrigido; validado. |
| AUD-02 | P1 | Caminho de ofertas precisava ser validado com banco relacional real; testes InMemory/Semaphore não demonstravam exclusão concorrente em produção. | Risco de sobre-reserva da última unidade. | Testes PostgreSQL com dois DbContexts independentes e banco descartável. | Cobertura real adicionada; validado. |
| AUD-03 | P1 | Fluxos de conclusão/pós-venda da Fase 7 não existiam. | Venda paga não podia ser concluída com baixa consistente, nem havia fluxo auditável de cancelamento/devolução. | Serviços, entidades, eventos, UI e migrations adicionados; testes de estado, estoque, idempotência, refund/inspeção e autorização. | Implementado; validado. |
| AUD-04 | P2 | Upload concorrente podia ultrapassar o máximo de oito imagens; limpeza de arquivo e banco precisava abranger falha de commit. | Registros/arquivos órfãos ou regra de quantidade violada. | Upload agora serializa contagem e gravação em transação; armazenamento é removido quando a persistência falha. Teste PostgreSQL concorrente inicia com sete arquivos e verifica limite e ausência de órfãos. | Corrigido; validado. |
| AUD-05 | P2 | Busca pública carregava produtos e aplicava parte dos filtros em memória. | Trabalho desnecessário e filtragem inconsistente conforme volume. | Consulta composta agora filtra no PostgreSQL. | Corrigido; build/testes passam. |
| AUD-06 | P2 | Hub SignalR existia sem cliente conectado na página de conversa. | Mensagens não tinham atualização em tempo real na interface. | Cliente SignalR local, reentrada após reconexão e fallback HTTP. `ApplicationSmokeTests` verifica asset local; testes de conversa cobrem autorização/persistência. | Corrigido; não há E2E de navegador. |
| AUD-07 | P2 | Reenvios OTP concorrentes podiam substituir código após duas requisições observarem o mesmo cooldown. | Código enviado poderia deixar de ser o código vigente. | Versão concorrente e comparação da versão observada antes de substituir; conflitos EF impedem gravação concorrente. `EmailVerificationTests` cobre cooldown, troca, senha e uso único. | Corrigido; validação unitária executada. Concorrência OTP PostgreSQL não tem teste dedicado. |
| AUD-08 | P2 | Handler de pagamento não era exclusivo Admin e limite multipart não estava explícito na configuração. | Possibilidade de tentativa não autorizada e limite dependente de defaults. | Autorização de Admin testada; `FormOptions.MultipartBodyLengthLimit` configurado em `Program.cs`. | Corrigido; validado por testes/build. |
| AUD-09 | P2 | Página pública anunciava catálogo futuro apesar do catálogo já existir; filtros e variações tinham controles sem rótulos explícitos. | Orientação confusa e acessibilidade reduzida. | CTA atualizado e labels explícitos nos formulários. | Corrigido; sem validação automatizada visual em browser. |
| AUD-10 | P3 | Plano e documentos descreviam Fase 7 como pendente e divergiam do fluxo de pagamento atual. | Planejamento não representava o software. | `IMPLEMENTATION_PLAN.md`, arquitetura, banco, ADRs, README e operações revisados. | Corrigido; revisão documental feita. |
| AUD-11 | P1 | Pedido de cancelamento lia estado da venda e inseria solicitação sem serialização com a conclusão; duas requisições podiam deixar solicitação pendente numa venda concluída. | Solicitação sem fluxo válido e bloqueio/risco de decisão impossível. | Solicitação agora bloqueia a linha da venda em transação serializável; conclusão continua verificando solicitação ativa na transição; índice único mantém uma solicitação ativa. `PostgresConcurrencyTests.Concurrent_cancellation_request_and_completion_cannot_leave_request_on_completed_sale` e `Concurrent_duplicate_aftercare_requests_create_only_one_active_request`. | Corrigido; ambos validados em PostgreSQL. |
| AUD-12 | P2 | Recebimento e inspeção estavam na mesma operação e timestamp. | Não havia histórico separado do recebimento físico e da avaliação. | Novo estado `ReceivedAwaitingInspection`, ação Admin de recebimento, inspeção posterior e eventos separados. Migration corretiva mantém estados existentes e amplia índice de solicitação ativa. `CompletionAndAftercareTests`. | Corrigido; testes executados. |

Não foi identificada vulnerabilidade P0 ou problema P1 remanescente que bloqueie a entrega da Fase 7.

## Implementação da Fase 7

`SaleCompletionService` permite definir local e concluir somente venda paga/reservada. A conclusão consome estoque físico e reservado na mesma transação, registra evento e aceita repetição sem novo efeito. A transição bloqueia venda com solicitação ativa de cancelamento.

`SaleAftercareService` oferece pedido de cancelamento pago antes do encontro e pedido de devolução após conclusão, sem prazo automático. Admin aprova/recusa; o pagamento externo é reembolsado e registrado antes de liberar/inspecionar. Recebimento e inspeção são registrados pelo Admin; somente a decisão explícita de reposição incrementa o estoque. Eventos preservam atores e mudanças. A interface está nos detalhes da conversa.

Migrations adicionadas: `20261224123305_AddSaleCompletionAndAftercare` e `20261224132221_KeepReceivedReturnsActive`, incluindo eventos, pedidos de pós-venda, índices/relacionamentos e unicidade de pagamento. `dotnet ef migrations has-pending-model-changes` confirmou que o snapshot corresponde ao modelo.

## Validações finais

- `dotnet restore ModaFacil.slnx`: passou sem NU1900 depois de remover os proxies inválidos somente do processo.
- `dotnet build ModaFacil.slnx -c Release -m:1 --no-restore`: passou, 0 avisos e 0 erros.
- `dotnet test ModaFacil.slnx -c Release -m:1 --no-build --no-restore`: **73 aprovados, 0 falhos, 0 ignorados**. Foram executados 11 testes com PostgreSQL real (18.7), conexões independentes e schemas descartáveis.
- `dotnet ef database update`: aplicou as sete migrations, incluindo `AddSaleCompletionAndAftercare` e `KeepReceivedReturnsActive`, num banco novo. `dotnet ef migrations has-pending-model-changes` confirmou snapshot atual.
- `npm run build:css` e `npm run build:client`: passaram.
- Playwright percorreu cadastro/confirmação/login/logout, catálogo e filtros, conversa SignalR, mensagem, oferta, aceite/reserva, confirmação e texto WhatsApp, pagamento externo sintético com centavos, conclusão, cancelamento pago, devolução, reembolso e inspeção. Cliente recebeu acesso negado ao painel Admin.
- Link `wa.me` foi inspecionado como texto e não aberto. Não houve pagamento ou reembolso real.
- `pg_dump -Fc` e `pg_restore` foram testados entre bancos descartáveis. A cópia restaurada continha 1 produto, 2 vendas e 2 registros de pagamento.
- Screenshots baseline e pós-fluxo estão em `docs/artifacts/phase8/` para 375, 390, 768, 1024, 1366 e 1920 px; imagens extras incluem detalhe de produto, login, cadastro Admin e conversa.

## Pendências e riscos restantes

1. Escolher hospedagem e provedor de e-mail transacional; nenhum fornecedor foi aprovado/configurado.
2. Selecionar armazenamento de fotos para produção. O armazenamento atual é local em desenvolvimento e o diretório precisa de backup separado do PostgreSQL.
3. Confirmar fuso da operação, horário de fechamento da reserva, local/endereço e política de divulgação. O valor atual `America/Porto_Velho` é somente default técnico.
4. Definir métodos/comprovantes registrados para pagamento externo. Não há checkout ou gateway no MVP.
5. Definir o que significa “administrar usuários” no MVP. O requisito não lista ações e não existe tela de usuários; decisão perguntada ao proprietário.
6. Não há cenário dedicado PostgreSQL de corrida de inspeção/reembolso ou OTP; as regras têm cobertura unitária e de integração não concorrente. A concorrência de estoque, aceite, pagamento e conclusão tem cobertura PostgreSQL.
7. A aplicação emite um aviso EF Core `MultipleCollectionIncludeWarning` ao carregar conversa com múltiplas coleções. O volume de referência é pequeno; revisar `AsSplitQuery` se essa consulta crescer.
8. O browser registrou `favicon.ico` 404 e aviso de autocomplete no formulário de confirmação. São diagnósticos visuais secundários; não quebraram os fluxos.

## Estado final da Fase 8

A estabilização técnica está concluída. A classificação é **Apto para homologação**, não produção: os fluxos centrais foram exercitados em ambiente isolado, mas as integrações operacionais e a administração de usuários ainda precisam de decisão/configuração.

Detalhes de falhas encontradas e corrigidas neste ciclo constam na seção seguinte e em `docs/TEST_REPORT.md`.

### Achados adicionados na Fase 8

| ID | Severidade | Arquivo/local | Evidência e impacto | Correção/teste | Status |
|---|---|---|---|---|---|
| AUD-13 | P1 | `ModaFacil/Pages/Conversations/Details.cshtml.cs`, handler `OnPostRecordPaymentAsync` | Valor de pagamento renderizado como decimal HTML era rejeitado quando tinha centavos. E2E com R$ 80,50 exibiu divergência e impedia registrar pagamento. | Handler parseia o texto HTML com `InvariantCulture`; regressão `Payment_page_accepts_decimal_amount_with_html_number_separator` e E2E com R$ 80,50 passaram. | Corrigido e validado. |
| AUD-14 | P2 | `tests/ModaFacil.Tests/Infrastructure/PostgresTestDatabase.cs`, teardown | `DROP DATABASE ... WITH (FORCE)` travou na barreira `ProcSignalBarrier` do PostgreSQL 18.7 Windows e expirou em várias limpezas. | Cada teste agora usa schema único e remove o schema em teardown; 11 casos PostgreSQL e a suíte 73/73 passaram. | Corrigido e validado. |
| AUD-15 | P2 | `README.md`, `docs/IMPLEMENTATION_PLAN.md`, `docs/AUDIT_REPORT.md`, `docs/PHASE2_OPERATIONS.md` | Arquivos continham mojibake e estado de fase/testes obsoleto. | UTF-8 corrigido e estado/documents sincronizado com resultados atuais. | Corrigido. |
| AUD-16 | P2 | `ModaFacil/Pages/Admin/` | Não há página de gestão de contas. O requisito aprovado “administrar usuários” não define ações (por exemplo, consultar, bloquear ou desbloquear). | Não foi inventada uma regra administrativa. A decisão foi enviada ao proprietário; testes de autorização confirmam que Cliente recebe acesso negado a Admin. | Pendente de decisão. |
| AUD-17 | P2 | `ModaFacil/Pages/Shared/_Layout.cshtml` | O limite global `max-w-3xl` deixava catálogo e administração estreitos em desktop, com grande área vazia. | Layout comum ampliado para `max-w-6xl`; edição de anúncios e formulários de conta mantêm limites de leitura próprios. Playwright verificou as páginas em mobile/desktop e não encontrou overflow. | Corrigido e validado visualmente. |
| AUD-18 | P2 | `ModaFacil/Pages/Catalog/Index.cshtml`, grupo de ações dos filtros | Texto ampliado a 32 px em 320 px fazia “Limpar” ultrapassar a largura disponível. | Adicionado `flex-wrap`; `design-taste-frontend`/`look.mjs` repetido passou sem overflow de reflow. Playwright confirmou larguras 375–1920 px. | Corrigido e validado. |
| AUD-19 | P2 | `ModaFacil/Pages/Account/Confirm.cshtml` | Os formulários de confirmação e reenvio renderizavam IDs duplicados para o e-mail. | ID próprio `ResendEmail` no campo oculto. Taste e Playwright repetidos confirmaram zero IDs duplicados e sem overflow em 375/1366 px. | Corrigido e validado. |

## Continuação da auditoria visual

A skill `.agents/skills/design-taste-frontend/SKILL.md` foi encontrada e utilizada com Playwright CLI. O catálogo, detalhe, Admin e conversa foram inspecionados com telas reais e capturas em `docs/artifacts/phase8/visual-after/`. Foram percorridos filtros combinados, detalhes e acesso de visitante, login/cadastro/confirmação, conversa/mensagem, oferta/aceite, reserva e confirmação do pedido. O link WhatsApp foi inspecionado sem abrir. O Taste reportou apenas heurísticas de quantidade de seções/texto disperso para catálogo/detalhe; a tela é um fluxo funcional de catálogo e mantém as informações necessárias para escolher a peça. Dashboard não teve achados. Testes do relatório registram larguras, overflow e evidência visual.
