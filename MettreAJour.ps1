# TruckParts Manager — mise à jour et lancement en un double-clic.
#
# 1. Récupère la dernière version : depuis GitHub si le PC y accède, sinon depuis un fichier
#    « .bundle » envoyé par votre assistant (placé dans ce dossier ou dans Téléchargements).
# 2. Compile l'application et la lance.
# 3. Met sur le Bureau deux raccourcis : « TruckParts Manager » ouvre directement le programme (sans fenêtre noire),
#    « Mettre à jour TruckParts » relance cette mise à jour.
# La branche installée est retenue (-Branche option-design une fois suffit) : sans -Branche, la même est reprise.
#
# Compatible Windows PowerShell 5.1 (déjà installé sur Windows 10 et 11).
# Lancement : double-clic sur MettreAJour.cmd (qui appelle ce script).

param(
    [switch]$SansLancer,      # met à jour et compile, sans ouvrir l'application
    [switch]$Diagnostic,      # affiche seulement le test de connexion à GitHub
    [string]$Branche = ''       # branche à installer (ex. -Branche option-design) ; vide = la dernière installée, sinon main
)

$Depot = 'https://github.com/bouzidi-a/truckparts-manager.git'
$Dossier = $PSScriptRoot
$Projet = Join-Path $Dossier 'src\TruckParts.App\TruckParts.App.csproj'
$Exe = Join-Path $Dossier 'src\TruckParts.App\bin\Release\net10.0-windows\TruckParts.App.exe'
$FichierBranche = Join-Path $env:LOCALAPPDATA 'TruckPartsManager\branche-installee.txt'
if (-not $Branche) {
    $Branche = if (Test-Path $FichierBranche) { (Get-Content $FichierBranche -Raw).Trim() } else { '' }
    if (-not $Branche) { $Branche = 'main' }
}

function Titre($texte) { Write-Host ''; Write-Host "== $texte ==" -ForegroundColor Cyan }
function Ok($texte) { Write-Host "  [OK] $texte" -ForegroundColor Green }
function Info($texte) { Write-Host "  $texte" }
function Attention($texte) { Write-Host "  [!] $texte" -ForegroundColor Yellow }
function Erreur($texte) { Write-Host "  [X] $texte" -ForegroundColor Red }

function Pause-Fin {
    Write-Host ''
    Read-Host 'Appuyez sur Entrée pour fermer / Press Enter to close' | Out-Null
}

# Teste une connexion TCP avec un délai court (Test-NetConnection attend 20 s quand c'est bloqué).
function Test-Port($hote, $port, $delaiMs) {
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $tache = $client.ConnectAsync($hote, $port)
        if ($tache.Wait($delaiMs)) { return $client.Connected }
        return $false
    } catch {
        return $false
    } finally {
        $client.Close()
    }
}

function Diagnostic-Github {
    Titre 'Diagnostic de la connexion à GitHub / GitHub connection check'
    try {
        $ips = [System.Net.Dns]::GetHostAddresses('github.com') | ForEach-Object { $_.IPAddressToString }
        Ok "Nom github.com trouvé (DNS) : $($ips -join ', ')"
    } catch {
        Erreur "Le nom github.com est introuvable (DNS). / github.com cannot be resolved (DNS)."
    }
    if (Test-Port 'github.com' 443 6000) { Ok 'Port 443 de github.com joignable. / github.com port 443 reachable.' }
    else { Erreur 'github.com:443 ne répond pas : connexion bloquée (fournisseur internet, pare-feu, antivirus ou VPN). / github.com:443 is blocked.' }
    $proxy = (& git config --global --get http.proxy) 2>$null
    if ($proxy) { Attention "git utilise un proxy : $proxy  (pour l'enlever : git config --global --unset http.proxy)" }
    if ($env:HTTPS_PROXY) { Attention "Variable HTTPS_PROXY = $($env:HTTPS_PROXY)" }
    Info 'Si https://github.com s''ouvre dans le navigateur mais pas ici : antivirus / pare-feu qui bloque git.exe.'
    Info 'If https://github.com opens in the browser but not here: an antivirus / firewall is blocking git.exe.'
    Info 'Solutions : partage de connexion du téléphone, VPN, ou fichier .bundle envoyé par votre assistant.'
}

function Creer-Raccourcis {
    $bureau = [Environment]::GetFolderPath('Desktop')
    if (-not $bureau -or -not (Test-Path $Exe)) { return }
    try {
        $shell = New-Object -ComObject WScript.Shell
        # Le programme lui-même : il s'ouvre directement, avec son logo (refait à chaque fois pour corriger un ancien raccourci).
        $programme = $shell.CreateShortcut((Join-Path $bureau 'TruckParts Manager.lnk'))
        $programme.TargetPath = $Exe
        $programme.WorkingDirectory = Split-Path $Exe
        $programme.Description = 'TruckParts Manager'
        $programme.IconLocation = "$Exe,0"
        $programme.Save()
        # La mise à jour, à part.
        $miseAJour = $shell.CreateShortcut((Join-Path $bureau 'Mettre à jour TruckParts.lnk'))
        $miseAJour.TargetPath = Join-Path $Dossier 'MettreAJour.cmd'
        $miseAJour.WorkingDirectory = $Dossier
        $miseAJour.Description = 'Met à jour puis lance TruckParts Manager'
        $miseAJour.IconLocation = "$env:SystemRoot\System32\shell32.dll,238"
        $miseAJour.Save()
        Ok 'Raccourcis du Bureau : « TruckParts Manager » et « Mettre à jour TruckParts ». / Desktop shortcuts ready.'
    } catch {
        Attention "Raccourcis non créés : $($_.Exception.Message)"
    }
}

# ------------------------------------------------------------------ début
Set-Location $Dossier
Write-Host 'TruckParts Manager — mise à jour / update' -ForegroundColor Cyan
Write-Host "Dossier : $Dossier"

if ($Diagnostic) { Diagnostic-Github; Pause-Fin; exit 0 }

Titre 'Vérifications / Checks'
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { Erreur 'git n''est pas installé (https://git-scm.com).'; Pause-Fin; exit 1 }
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { Erreur 'Le SDK .NET 10 n''est pas installé (https://dotnet.microsoft.com).'; Pause-Fin; exit 1 }
if (-not (Test-Path (Join-Path $Dossier '.git'))) { Erreur 'Ce dossier n''est pas le projet (pas de dossier .git). Mettez MettreAJour.cmd dans le dossier du projet.'; Pause-Fin; exit 1 }
Ok 'git et .NET présents.'

# Fichiers du projet modifiés à la main : mis de côté (rien n'est perdu, « git stash list » les montre).
$modifies = & git status --porcelain --untracked-files=no
if ($modifies) {
    & git stash push -m "avant mise a jour $(Get-Date -Format 'yyyy-MM-dd HH:mm')" | Out-Null
    Attention 'Des fichiers modifiés ont été mis de côté (git stash). / Local changes were stashed.'
}

$courante = (& git branch --show-current)
if ($courante -ne $Branche) {
    & git checkout $Branche 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { & git checkout -b $Branche "origin/$Branche" 2>$null | Out-Null }
    if ($LASTEXITCODE -ne 0) { Erreur "Impossible de passer sur la branche $Branche."; Pause-Fin; exit 1 }
    Ok "Branche $Branche."
}
$avant = (& git rev-parse --short HEAD)

# Première fois : MettreAJour.cmd / .ps1 ont été copiés à la main et ne font pas encore partie du projet.
# La mise à jour va les apporter ; git refuse d'écraser un fichier non suivi, donc on retire les copies
# (le script est déjà chargé en mémoire, il continue de tourner).
foreach ($f in @('MettreAJour.ps1', 'MettreAJour.cmd')) {
    & git ls-files --error-unmatch $f 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0 -and (Test-Path (Join-Path $Dossier $f))) { Remove-Item (Join-Path $Dossier $f) -Force }
}

Titre 'Récupération de la dernière version / Getting the latest version'
$misAJour = $false
if (Test-Port 'github.com' 443 6000) {
    Info 'GitHub est joignable : téléchargement… / GitHub reachable: downloading…'
    & git pull --ff-only origin $Branche
    if ($LASTEXITCODE -eq 0) { $misAJour = $true; Ok 'Téléchargé depuis GitHub.' }
    else { Attention 'Le téléchargement depuis GitHub a échoué ; on essaie les fichiers .bundle.' }
} else {
    Attention 'GitHub n''est pas joignable depuis ce PC : recherche d''un fichier .bundle. / GitHub blocked: looking for a .bundle file.'
}

if (-not $misAJour) {
    $lieux = @($Dossier, (Join-Path $env:USERPROFILE 'Downloads'), (Join-Path $env:USERPROFILE 'Desktop'))
    $bundles = $lieux | Where-Object { Test-Path $_ } |
        ForEach-Object { Get-ChildItem -Path $_ -Filter '*.bundle' -File -ErrorAction SilentlyContinue } |
        Sort-Object LastWriteTime -Descending
    if (-not $bundles) {
        Attention 'Aucun fichier .bundle trouvé (dossier du projet, Téléchargements, Bureau).'
        Info 'Demandez à votre assistant « envoie-moi le fichier de mise à jour », enregistrez-le dans Téléchargements et relancez.'
        Info 'Ask your assistant for the update file, save it in Downloads, then run this again.'
        Diagnostic-Github
    }
    foreach ($b in $bundles) {
        & git bundle verify $b.FullName 2>$null | Out-Null
        if ($LASTEXITCODE -ne 0) { Attention "$($b.Name) : ne s'applique pas à ce PC (base manquante), ignoré."; continue }
        # Branche contenue dans le fichier : celle du projet si présente, sinon la première.
        $tetes = @(& git bundle list-heads $b.FullName | ForEach-Object { ($_ -split ' ', 2)[1] })
        $ref = $tetes | Where-Object { $_ -eq "refs/heads/$Branche" } | Select-Object -First 1
        if (-not $ref) { $ref = $tetes | Select-Object -First 1 }
        & git pull --ff-only $b.FullName $ref
        if ($LASTEXITCODE -eq 0) { $misAJour = $true; Ok "Mise à jour appliquée depuis $($b.Name)."; break }
        Attention "$($b.Name) : non appliqué."
    }
}

$apres = (& git rev-parse --short HEAD)
$version = (& git log -1 --format='%h %s')
if ($avant -ne $apres) { Ok "Nouvelle version : $version" }
else { Info "Version actuelle (inchangée) : $version" }

Titre 'Compilation / Build'
& dotnet build $Projet -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) {
    Erreur 'La compilation a échoué. Envoyez une capture de cette fenêtre à votre assistant. / Build failed: send a screenshot to your assistant.'
    Pause-Fin
    exit 1
}
Ok 'Application compilée.'

# Branche retenue pour la prochaine mise à jour sans -Branche.
New-Item -ItemType Directory -Force -Path (Split-Path $FichierBranche) | Out-Null
Set-Content -Path $FichierBranche -Value $Branche -Encoding ASCII
Info "Branche installée : $Branche (reprise à la prochaine mise à jour)."

Creer-Raccourcis

if ($SansLancer) { Pause-Fin; exit 0 }
Titre 'Lancement / Starting'
if (Test-Path $Exe) {
    Start-Process -FilePath $Exe -WorkingDirectory (Split-Path $Exe)
    Ok 'TruckParts Manager est lancé. Cette fenêtre se ferme dans 5 secondes.'
    Start-Sleep -Seconds 5
} else {
    Erreur "Programme introuvable : $Exe"
    Pause-Fin
}
