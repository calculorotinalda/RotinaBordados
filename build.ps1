<#
.SYNOPSIS
    RotinaBordados Studio Pro — Build, Test, Publish, Inno Setup & Update Manifest Pipeline
.DESCRIPTION
    Le a versao centralizada em version.json (ou parametro -Version), compila em Release,
    executa testes xUnit, publica self-contained win-x64 com SQLite e icones, compila o
    instalador Inno Setup 6 (preparado para atualizacoes in-place), gera update-manifest.json
    com SHA-256 para distribuicao de futuras atualizacoes, e regista tudo em log.txt na raiz.
.EXAMPLE
    .\build.ps1
.EXAMPLE
    .\build.ps1 -Version "1.2.0" -CopyToDesktop
#>

[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$DownloadBaseUrl = "",
    [switch]$CopyToDesktop,
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $ProjectRoot

$LogFile = Join-Path $ProjectRoot "log.txt"
$VersionJsonPath = Join-Path $ProjectRoot "version.json"
$PublishDir = Join-Path $ProjectRoot "artifacts\publish"
$InstallerOutDir = Join-Path $ProjectRoot "artifacts\installer"
$IssScript = Join-Path $ProjectRoot "installer\RotinaBordados.iss"
$IconPath = Join-Path $ProjectRoot "assets\rotinabordados.ico"
$Stopwatch = [System.Diagnostics.Stopwatch]::StartNew()

# Initialize fresh log.txt in project root
"" | Out-File -FilePath $LogFile -Encoding UTF8

function Write-Log {
    param(
        [string]$Message,
        [ValidateSet("INFO", "STEP", "OK", "WARN", "ERROR")]
        [string]$Level = "INFO"
    )
    $ts = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
    $line = "[$ts] [$Level] $Message"
    Add-Content -Path $LogFile -Value $line -Encoding UTF8
    switch ($Level) {
        "STEP"  { Write-Host "`n$line" -ForegroundColor Cyan }
        "OK"    { Write-Host $line -ForegroundColor Green }
        "WARN"  { Write-Host $line -ForegroundColor Yellow }
        "ERROR" { Write-Host $line -ForegroundColor Red }
        default { Write-Host $line }
    }
}

function Invoke-LoggedCommand {
    param(
        [string]$Title,
        [string]$FilePath,
        [string[]]$Arguments
    )
    Write-Log -Level "STEP" -Message "$Title -> $FilePath $($Arguments -join ' ')"
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $output = & $FilePath @Arguments 2>&1
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $prevPref

    foreach ($line in $output) {
        $text = "$line"
        Add-Content -Path $LogFile -Value $text -Encoding UTF8
        Write-Host $text
    }

    if ($exitCode -ne 0) {
        Write-Log -Level "ERROR" -Message "$Title falhou com codigo de saida $exitCode."
        throw "$Title falhou (ExitCode=$exitCode). Consulte $LogFile."
    }
    Write-Log -Level "OK" -Message "$Title concluido com sucesso."
}

try {
    # Load centralized version.json
    $verMeta = $null
    if (Test-Path $VersionJsonPath) {
        $verMeta = Get-Content -Path $VersionJsonPath -Raw -Encoding UTF8 | ConvertFrom-Json
    }
    if ([string]::IsNullOrWhiteSpace($Version)) {
        $Version = if ($verMeta -and $verMeta.version) { "$($verMeta.version)" } else { "1.1.0" }
    }
    $AssemblyVer = "$Version.0"
    $Channel = if ($verMeta -and $verMeta.channel) { "$($verMeta.channel)" } else { "stable" }
    $ReleaseNotes = if ($verMeta -and $verMeta.releaseNotes) { @($verMeta.releaseNotes) } else { @("Atualizacao RotinaBordados Studio Pro v$Version") }

    Write-Log -Level "STEP" -Message "=================================================================="
    Write-Log -Level "STEP" -Message "RotinaBordados Studio Pro v$Version — Build & Release Pipeline"
    Write-Log -Level "INFO" -Message "Diretorio Raiz : $ProjectRoot"
    Write-Log -Level "INFO" -Message "Log Output     : $LogFile"
    Write-Log -Level "INFO" -Message "Versao Alvo    : $Version ($Channel)"
    Write-Log -Level "INFO" -Message "Configuracao   : $Configuration ($Runtime)"
    Write-Log -Level "INFO" -Message "Maquina / User : $env:COMPUTERNAME / $env:USERNAME"

    # 1. Verify required assets & tools
    Write-Log -Level "STEP" -Message "1. Verificacao de ferramentas e assets de marca"
    if (-not (Test-Path $IconPath)) {
        throw "Icone obrigatorio nao encontrado: $IconPath"
    }
    Write-Log -Level "OK" -Message "Icone verificado: $IconPath ($((Get-Item $IconPath).Length) bytes)"

    $dotnetVer = (& dotnet --version)
    Write-Log -Level "INFO" -Message "dotnet SDK ativo: $dotnetVer"

    $isccCandidates = @(
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 5\ISCC.exe"
    )
    $isccExe = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $isccExe) {
        $cmdIscc = Get-Command iscc -ErrorAction SilentlyContinue
        if ($cmdIscc) { $isccExe = $cmdIscc.Source }
    }
    if (-not $isccExe) {
        throw "Inno Setup (ISCC.exe) nao encontrado. Instale o Inno Setup 6."
    }
    Write-Log -Level "OK" -Message "Inno Setup detetado: $isccExe"

    # 2. Clean previous publish dir
    Write-Log -Level "STEP" -Message "2. Limpeza de diretorios de publicacao"
    if (Test-Path $PublishDir) { Remove-Item -Path $PublishDir -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $PublishDir, $InstallerOutDir | Out-Null

    # 3. Restore
    Invoke-LoggedCommand -Title "3. Restore NuGet" -FilePath "dotnet" -Arguments @("restore", "RotinaBordados.sln")

    # 4. Build Solution with synced version
    Invoke-LoggedCommand -Title "4. Build Solution ($Configuration v$Version)" -FilePath "dotnet" -Arguments @(
        "build", "RotinaBordados.sln", "-c", $Configuration, "--no-restore",
        "-p:Version=$Version", "-p:AssemblyVersion=$AssemblyVer", "-p:FileVersion=$AssemblyVer"
    )

    # 5. Run xUnit Tests
    if (-not $SkipTests) {
        Invoke-LoggedCommand -Title "5. Testes Automatizados (xUnit)" -FilePath "dotnet" -Arguments @(
            "test", "tests\RotinaBordados.Tests\RotinaBordados.Tests.csproj",
            "-c", $Configuration, "--no-build", "--verbosity", "normal"
        )
    } else {
        Write-Log -Level "WARN" -Message "5. Testes ignorados por parametro -SkipTests."
    }

    # 6. Publish Self-Contained Windows x64 App
    Invoke-LoggedCommand -Title "6. Publish Self-Contained ($Runtime v$Version)" -FilePath "dotnet" -Arguments @(
        "publish",
        "src\RotinaBordados.App\RotinaBordados.App.csproj",
        "-c", $Configuration,
        "-r", $Runtime,
        "--self-contained", "true",
        "-p:Version=$Version",
        "-p:AssemblyVersion=$AssemblyVer",
        "-p:FileVersion=$AssemblyVer",
        "-p:PublishReadyToRun=true",
        "-p:IncludeNativeLibrariesForSelfExtract=true",
        "-o", $PublishDir
    )

    $publishedFiles = Get-ChildItem -Path $PublishDir -Recurse -File
    $publishMB = [math]::Round(($publishedFiles | Measure-Object Length -Sum).Sum / 1MB, 2)
    Write-Log -Level "OK" -Message "Publicacao concluida: $($publishedFiles.Count) ficheiros ($publishMB MB) em $PublishDir"

    # 7. Compile Inno Setup Installer with injected MyAppVersion
    Invoke-LoggedCommand -Title "7. Compilacao Instalador Inno Setup (v$Version)" -FilePath $isccExe -Arguments @(
        "/DMyAppVersion=$Version",
        $IssScript
    )

    # 8. Artifact Verification, SHA-256 & update-manifest.json Generation
    Write-Log -Level "STEP" -Message "8. Verificacao do instalador e geracao do update-manifest.json"
    $expectedExe = Join-Path $InstallerOutDir "RotinaBordados_StudioPro_Setup_$Version.exe"
    $installer = if (Test-Path $expectedExe) { Get-Item $expectedExe } else { Get-ChildItem -Path $InstallerOutDir -Filter "*.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1 }
    if (-not $installer) {
        throw "Nenhum ficheiro instalador .exe encontrado em $InstallerOutDir"
    }
    $hash = (Get-FileHash -Path $installer.FullName -Algorithm SHA256).Hash
    $sizeMB = [math]::Round($installer.Length / 1MB, 2)

    $downloadUrl = ""
    if (-not [string]::IsNullOrWhiteSpace($DownloadBaseUrl)) {
        $downloadUrl = "$($DownloadBaseUrl.TrimEnd('/'))/$($installer.Name)"
    }

    $manifestObj = [ordered]@{
        productName       = "RotinaBordados Studio Pro"
        version           = $Version
        releaseDate       = (Get-Date -Format "yyyy-MM-dd")
        channel           = $Channel
        installerFileName = $installer.Name
        downloadUrl       = $downloadUrl
        sha256            = $hash
        sizeBytes         = $installer.Length
        releaseNotes      = $ReleaseNotes
    }
    $manifestPath = Join-Path $InstallerOutDir "update-manifest.json"
    $manifestObj | ConvertTo-Json -Depth 5 | Out-File -FilePath $manifestPath -Encoding UTF8
    Write-Log -Level "OK" -Message "Manifesto de atualizacao gerado: $manifestPath"

    if ($CopyToDesktop) {
        $desktop = [Environment]::GetFolderPath('Desktop')
        $desktopDest = Join-Path $desktop $installer.Name
        Copy-Item -Path $installer.FullName -Destination $desktopDest -Force
        Write-Log -Level "OK" -Message "Instalador copiado para Desktop: $desktopDest"
    }

    $Stopwatch.Stop()
    Write-Log -Level "OK" -Message "Instalador criado : $($installer.FullName)"
    Write-Log -Level "OK" -Message "Tamanho           : $sizeMB MB"
    Write-Log -Level "OK" -Message "SHA-256           : $hash"
    Write-Log -Level "OK" -Message "Tempo total       : $([math]::Round($Stopwatch.Elapsed.TotalSeconds, 2)) segundos"
    Write-Log -Level "OK" -Message "BUILD PIPELINE v$Version CONCLUIDO COM SUCESSO!"
    exit 0
}
catch {
    $Stopwatch.Stop()
    Write-Log -Level "ERROR" -Message "ERRO FATAL: $($_.Exception.Message)"
    Write-Log -Level "ERROR" -Message "StackTrace: $($_.ScriptStackTrace)"
    exit 1
}
