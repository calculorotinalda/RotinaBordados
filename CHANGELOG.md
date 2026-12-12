# Changelog — RotinaBordados Studio Pro

Todas as alterações relevantes do **RotinaBordados Studio Pro** são documentadas neste ficheiro.

## [1.1.1] - 2026-12-12
### Corrigido
- Corrigido o contraste de texto em todos os menus e submenus (`Ficheiro`, `Editar`, `Bordado`, `Ajuda` e `Modelos de Gola Floral`) através de um `DarkToolStripRenderer` dedicado com texto claro de alto contraste, setas de submenu douradas e separadores visíveis.
- Corrigida largura do cabeçalho superior direito para exibir integralmente a etiqueta `Desenho:`.
- Pré-preenchido o URL oficial de atualizações do GitHub em `Ajuda -> Verificar Atualizações...`.

## [1.1.0] - 2026-12-12
### Corrigido
- Corrigida recursão infinita (`StackOverflowException / 0xc00000fd`) no evento `SelectedIndexChanged` da lista `Cor-Objeto` ao selecionar ou criar objetos de bordado.
- Protegidos todos os `SplitContainer` contra erros de redimensionamento em ecrãs pequenos ou DPI elevado.
- Corrigida gestão de `ToolTip` na paleta de cores para evitar acumulação de recursos GDI.

### Melhorado
- **Ferramentas de Desenho CAD:** suporte simultâneo a desenho livre (clicar e arrastar) e desenho ponto-a-ponto (`Enter` / botão direito / duplo clique; `Esc` para cancelar) em Ponto Corrido, Ponto Cheio (Satin) e Enchimento Tatami.
- Redimensionamento interativo pelos cantos na ferramenta `Selecionar`.
- Diálogo dedicado ao inserir `Letras / Monograma` para definir texto, altura, arco e tipo de ponto.
- Dica contextual ativa no topo da área de trabalho para cada ferramenta.
- Inserção de Ramo Floral agrupada numa única operação de Undo/Redo.

### Preparação para Futuras Atualizações
- Fonte única de versão em `version.json` sincronizada automaticamente pelo `build.ps1` com o assembly C#, instalador Inno Setup e `update-manifest.json` (com hash SHA-256).
- **Motor de Migrações SQLite (`SchemaMigrations`)** com criação automática de backup de segurança em `%LocalAppData%\RotinaBordados\backups\` antes de aplicar qualquer migração futura.
- **Verificador de Atualizações Integrado** (`Ajuda -> Verificar Atualizações...`) compatível com pasta local, rede interna, Pen USB ou URL HTTPS.
- Instalador Inno Setup configurado para atualizações **in-place** (`CloseApplications=yes`, `RestartApplications=yes`, `UsePreviousAppDir=yes`) preservando integralmente a base de dados SQLite do utilizador.

## [1.0.0] - 2026-12-12
- Lançamento inicial do RotinaBordados Studio Pro (Arquitetura MVP, Motor TrueView 3D, Codecs `.DST`/`.PES`/`.EXP`/`.U01`/`.U03`/`.EMB`/`.SVG`/`.RBD`, Catálogo SQLite, Ordens de Produção, Auto-Graduação de Tamanhos, Simulador de Bordado e Ficha Técnica HTML).
