# Checklist de preparação para produção

Este checklist descreve o que precisa estar pronto antes de publicar o ModaFácil. Nenhum fornecedor foi escolhido ou contratado neste ciclo.

## Bloqueadores antes de produção

- [ ] Proprietário decide o que “administrar usuários” significa no MVP e aprova as ações necessárias.
- [ ] Escolher hospedagem para ASP.NET Core .NET 10 e PostgreSQL, com região, custo, backup e restauração conhecidos.
- [ ] Escolher e configurar provedor de e-mail transacional. Fazer entrega, domínio/remetente e limites de envio; não logar códigos de confirmação.
- [ ] Escolher armazenamento persistente de imagens e política de backup/retensão. Atualmente o disco local serve ao desenvolvimento e precisa ser preservado separadamente do banco.
- [ ] Confirmar fuso IANA da operação, horário limite de reserva, endereço/local fixo, horários e política de divulgação.
- [ ] Definir meios de pagamento externo aceitos e os campos administrativos para comprovante/referência.
- [ ] Definir domínio e HTTPS. Habilitar cookies seguros em produção.
- [ ] Executar restore, build e testes em pipeline/ambiente de release; revisar migration antes de aplicá-la.
- [ ] Testar backup e restauração no ambiente escolhido e documentar RPO/RTO aprovados.
- [ ] Definir monitoramento, retenção de logs, alertas e contatos para incidentes.
- [ ] Revisar privacidade, retenção e solicitações de titulares para dados pessoais coletados.

## Configuração e segurança

- [ ] Fornecer `ConnectionStrings__ModaFacil` por secret manager do ambiente.
- [ ] Configurar `Store__TimeZoneId` e `Store__WhatsAppNumber`; confirmar número oficial da equipe.
- [ ] Fazer bootstrap do primeiro Admin com `MODAFACIL_BOOTSTRAP_EMAIL`, `MODAFACIL_BOOTSTRAP_PASSWORD`, `MODAFACIL_BOOTSTRAP_PHONE` e `MODAFACIL_BOOTSTRAP_NAME`; remover as variáveis depois.
- [ ] Confirmar que a conta Admin foi validada e que nenhuma credencial padrão foi criada.
- [ ] Verificar HTTPS, política de cookie, antiforgery, permissões e limites de upload por ambiente.
- [ ] Confirmar que banco e storage não estão expostos publicamente sem necessidade.
- [ ] Confirmar logs sem senha, código de confirmação, tokens, conteúdo sensível desnecessário ou dados de pagamento.

## Antes de liberar acesso

- [ ] Aplicar migrations aprovadas em etapa controlada e registrar migration atual.
- [ ] Executar smoke test em URL de homologação com dados sintéticos.
- [ ] Validar catálogo público, registro/confirmação/login, conversa, oferta, reserva, WhatsApp manual, pagamento externo registrado, conclusão, cancelamento e devolução.
- [ ] Testar backup e restauração da base e das imagens.
- [ ] Preparar plano de rollback e confirmar artefato anterior compatível com o schema.
- [ ] Remover contas, peças, imagens e mensagens sintéticas antes de abrir o ambiente ao público.

## Estado em 28/12/2026

Build, suíte de testes, migrations, assets, fluxos locais e backup/restauração descartáveis passaram. Hospedagem, e-mail de produção, storage de produção, fuso/local, dados de comprovante e gestão de usuários permanecem pendentes. Portanto, o sistema está **apto para homologação**, não declarado apto para produção.
