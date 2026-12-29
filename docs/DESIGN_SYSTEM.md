# Design system ModaFácil

## Direção

Boutique de bazar com linguagem editorial, fotografia de produto em primeiro plano e navegação de loja objetiva. A referência é estrutural: imagem grande, categorias legíveis, busca próxima ao catálogo e decisão acompanhada de conversa. O ModaFácil mantém identidade própria. Referências consultadas: [COS](https://www.cos.com/en-us/women), [Mango](https://shop.mango.com/us/en/h/women), [Aritzia](https://www.aritzia.com/us/en), [Zara](https://www.zara.com/ww/) e [Pinterest visual discovery](https://newsroom.pinterest.com/en-au/news/introducing-new-visual-search-features/).

## Tokens

| Uso | Token | Valor |
|---|---|---|
| Ação e identidade | `--wine` | `#722F45` |
| Destaque secundário | `--rose` | `#C58B96` |
| Superfície acolhedora | `--nude` | `#EAD8CF` |
| Fundo | `--paper` | `#FAF8F6` |
| Texto principal | `--ink` | `#252225` |
| Texto secundário | `--muted` | `#6D6568` |
| Sucesso/disponibilidade | `--success` | `#28734D` |

As variáveis ficam em `ModaFacil/Styles/site.css`. Títulos usam serifas disponíveis no sistema (`Iowan Old Style`, `Palatino Linotype`, `Book Antiqua`, `Georgia`); navegação e controles usam sans-serif do sistema. Nenhuma fonte ou dependência visual foi adicionada.

## Componentes

- `.mf-header`, `.mf-search`, `.mf-navigation`: cabeçalho, busca e navegação. Links visíveis no desktop; `details` vira menu recolhível no celular.
- `.mf-hero`, `.mf-hero-photo`: abertura editorial apoiada na primeira peça publicada com imagem. Sem foto, a chamada e o catálogo continuam acessíveis.
- `.mf-product-grid`, `.mf-catalog-grid`, `.mf-product-card`, `.mf-product-photo`: grid de quatro colunas em desktop, três em tablet e duas no celular; foto 3:4, tamanhos com saldo e segunda foto em hover/foco quando existir.
- `.mf-filter-drawer`: busca, categoria, tamanho, marca e faixa de preço. No celular abre como painel nativo `details`; em desktop permanece aberto.
- `.mf-product-detail`, `.mf-gallery-track`, `.mf-gallery-zoom`: galeria com scroll snap, miniaturas, contador e `<dialog>` nativo para ampliar.
- `.mf-auth`, `.mf-auth-form`, `.mf-password-toggle`: identidade para autenticação, campos e alternância de senha.
- `.mf-panel`, `.mf-button`, `.mf-muted`, `.mf-page-heading`, `.mf-empty`: padrões usados por conversas e administração.

## Interação e acessibilidade

Transições explícitas entre 180 e 350 ms, zoom leve na fotografia e resposta ao pressionar botões. `prefers-reduced-motion` reduz movimento. Há skip link, foco visível, labels, texto alternativo, ícones decorativos ocultos a leitores de tela, dimensões de imagem e lazy loading abaixo da dobra.

Breakpoints: até 700 px (menu móvel, grid de duas colunas, filtro em painel), 701–1050 px (três colunas) e acima de 1050 px (quatro colunas e filtros visíveis). Não foram inventados descontos, métricas, avaliações ou ações comerciais.

## Validação

`npm run build:css` e `npm run build:client` passaram. Taste Skill e Playwright validaram início e catálogo em 360, 375, 390, 430, 768, 1024, 1366, 1440 e 1920 px. Capturas antes/depois em `docs/artifacts/phase8/redesign-before/` e `docs/artifacts/phase8/redesign-after/`.

Taste anotou aumento vertical de 56 px quando o texto base é ampliado a 32 px em 320 px; a captura não mostra corte horizontal. O Taste também sugere oito seções na vitrine. Esse critério não se aplica ao escopo aprovado: as seções usam categorias e peças reais, sem conteúdo promocional inventado.
