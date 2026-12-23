# ADR 0004: conta, verificação de e-mail e autorização

- **Status:** Proposed — estratégia detalhada ainda não aprovada.
- **Data:** 2026-12-23

## Contexto

Catálogo é público. Conversa/oferta exige conta. E-mail deve ser verificado com código; telefone é obrigatório como contato. Não usar WhatsApp para envio automático. Há um Admin inicial e nenhuma inscrição pública de Admin.

## Opções

- ASP.NET Core Identity com senha e código de confirmação do e-mail.
- Login sem senha com código de e-mail em toda entrada, implementado sobre Identity ou serviço próprio.
- Serviço de identidade externo, que adiciona conta e configuração de terceiro.

## Recomendação

Usar ASP.NET Core Identity e cookie de sessão no próprio aplicativo; escolher entre confirmação de e-mail apenas e código em cada login. A recomendação inicial é senha + confirmação de e-mail, por usar o caminho mais padrão e evitar implementar um mecanismo de login passwordless completo. Se a intenção do proprietário era que o código seja o próprio login, escolher passwordless antes da implementação.

Em ambos os casos: Customer e Admin autorizados por papel/política, telefone privado, códigos curtos/uso único/expiração/limite de tentativas e criação de Admin via bootstrap protegido.

## Consequências

- Não depender de WhatsApp OTP.
- Entrega de e-mail e custos passam a ser requisito operacional.
- Cookies exigem antiforgery para mutações e cuidado com autorização de SignalR.

## Aprovação necessária

Confirmar o significado do código de e-mail, validade, tentativas, cooldown e método de bootstrap do primeiro Admin.
