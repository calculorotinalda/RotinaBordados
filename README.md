# RotinaBordados Studio Pro

<p align="center">
  <img src="assets/logo.png" alt="RotinaBordados Studio Pro" width="128" />
</p>

Estúdio **CAD de Bordados Profissional** em **C# (.NET 8 WinForms)** com arquitetura **MVP (Model-View-Presenter)**, motor **TrueView 3D**, base de dados **SQLite embutida** com migrações automáticas, gestão de ordens de produção e pipeline completo de compilação + instalador **Inno Setup 6**.

---

## Funcionalidades Principais
- **Estúdio CAD & Simulador TrueView 3D:**
  - Ferramentas de digitalização: **Ponto Corrido (Run)**, **Ponto Triplo**, **Pesponto**, **Ponto Cheio (Satin)** (com espaçamento automático %, divisão automática máx/mín mm e compensação de repuxo), **Enchimento Tatami**, **Retângulo**, **Elipse**, **Molde de Gola**, **Ramo Floral**, **Letras/Monogramas** (reto e em arco) e **Régua (mm)**.
  - Desenho livre (arrastar) **e** desenho ponto-a-ponto (`Enter` / botão direito / duplo clique; `Esc` para cancelar).
  - Redimensionamento interativo pelos cantos, **Simetria Automática de Gola (Eixo X=0)**, espelhar H/V, duplicar, Undo/Redo e otimização de sequência de cores.
  - **Simulador de Bordado (Stitch Player)** passo-a-passo com estimativa real de tempo de máquina (SPM).
- **Codecs Reais de Bordado:**
  - Leitura e escrita binária: **Tajima `.DST`**, **Brother `.PES`**, **Melco `.EXP`**, projeto nativo **`.RBD`**, exportação **`.SVG`** e **`.PNG` TrueView**.
  - Leitura/indexação: **Barudan `.U01`/`.U03`**, bridge **Wilcom `.EMB`** e importador de cartas de linhas **Wilcom `.TCH`**.
- **Backend SQLite Embutido (`RotinaBordados.Data`):**
  - Base de dados em `%LocalAppData%\RotinaBordados\rotinabordados.db` (modo WAL + `FOREIGN KEYS`).
  - Catálogo de desenhos com miniaturas TrueView e **Histórico de Revisões (Time-Travel)**.
  - **Ordens de Produção & Custos** (cálculo automático de metros de linha superior/bobina, tempo de máquina e preço/peça).
  - **Auto-Graduação em Lote** (`12M`, `2A`, `4A`, `5A-6A`, `7A-8A`, `10A`, `12A`) com exportação direta para **Pen USB** e **Ficha Técnica HTML**.
  - **Motor de Migrações Automáticas (`SchemaMigrations`)** com backup automático de segurança antes de cada atualização de esquema.
- **Gestor de Atualizações Integrado (`Ajuda -> Verificar Atualizações...`):**
  - Suporta atualizações a partir de **URL HTTPS** (ex.: GitHub Releases), pasta de rede ou **Pen USB** contendo `update-manifest.json`, com validação **SHA-256** e atualização *in-place* via Inno Setup preservando a base de dados do utilizador.

---

## Estrutura da Solução (MVP)
```text
RotinaBordados.sln
├── src/
│   ├── RotinaBordados.Domain   # Entidades, geometria mm, parâmetros de pontos
│   ├── RotinaBordados.Engine   # Gerador de pontos, TrueView 3D, Codecs, Custos, Ficha Técnica
│   ├── RotinaBordados.Data     # SQLite, Migrações automáticas, Repositórios, Backup online
│   └── RotinaBordados.App      # WinForms UI + MVP (IStudioView, StudioPresenter) + UpdateService
├── tests/
│   └── RotinaBordados.Tests    # Testes automatizados xUnit (Engine, Codecs, SQLite, MVP, UI)
├── assets/                     # Logótipo PNG, ícone multi-resolução .ico, gráficos Inno Setup
├── installer/                  # Script Inno Setup 6 (RotinaBordados.iss)
├── version.json                # Fonte única de versão & release notes
├── CHANGELOG.md                # Histórico de alterações
└── build.ps1                   # Pipeline completo (build, testes, publish, Inno Setup, manifest, log.txt)
```

---

## Como Compilar e Gerar Novas Atualizações
Pré-requisitos: **.NET 8 SDK** e **Inno Setup 6**.

```powershell
# Compilar versão definida em version.json (gera log.txt, instalador e update-manifest.json)
.\build.ps1

# Compilar uma nova versão e copiar o instalador para o Desktop
.\build.ps1 -Version "1.2.0" -CopyToDesktop
```

Os artefactos gerados ficam em `artifacts/installer/`:
- `RotinaBordados_StudioPro_Setup_<versao>.exe`
- `update-manifest.json` (com hash SHA-256 para o verificador de atualizações)
- `log.txt` na raiz do projeto com o registo detalhado da execução.
