# ModaFácil

Aplicação web modular em ASP.NET Core .NET 10 para o bazar ModaFácil: catálogo público, contas confirmadas por e-mail, chat persistido, ofertas, reservas, registro manual de pagamentos externos e pós-venda.

O MVP não processa pagamentos e não envia mensagens pelo WhatsApp. Depois de confirmar um pedido, a aplicação apresenta um link `wa.me` com o texto preparado para envio manual.

## Desenvolvimento

Requisitos locais: .NET SDK 10, PostgreSQL e Node.js/npm. Configure `ConnectionStrings__ModaFacil` fora do repositório e aplique as migrations antes de iniciar. Para criar o primeiro Admin, consulte [docs/PHASE2_OPERATIONS.md](docs/PHASE2_OPERATIONS.md).

```powershell
$env:ConnectionStrings__ModaFacil = 'Host=localhost;Database=modafacil;Username=...;Password=...'
dotnet ef database update --project ModaFacil/ModaFacil.csproj --startup-project ModaFacil/ModaFacil.csproj
dotnet run --project ModaFacil/ModaFacil.csproj
```

Para recompilar CSS e o cliente SignalR, execute `npm run build:css` e `npm run build:client` no diretório `ModaFacil/`.

## Validar

```powershell
dotnet restore ModaFacil.slnx
dotnet build ModaFacil.slnx -c Release -m:1
dotnet test ModaFacil.slnx -c Release -m:1
```

Os 11 testes de concorrência PostgreSQL só rodam quando `MODAFACIL_TEST_POSTGRES_ADMIN` aponta para um cluster local descartável com permissão para criar schemas no banco `postgres`. Sem essa variável, o runner os marca como ignorados. Consulte [docs/PHASE2_OPERATIONS.md](docs/PHASE2_OPERATIONS.md) para o formato da variável. Nunca use conexão de produção ou banco compartilhado.

## Documentação

- [Arquitetura](docs/ARCHITECTURE.md)
- [Modelo de dados](docs/DATABASE.md)
- [Plano de implementação](docs/IMPLEMENTATION_PLAN.md)
- [Relatório de auditoria](docs/AUDIT_REPORT.md)
- [Relatório de testes da Fase 8](docs/TEST_REPORT.md)
- [Checklist de produção](docs/PRODUCTION_CHECKLIST.md)
- [Operação, implantação e rollback](docs/DEPLOYMENT.md)
- [Bootstrap e operação local](docs/PHASE2_OPERATIONS.md)

As pendências de hospedagem, e-mail transacional, armazenamento de fotos e configuração operacional permanecem descritas na documentação; nenhuma delas foi escolhida nesta etapa.
