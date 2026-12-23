# ADR 0002: interface no mesmo projeto ASP.NET Core

- **Status:** Accepted — Razor Pages e Tailwind CSS aprovados pelo proprietário na Fase 2.
- **Data:** 2026-12-23

## Contexto

O produto precisa funcionar em computador e celular. O proprietário conhece .NET/C#, desenvolverá sozinho e a arquitetura exige um deployável. O chat precisa de atualização em tempo real.

## Opções

1. Razor Pages no projeto ASP.NET Core, com CSS responsivo, endpoints JSON onde necessário e SignalR para mensagens.
2. MVC no mesmo projeto, com views e controllers.
3. Blazor Web App no mesmo projeto.
4. SPA independente consumindo API.

## Decisão

Usar Razor Pages no projeto ASP.NET Core e Tailwind CSS compilado para um arquivo estático. Endpoints JSON e SignalR serão adicionados somente quando os módulos futuros precisarem deles.

## Consequências

- Menos tooling e uma única publicação.
- Um cliente JavaScript pequeno será necessário para SignalR.
- MVC permanece equivalente se o proprietário preferir controllers/views; SPA fica fora do MVP salvo nova decisão.
- Tailwind é compilado por CLI; o CSS gerado é servido pela aplicação, sem dependência de CDN em execução.

## Pendências

O desenho visual do catálogo e das páginas administrativas pertence às fases correspondentes.
