$ErrorActionPreference = 'Stop'
$fx = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
$compiler = Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$references = 'mscorlib','System','System.Core','System.Web.Extensions','System.Xaml','System.Xml','System.Windows.Forms','System.Drawing','WindowsBase','PresentationCore','PresentationFramework' |
    ForEach-Object { "/reference:$fx\$_.dll" }
Push-Location $PSScriptRoot
try {
    $output = '..\CardBoardDesigner.exe'
    $sources = 'Data.cs','Controls.cs','Dialogs.cs','CardArt.cs','CardDecoration.cs','FantasyArt.cs','CardReference.cs','DesignOptions.cs','TextFinish.cs','DesignDialog.cs','BatchDesignDialog.cs','BoardExport.cs','Webp.cs','Editor.cs'
    $sources += 'RichCardText.cs','PieceSettings.cs','CardMotion.cs','AnimatedCard.cs','FreeText.cs','Collections.cs','Particles.cs'
    $options = '/noconfig','/nostdlib','/nologo','/codepage:65001','/platform:x64','/deterministic','/optimize+','/win32icon:icon.ico','/resource:Theme.xml,Theme.xml','/resource:BoardPreview.html,BoardPreview.html'
    dotnet $compiler $options /define:MURDER_BOARD /target:winexe "/out:$output" $references $sources
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    Get-Item -LiteralPath $output
    $mcp = '..\CardBoardDesignerMcp.exe'
    dotnet $compiler $options /define:MURDER_BOARD /target:exe /main:MurderBoard.Mcp "/out:$mcp" $references $sources Mcp.cs McpSchema.cs McpBoard.cs McpDesign.cs McpEditing.cs
    if ($LASTEXITCODE -ne 0) { throw 'MCP build failed' }
    Get-Item -LiteralPath $mcp
} finally { Pop-Location }
