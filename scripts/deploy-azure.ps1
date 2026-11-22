# Wdrożenie na Azure (darmowe progi): App Service F1 (Linux, .NET 9) + Azure SQL Database (darmowa oferta, serverless).
# Adres: https://<Name>.azurewebsites.net – HTTPS od Azure, frontend serwuje API (wwwroot), jedna domena, bez CORS.
#
#   .\scripts\deploy-azure.ps1 -Create      # raz: zakłada zasoby, ustawia konfigurację i wdraża aplikację
#   .\scripts\deploy-azure.ps1              # kolejne wdrożenia: build frontu + publish API + wysłanie paczki
#   .\scripts\deploy-azure.ps1 -Sku B1      # płatnie z kredytu: plan B1 + Always On, baza S1 (~13 + ~30 USD/mies.), bez usypiania
#   .\scripts\deploy-azure.ps1 -Sku F1      # powrót na darmowe: F1 + NOWA darmowa baza (dane przepadają, wracają dane demo)
#                                           # (-Sku nie buduje i nie wdraża aplikacji)
#
# Polityka subskrypcji (azure-free-only.policy.json) dopuszcza tylko plan F1 i B1 oraz bazę darmową albo Standard S0/S1.
# Uwaga: przy B1 + Always On darmowa baza nie zasypia (outbox odpytuje ją co 2 s) i szybko zużywa darmowy limit – na B1
# baza powinna być płatna (S0/S1). Płatnej bazy nie da się zamienić na darmową: powrót = nowa darmowa baza + dane. Subskrypcja Free Trial ma limit
# wydatków: po wyczerpaniu kredytu Azure wyłącza zasoby, nie obciąża karty. Na F1 wróć przed końcem kredytu.
#
# Wymaga: Azure CLI (winget install Microsoft.AzureCLI) i zalogowania: az login. Sekrety (hasło bazy, klucz JWT) skrypt
# generuje sam i zapisuje poza repo: %USERPROFILE%\.icanhelp\azure-<Name>.json – przy kolejnym -Create użyje tych samych.
param(
    [switch]$Create,
    [string]$Name = 'icanhelp-u',              # nazwa aplikacji = adres <Name>.azurewebsites.net (musi być wolna w całym Azure)
    [string]$Location = 'polandcentral',       # baza SQL
    [string]$AppLocation = 'swedencentral',    # plan F1 + aplikacja (nowa subskrypcja ma limit F1 = 0 w polandcentral,
                                               # germanywestcentral, northeurope; westeurope zablokowany)
    [string]$FirebaseJson = '',                # plik klucza konta serwisowego Firebase (push); pusty = push tylko w logu
    [switch]$DemoData,                         # dane demo (Marek, Tomek…) w pustej bazie – do pokazu
    [ValidateSet('', 'F1', 'B1')]
    [string]$Sku = ''                          # tylko zmiana planu (bez wdrożenia): F1 = darmowy, B1 = płatny z kredytu
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$group = "$Name-rg"
$sqlServer = "$Name-sql"
$plan = "$Name-plan"
$db = 'ICanHelp'

# Windows PowerShell 5.1 przy 'Stop' przerywa skrypt na każdej linii stderr programu (np. ostrzeżeniu az) – dlatego
# wewnątrz funkcji 'Continue', a o błędzie decyduje kod wyjścia.
function Az { $ErrorActionPreference = 'Continue'; & $azExe @args; if ($LASTEXITCODE -ne 0) { throw "az $($args[0..2] -join ' ') – błąd ($LASTEXITCODE)" } }   # bez reszty argumentów (sekrety)
function AzExists { $ErrorActionPreference = 'Continue'; & $azExe @args --only-show-errors -o none *> $null; return $LASTEXITCODE -eq 0 }
function NewSecret([int]$bytes) {
    $b = New-Object byte[] $bytes
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
    return [Convert]::ToBase64String($b)
}

$azExe = (Get-Command az -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if (-not $azExe) { throw 'Brak Azure CLI: winget install Microsoft.AzureCLI, potem nowe okno i az login.' }
if (-not (AzExists account show)) { throw 'Nie jesteś zalogowany do Azure: az login' }

function NewFreeDatabase {
    Az sql db create -g $group -s $sqlServer -n $db --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless `
        --use-free-limit --free-limit-exhaustion-behavior AutoPause --backup-storage-redundancy Local --only-show-errors -o none
}

if ($Sku -eq 'B1') {
    # B1 + Always On: aplikacja nie usypia, więc darmowa baza też by nie zasnęła (outbox co 2 s) – baza płatna S1.
    Write-Host "→ Plan $plan → B1 + Always On"
    Az appservice plan update -g $group -n $plan --sku B1 --only-show-errors -o none
    Az webapp config set -g $group -n $Name --always-on true --only-show-errors -o none
    Write-Host '→ Baza → Standard S1 (bez usypiania; dane zostają)'
    Az sql db update -g $group -s $sqlServer -n $db --edition Standard --service-objective S1 --max-size 250GB `
        --use-free-limit false --only-show-errors -o none
    Write-Host "Gotowe: B1 + S1 (https://$Name.azurewebsites.net)"
    return
}
if ($Sku -eq 'F1') {
    # Powrót na darmowe. Płatnej bazy nie da się zamienić na darmową – kasujemy ją i zakładamy nową darmową o tej samej
    # nazwie (connection string bez zmian). Dane przepadają: przy starcie migracje, kategorie i dane demo (Seed__DemoData).
    Write-Host "→ Plan $plan → F1 (bez Always On)"
    Az webapp config set -g $group -n $Name --always-on false --only-show-errors -o none
    Az appservice plan update -g $group -n $plan --sku F1 --only-show-errors -o none
    $dbFree = & { $ErrorActionPreference = 'Continue'; & $azExe sql db show -g $group -s $sqlServer -n $db --query useFreeLimit -o tsv --only-show-errors 2>$null }
    if ($dbFree -ne 'true') {
        Write-Host '→ Baza płatna → usuwam i zakładam nową darmową (dane demo wrócą przy starcie aplikacji)'
        Az webapp stop -g $group -n $Name --only-show-errors -o none
        if (AzExists sql db show -g $group -s $sqlServer -n $db) { Az sql db delete -g $group -s $sqlServer -n $db --yes --only-show-errors -o none }
        NewFreeDatabase
        Az webapp start -g $group -n $Name --only-show-errors -o none
    }
    Write-Host "Gotowe: F1 + darmowa baza (https://$Name.azurewebsites.net; pierwsze otwarcie do kilku minut)"
    return
}

if ($Create) {
    # Sekrety: raz wygenerowane, potem czytane z pliku (ponowne -Create nie zmienia hasła ani klucza).
    $secretsDir = Join-Path $env:USERPROFILE '.icanhelp'
    $secretsFile = Join-Path $secretsDir "azure-$Name.json"
    New-Item -ItemType Directory -Force $secretsDir | Out-Null
    if (Test-Path $secretsFile) {
        $secrets = Get-Content $secretsFile -Raw | ConvertFrom-Json
    } else {
        $secrets = [pscustomobject]@{
            sqlUser = 'icanhelpadmin'
            sqlPassword = 'Ih!' + ((NewSecret 18) -replace '[+/=]', 'x') + '9a'
            signingKey = NewSecret 48
        }
        $secrets | ConvertTo-Json | Set-Content -Encoding utf8 $secretsFile
        Write-Host "Sekrety zapisane w $secretsFile (poza repo)."
    }

    # Blokada kosztów: polityka na całej subskrypcji odrzuca wszystko poza darmowym F1 i darmową bazą SQL
    # (inne typy zasobów, płatne plany, bazy bez free limit, sloty, elastic pools) – płatnego zasobu nie da się założyć.
    Write-Host '→ Polityka „tylko darmowe zasoby” na subskrypcji'
    $subId = (& $azExe account show --query id -o tsv)
    $policyRule = Join-Path $PSScriptRoot 'azure-free-only.policy.json'
    # aktualizacja reguły: na chwilę zdejmujemy przypisanie (inaczej starsza wersja mogłaby zablokować zmianę)
    if (AzExists policy assignment show -n 'free-only' --scope "/subscriptions/$subId") {
        Az policy assignment delete -n 'free-only' --scope "/subscriptions/$subId" --only-show-errors -o none
    }
    Az policy definition create -n 'icanhelp-free-only' --display-name 'ICanHelp: tylko darmowe zasoby (F1 + darmowa baza SQL)' `
        --mode All --rules $policyRule --only-show-errors -o none
    Az policy assignment create -n 'free-only' --display-name 'Tylko darmowe zasoby' --policy 'icanhelp-free-only' `
        --scope "/subscriptions/$subId" --only-show-errors -o none
    foreach ($ns in 'Microsoft.Web', 'Microsoft.Sql') { Az provider register -n $ns --wait --only-show-errors -o none }

    Write-Host '→ Grupa zasobów'
    Az group create -n $group -l $Location --only-show-errors -o none

    Write-Host '→ Serwer SQL i baza (darmowa oferta: przy wyczerpaniu limitu baza się wstrzymuje, nic nie dopłacasz)'
    if (-not (AzExists sql server show -g $group -n $sqlServer)) {
        Az sql server create -g $group -n $sqlServer -l $Location -u $secrets.sqlUser -p $secrets.sqlPassword --only-show-errors -o none
    }
    # 0.0.0.0 = dostęp z usług Azure (App Service); z internetu baza zamknięta
    Az sql server firewall-rule create -g $group -s $sqlServer -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 --only-show-errors -o none
    if (-not (AzExists sql db show -g $group -s $sqlServer -n $db)) { NewFreeDatabase }

    Write-Host '→ Plan F1 (darmowy) i aplikacja (.NET 10 runtime)'
    Az appservice plan create -g $group -n $plan --sku F1 --is-linux -l $AppLocation --only-show-errors -o none
    if (-not (AzExists webapp show -g $group -n $Name)) {
        Az webapp create -g $group -p $plan -n $Name --runtime 'DOTNETCORE:10.0' --only-show-errors -o none
    }
    Az webapp config set -g $group -n $Name --web-sockets-enabled true --http20-enabled true --only-show-errors -o none
    Az webapp update -g $group -n $Name --https-only true --only-show-errors -o none

    Write-Host '→ Konfiguracja (zmienne środowiskowe aplikacji)'
    $url = "https://$Name.azurewebsites.net"
    $settings = [ordered]@{
        ASPNETCORE_ENVIRONMENT = 'Production'
        DOTNET_ROLL_FORWARD = 'Major'                  # Azure Linux nie ma już .NET 9 – aplikacja net9.0 działa na runtime 10
        ASPNETCORE_FORWARDEDHEADERS_ENABLED = 'true'
        Auth__SigningKey = $secrets.signingKey
        Storage__ImagesPath = '/home/data/images'      # /home przetrwa restart i kolejne wdrożenia
        Push__Fcm__WebAppUrl = $url
        Seed__DemoData = $DemoData.IsPresent.ToString().ToLower()
    }
    if ($FirebaseJson) {
        $raw = Get-Content $FirebaseJson -Raw
        $settings.Push__Enabled = 'true'
        $settings.Push__Fcm__ProjectId = ($raw | ConvertFrom-Json).project_id
        $settings.Push__Fcm__CredentialsJson = $raw -replace '\s*\r?\n\s*', ''
    }
    # przez plik: az.cmd na Windows psuje cudzysłowy w argumentach (JSON klucza Firebase); plik od razu kasujemy
    $settingsFile = Join-Path $env:TEMP "icanhelp-appsettings-$([guid]::NewGuid()).json"
    try {
        [IO.File]::WriteAllText($settingsFile, ($settings | ConvertTo-Json -Compress), [Text.UTF8Encoding]::new($false))
        Az webapp config appsettings set -g $group -n $Name --settings "@$settingsFile" --only-show-errors -o none
    } finally { Remove-Item $settingsFile -ErrorAction SilentlyContinue }
    $conn = "Server=tcp:$sqlServer.database.windows.net,1433;Database=$db;User ID=$($secrets.sqlUser);Password=$($secrets.sqlPassword);Encrypt=True;TrustServerCertificate=False;Connection Timeout=90"
    Az webapp config connection-string set -g $group -n $Name -t SQLAzure --settings "DefaultConnection=$conn" --only-show-errors -o none
}

# ---------- Build i wdrożenie ----------
$out = Join-Path $root '.deploy'
$publish = Join-Path $out 'publish'
$zip = Join-Path $out 'app.zip'
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null

Write-Host '→ Build frontendu (npm run build)'
Push-Location (Join-Path $root 'ICanHelp.Web')
try { $ErrorActionPreference = 'Continue'; npm run build; $ErrorActionPreference = 'Stop'; if ($LASTEXITCODE -ne 0) { throw 'npm run build – błąd' } } finally { Pop-Location }

Write-Host '→ dotnet publish (Release)'
$ErrorActionPreference = 'Continue'
dotnet publish (Join-Path $root 'ICanHelp.Api') -c Release -o $publish --nologo
$ErrorActionPreference = 'Stop'
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish – błąd' }
$wwwroot = Join-Path $publish 'wwwroot'
if (Test-Path $wwwroot) { Remove-Item -Recurse -Force $wwwroot }
Copy-Item -Recurse (Join-Path $root 'ICanHelp.Web\www') $wwwroot

Write-Host '→ Paczka i wysłanie do Azure'
# nie Compress-Archive: w PowerShell 5.1 zapisuje ścieżki z „\”, których Linux w Azure nie rozumie
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    Get-ChildItem $publish -Recurse -File | ForEach-Object {
        $entry = $_.FullName.Substring($publish.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $_.FullName, $entry, 'Optimal')
    }
} finally { $archive.Dispose() }
Az webapp deploy -g $group -n $Name --src-path $zip --type zip --clean true --only-show-errors -o none

Write-Host ''
Write-Host "Gotowe: https://$Name.azurewebsites.net  (pierwsze otwarcie może trwać ok. minuty – start aplikacji i bazy)"
