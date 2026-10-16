<#
.SYNOPSIS
    Prépare le PC serveur du magasin pour TruckParts Manager en réseau (plusieurs postes).

.DESCRIPTION
    À lancer UNE fois sur le PC serveur, en administrateur, après avoir installé PostgreSQL (17 conseillé,
    https://www.postgresql.org/download/windows/ — garder le port 5432 et noter le mot de passe « postgres »).
    Le script :
      1. crée l'utilisateur « truckparts » et la base « truckparts » (ou change le mot de passe s'ils existent) ;
      2. fait écouter PostgreSQL sur le réseau du magasin et n'accepte que ce réseau (pg_hba.conf) ;
      3. redémarre le service PostgreSQL ;
      4. ouvre le port dans le pare-feu Windows, pour le réseau du magasin seulement.
    Il affiche ensuite ce qu'il faut taper sur chaque poste (Paramètres › Poste et base de données).
    Voir docs/13-multi-postes.md.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\Serveur\PreparerServeur.ps1
.EXAMPLE
    .\PreparerServeur.ps1 -Reseau 192.168.1.0/24
#>
[CmdletBinding()]
param(
    [string]$Reseau,                     # ex. 192.168.1.0/24 ; deviné depuis la carte réseau si vide
    [int]$Port = 5432,
    [string]$Base = 'truckparts',
    [string]$Utilisateur = 'truckparts'
)

$ErrorActionPreference = 'Stop'

function Ecrire([string]$texte, [ConsoleColor]$couleur = 'Gray') { Write-Host $texte -ForegroundColor $couleur }
function EnClair([Security.SecureString]$s) {
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($s)
    try { [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}

# --- Administrateur ---
$identite = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $identite.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Ecrire "Lancez ce script en administrateur (clic droit sur PowerShell › Exécuter en tant qu'administrateur)." Red
    exit 1
}

# --- PostgreSQL installé ? ---
$bin = Get-ChildItem 'C:\Program Files\PostgreSQL\*\bin\psql.exe' -ErrorAction SilentlyContinue |
    Sort-Object { [int]($_.Directory.Parent.Name -replace '\D', '') } -Descending | Select-Object -First 1
if (-not $bin) {
    Ecrire "PostgreSQL n'est pas installé sur ce PC (C:\Program Files\PostgreSQL)." Red
    Ecrire "Installez-le depuis https://www.postgresql.org/download/windows/ puis relancez ce script." Yellow
    exit 1
}
$psql = $bin.FullName
$service = Get-Service -Name 'postgresql*' | Sort-Object Name -Descending | Select-Object -First 1
if (-not $service) { Ecrire "Service PostgreSQL introuvable." Red; exit 1 }
if ($service.Status -ne 'Running') { Start-Service $service.Name }
Ecrire "PostgreSQL : $($bin.Directory.Parent.Name) (service $($service.Name))" Green

# --- Réseau du magasin ---
if (-not $Reseau) {
    $ip = Get-NetIPAddress -AddressFamily IPv4 -PrefixOrigin Dhcp, Manual -ErrorAction SilentlyContinue |
        Where-Object { $_.IPAddress -notlike '169.254.*' -and $_.IPAddress -ne '127.0.0.1' } | Select-Object -First 1
    if (-not $ip) { Ecrire "Adresse réseau introuvable : relancez avec -Reseau 192.168.x.0/24." Red; exit 1 }
    $octets = $ip.IPAddress.Split('.')
    $Reseau = if ($ip.PrefixLength -ge 24) { "$($octets[0]).$($octets[1]).$($octets[2]).0/24" } else { "$($octets[0]).$($octets[1]).0.0/16" }
}
if ($Reseau -notmatch '^\d{1,3}(\.\d{1,3}){3}/\d{1,2}$') { Ecrire "Réseau invalide : $Reseau (attendu : 192.168.1.0/24)." Red; exit 1 }
Ecrire "Réseau du magasin : $Reseau"

# --- Mots de passe ---
$motPostgres = EnClair (Read-Host "Mot de passe de l'utilisateur « postgres » (choisi à l'installation)" -AsSecureString)
do {
    $mot1 = EnClair (Read-Host "Nouveau mot de passe de la base « $Base » (8 caractères minimum, à taper ensuite sur chaque poste)" -AsSecureString)
    $mot2 = EnClair (Read-Host "Retapez-le" -AsSecureString)
    if ($mot1 -ne $mot2) { Ecrire "Les deux mots de passe sont différents." Yellow }
    elseif ($mot1.Length -lt 8) { Ecrire "8 caractères minimum." Yellow }
} while ($mot1 -ne $mot2 -or $mot1.Length -lt 8)

$env:PGPASSWORD = $motPostgres
function Sql([string]$requete, [string]$baseCible = 'postgres') {
    $sortie = & $psql -h localhost -p $Port -U postgres -d $baseCible -v ON_ERROR_STOP=1 -tAc $requete 2>&1
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL : $sortie" }
    return ($sortie | Out-String).Trim()
}

try {
    # --- 1. Utilisateur et base ---
    $motSql = $mot1.Replace("'", "''")
    if ((Sql "SELECT 1 FROM pg_roles WHERE rolname = '$Utilisateur'") -eq '1') {
        Sql "ALTER ROLE $Utilisateur WITH LOGIN PASSWORD '$motSql'" | Out-Null
        Ecrire "Utilisateur « $Utilisateur » : mot de passe changé."
    } else {
        Sql "CREATE ROLE $Utilisateur WITH LOGIN PASSWORD '$motSql'" | Out-Null
        Ecrire "Utilisateur « $Utilisateur » créé."
    }
    if ((Sql "SELECT 1 FROM pg_database WHERE datname = '$Base'") -ne '1') {
        Sql "CREATE DATABASE $Base OWNER $Utilisateur ENCODING 'UTF8' TEMPLATE template0" | Out-Null
        Ecrire "Base « $Base » créée."
    } else {
        Ecrire "Base « $Base » déjà là (rien n'est effacé)."
    }
    # citext (textes sans distinction majuscules/minuscules) : créé ici par l'administrateur, au cas où.
    Sql "CREATE EXTENSION IF NOT EXISTS citext" $Base | Out-Null

    # --- 2. Écoute réseau et accès du magasin seulement ---
    Sql "ALTER SYSTEM SET listen_addresses = '*'" | Out-Null
    $hba = Sql "SHOW hba_file"
    $ligne = "host    $Base    $Utilisateur    $Reseau    scram-sha-256"
    $contenu = Get-Content $hba -Raw
    if ($contenu -notmatch [regex]::Escape($ligne)) {
        Copy-Item $hba "$hba.avant-truckparts" -Force
        Add-Content -Path $hba -Value "`r`n# TruckParts Manager : postes du magasin`r`n$ligne" -Encoding ASCII
        Ecrire "Accès autorisé pour $Reseau (copie de l'ancien fichier : pg_hba.conf.avant-truckparts)."
    }
}
finally {
    Remove-Item Env:\PGPASSWORD -ErrorAction SilentlyContinue
}

# --- 3. Redémarrage ---
Ecrire "Redémarrage de PostgreSQL…"
Restart-Service $service.Name

# --- 4. Pare-feu ---
$nomRegle = 'TruckParts Manager - PostgreSQL'
Get-NetFirewallRule -DisplayName $nomRegle -ErrorAction SilentlyContinue | Remove-NetFirewallRule
New-NetFirewallRule -DisplayName $nomRegle -Direction Inbound -Protocol TCP -LocalPort $Port -RemoteAddress $Reseau `
    -Action Allow -Profile Private, Domain | Out-Null
Ecrire "Pare-feu : port $Port ouvert pour $Reseau (réseaux privés)."
$profil = Get-NetConnectionProfile -ErrorAction SilentlyContinue | Select-Object -First 1
if ($profil -and $profil.NetworkCategory -eq 'Public') {
    Ecrire "Attention : le réseau « $($profil.Name) » est en « Public ». Passez-le en « Privé » (Paramètres › Réseau) pour que les postes puissent se connecter." Yellow
}

# --- Ce qu'il faut taper sur les postes ---
$adresses = (Get-NetIPAddress -AddressFamily IPv4 | Where-Object { $_.IPAddress -notlike '169.254.*' -and $_.IPAddress -ne '127.0.0.1' }).IPAddress -join ', '
Ecrire ""
Ecrire "Serveur prêt." Green
Ecrire "Sur chaque poste : TruckParts › Paramètres › Poste et base de données › Régler la connexion"
Ecrire "  (ou, avant connexion : « Base de données / serveur du magasin… »)"
Ecrire "  Serveur      : $env:COMPUTERNAME   (ou $adresses)"
Ecrire "  Port         : $Port"
Ecrire "  Base         : $Base"
Ecrire "  Utilisateur  : $Utilisateur"
Ecrire "  Mot de passe : celui que vous venez de choisir"
Ecrire "Sur CE PC, cochez aussi « Ce PC est le serveur » ; et s'il a les données du magasin, « Copier les données de ce PC sur le serveur »."
Ecrire "Conseil : donnez une adresse IP fixe à ce PC (réservation DHCP dans la box)."
