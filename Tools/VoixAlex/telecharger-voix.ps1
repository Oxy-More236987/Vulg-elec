# Voix du parcours, une par une, SANS clé d'API.
#
# Pour chaque réplique du manifeste (exporté depuis Unity : Vulg'elec > Parcours réseau > Voix : exporter) :
#   1. le texte est copié dans le presse-papier ;
#   2. tu le colles sur le site d'ElevenLabs, tu génères puis tu cliques sur Télécharger ;
#   3. le script repère le .mp3 qui arrive dans ton dossier Téléchargements, le renomme
#      Parcours_<id>.mp3 et le range dans Assets/VulgElec/Phase2/Voix, puis passe à la suivante.
# La progression est enregistrée (etat-manuel.json) : tu peux t'arrêter et reprendre plus tard,
# seules les répliques nouvelles ou modifiées sont redemandées.
#
# Lancement (depuis Tools\VoixAlex) :
#   powershell -ExecutionPolicy Bypass -File telecharger-voix.ps1
# Options :
#   -Ids intro_0,metier_14   seulement ces répliques
#   -Depuis p2_accueil_0     commencer à cette réplique
#   -Refaire                 redemander aussi celles déjà faites
# Pendant l'attente : C = recopier le texte, S = passer cette réplique, Q = quitter.

param(
    [string[]]$Ids,
    [string]$Depuis,
    [switch]$Refaire,
    [string]$FichierManifeste = "repliques-parcours.json",
    [string]$Telechargements
)

$ErrorActionPreference = "Stop"
$ici = $PSScriptRoot
$racine = Resolve-Path (Join-Path $ici "..\..")

$cheminManifeste = Join-Path $ici $FichierManifeste
if (-not (Test-Path $cheminManifeste)) {
    Write-Host "Manifeste introuvable : $cheminManifeste" -ForegroundColor Red
    Write-Host "Dans Unity : Vulg'elec > Parcours réseau > Voix : exporter les répliques pour le script."
    exit 1
}
$manifeste = Get-Content $cheminManifeste -Raw -Encoding UTF8 | ConvertFrom-Json
$dossierVoix = Join-Path $racine $manifeste.dossier
New-Item -ItemType Directory -Force $dossierVoix | Out-Null

# Progression : id -> empreinte du texte au moment du téléchargement
$cheminEtat = Join-Path $ici "etat-manuel.json"
$etat = @{}
if (Test-Path $cheminEtat) {
    (Get-Content $cheminEtat -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $etat[$_.Name] = $_.Value }
}
function Save-Etat {
    $etat | ConvertTo-Json | Set-Content $cheminEtat -Encoding UTF8
}

# Dossier Téléchargements (même s'il a été déplacé)
if ($Telechargements) { $telechargements = $Telechargements }
else {
    try { $telechargements = (New-Object -ComObject Shell.Application).NameSpace("shell:Downloads").Self.Path }
    catch { $telechargements = Join-Path $env:USERPROFILE "Downloads" }
}

# Répliques à faire
$liste = @($manifeste.repliques)
if ($Ids) { $liste = @($liste | Where-Object { $Ids -contains $_.id }) }
if ($Depuis) {
    $index = [Array]::FindIndex([object[]]$liste, [Predicate[object]] { param($r) $r.id -eq $Depuis })
    if ($index -lt 0) { Write-Host "Réplique « $Depuis » introuvable." -ForegroundColor Red; exit 1 }
    $liste = @($liste[$index..($liste.Count - 1)])
}
$aFaire = @($liste | Where-Object {
    $fichier = Join-Path $dossierVoix ($manifeste.prefixe + $_.id + ".mp3")
    $Refaire -or -not (Test-Path $fichier) -or $etat[$_.id] -ne $_.empreinte
})

$caracteres = ($aFaire | ForEach-Object { $_.texte.Length } | Measure-Object -Sum).Sum
Write-Host ""
Write-Host "$($aFaire.Count) réplique(s) à télécharger ($caracteres caractères, environ autant de crédits ElevenLabs)."
Write-Host "Téléchargements surveillés : $telechargements"
Write-Host "Voix à choisir sur le site : $($manifeste.reglages.voiceId) (la même pour toutes les répliques)."
Write-Host "Site : https://elevenlabs.io/app/speech-synthesis/text-to-speech"
Write-Host "Touches pendant l'attente : C = recopier le texte, S = passer, Q = quitter."
if ($aFaire.Count -eq 0) { Write-Host "Rien à faire."; exit 0 }

$extensionsPartielles = @(".crdownload", ".part", ".tmp", ".download")
$n = 0
foreach ($r in $aFaire) {
    $n++
    $cible = Join-Path $dossierVoix ($manifeste.prefixe + $r.id + ".mp3")

    Write-Host ""
    Write-Host "[$n/$($aFaire.Count)] $($r.id)" -ForegroundColor Cyan
    Write-Host "  $($r.texte)"
    Set-Clipboard -Value $r.texte
    Write-Host "  Texte copié. Colle-le sur ElevenLabs, génère, puis télécharge le MP3..." -ForegroundColor DarkGray

    $deja = @{}
    Get-ChildItem $telechargements -File -ErrorAction SilentlyContinue | ForEach-Object { $deja[$_.FullName] = $true }

    $recu = $null
    $passer = $false
    while (-not $recu -and -not $passer) {
        $toucheDispo = $false
        try { $toucheDispo = [Console]::KeyAvailable } catch { } # pas de clavier (lancé hors console)
        if ($toucheDispo) {
            $touche = [Console]::ReadKey($true).Key
            if ($touche -eq "Q") { Save-Etat; Write-Host "Arrêt. Relance le script pour reprendre."; exit 0 }
            if ($touche -eq "S") { $passer = $true; Write-Host "  Passée." -ForegroundColor Yellow; break }
            if ($touche -eq "C") { Set-Clipboard -Value $r.texte; Write-Host "  Texte recopié." -ForegroundColor DarkGray }
        }

        $nouveau = Get-ChildItem $telechargements -File -ErrorAction SilentlyContinue |
            Where-Object { -not $deja.ContainsKey($_.FullName) -and $extensionsPartielles -notcontains $_.Extension.ToLower() } |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1

        if ($nouveau) {
            if ($nouveau.Extension.ToLower() -ne ".mp3") {
                Write-Host "  « $($nouveau.Name) » n'est pas un MP3, ignoré (choisis le format MP3 sur le site)." -ForegroundColor Yellow
                $deja[$nouveau.FullName] = $true
            }
            else {
                # Attendre la fin de l'écriture (taille stable)
                $taille = -1
                while ($taille -ne (Get-Item $nouveau.FullName).Length) {
                    $taille = (Get-Item $nouveau.FullName).Length
                    Start-Sleep -Milliseconds 500
                }
                $recu = $nouveau
            }
        }
        Start-Sleep -Milliseconds 300
    }
    if ($passer) { continue }

    Move-Item -LiteralPath $recu.FullName -Destination $cible -Force
    $etat[$r.id] = $r.empreinte
    Save-Etat
    Write-Host "  OK -> $($manifeste.prefixe)$($r.id).mp3" -ForegroundColor Green
}

Write-Host ""
Write-Host "Terminé. Dans Unity : Vulg'elec > Parcours réseau > Voix : relier les fichiers générés." -ForegroundColor Green
