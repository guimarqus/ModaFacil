# ADR 0001: monólito modular para o MVP

- **Status:** Accepted — decisão de arquitetura aprovada pelo proprietário.
- **Data:** 2026-12-23

## Contexto

O ModaFácil começa com um desenvolvedor, uma conta administradora e alvo de até 100 clientes/500 peças no primeiro ano. O repositório usa um único projeto ASP.NET Core. O MVP contém catálogo, chat, ofertas, estoque e registro manual de pagamentos externos.

## Decisão

Usar uma aplicação ASP.NET Core modular em um único deployável, com PostgreSQL via EF Core e módulos organizados por responsabilidade dentro do projeto. A plataforma alvo aprovada é .NET 10 LTS. Não usar microsserviços no MVP.

## Alternativas

- API e frontend SPA com deploy separado: maior flexibilidade, mas adiciona segunda stack e operação.
- Microsserviços: isolamento e escala por serviço, mas criam custo operacional desproporcional.
- ASP.NET Core em um projeto modular: menor custo para desenvolver e operar; favorece implantação simples.

## Consequências

- Transações de estoque e venda usam um banco relacional e ficam simples de coordenar.
- SignalR pode rodar na mesma aplicação para chat; não precisa de backplane com uma instância.
- Pastas por módulo fornecem limites sem projetos/abstrações prematuras.
- UI e banco estão definidos em ADRs próprios. Hosting, e-mail de produção e armazenamento de imagens seguem pendentes. O MVP não usa gateway de pagamento.
