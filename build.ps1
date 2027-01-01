[CmdletBinding()]
param([switch] $Test)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'This build requires 64-bit Windows with .NET Framework 4.8 or newer.'
}

Push-Location $PSScriptRoot
try {
    $null = New-Item -ItemType Directory -Path 'bin' -Force
    $common = @(
        '/nologo', '/optimize+', '/platform:anycpu', '/codepage:65001', '/warnaserror+',
        '/reference:System.Xaml.dll',
        "/reference:$framework\WPF\PresentationFramework.dll",
        "/reference:$framework\WPF\PresentationCore.dll",
        "/reference:$framework\WPF\WindowsBase.dll"
    )
    $app = @(
        '/win32icon:src\PathPipit.ico', '/win32manifest:src\app.manifest',
        '/resource:src\Window.xaml,Window.xaml',
        'src\Assembly.cs', 'src\Desktop.cs', 'src\Locations.cs', 'src\Launcher.cs'
    )
    & $compiler /target:winexe /out:bin\PathPipit.exe @common @app
    if ($LASTEXITCODE) { throw 'Application build failed.' }
    if ($Test) {
        & $compiler /target:exe /out:bin\Checks.exe /reference:bin\PathPipit.exe @common tests\Checks.cs
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        & .\bin\Checks.exe
        if ($LASTEXITCODE) { throw 'Tests failed.' }
    }
    Get-FileHash -Algorithm SHA256 -LiteralPath 'bin\PathPipit.exe' | Format-List
} finally {
    Pop-Location
}
