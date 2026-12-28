# Relatório de testes — estabilização do MVP

**Data:** 28/12/2026  
**Branch:** `feature/modafacil-phase-8`  
**Ambiente:** Windows, .NET 10, PostgreSQL 18.7 local descartável, dados sintéticos.

## Resultado automatizado

| Verificação | Resultado | Evidência |
|---|---:|---|
| `dotnet restore ModaFacil.slnx` | Passou, sem NU1900 | Restore com os proxies inválidos removidos apenas do processo; auditoria NuGet permaneceu ativa. |
| `dotnet build ModaFacil.slnx -c Release -m:1 --no-restore` | Passou, 0 avisos e 0 erros | Build da solução Release. |
| `dotnet test ModaFacil.slnx -c Release -m:1 --no-build --no-restore` | **73 passaram, 0 falharam, 0 ignorados** | Inclui 11 cenários contra PostgreSQL real. |
| Migrations | Passou | Banco novo recebeu as sete migrations; `has-pending-model-changes` não encontrou diferença no snapshot. |
| `npm run build:css` | Passou | Assets Tailwind. |
| `npm run build:client` | Passou | Cliente SignalR local. |
| Backup/restauração | Passou | `pg_dump -Fc` e `pg_restore` em bancos descartáveis; destino preservou 1 produto, 2 vendas e 2 pagamentos sintéticos. |

Na última repetição, a primeira chamada sem `MODAFACIL_TEST_POSTGRES_ADMIN` marcou corretamente os 11 testes PostgreSQL como ignorados (62 passaram). Com a conexão do cluster descartável em `127.0.0.1:55435` definida somente para o processo, a execução completa seguinte passou: 73 aprovados, zero falhas e zero ignorados.

O teardown dos testes PostgreSQL foi alterado para schemas isolados porque `DROP DATABASE ... WITH (FORCE)` ficou preso na barreira ProcSignalBarrier no PostgreSQL 18.7 para Windows. A suíte confirmou limpeza e isolamento com schemas exclusivos. O PostgreSQL usado é local e descartável; não foi usado banco compartilhado ou de produção.

## Fluxos de navegador percorridos

Playwright CLI percorreu páginas locais com conta Admin, cliente e produto sintéticos:

- Visitante abriu catálogo, aplicou busca/filtros combinados, abriu detalhe e tentou negociar sem login; foi encaminhado à autenticação com retorno à operação.
- Cliente registrou conta, confirmou e-mail usando a caixa local de desenvolvimento, autenticou e encerrou a sessão.
- Cliente e Admin conversaram; mensagens persistiram e a sessão autenticada de Admin recebeu atualização SignalR. Reabertura da conversa mostrou o histórico.
- Cliente criou oferta; Admin aceitou e a unidade ficou reservada.
- Cliente confirmou dados e local do pedido. O href foi inspecionado: número `5569992117425`, pedido, produto, valor, variação, quantidade e local; sem data. O link não foi aberto e nenhuma mensagem foi enviada.
- Admin registrou pagamento externo sintético, inclusive R$ 80,50, concluiu venda e tratou devolução, reembolso sintético, recebimento e inspeção.
- Segundo fluxo percorreu solicitação de cancelamento depois do pagamento, decisão Admin, registro de reembolso externo sintético e liberação da unidade.
- Cliente tentou acessar `/Admin/Catalog` e recebeu o fluxo de acesso negado.

Nenhum pagamento, reembolso ou envio de WhatsApp real ocorreu. Testes de browser não cobriram navegação deliberada em todas as páginas administrativas de usuários, pois essa tela não existe e a regra de gestão não foi definida.

## Viewports e screenshots

O catálogo foi capturado em 375, 390, 768, 1024, 1366 e 1920 px. Há referências de catálogo vazio em `artifacts/phase8/before-empty-catalog/` e catálogo com dado sintético em `artifacts/phase8/after-catalog/`. Detalhes, login, cadastro de produto e conversa estão em `artifacts/phase8/after-flows/`.

As imagens `before-empty-catalog` são uma linha de base visual com catálogo vazio capturada antes da inclusão da peça sintética; não representam uma comparação antes/depois de código. Inspeção visual manual incluiu catálogo em 375/1920 px, detalhe em 375/1366 px, cadastro Admin em 375 px e conversa Admin em 1366 px. Observou-se layout empilhado em celular, conteúdo centralizado em desktop e sem overflow horizontal visível nessas telas.

## Falhas encontradas e regressões

- Pagamento com centavos era rejeitado pelo input numérico HTML devido à diferença entre representação do navegador e cultura de parsing do servidor. Corrigido em `DetailsModel.OnPostRecordPaymentAsync`; `Payment_page_accepts_decimal_amount_with_html_number_separator` e E2E com R$ 80,50 passaram.
- Teardown de banco de teste travava no PostgreSQL 18.7 Windows. Substituído por schema exclusivo; 11 testes PostgreSQL e a suíte inteira passaram.
- Restore emitia NU1900 enquanto proxies herdados apontavam para `127.0.0.1:9`. Restore repetido sem esses proxies no processo passou sem NU1900 e sem suprimir a auditoria.

## Diagnósticos e limites

- EF Core registrou `MultipleCollectionIncludeWarning` ao carregar conversa com várias coleções; não foi silenciado. Com a escala prevista, permanece risco de consulta; avaliar `AsSplitQuery` com medição antes de alterar.
- Browser reportou `favicon.ico` 404 e aviso de autocomplete no formulário de confirmação. Não impediram os fluxos e não foram tratados como aprovados por teste automatizado.
- Não há teste PostgreSQL específico para concorrência de OTP nem corrida de reembolso/inspeção. Essas regras têm testes não concorrentes; concorrência de estoque, ofertas, pagamentos e pós-venda está nos testes PostgreSQL existentes.
- A validação visual não executou auditoria automatizada de acessibilidade nem cobertura de cada tela em todas as seis larguras. A evidência acima delimita o que foi inspecionado.
- Uma tentativa de abrir uma nova sessão Playwright depois da captura de evidências falhou porque o ambiente bloqueou a criação do log do daemon do navegador (`EPERM`). Os fluxos e screenshots descritos acima foram capturados durante a execução E2E anterior, não nessa tentativa.

**Classificação técnica:** apto para homologação. A evidência não qualifica o sistema para produção enquanto infraestrutura e regras pendentes não forem decididas e configuradas.
