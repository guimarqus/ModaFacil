# ModaFácil — requisitos e orientação do projeto

Este arquivo registra os requisitos e decisões fornecidos pelo proprietário do produto. Use-o como referência antes de planejar ou implementar funcionalidades. Requisitos confirmados prevalecem sobre sugestões técnicas. Não trate itens pendentes como decisões aprovadas.

## 1. Produto

- Nome atual do produto: **ModaFácil**.
- O projeto .NET e o produto se chamam **ModaFacil/ModaFácil**. O diretório do repositório continua chamado `TrocaFacil`.
- O produto é um bazar de roupas com catálogo público e negociação digital.
- Objetivo: organizar as vendas da loja, apresentar melhor as roupas e conduzir a negociação até a conclusão.
- O público prioritário é feminino, interessado em moda e inicialmente composto por pessoas de um círculo conhecido. Apesar disso, o catálogo foi definido como público.
- A negociação ocorre no chat interno. Depois de confirmar os dados do pedido, o cliente pode abrir uma conversa no WhatsApp da equipe com uma mensagem pronta; o pagamento é combinado com a equipe pelo WhatsApp ou presencialmente.

## 2. Escopo do MVP

O MVP vende somente peças pertencentes à loja.

Incluído:

- Catálogo público de peças da loja.
- Cadastro e administração dos anúncios pela equipe.
- Conta de cliente com e-mail verificado por código e telefone obrigatório como contato.
- Chat interno para negociação.
- Oferta do comprador com preço proposto.
- Aceite ou recusa da oferta pela equipe.
- Reserva e controle de disponibilidade.
- Registro manual, pela equipe, do pagamento combinado fora do sistema, incluindo pagamento tratado pelo WhatsApp ou presencialmente.
- Confirmação dos dados do pedido e abertura do WhatsApp da equipe com mensagem pré-preenchida.
- Registro de encontro e conclusão manual pela equipe.
- Solicitação e análise de cancelamento e devolução.
- Link manual para abrir conversa no WhatsApp.

Fora do MVP:

- Troca ou permuta de roupas, inclusive diferença em dinheiro.
- Consignação.
- Cadastro de anúncios por clientes.
- Comissão sobre anúncios ou consignação.
- Checkout Pix/cartão dentro do ModaFácil.
- Envio automático de mensagens pelo WhatsApp ou WhatsApp OTP. O MVP só abre um rascunho para o próprio cliente enviar.

Consignação e anúncios de terceiros podem ser considerados numa fase posterior. Caso sejam adicionados, anúncios de clientes precisarão de aprovação da equipe e as conversas serão intermediadas pela equipe, que poderá incluir o anunciante. O percentual e a regra de comissão deverão ser decididos nessa fase; não assumir a sugestão de 30% feita durante a conversa.

## 3. Acesso e contas

- Visitantes sem conta podem ver o catálogo e os preços.
- Conta é necessária para iniciar conversa e negociar.
- E-mail é verificado por código enviado por e-mail.
- Telefone é obrigatório como contato, mas não será verificado automaticamente por WhatsApp no MVP.
- O WhatsApp será aberto por link manual com texto pré-preenchido depois que o cliente preencher e confirmar os dados do pedido.
- O cliente precisa tocar em enviar no WhatsApp; abrir o link não envia a mensagem, não confirma pagamento e não conclui a venda.
- A equipe começa com uma conta administradora.
- Não há outros papéis internos confirmados para o MVP.
- Dados privados, como telefone e e-mail, não devem aparecer no catálogo público.

## 4. Catálogo e estoque

### Campos obrigatórios

- Fotos.
- Marca.
- Categoria.
- Descrição.
- Estado de conservação.
- Tamanho.
- Preço.

Estados de conservação disponíveis:

- Novo com etiqueta.
- Novo sem etiqueta.
- Excelente.
- Bom.
- Com marcas de uso.

### Fotos

- Até 8 fotos por anúncio.
- Até 8 MB por foto.
- Formatos aceitos: `JPEG`, `PNG` e `WebP`, validando assinatura real (magic bytes), extensão e MIME; sem redimensionamento obrigatório no MVP.

### Estoque e variações

- O catálogo suporta anúncios de peça única e anúncios com várias unidades/variações.
- Tamanho e cor têm quantidades de estoque separadas.
- Variações do mesmo anúncio têm o mesmo preço.
- Cada aceite/reserva deve afetar a unidade ou quantidade correspondente, e não indisponibilizar unidades não reservadas.
- Na Fase 3: `Title` é obrigatório no anúncio; categorias ficam em tabela administrada pela equipe (com seed inicial); tamanho e cor são texto livre normalizado com unicidade por `(ProductId, Size, Color)` — peças de mesma cor/tamanho com estado de conservação diferente viram anúncio separado.

### Descoberta

O catálogo deve oferecer:

- Busca por texto.
- Filtro por categoria.
- Filtro por tamanho.
- Filtro por marca.
- Filtro por faixa de preço.

## 5. Ofertas, negociação e reserva

- O comprador pode propor um preço diferente do preço anunciado.
- A equipe aceita ou recusa a oferta.
- Contraoferta da equipe não está prevista no MVP.
- O preço não pode ser editado enquanto existir oferta ou reserva ativa para a peça/unidade.
- A equipe pode alterar o preço depois que a negociação for encerrada.
- A peça/unidade fica reservada somente depois que a equipe aceita a oferta.
- A reserva dura até o fim do dia.
- O fim do dia usa o fuso local da operação; o fuso específico e a hora de encerramento ainda precisam ser configurados.
- A reserva vencida não libera estoque automaticamente. A equipe precisa encerrar/cancelar manualmente a negociação para liberar o estoque.
- Se o comprador cancelar antes do pagamento, a peça/unidade volta a ficar disponível.

## 6. Pedido, pagamento, cancelamento e conclusão

- A negociação e as informações entre cliente e equipe ficam no chat interno.
- Depois que a oferta for aceita, o cliente preenche os dados do pedido e confirma no ModaFácil.
- Após a confirmação, o sistema abre um rascunho de WhatsApp endereçado ao número da equipe.
- A mensagem pronta deve conter identificação do pedido, produto, valor acordado, tamanho/cor, quantidade e local.
- Modelo inicial: `Quero realizar a compra do pedido {numero}, produto {produto}, pelo valor de R$ {valor}, tamanho/cor {variacao}, quantidade {quantidade}, para o local {local}.` Os valores são inseridos pelo sistema a partir do pedido confirmado.
- Número de WhatsApp da equipe para o link `wa.me`: `5569992117425`. O app não usa API de envio e não sabe se a mensagem foi enviada.
- O pagamento Pix/cartão dentro do ModaFácil foi removido do MVP. Cliente e equipe combinam o pagamento pelo WhatsApp ou presencialmente.
- A equipe registra manualmente no sistema o pagamento confirmado e eventual reembolso feito fora do ModaFácil. Métodos de pagamento aceitos e comprovantes ainda precisam ser definidos.
- A equipe marca manualmente a negociação como concluída após o encontro.
- A equipe pode cancelar uma negociação em qualquer etapa.
- Se houver pagamento, o sistema registra o cancelamento; a equipe trata o reembolso externamente e registra o resultado.
- Depois de pago e antes do encontro, o comprador pode pedir cancelamento. A equipe decide e trata eventual reembolso externamente.
- A equipe registra o local combinado para o encontro, quando aplicável.
- A equipe marca manualmente a venda como concluída após o encontro.
- O comportamento em falhas, pagamentos pendentes, pagamentos duplicados e divergência entre notificação do provedor e registro interno ainda precisa ser especificado no desenho da integração.

## 7. Devoluções após conclusão

- O comprador pode abrir um pedido de devolução depois que a equipe marcar a venda como concluída.
- Não haverá prazo automático configurado no sistema; a equipe decide caso a caso.
- A equipe analisa e registra o pedido.
- Se a devolução for aprovada, a equipe faz o reembolso antes de inspecionar a peça.
- A peça permanece indisponível até ser recebida e inspecionada.
- Após a inspeção, a equipe registra a condição e decide o estado seguinte da peça.
- Critérios de elegibilidade, motivos permitidos, prazos legais/operacionais e evidências necessárias não foram definidos neste documento.

## 8. Chat e WhatsApp

- O chat interno é o canal prioritário para negociar e fechar a venda.
- Conversas devem ter histórico associado ao usuário e à negociação/anúncio.
- A equipe conduz as conversas no MVP.
- Depois que o cliente preencher e confirmar o pedido, um link abre o WhatsApp da equipe com mensagem pré-preenchida para envio manual.
- O texto contém pedido, produto, valor, tamanho/cor, quantidade e local.
- O chat interno continua sendo o canal de negociação. O WhatsApp é o canal para encaminhar o pedido confirmado e combinar o pagamento.
- Não enviar OTPs nem mensagens automaticamente pelo WhatsApp.
- Notificações por e-mail de novas mensagens e eventos ainda não foram definidas.

## 9. Equipe e administração

A conta administradora precisa administrar:

- Anúncios e estoque.
- Usuários.
- Ofertas e negociações.
- Reservas e cancelamentos.
- Pagamentos presenciais e demais registros de pagamento.
- Conclusão de vendas.
- Pedidos de cancelamento e devolução.
- Registro manual de reembolso e inspeção de peça devolvida.

## 10. Local de encontro

- Existe um local fixo prioritário para vendas/encontros.
- Outro local pode ser combinado caso a caso.
- Endereço, horários, campos de local e política de divulgação do endereço ainda não foram informados.

## 11. Escala e contexto de desenvolvimento

- Meta de capacidade no primeiro ano: até 100 clientes e 500 peças.
- O proprietário desenvolverá o sistema sozinho.
- Não há prazo rígido definido.
- Orçamento mensal para hospedagem e serviços externos ainda não foi definido.
- O proprietário conhece e quer manter a plataforma .NET/C#.

## 12. Arquitetura aprovada

Arquitetura aprovada em alto nível: aplicação web modular, em um único deployável, adequada à escala inicial e à manutenção por uma pessoa.

- ASP.NET Core em .NET 10 LTS.
- Interface responsiva para computador e celular no mesmo produto/deploy.
- Banco relacional com Entity Framework Core.
- Chat com histórico persistido e atualização em tempo real, com SignalR como opção arquitetural aprovada.
- Fotos guardadas em armazenamento de objetos; banco guarda metadados e referências.
- Registro administrativo de pagamentos combinados fora do sistema; sem checkout ou gateway no MVP.
- E-mail para códigos de verificação.
- Link manual de WhatsApp.
- Sem microsserviços no MVP.

Definidos na Fase 2: Razor Pages com Tailwind CSS, PostgreSQL com EF Core/Npgsql e ASP.NET Core Identity com e-mail, senha e confirmação por código de seis dígitos. O código vale dez minutos, permite cinco tentativas, reenvio após sessenta segundos e uso único. Ainda não definidos: hospedagem, provedor de e-mail de produção e armazenamento de fotos.

O projeto contém um esqueleto de API REST alinhado a `net10.0` na Fase 1. .NET 10 LTS preserva a escolha por .NET e mantém a aplicação numa versão suportada. Consultar a política oficial antes de escolher versão de runtime ou atualizar: https://dotnet.microsoft.com/en-us/platform/support/policy

## 13. Segurança e operação

Requisitos técnicos mínimos derivados do produto:

- HTTPS em produção.
- Autorização explícita para ações administrativas.
- E-mail de verificação com validade e limite de tentativas definidos durante a implementação.
- Validar entrada e uploads de imagem; aplicar os limites de 8 imagens e 8 MB por imagem.
- Não expor dados de contato no catálogo público.
- A ação de abrir WhatsApp não pode marcar pagamento, aceite ou conclusão como ocorridos; somente registro autenticado da equipe altera esses estados.
- Registrar ações importantes de administração, pagamento, cancelamento, devolução e alteração de estoque.
- Fazer backup do banco de dados e definir procedimento de restauração antes de produção.
- Observar requisitos de privacidade aplicáveis aos dados pessoais coletados.

Disponibilidade alvo, tempo de recuperação, retenção de dados, política de exclusão de conta e requisitos de acessibilidade ainda não foram definidos.

## 14. Entidades de domínio previstas

Modelo conceitual inicial, sujeito à implementação dos requisitos acima:

- Usuário.
- Anúncio/Produto.
- Variação de produto (tamanho/cor) e saldo de estoque.
- Foto do produto.
- Conversa e mensagem.
- Oferta.
- Negociação/reserva.
- Registro de pagamento manual.
- Solicitação de cancelamento/devolução e inspeção, persistida como `SaleAftercareRequest`.
- Histórico de eventos da venda, persistido como `SaleEvent`.
- Local combinado, armazenado em `Sale.MeetingLocation`; endereço fixo ainda não foi informado.

Não criar no MVP entidades ou fluxos de consignação, vendedor externo, repasse ou comissão sem aprovação para a fase futura.

## 15. Diretrizes para agentes e contribuidores

- Ler este arquivo antes de propor alterações de produto.
- Manter o nome de produto **ModaFácil** em interfaces e documentação nova e o nome técnico do projeto .NET como `ModaFacil`; o nome do diretório/repositório permanece `TrocaFacil`.
- Implementar primeiro o MVP definido neste documento. Não incluir consignação, anúncios de clientes, troca, comissão, checkout no sistema ou envio automático de mensagens pelo WhatsApp.
- Se uma implementação depender de uma decisão listada como indefinida, destacar a dependência e propor a menor opção compatível, sem transformar a proposta em requisito aprovado.
- Preservar segurança de autenticação, autorização, pagamento e estoque mesmo ao buscar simplicidade.
- Não trocar a arquitetura aprovada por microsserviços ou por uma stack diferente sem nova decisão do proprietário.
