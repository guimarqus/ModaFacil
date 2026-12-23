# ADR 0002: interface no mesmo projeto ASP.NET Core

- **Status:** Proposed — recomendação, ainda não aprovada.
- **Data:** 2026-12-23

## Contexto

O produto precisa funcionar em computador e celular. O proprietário conhece .NET/C#, desenvolverá sozinho e a arquitetura exige um deployável. O chat precisa de atualização em tempo real.

## Opções

1. Razor Pages no projeto ASP.NET Core, com CSS responsivo, endpoints JSON onde necessário e SignalR para mensagens.
2. MVC no mesmo projeto, com views e controllers.
3. Blazor Web App no mesmo projeto.
4. SPA independente consumindo API.

## Recomendação

Começar com Razor Pages e SignalR, mantendo formulários e páginas no mesmo deploy. Usar endpoints JSON somente para mensagens/ações interativas. É a menor estrutura para páginas de catálogo/admin sem uma segunda aplicação.

## Consequências

- Menos tooling e uma única publicação.
- Um cliente JavaScript pequeno será necessário para SignalR.
- MVC permanece equivalente se o proprietário preferir controllers/views; SPA fica fora do MVP salvo nova decisão.
- Não adicionar componentes/UI framework externo sem necessidade comprovada.

## Aprovação necessária

Escolher Razor Pages, MVC ou Blazor antes da Fase 1 da UI. A recomendação acima não é decisão aprovada.
