# ADR 0004: conta, verificação de e-mail e autorização

- **Status:** Accepted — estratégia detalhada aprovada pelo proprietário na Fase 2.
- **Data:** 2026-12-23

## Contexto

Catálogo é público. Conversa/oferta exige conta. E-mail deve ser verificado com código; telefone é obrigatório como contato. Não usar WhatsApp para envio automático. Há um Admin inicial e nenhuma inscrição pública de Admin.

## Opções

- ASP.NET Core Identity com senha e código de confirmação do e-mail.
- Login sem senha com código de e-mail em toda entrada, implementado sobre Identity ou serviço próprio.
- Serviço de identidade externo, que adiciona conta e configuração de terceiro.

## Decisão

Usar ASP.NET Core Identity com e-mail e senha. O código enviado por e-mail confirma a conta; ele não substitui a senha em cada login. O código tem seis dígitos, expira após dez minutos, permite no máximo cinco tentativas, só pode ser usado uma vez e pode ser reenviado após sessenta segundos. O reenvio pede a senha da conta para impedir que terceiros substituam o código recebido.

Em ambos os casos: Customer e Admin autorizados por papel/política, telefone privado, códigos curtos/uso único/expiração/limite de tentativas e criação de Admin via bootstrap protegido.

## Consequências

- Não depender de WhatsApp OTP.
- Entrega de e-mail e custos passam a ser requisito operacional.
- Cookies exigem antiforgery para mutações e cuidado com autorização de SignalR.

## Operação

O primeiro Admin é criado por comando local com dados passados por variáveis de ambiente, depois da migration. A criação no PostgreSQL usa transação serializável. Não existe credencial padrão ou cadastro público de Admin.
