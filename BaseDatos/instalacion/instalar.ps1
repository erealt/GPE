<#
    Crea la base de datos de GPE completa en un SQL Server: tablas, datos iniciales y usuarios.
    Solo para una instalación nueva: si la base de datos ya tiene tablas, no toca nada.
    Quien lo ejecuta tiene que poder crear bases de datos en ese SQL Server (sysadmin o dbcreator).

    Ejecuta, en este orden, los archivos de esta carpeta:
      01_tablas.sql             tablas, índices y triggers
      02_datos_iniciales.sql    fábrica, roles, desplegables de calidad, rutina, agua, zonas, productos
      03_usuarios.sql           usuarios del escritorio y de la web
      04_historico_excel.sql    (solo con -ConHistorico) lo ya apuntado en los Excel de mantenimiento y frágiles

    Ejemplos:
      .\instalar.ps1 -Servidor localhost
      .\instalar.ps1 -Servidor SERVIDOR\SQLEXPRESS -Base GPE -ConHistorico
#>
param(
    [Parameter(Mandatory)] [string] $Servidor,   # SERVIDOR o SERVIDOR\INSTANCIA
    [string] $Base = 'GPE',
    [switch] $ConHistorico
)

$ErrorActionPreference = 'Stop'

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'No se encuentra sqlcmd. Hay que instalarlo o ejecutar este script desde un equipo que lo tenga.'
}

$archivos = @('01_tablas.sql', '02_datos_iniciales.sql', '03_usuarios.sql')
if ($ConHistorico) { $archivos += '04_historico_excel.sql' }
foreach ($archivo in $archivos) {
    if (-not (Test-Path (Join-Path $PSScriptRoot $archivo))) { throw "Falta $archivo junto a este script." }
}

function Consultar($baseDatos, $sql) {
    $conexion = New-Object System.Data.SqlClient.SqlConnection(
        "Server=$Servidor;Database=$baseDatos;Integrated Security=True;TrustServerCertificate=True;")
    $conexion.Open()
    try {
        $comando = $conexion.CreateCommand()
        $comando.CommandText = $sql
        return $comando.ExecuteScalar()
    }
    finally { $conexion.Close() }
}

if ((Consultar 'master' "SELECT DB_ID('$Base')") -is [DBNull]) {
    Write-Host "Creando la base de datos $Base..."
    [void](Consultar 'master' "CREATE DATABASE [$Base]")
}
elseif ((Consultar 'master' "SELECT COUNT(*) FROM [$Base].sys.tables") -gt 0) {
    throw "La base de datos $Base ya tiene tablas en $Servidor. No se ha cambiado nada."
}

foreach ($archivo in $archivos) {
    Write-Host "Ejecutando $archivo..."
    # -I: lo necesitan las columnas calculadas. -f 65001: por las tildes. -C: acepta el certificado del servidor.
    $salida = sqlcmd -S $Servidor -E -C -b -I -f 65001 -d $Base -i (Join-Path $PSScriptRoot $archivo)
    if ($LASTEXITCODE -ne 0) {
        $salida | ForEach-Object { Write-Host $_ }
        throw "Ha fallado $archivo. La instalación se ha parado en ese punto: borra la base $Base y vuelve a empezar."
    }
}

Write-Host ""
Write-Host "Base de datos $Base lista en $Servidor."
Write-Host "Usuarios: admin, celia, alba, marcoantonio, ana, lidia, cati, antonioraul (contraseñas en 03_usuarios.sql: cámbialas)."
