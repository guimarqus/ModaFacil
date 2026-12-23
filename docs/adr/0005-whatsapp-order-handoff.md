# ADR 0005: pedido confirmado via WhatsApp e pagamentos externos registrados manualmente

- **Status:** Accepted — regra de produto confirmada pelo proprietário.
- **Data:** 2026-12-23

## Contexto

O chat interno continua sendo o canal de negociação. Depois de preencher e confirmar os dados do pedido, o cliente deve abrir o WhatsApp da equipe com uma mensagem pronta. O cliente envia a mensagem manualmente. O checkout Pix/cartão dentro do ModaFácil foi removido do MVP; pagamento é combinado com a equipe pelo WhatsApp ou presencialmente e registrado pela equipe no sistema.

## Decisão

- O ModaFácil gera número de pedido e deep link `wa.me` com texto codificado.
- O texto contém pedido, produto, preço acordado, tamanho/cor, quantidade e local.
- Abrir o link não significa que a mensagem foi enviada, que o pagamento ocorreu ou que a venda foi concluída.
- Admin registra manualmente pagamento e reembolso feitos fora do sistema.
- Não integrar API do WhatsApp, checkout de gateway ou webhooks de pagamento no MVP.

## Texto de referência

```text
Quero realizar a compra do pedido {numero}, produto {produto}, pelo valor de R$ {valor}, tamanho/cor {variacao}, quantidade {quantidade}, para o local {local}.
```

## Consequências

- Reduz custo e complexidade de gateway no MVP.
- O número oficial de WhatsApp da equipe é `5569992117425`.
- Os meios externos de pagamento aceitos ainda precisam ser fechados.
- O sistema não consegue confirmar entrega/envio da mensagem. Admin continua dono das transições de pagamento e conclusão.
- Futuro checkout interno exige nova decisão e novo ADR; não deve ser introduzido por antecipação.
