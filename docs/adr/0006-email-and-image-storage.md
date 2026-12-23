# ADR 0006: provedores de e-mail e armazenamento de fotos

- **Status:** Proposed — fornecedores ainda não selecionados.
- **Data:** 2026-12-23

## Contexto

O MVP envia código de verificação de conta por e-mail e aceita até oito fotos por produto, cada uma com até 8 MB. O orçamento mensal de operação ainda não foi definido. O chat de negociação é interno, mas o encaminhamento do pedido usa um link `wa.me`; não haverá envio automatizado de WhatsApp.

## Opções

- E-mail: SMTP existente da loja, serviço transacional gerenciado, ou solução de hospedagem com relay incluído.
- Fotos: armazenamento de objetos gerenciado, disco local do host, ou banco de dados.

## Recomendação

- Usar serviço transacional de e-mail com limites e custo mensal compatíveis; não depender de caixa de e-mail pessoal para envio automatizado em produção.
- Usar armazenamento de objetos gerenciado em produção e filesystem somente em desenvolvimento/testes.
- Persistir no banco apenas metadados/chaves das imagens.

## Consequências

- Escolhas aguardam comparação de custo/limites e aprovação.
- Configuração e credenciais ficam fora do Git.
- Testes usam fake/local e não enviam e-mail real.
- A Fase 2 usa uma caixa de saída em diretório temporário somente em desenvolvimento; produção deve falhar explicitamente até um provedor de e-mail ser aprovado e integrado.
- Upload valida tipo, tamanho e máximo de imagens antes de persistir.

## Aprovação necessária

Escolher provedor e plano antes da integração de produção. Não criar contas nem instalar SDKs durante a etapa de planejamento.
