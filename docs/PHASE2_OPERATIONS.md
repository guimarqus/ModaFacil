# Operação local — contas e banco

## Configuração

- Defina `ConnectionStrings__ModaFacil` no ambiente ou use ASP.NET Core User Secrets. A aplicação falha explicitamente quando a conexão não está configurada.
- Não coloque a connection string, senha de banco ou senha do administrador em `appsettings.json` ou no Git.
- O PostgreSQL foi aprovado; provedor de e-mail de produção e hospedagem ainda precisam de aprovação. A aplicação em produção falha até essa integração ser configurada.
- Em desenvolvimento, códigos de confirmação são escritos em arquivos individuais em `Path.GetTempPath()/ModaFacil/EmailOutbox`. Em testes, o emissor é substituído por um fake em memória. Códigos não são escritos em logs. O reenvio solicita a senha e respeita o intervalo de 60 segundos.

## Preparar o banco

Depois de configurar a connection string para um banco PostgreSQL que você controla:

```powershell
dotnet ef database update --project ModaFacil/ModaFacil.csproj --startup-project ModaFacil/ModaFacil.csproj
```

A migration não é aplicada automaticamente no início da aplicação. Revise e aplique migrations de produção em uma etapa controlada.

## Criar o primeiro administrador

Após aplicar a migration, defina fora do Git `MODAFACIL_BOOTSTRAP_EMAIL`, `MODAFACIL_BOOTSTRAP_PASSWORD`, `MODAFACIL_BOOTSTRAP_PHONE` e `MODAFACIL_BOOTSTRAP_NAME`. Então execute:

```powershell
dotnet run --project ModaFacil/ModaFacil.csproj -- --bootstrap-admin
```

O comando cria os papéis `Customer` e `Admin`, atribui `Admin` à primeira conta confirmada e recusa uma segunda execução. Remova as variáveis de bootstrap do ambiente após o uso. Não há endpoint público para criar administradores.

## Validação da migration

Os testes `PostgresConcurrencyTests` criam um schema aleatório dentro do banco `postgres` do cluster descartável, aplicam todas as migrations e removem esse schema no teardown. A connection string administrativa deve apontar ao cluster PostgreSQL local descartável:

```powershell
$env:MODAFACIL_TEST_POSTGRES_ADMIN = 'Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres;Password=...'
dotnet test ModaFacil.slnx -m:1
Remove-Item Env:MODAFACIL_TEST_POSTGRES_ADMIN
```

Os testes não usam WhatsApp ou e-mail reais. Nunca configure a variável para banco compartilhado/produção. O harness cria um schema exclusivo por teste e o remove ao terminar.

## Interface

O CSS Tailwind e o cliente SignalR compilados/copied estão em `ModaFacil/wwwroot/`. Após alterar páginas ou atualizar o cliente, execute `npm ci`, `npm run build:css` e `npm run build:client` dentro de `ModaFacil/`.
