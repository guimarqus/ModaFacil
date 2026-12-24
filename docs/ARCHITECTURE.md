# Arquitetura do MVP do ModaFácil

**Status:** monólito modular aprovado; Fases 1–7 implementadas. Provedores de produção de e-mail e imagens, hospedagem e operação seguem pendentes.

**Fonte dos requisitos:** [`AGENTS.md`](../AGENTS.md), na raiz Git do repositório.

## Contexto atual

- `ModaFacil/ModaFacil.csproj` é o único projeto de aplicação e usa `net10.0`.
- A aplicação declara `Microsoft.AspNetCore.OpenApi` 10.0.14.
- `ModaFacil.slnx` é a solução canônica e inclui a aplicação e `tests/ModaFacil.Tests`.
- `tests/ModaFacil.Tests` usa xUnit e `Microsoft.AspNetCore.Mvc.Testing` para verificar a inicialização HTTP da aplicação.
- A aplicação contém Identity, catálogo, imagens locais em desenvolvimento, conversas/SignalR, ofertas, reservas, pagamentos externos, conclusão e pós-venda. As migrations estão versionadas em `ModaFacil/Infrastructure/Persistence/Migrations/`.
- A arquitetura de alto nível foi aprovada: aplicação modular em um único deployável, .NET 10 LTS, Razor Pages, Tailwind CSS, EF Core/PostgreSQL, chat persistido em tempo real e armazenamento externo de fotos. Pagamentos externos serão registrados manualmente.

## Objetivos arquiteturais

1. Entregar o MVP para até 100 clientes e 500 peças sem infraestrutura distribuída.
2. Permitir catálogo público e ações autenticadas de conversa, oferta e negociação.
3. Impedir duas reservas simultâneas sobre o mesmo saldo de uma variação.
4. Entregar ao WhatsApp da equipe um rascunho com dados confirmados do pedido e registrar manualmente pagamentos/cancelamentos/devoluções.
5. Manter integrações externas atrás de responsabilidades pequenas, sem criar infraestrutura de microsserviços.

## Alternativas de arquitetura

| Alternativa | Vantagens | Custos e limites | Estado |
|---|---|---|---|
| ASP.NET Core modular em um deployável, com UI server-rendered | Um projeto de produção, C# no servidor e UI, menos configuração e operação | Interações dinâmicas do chat exigem cliente SignalR e JavaScript pequeno | Modular monolith e Razor Pages aprovados |
| API .NET e SPA separada | Flexibilidade visual e separação de deploys | Duas aplicações, autenticação entre origens, mais tooling e operação solo | Não recomendada para o MVP |
| Microserviços | Escala e deploy independente por serviço | Banco, rede, observabilidade e falhas distribuídas sem benefício para a escala prevista | Excluída pelo requisito |

### Interface aprovada

Usar Razor Pages no próprio ASP.NET Core e Tailwind CSS compilado para arquivo estático. Endpoints JSON e SignalR serão usados somente onde a interação exigir.

Blazor Web App é alternativa se o proprietário preferir UI principalmente em C#, mas adiciona modelo de componentes e circuito interativo. Uma SPA independente não é indicada para este escopo.

## Organização proposta

### Projetos

- `ModaFacil/ModaFacil.csproj`: aplicação web, API interna, regras do MVP, persistência e integrações. Um deploy de produção.
- `tests/ModaFacil.Tests/ModaFacil.Tests.csproj`: testes de unidade e integração. Projeto de teste, não é serviço ou deploy adicional.
- Não criar bibliotecas `Domain`, `Application` ou `Infrastructure` separadas no início. As fronteiras ficam em pastas por módulo no único projeto; extrair assemblies somente se houver necessidade demonstrada.

### Pastas e responsabilidades

```text
ModaFacil/
  Accounts/          identidade, verificação de e-mail, políticas de acesso
  Catalog/           produtos, categorias, variações, fotos, consulta pública
  Conversations/     conversas, mensagens, autorização do chat, SignalR hub
  Sales/             ofertas, aceite/recusa, reserva, conclusão e cancelamento
  Payments/          registros manuais de pagamentos externos
  Sales/             ofertas, reservas, conclusão e pós-venda
  Infrastructure/    DbContext, EF configurations, e-mail e fotos
  Pages/             interface web Razor Pages
  Controllers/       endpoints JSON que forem necessários
  Program.cs         composição, middleware, rotas, autenticação e políticas
tests/
  ModaFacil.Tests/   unidade e integração
docs/
```

Cada módulo guarda seus contratos de entrada/saída e regras. `Infrastructure` implementa acesso ao banco e integrações; não deve concentrar regra de negócio. `Program.cs` registra os serviços e middlewares, sem implementar fluxos.

## Responsabilidades e dependências entre módulos

| Módulo | Responsabilidade | Depende de |
|---|---|---|
| Accounts | Conta, e-mail verificado, telefone de contato, perfil Admin/Customer e autorização | EF Core, provedor de e-mail |
| Catalog | Catálogo público, cadastro administrativo, categoria, busca/filtros, imagens, variações e saldo | Accounts para escrita; EF Core; armazenamento de fotos |
| Conversations | Histórico de conversa e mensagens; entregar mensagens em tempo real | Accounts, Catalog, SignalR |
| Sales | Oferta, aceite/recusa, preço aceito, reserva, cancelamento e conclusão | Accounts, Catalog, Conversations, Payments |
| Payments | Registrar manualmente pagamento combinado no WhatsApp ou presencialmente, e reembolso realizado fora do sistema | Sales, Admin |
| Pós-venda (Sales) | Solicitação e decisão de cancelamento/devolução, reembolso externo, inspeção e reposição | Payments, Catalog |

Fluxo principal: Accounts → Catalog → Conversations → Sales → confirmação do pedido/WhatsApp → registro manual de pagamento → conclusão → pós-venda (quando solicitado). O catálogo não depende de autenticação para leitura.

## Autenticação e autorização

### Requisitos confirmados

- Catálogo e preços públicos.
- Conta exigida para conversar/negociar.
- E-mail verificado por código; telefone obrigatório como contato, sem validação automatizada via WhatsApp.
- Um administrador inicial. Não há cadastro público de administradores.

### Decisão aprovada na Fase 2

- ASP.NET Core Identity para usuários, hash de senha, cookie de autenticação e papéis.
- Conta Customer exige e-mail confirmado antes de conversar ou enviar oferta.
- Papel Admin é atribuído apenas por bootstrap controlado, nunca por campo de cadastro enviado pelo cliente.
- Cookie `HttpOnly`, `Secure` em produção, `SameSite` adequado, antiforgery nas alterações via formulário e SignalR autenticado pelo cookie.
- Limitar envio/reenvio de códigos e tentativas; código tem validade curta, uso único e não deve aparecer em logs.
- Telefone fica privado e obrigatório no perfil; não é fator de autenticação no MVP.
- Política `AdminOnly` protege cadastro/edição, aceite/recusa, pagamentos presenciais, cancelamento, conclusão, reembolso registrado e inspeção.
- Endpoints públicos só expõem dados de catálogo explicitamente públicos.

O login usa e-mail e senha; o código de seis dígitos confirma o e-mail, vale dez minutos, permite cinco tentativas, reenvio após sessenta segundos e uso único. O envio de produção continua pendente; desenvolvimento usa caixa de saída local e testes usam fake.

## Contratos HTTP e tempo real

O MVP usa Razor Pages e handlers POST com antiforgery. Não há API REST pública; o transporte em tempo real do chat é `/hubs/chat`.

| Fluxo implementado | Acesso | Entrada/resultado relevante |
|---|---|---|
| `/Catalog` e `/Catalog/Details/{id}` | Público | Busca e filtros executados no banco; só produtos publicados aparecem |
| `/Conversations` | Customer verificado | Inicia e lista conversas próprias |
| `/Conversations/Details/{id}` | Participante/Admin | Histórico, ofertas, reserva, WhatsApp, pagamento e pós-venda |
| Handlers na página de conversa | Customer/Admin | Oferta, liberação, confirmação e pagamento conforme papel e dono da conversa |
| SignalR `/hubs/chat` | Participante/Admin | Associação e envio validam acesso; a mensagem é persistida antes do broadcast |
| Handlers de pós-venda | Customer/Admin | Cliente solicita; Admin decide, registra reembolso externo, inspeção e estoque |

DTOs não devem aceitar `UserId`, papel, preço pago final, status de pagamento ou saldo como autoridade do cliente. O servidor obtém usuário, preço publicado e estado do banco e valida a transição.

### Mensagem pré-preenchida para WhatsApp

Depois da oferta aceita, o cliente informa os dados do pedido e confirma. O servidor gera um número de pedido e uma URL `https://wa.me/5569992117425?text={textoCodificado}`. A mensagem segue este modelo:

> Quero realizar a compra do pedido {numero}, produto {produto}, pelo valor de R$ {valor}, tamanho/cor {variacao}, quantidade {quantidade}, para o local {local}.

O clique apenas abre o WhatsApp com o rascunho; o cliente envia. Não há webhook/retorno confiável de envio e o sistema não altera pagamento ou conclusão por causa da abertura do link. O número `5569992117425` foi fornecido pela equipe. Não incluir data no formulário ou na mensagem.

## Integrações externas

| Integração | Necessidade | Recomendação/pendência |
|---|---|---|
| Pagamento | Cliente combina com equipe pelo WhatsApp ou presencialmente; equipe registra no ModaFácil | Sem checkout, gateway ou webhook no MVP. Métodos aceitos e comprovantes ainda não foram definidos |
| E-mail | Enviar código de verificação | Escolher serviço e limites/custos; não usar WhatsApp para OTP |
| Armazenamento de imagens | Guardar até 8 imagens por anúncio, máx. 8 MB por arquivo | Bucket/objeto gerenciado em produção; persistir chave e metadados, não binário na tabela |
| WhatsApp | Encaminhar pedido confirmado à equipe e combinar pagamento | Link `wa.me` para `5569992117425` com mensagem pré-preenchida; o cliente envia manualmente. Não incluir data |
| Banco | Persistência relacional transacional | PostgreSQL com EF Core/Npgsql aprovado; hospedagem e backup pendentes, veja ADR 0003 |

Não há provedor de e-mail de produção nem storage de objetos selecionados. O cliente SignalR é servido localmente; o runtime não depende de CDN.

## Segurança, operação e requisitos não funcionais

- HTTPS em produção; cookie de sessão protegido; antiforgery quando cookie autentica mutações.
- Autorização Admin no servidor, mesmo que a UI esconda botões administrativos.
- Restringir taxa/tentativas de OTP, mensagens e criação de ofertas; bloquear abuso sem expor existência de conta.
- Verificar tipo real e tamanho de uploads; nome/chave de armazenamento aleatória; servir fotos como conteúdo, nunca executável.
- Não expor telefone/e-mail do cliente no catálogo ou para outro comprador.
- Não tratar clique no link, abertura de WhatsApp ou texto pré-preenchido como prova de envio, pagamento ou conclusão.
- Só Admin pode registrar que um pagamento externo foi recebido ou que um reembolso externo foi efetuado.
- Registrar alterações administrativas, transições de venda, operações de saldo e eventos de pagamento/refund sem incluir segredos ou dados de cartão.
- Definir backup/restauração antes de produção. Metas RPO/RTO, disponibilidade, retenção/exclusão de contas e acessibilidade precisam de decisão antes do lançamento.
- Otimizar imagens para entrega pública é recomendado, mas dimensões/formato e processamento ainda não foram decididos.
- Escala prevista de 100 clientes/500 peças: uma aplicação e banco gerenciado, sem cache distribuído, fila ou backplane SignalR no primeiro deploy; adicionar apenas após necessidade observada.

## Diagrama de implantação proposto

```mermaid
flowchart LR
  U[Cliente ou equipe<br/>browser responsivo] --> W[ModaFacil ASP.NET Core<br/>páginas, endpoints, SignalR]
  W --> DB[(Banco relacional<br/>EF Core)]
  W --> IMG[(Armazenamento de objetos<br/>fotos)]
  W --> MAIL[Provedor de e-mail<br/>código de verificação]
  W --> WA[WhatsApp da equipe<br/>rascunho wa.me]
```

PostgreSQL é o banco aprovado; hospedagem, armazenamento de imagens e provedor de e-mail de produção ainda não foram escolhidos. O WhatsApp é aberto por link; não há integração automatizada de mensagens. Pagamento é combinado externamente e lançado manualmente pela equipe.
