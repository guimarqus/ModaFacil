# Implantação e operação do ModaFácil

## Estado atual e limites

Não existe fornecedor de hospedagem, e-mail ou armazenamento de imagens aprovado. Esta página descreve um procedimento neutro para ASP.NET Core .NET 10 e PostgreSQL; valores entre `<...>` são placeholders, não decisões de infraestrutura.

## Variáveis de ambiente

| Variável | Uso | Segredo? |
|---|---|---|
| `ConnectionStrings__ModaFacil` | Conexão PostgreSQL | Sim; secret manager |
| `Store__TimeZoneId` | Fuso local para vencimentos de reserva | Não; confirmar com a operação |
| `Store__WhatsAppNumber` | Número internacional sem `+` usado no `wa.me` | Não; confirmar antes da publicação |
| `MODAFACIL_BOOTSTRAP_EMAIL` | E-mail do primeiro Admin | Dado pessoal; somente durante bootstrap |
| `MODAFACIL_BOOTSTRAP_PASSWORD` | Senha do primeiro Admin | Sim; somente durante bootstrap |
| `MODAFACIL_BOOTSTRAP_PHONE` | Contato do primeiro Admin | Dado pessoal; somente durante bootstrap |
| `MODAFACIL_BOOTSTRAP_NAME` | Nome do primeiro Admin | Dado pessoal; somente durante bootstrap |

Em desenvolvimento, o e-mail de confirmação é escrito em `Path.GetTempPath()/ModaFacil/EmailOutbox`; isso não é um transporte de produção. Em `Testing`, a abstração usa fake. Fora de Development/Testing, o app falha intencionalmente até integrar e-mail e storage de produção.

## PostgreSQL e migrations

1. Provisionar PostgreSQL numa versão suportada e criar banco/usuário de aplicação com privilégios mínimos.
2. Configurar `ConnectionStrings__ModaFacil` em secret manager; nunca inserir credenciais no Git ou em `appsettings.json`.
3. Fazer backup antes da migration e executar a versão revisada do artefato com `dotnet ef database update --project ModaFacil/ModaFacil.csproj --startup-project ModaFacil/ModaFacil.csproj` em etapa controlada.
4. Confirmar em `__EFMigrationsHistory` a migration mais recente e executar smoke checks.
5. A aplicação não aplica migrations automaticamente ao iniciar.

Foi validada a aplicação de todas as sete migrations em PostgreSQL local descartável e confirmado que o model snapshot não tem alterações pendentes.

## Primeiro administrador

Depois de aplicar migrations, definir temporariamente as quatro variáveis `MODAFACIL_BOOTSTRAP_*` no ambiente isolado e executar:

```powershell
dotnet run --project ModaFacil/ModaFacil.csproj -- --bootstrap-admin
```

O comando semeia papéis e cria a conta Admin inicial; deve ser usado uma única vez. Remover as variáveis após o processo. Não há credencial padrão no código.

## Fotos, e-mail e WhatsApp

- Fotos: limite de 8 imagens por produto, 8 MB cada, JPEG/PNG/WebP. O provedor de produção está pendente. Definir durabilidade, acesso privado, lifecycle, backup e restauração antes de aceitar dados reais.
- E-mail: escolher provedor de produção, remetente autenticado, limites e monitoramento de entrega. O código de confirmação é de 6 dígitos, 10 minutos, cinco tentativas, reenvio a cada 60 segundos e uso único.
- WhatsApp: configurar número validado em `Store__WhatsAppNumber`. O app somente abre rascunho manual; não usa API de envio nem confirma que a mensagem foi enviada.

## Logs e monitoramento

O app escreve logs via providers ASP.NET Core configurados pelo host. Em produção, direcionar para sistema escolhido pela operação, restringir acesso, definir retenção e alertar por falhas de inicialização, indisponibilidade do banco, erros HTTP e falhas do e-mail. Não habilitar logging de corpo de requisição, senhas, tokens/códigos de confirmação ou dados de cartão. O ModaFácil não processa pagamento online.

## Backup e restauração

Em PostgreSQL, usar backup consistente oferecido pelo host ou `pg_dump -Fc` com credenciais por ambiente. Armazenar cópias cifradas e com acesso restrito. Backups de imagens precisam ser independentes do banco.

Exemplo para ambiente controlado (substituir valores e proteger credenciais):

```powershell
pg_dump --format=custom --file=modafacil.dump --dbname="$env:ConnectionStrings__ModaFacil"
pg_restore --clean --if-exists --dbname="$env:MODAFACIL_RESTORE_CONNECTION" modafacil.dump
```

Validar integridade e contagens no destino isolado; nunca restaurar sobre produção durante um exercício. Backup e restauração foram exercitados em bancos descartáveis nesta fase. Frequência, RPO/RTO e retenção ainda precisam de aprovação operacional.

## Release e rollback

1. Criar artefato imutável da branch/revisão aprovada; executar restore, build, testes, asset builds e verificação de vulnerabilidades sem ignorar warnings.
2. Implantar primeiro em homologação e executar smoke tests com dados sintéticos.
3. Criar backup consistente do banco e imagens antes da migration.
4. Aplicar migrations revisadas como etapa controlada e então trocar a versão da aplicação.
5. Verificar startup, login, catálogo, conversa, registro manual de pagamento e logs.
6. Para rollback de aplicação, voltar ao artefato anterior somente se for compatível com o schema atual. Não remover colunas/dados automaticamente. Se uma migration não for compatível, interromper e seguir procedimento de restauração aprovado em ambiente isolado; não improvisar rollback destrutivo.

Sem fornecedor, domínio ou procedimento do host aprovado, não há comando de deploy específico. Nenhum deploy foi realizado nesta auditoria.
