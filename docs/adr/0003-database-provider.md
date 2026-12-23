# ADR 0003: provider relacional do EF Core

- **Status:** Proposed — provider ainda não selecionado.
- **Data:** 2026-12-23

## Contexto

O MVP precisa de integridade de relações, histórico de vendas e transação atômica na aceitação de ofertas. O proprietário conhece .NET; escala prevista é pequena, mas duas clientes ainda podem tentar reservar a última unidade ao mesmo tempo.

## Opções

- PostgreSQL gerenciado: open source, robusto, EF Core via provider Npgsql; requer serviço gerenciado/hosting.
- SQL Server: boa integração Microsoft/Visual Studio e suporte EF Core; custo e hospedagem dependem do plano.
- SQLite: mínimo para desenvolvimento/local; não é a recomendação para produção por limitações operacionais/concorrência para este serviço.

## Recomendação

PostgreSQL gerenciado, se custo e hospedagem escolhidos forem adequados. SQL Server é alternativa válida se a familiaridade e o serviço disponível tiverem menor custo. Não decidir por preço sem comparar hosting/backups.

## Consequências

- Aceite de oferta e reserva são implementados com transação e update condicional no provider escolhido.
- Testes de concorrência usam o mesmo tipo de banco que produção.
- Migrações EF Core ficam versionadas.

## Aprovação necessária

Escolher o provider e hospedagem antes de criar migration inicial. Nenhum pacote/provider será adicionado neste planejamento.
