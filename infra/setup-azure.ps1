# Prepara un ambiente (QA o producción) en Azure. Recursos propios de Préstamos, en opciones gratuitas.
# Se puede ejecutar de nuevo: no vuelve a generar los secretos de una aplicación que ya existe.
# Ningún secreto se muestra ni se guarda en disco.
#
#   ./infra/setup-azure.ps1 -Environment production -Image ghcr.io/soygustavofernandez/prestamos:<sha>
#   ./infra/setup-azure.ps1 -Environment qa
#
# Si la imagen es privada, añadir -RegistryServer, -RegistryUser y -RegistryPassword.
param(
    [Parameter(Mandatory)]
    [ValidateSet('qa', 'production')]
    [string]$Environment,
    [string]$Subscription = '7be37ef8-b0a2-4498-9f97-dae402943c21', # Azure for Students
    [string]$Location = 'brazilsouth',
    # El subject OIDC que muestra GitHub Actions. Distingue mayúsculas.
    [string]$Subject = "repo:SoyGustavoFernandez@44619972/Prestamos@1507752079:environment:$Environment",
    [string]$Image = '',
    [string]$RegistryServer = '',
    [string]$RegistryUser = '',
    [string]$RegistryPassword = ''
)

$ErrorActionPreference = 'Stop'

# Los nombres deben coincidir con los de .github/workflows/deploy.yml. QA conserva los que tenía como UAT.
if ($Environment -eq 'qa') {
    $Sufijo = 'uat'
    $AppName = 'ca-prestamos'
    $Dominio = 'prestamosqa.kompila.pe'
}
else {
    $Sufijo = 'prod'
    $AppName = 'ca-prestamos-prod'
    $Dominio = 'prestamos.kompila.pe'
}
$ResourceGroup = "rg-prestamos-$Sufijo"
$EnvName = "cae-prestamos-$Sufijo"
$LogName = "log-prestamos-$Sufijo"
$SqlServerName = "sql-prestamos-$Sufijo-gfs"
$StorageName = "stprestamos${Sufijo}gfs"

# Ejecuta az siempre contra la suscripción indicada y se detiene si falla.
function Invoke-Az {
    $salida = & az @args --subscription $Subscription --only-show-errors
    if ($LASTEXITCODE -ne 0) { throw "Fallo: az $($args[0]) $($args[1]) $($args[2])" }
    $salida
}

function New-Secreto([int]$Bytes = 48) {
    $datos = New-Object byte[] $Bytes
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($datos)
    [Convert]::ToBase64String($datos).Replace('+', 'A').Replace('/', 'b').Replace('=', '')
}

$cuenta = Invoke-Az account show --query name -o tsv
if ($cuenta -ne 'Azure for Students') { throw "Suscripción inesperada: $cuenta" }

foreach ($proveedor in 'Microsoft.App', 'Microsoft.Sql', 'Microsoft.Storage', 'Microsoft.OperationalInsights') {
    Invoke-Az provider register -n $proveedor --wait
}

Invoke-Az group create -n $ResourceGroup -l $Location --output none

Write-Host 'Registros y entorno de Container Apps...'
if (@(Invoke-Az containerapp env list -g $ResourceGroup --query "[].name" -o tsv) -notcontains $EnvName) {
    # Tope de 0.1 GB al día, dentro de la franquicia gratuita.
    Invoke-Az monitor log-analytics workspace create -g $ResourceGroup -n $LogName -l $Location --retention-time 30 --quota 0.1 --output none
    $idRegistros = Invoke-Az monitor log-analytics workspace show -g $ResourceGroup -n $LogName --query customerId -o tsv
    $claveRegistros = Invoke-Az monitor log-analytics workspace get-shared-keys -g $ResourceGroup -n $LogName --query primarySharedKey -o tsv
    Invoke-Az containerapp env create -g $ResourceGroup -n $EnvName -l $Location --environment-mode Express --logs-workspace-id $idRegistros --logs-workspace-key $claveRegistros --output none
}

Write-Host 'Almacenamiento de contratos...'
if (@(Invoke-Az storage account list -g $ResourceGroup --query "[].name" -o tsv) -notcontains $StorageName) {
    Invoke-Az storage account create -g $ResourceGroup -n $StorageName -l $Location --sku Standard_LRS --kind StorageV2 --min-tls-version TLS1_2 --allow-blob-public-access false --https-only true --output none
}

Write-Host 'Identidad de despliegue para GitHub Actions...'
$identidad = Invoke-Az identity create -g $ResourceGroup -n id-prestamos-github -l $Location -o json | ConvertFrom-Json
$idGrupo = Invoke-Az group show -n $ResourceGroup --query id -o tsv
if (-not (Invoke-Az role assignment list --scope $idGrupo --assignee $identidad.principalId --query "[].id" -o tsv)) {
    # Solo puede tocar el grupo de recursos de este ambiente.
    Invoke-Az role assignment create --assignee-object-id $identidad.principalId --assignee-principal-type ServicePrincipal --role Contributor --scope $idGrupo --output none
}
Invoke-Az identity federated-credential create -g $ResourceGroup --identity-name id-prestamos-github -n "gh-$Environment" --issuer https://token.actions.githubusercontent.com --subject $Subject --audiences api://AzureADTokenExchange --output none

$existeApp = @(Invoke-Az containerapp list -g $ResourceGroup --query "[].name" -o tsv) -contains $AppName
if (-not $existeApp -and -not $Image) {
    Write-Host 'Falta -Image: no se crea la base de datos ni la aplicación.'
    return
}

if (-not $existeApp) {
    Write-Host 'Base de datos (oferta gratuita)...'
    $claveSql = 'Aa1-' + (New-Secreto 32)
    if (@(Invoke-Az sql server list -g $ResourceGroup --query "[].name" -o tsv) -notcontains $SqlServerName) {
        Invoke-Az sql server create -g $ResourceGroup -n $SqlServerName -l $Location --admin-user prestamosadmin --admin-password $claveSql --minimal-tls-version 1.2 --output none
    }
    else {
        # La aplicación aún no existe, así que nadie usa la clave anterior.
        Invoke-Az sql server update -g $ResourceGroup -n $SqlServerName --admin-password $claveSql --output none
    }
    # "Permitir servicios de Azure": desde fuera de Azure no hay acceso.
    Invoke-Az sql server firewall-rule create -g $ResourceGroup -s $SqlServerName -n AllowAllWindowsAzureIps --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 --output none
    if (@(Invoke-Az sql db list -g $ResourceGroup -s $SqlServerName --query "[].name" -o tsv) -notcontains 'Prestamos') {
        # Si se agota la cuota gratuita del mes, la base se pausa en vez de cobrar.
        Invoke-Az sql db create -g $ResourceGroup -s $SqlServerName -n Prestamos --edition GeneralPurpose --family Gen5 --capacity 1 --compute-model Serverless --min-capacity 0.5 --auto-pause-delay 60 --max-size 32GB --backup-storage-redundancy Local --use-free-limit --free-limit-exhaustion-behavior AutoPause --output none
    }

    Write-Host 'Aplicación...'
    $fqdnSql = Invoke-Az sql server show -g $ResourceGroup -n $SqlServerName --query fullyQualifiedDomainName -o tsv
    $conexion = "Server=tcp:$fqdnSql,1433;Database=Prestamos;User Id=prestamosadmin;Password=$claveSql;Encrypt=True;Connect Timeout=90"
    $almacen = Invoke-Az storage account show-connection-string -g $ResourceGroup -n $StorageName --query connectionString -o tsv
    $argumentos = @(
        'containerapp', 'create', '-g', $ResourceGroup, '-n', $AppName, '--environment', $EnvName, '--image', $Image,
        '--ingress', 'external', '--target-port', '8080', '--cpu', '0.25', '--memory', '0.5Gi',
        '--min-replicas', '0', '--max-replicas', '1',
        '--secrets', "conn-prestamos=$conexion", "jwt-key=$(New-Secreto)", "storage-conn=$almacen",
        '--env-vars', 'ASPNETCORE_ENVIRONMENT=Production', 'ConnectionStrings__Prestamos=secretref:conn-prestamos',
        'Jwt__Key=secretref:jwt-key', 'Storage__Provider=AzureBlob', 'Storage__ConnectionString=secretref:storage-conn',
        'Database__MigrateOnStartup=true', 'Seed__Enabled=false', 'ForwardedHeaders__Enabled=true',
        'ForwardedHeaders__KnownNetworks__0=10.0.0.0/8', 'ForwardedHeaders__KnownNetworks__1=100.64.0.0/10',
        'ForwardedHeaders__KnownNetworks__2=172.16.0.0/12', 'ForwardedHeaders__KnownNetworks__3=192.168.0.0/16',
        '--output', 'none')
    if ($RegistryServer) {
        $argumentos += @('--registry-server', $RegistryServer, '--registry-username', $RegistryUser, '--registry-password', $RegistryPassword)
    }
    Invoke-Az @argumentos
}

$fqdn = Invoke-Az containerapp show -g $ResourceGroup -n $AppName --query properties.configuration.ingress.fqdn -o tsv
# El nombre de Azure (lo usa la comprobación del despliegue) y el dominio propio.
Invoke-Az containerapp update -g $ResourceGroup -n $AppName --set-env-vars "AllowedHosts=$fqdn;$Dominio" --output none

Write-Host "URL: https://$fqdn"
Write-Host "AZURE_CLIENT_ID para el ambiente '$Environment' de GitHub: $($identidad.clientId)"
