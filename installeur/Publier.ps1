# Builds the files to sell TruckParts Manager, in one folder (default: "Ready to sell" on the Desktop):
#   Installation TruckParts Manager <version>.exe  - the installer (no administrator rights needed)
#   TruckParts Manager.exe                         - the program alone (runs without installing)
#   Lisez-moi.txt, Licences tierces.txt
# Usage: powershell -ExecutionPolicy Bypass -File installeur\Publier.ps1 [-Destination "D:\Livraison"]
# Seller only: -Generateur rebuilds the activation key maker into the private folder on the Desktop (next to
# cle-secrete.pem, which is never in the repository nor in "Ready to sell").
param([string]$Destination = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Ready to sell'), [switch]$Generateur)

$ErrorActionPreference = 'Stop'
$racine = Split-Path $PSScriptRoot -Parent

if ($Generateur) {
    $prive = Get-ChildItem ([Environment]::GetFolderPath('Desktop')) -Directory -Filter 'TruckParts - G*n*rateur de cl*s*' | Select-Object -First 1
    if (-not $prive -or -not (Test-Path (Join-Path $prive.FullName 'cle-secrete.pem'))) { throw 'Private folder with cle-secrete.pem not found on the Desktop.' }
    & dotnet publish (Join-Path $racine 'outils\GenerateurCles\GenerateurCles.csproj') -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:SatelliteResourceLanguages=fr `
        -o $prive.FullName --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
    Get-ChildItem $prive.FullName | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
    return
}
$travail = Join-Path $PSScriptRoot 'bin\publication'
$version = ([xml](Get-Content (Join-Path $racine 'Directory.Build.props'))).Project.PropertyGroup.Version
if (Test-Path $travail) { Remove-Item -Recurse -Force $travail }
New-Item -ItemType Directory -Force $travail | Out-Null

function Etape($texte) { Write-Host "== $texte" -ForegroundColor Cyan }
function Lancer-Dotnet { & dotnet @args; if ($LASTEXITCODE -ne 0) { throw "dotnet $($args[0]) failed ($LASTEXITCODE)" } }

Etape "TruckParts Manager $version : one self-contained exe (no .NET to install on the PC)"
$app = Join-Path $travail 'app'
Lancer-Dotnet publish (Join-Path $racine 'src\TruckParts.App\TruckParts.App.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:SatelliteResourceLanguages=fr `
    -o $app --nologo -v quiet
$exe = Join-Path $travail 'TruckParts Manager.exe'
Move-Item (Join-Path $app 'TruckParts.App.exe') $exe

Etape 'Compressing the program for the installer'
$gz = Join-Path $travail 'TruckParts.exe.gz'
$entree = [IO.File]::OpenRead($exe)
$sortie = [IO.File]::Create($gz)
$zip = New-Object IO.Compression.GZipStream($sortie, [IO.Compression.CompressionLevel]::Optimal)
$entree.CopyTo($zip)
$zip.Dispose(); $sortie.Dispose(); $entree.Dispose()

Etape 'Uninstaller'
$projet = Join-Path $PSScriptRoot 'TruckParts.Installeur.csproj'
Lancer-Dotnet build $projet -c Release -o (Join-Path $travail 'desinstalleur') --no-incremental --nologo -v quiet
$desinstalleur = Join-Path $travail 'Desinstaller.exe'
Copy-Item (Join-Path $travail 'desinstalleur\Installation-TruckParts.exe') $desinstalleur

Etape 'Installer'
Lancer-Dotnet build $projet -c Release -o (Join-Path $travail 'installeur') --no-incremental --nologo -v quiet "-p:Charge=$gz" "-p:Desinstalleur=$desinstalleur"

Etape "Folder: $Destination"
New-Item -ItemType Directory -Force $Destination | Out-Null
Get-ChildItem $Destination -Filter 'Installation TruckParts Manager *.exe' | Remove-Item -Force
Copy-Item (Join-Path $travail 'installeur\Installation-TruckParts.exe') (Join-Path $Destination "Installation TruckParts Manager $version.exe") -Force
Copy-Item $exe (Join-Path $Destination 'TruckParts Manager.exe') -Force
(Get-Content (Join-Path $PSScriptRoot 'Lisez-moi.txt') -Raw -Encoding UTF8).Replace('{version}', $version) |
    Out-File (Join-Path $Destination 'Lisez-moi.txt') -Encoding utf8
Get-Content (Join-Path $racine 'LICENSES.md') -Raw -Encoding UTF8 | Out-File (Join-Path $Destination 'Licences tierces.txt') -Encoding utf8
Copy-Item (Join-Path $PSScriptRoot "TruckParts Manager - Worker's guide.pdf") $Destination -Force

Get-ChildItem $Destination | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
