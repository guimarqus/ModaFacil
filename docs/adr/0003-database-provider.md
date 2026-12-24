# ADR 0003: provider relacional do EF Core

- **Status:** Accepted — PostgreSQL com EF Core/Npgsql aprovado pelo proprietário na Fase 2.
- **Data:** 2026-12-23

## Contexto

O MVP precisa de integridade de relações, histórico de vendas e transação atômica na aceitação de ofertas. O proprietário conhece .NET; escala prevista é pequena, mas duas clientes ainda podem tentar reservar a última unidade ao mesmo tempo.

## Opções

- PostgreSQL gerenciado: open source, robusto, EF Core via provider Npgsql; requer serviço gerenciado/hosting.
- SQL Server: boa integração Microsoft/Visual Studio e suporte EF Core; custo e hospedagem dependem do plano.
- SQLite: mínimo para desenvolvimento/local; não é a recomendação para produção por limitações operacionais/concorrência para este serviço.

## Decisão

Usar PostgreSQL com o provider Npgsql para EF Core. Hospedagem e serviço gerenciado ainda não foram escolhidos.

## Consequências

- Aceite de oferta e reserva são implementados com transação e update condicional no provider escolhido.
- Testes de concorrência usam o mesmo tipo de banco que produção.
- Migrações EF Core ficam versionadas.
- Testes de concorrência usam bancos descartáveis PostgreSQL e contextos independentes; o provider InMemory não conta como prova de concorrência real.

## Pendência

Escolher hospedagem, rotina de backup e credenciais de produção antes do deploy. A connection string fica fora do Git.
