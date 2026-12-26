$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $stage = Join-Path $PSScriptRoot 'bin\portable'
    foreach ($kind in 'gui','mcp') {
        $mcp = ($kind -eq 'mcp').ToString().ToLowerInvariant()
        $outDir = Join-Path $stage $kind
        dotnet publish .\CardBoardDesigner.csproj -c Release "-p:DesignerMcp=$mcp" -o $outDir --nologo
        if ($LASTEXITCODE -ne 0) { throw "$kind publish failed" }
    }
    foreach ($name in 'gui\CardBoardDesigner.exe','mcp\CardBoardDesignerMcp.exe') {
        $file = Get-Item -LiteralPath (Join-Path $stage $name)
        Copy-Item -LiteralPath $file.FullName -Destination .. -Force
        Get-Item -LiteralPath (Join-Path .. $file.Name)
    }
} finally { Pop-Location }
